using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Perpetuum.Accounting.Characters;
using Perpetuum.Log;
using Perpetuum.Services.Mentoring;
using Perpetuum.Services.MissionEngine;
using Perpetuum.Services.MissionEngine.AdministratorObjects;
using Perpetuum.Services.MissionEngine.MissionDataCacheObjects;
using Perpetuum.Services.MissionEngine.MissionProcessorObjects;
using Perpetuum.Services.MissionEngine.Missions;
using Perpetuum.Services.MissionEngine.MissionStructures;
using Perpetuum.Services.Sessions;

namespace Perpetuum.Services.Onboarding
{
    /// <summary>
    /// Presents an already persisted onboarding mission after character selection. Enrollment and
    /// presentation are deliberately separate: login can race the asynchronous post-create start,
    /// so presentation retries for a short bounded interval without starting or mutating missions.
    /// </summary>
    public sealed class FieldCertificationPresentation
    {
        private const int MaximumAttempts = 8;
        private const int MaximumTerrainWaitAttempts = 1800;
        private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan TerrainPollDelay = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan TerrainPresentationDelay = TimeSpan.FromSeconds(4);

        private readonly ISessionManager _sessionManager;
        private readonly Lazy<MissionDataCache> _missionDataCache;
        private readonly Lazy<MissionProcessor> _missionProcessor;
        private readonly Lazy<IFieldCertificationStarterLoadout> _starterLoadout;
        private readonly CombatCertificationMissionContract _combatContract;
        private readonly IMentorResponseSink _mentorResponseSink;
        private readonly MentorOptions _mentorOptions;

        public FieldCertificationPresentation(
            ISessionManager sessionManager,
            Lazy<MissionDataCache> missionDataCache,
            Lazy<MissionProcessor> missionProcessor,
            Lazy<IFieldCertificationStarterLoadout> starterLoadout,
            CombatCertificationMissionContract combatContract,
            IMentorResponseSink mentorResponseSink,
            MentorOptions mentorOptions)
        {
            _sessionManager = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));
            _missionDataCache = missionDataCache ?? throw new ArgumentNullException(nameof(missionDataCache));
            _missionProcessor = missionProcessor ?? throw new ArgumentNullException(nameof(missionProcessor));
            _starterLoadout = starterLoadout ?? throw new ArgumentNullException(nameof(starterLoadout));
            _combatContract = combatContract ?? throw new ArgumentNullException(nameof(combatContract));
            _mentorResponseSink = mentorResponseSink ?? throw new ArgumentNullException(nameof(mentorResponseSink));
            _mentorOptions = mentorOptions ?? throw new ArgumentNullException(nameof(mentorOptions));

            _sessionManager.SessionAdded += OnSessionAdded;
        }

        private void OnSessionAdded(ISession session)
        {
            session.CharacterSelected += OnCharacterSelected;
        }

        private void OnCharacterSelected(ISession session, Character character)
        {
            if (character == null || character == Character.None || !character.IsInTraining())
                return;

            // Character selection may run inside a request transaction. Keep that ambient
            // transaction out of the delayed, read-only presentation task.
            using (ExecutionContext.SuppressFlow())
            {
                Task.Run(() => PresentWhenAvailableAsync(session, character)).LogExceptions();
            }
        }

        private async Task PresentWhenAvailableAsync(ISession session, Character character)
        {
            await Task.Delay(InitialDelay).ConfigureAwait(false);

            for (int attempt = 1; attempt <= MaximumAttempts; attempt++)
            {
                if (session.Character == null || session.Character.Id != character.Id)
                    return;

                if (TryGetActiveOnboardingMission(character, out MissionInProgress activeMission))
                {
                    bool wasDocked = character.IsDocked;
                    Present(session, character, activeMission, attempt);

                    if (wasDocked)
                    {
                        await PresentTerrainWindowsWhenDeployedAsync(
                                session,
                                character,
                                activeMission.missionGuid)
                            .ConfigureAwait(false);
                    }

                    return;
                }

                await Task.Delay(RetryDelay).ConfigureAwait(false);
            }

            Logger.Warning(
                $"onboarding character_id={character.Id} event=field_certification_not_presented " +
                $"reason=mission_not_running attempts={MaximumAttempts}");
        }

        private async Task PresentTerrainWindowsWhenDeployedAsync(
            ISession session,
            Character character,
            Guid missionGuid)
        {
            for (int attempt = 1; attempt <= MaximumTerrainWaitAttempts; attempt++)
            {
                if (!IsCurrentSession(session, character))
                    return;

                if (!character.IsDocked)
                {
                    if (character.ZoneId != FieldCertificationMissionContract.TrainingZoneId)
                        return;

                    // The docked flag changes before the terrain client has finished loading.
                    // Give it a short grace period so this prompt is visible in terrain, where
                    // the upper-right Terrain Windows control is available.
                    await Task.Delay(TerrainPresentationDelay).ConfigureAwait(false);

                    if (!IsCurrentSession(session, character) ||
                        character.IsDocked ||
                        character.ZoneId != FieldCertificationMissionContract.TrainingZoneId ||
                        !TryGetActiveOnboardingMission(character, out MissionInProgress activeMission) ||
                        activeMission.missionGuid != missionGuid)
                    {
                        return;
                    }

                    session.SendMessage(
                        Message.Builder
                            .SetCommand(Commands.ServerMessage)
                            .WithData(new Dictionary<string, object>
                            {
                                { k.message, SelectTerrainWindowsNotice() },
                                { k.type, 0 },
                                { k.recipients, character.Id },
                                { k.translate, 0 }
                            }));

                    Logger.Info(
                        $"onboarding character_id={character.Id} event=terrain_windows_presented " +
                        $"mission_guid={missionGuid} wait_attempt={attempt}");
                    return;
                }

                await Task.Delay(TerrainPollDelay).ConfigureAwait(false);
            }

            Logger.Info(
                $"onboarding character_id={character.Id} event=terrain_windows_not_presented " +
                $"reason=deployment_not_observed mission_guid={missionGuid} " +
                $"attempts={MaximumTerrainWaitAttempts}");
        }

        private bool IsCurrentSession(ISession session, Character character)
        {
            return _sessionManager.Contains(session.Id) &&
                   session.Character != null &&
                   session.Character.Id == character.Id;
        }

        private bool TryGetActiveOnboardingMission(
            Character character,
            out MissionInProgress missionInProgress)
        {
            missionInProgress = null;
            if (!_missionProcessor.Value.MissionAdministrator.GetMissionInProgressCollector(
                    character,
                    out MissionInProgressCollector collector))
            {
                return false;
            }

            MissionInProgress[] running = collector.GetMissionsInProgress().ToArray();
            if (_missionDataCache.Value.GetMissionByName(
                    CombatCertificationMissionContract.MissionName,
                    out Mission combat) &&
                IsValidCombatMission(combat))
            {
                missionInProgress = running.FirstOrDefault(candidate => candidate.MissionId == combat.id);
                if (missionInProgress != null)
                    return true;
            }

            if (!_missionDataCache.Value.GetMissionByName(
                    FieldCertificationMissionContract.MissionName,
                    out Mission transport))
            {
                return false;
            }

            missionInProgress = running.FirstOrDefault(candidate => candidate.MissionId == transport.id);
            return missionInProgress != null;
        }

        private bool IsValidCombatMission(Mission mission)
        {
            if (!_missionDataCache.Value.GetLocationById(
                    mission.LocationId,
                    out MissionLocation location))
            {
                Logger.Warning(
                    $"onboarding event=combat_certification_invalid reason=training_location_not_found " +
                    $"mission_id={mission.id}");
                return false;
            }

            var orderedTargets = mission.Targets
                .OrderBy(target => target.targetOrder)
                .ThenBy(target => target.displayOrder)
                .ToArray();
            MissionTargetType[] targetTypes = orderedTargets
                .Select(target => target.Type)
                .ToArray();
            int? outboundTeleportChannel = orderedTargets
                .FirstOrDefault(target => target.Type == MissionTargetType.teleport)
                ?.teleportChannel;
            int[] persistentTargetPresenceIds = orderedTargets
                .Where(target => target.Type == MissionTargetType.lock_unit ||
                                 target.Type == MissionTargetType.kill_definition)
                .Select(target => target.NpcPresenceId)
                .ToArray();
            int? lootDefinition = orderedTargets
                .FirstOrDefault(target => target.Type == MissionTargetType.loot_item)
                ?.Definition;
            if (_combatContract.TryValidate(
                    mission.Name,
                    location.zoneId,
                    mission.rewardFee,
                    targetTypes,
                    outboundTeleportChannel,
                    persistentTargetPresenceIds,
                    lootDefinition,
                    out string failureReason))
            {
                return true;
            }

            Logger.Warning(
                $"onboarding event=combat_certification_invalid reason={failureReason} " +
                $"mission_id={mission.id}");
            return false;
        }

        private void Present(
            ISession session,
            Character character,
            MissionInProgress missionInProgress,
            int attempt)
        {
            bool isTransport = string.Equals(
                missionInProgress.myMission.Name,
                FieldCertificationMissionContract.MissionName,
                StringComparison.Ordinal);
            if (isTransport)
            {
                _starterLoadout.Value.EnsureMissionCargoCapacity(character, character.GetActiveRobot());
            }

            session.SendMessage(
                Message.Builder
                    .SetCommand(Commands.MissionListRunning)
                    .WithData(_missionProcessor.Value.RunningMissionList(character)));

            // Auto-enrollment normally happens before the first client session, so the stock
            // ZoneMissionNew presentation toast is missed. Replaying this read-only notification
            // makes the already-persisted assignment visible without starting it twice.
            session.SendMessage(
                Message.Builder
                    .SetCommand(Commands.ZoneMissionNew)
                    .WithData(missionInProgress.ToDictionary()));

            session.SendMessage(
                Message.Builder
                    .SetCommand(Commands.ServerMessage)
                    .WithData(new Dictionary<string, object>
                    {
                        { k.message, SelectStartupNotice(isTransport) },
                        { k.type, 0 },
                        { k.recipients, character.Id },
                        { k.translate, 0 }
                    }));

            string briefing = SelectBriefing(isTransport);

            _mentorResponseSink.Send(new MentorResponse(
                Guid.NewGuid(),
                character.Id,
                _mentorOptions.ChannelName,
                briefing));

            Logger.Info(
                $"onboarding character_id={character.Id} event=field_certification_presented " +
                $"mission_id={missionInProgress.MissionId} mission_guid={missionInProgress.missionGuid} " +
                $"attempt={attempt}");
        }

        public static string SelectBriefing(bool isTransport)
        {
            return isTransport
                ? "Start of shift: Transport training is active in Assignments. Your training Arkhe " +
                  "is already active. Minimize the completed Rookie Checklist, review " +
                  "Transport Training in Assignments, then select the Mentor chat tab. Deploy and " +
                  "open Landmarks; double-click objective A to travel there. Robot status and Cargo " +
                  "show the machine and its hold when needed."
                : "Target Acquisition is active. Follow objective A to the nearby teleporter. You " +
                  "can walk to the range, but the teleporter is faster and its outbound Shooting " +
                  "Range channel is the next verified step. I will brief locking and combat after " +
                  "you arrive.";
        }

        public static string SelectStartupNotice(bool isTransport)
        {
            return isTransport
                ? "START OF SHIFT: Minimize the completed Rookie Checklist. Open " +
                  "Assignments and review Transport Training, then select the Mentor chat tab. " +
                  "Deploy when ready; terrain guidance will follow."
                : "TARGET ACQUISITION: Open Assignments, Landmarks, and the Mentor chat tab. " +
                  "Double-click objective A to travel to the nearby teleporter.";
        }

        public static string SelectTerrainWindowsNotice()
        {
            return "TERRAIN WINDOWS: Use the menu button in the upper-right of the screen, select " +
                   "Terrain Windows, then open Landmarks and Assignments. In Landmarks, " +
                   "double-click objective A to travel to the first destination.";
        }
    }
}
