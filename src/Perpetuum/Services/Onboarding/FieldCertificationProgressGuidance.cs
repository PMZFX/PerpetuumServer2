using System;
using System.Threading;
using Perpetuum.Log;
using Perpetuum.Services.Mentoring;
using Perpetuum.Services.MissionEngine;
using Perpetuum.Services.MissionEngine.MissionProcessorObjects;
using Perpetuum.Services.Sessions;

namespace Perpetuum.Services.Onboarding
{
    /// <summary>
    /// Turns committed, server-owned certification progress into short Mentor handoffs. These
    /// messages are deterministic navigation aids; the language model remains available for the
    /// player's questions and diagnostics.
    /// </summary>
    public sealed class FieldCertificationProgressGuidance
    {
        private readonly Lazy<MissionProcessor> _missionProcessor;
        private readonly IMentorResponseSink _mentorResponseSink;
        private readonly MentorOptions _mentorOptions;
        private int _attached;

        public FieldCertificationProgressGuidance(
            ISessionManager sessionManager,
            Lazy<MissionProcessor> missionProcessor,
            IMentorResponseSink mentorResponseSink,
            MentorOptions mentorOptions)
        {
            if (sessionManager == null)
                throw new ArgumentNullException(nameof(sessionManager));
            _missionProcessor = missionProcessor ?? throw new ArgumentNullException(nameof(missionProcessor));
            _mentorResponseSink = mentorResponseSink ?? throw new ArgumentNullException(nameof(mentorResponseSink));
            _mentorOptions = mentorOptions ?? throw new ArgumentNullException(nameof(mentorOptions));

            // Resolving MissionProcessor during Autofac auto-activation is too early: its process
            // registration depends on the fully built root container. SessionAdded happens after
            // bootstrap and before a selected character can advance an objective.
            sessionManager.SessionAdded += OnSessionAdded;
        }

        private void OnSessionAdded(ISession session)
        {
            if (Interlocked.Exchange(ref _attached, 1) != 0)
                return;

            try
            {
                _missionProcessor.Value.MissionProgressed += OnMissionProgressed;
            }
            catch
            {
                Interlocked.Exchange(ref _attached, 0);
                throw;
            }
        }

        private void OnMissionProgressed(MissionProgressEvent progress)
        {
            string message = SelectMessage(
                progress.MissionName,
                progress.TargetType,
                progress.TargetOrder,
                progress.TargetCompleted,
                progress.MissionCompleted);

            if (message == null)
                return;

            _mentorResponseSink.Send(new MentorResponse(
                Guid.NewGuid(),
                progress.CharacterId,
                _mentorOptions.ChannelName,
                message));

            Logger.Info(
                $"onboarding character_id={progress.CharacterId} event=field_certification_guidance " +
                $"mission_id={progress.MissionId} mission_guid={progress.MissionGuid} " +
                $"target_type={progress.TargetType} mission_completed={progress.MissionCompleted}");
        }

        public static string SelectMessage(
            string missionName,
            MissionTargetType targetType,
            int targetOrder,
            bool targetCompleted,
            bool missionCompleted)
        {
            if (!targetCompleted ||
                (string.IsNullOrEmpty(missionName)))
            {
                return null;
            }

            if (string.Equals(
                    missionName,
                    FieldCertificationMissionContract.MissionName,
                    StringComparison.Ordinal))
            {
                if (missionCompleted)
                {
                    return "Delivery accepted. First shift complete; the assignment's 10,000 NIC " +
                           "reward has been issued. Keep the Arkhe—it is your starter robot. Your " +
                           "next assignment, Target Acquisition, is being added now.";
                }

                switch (targetType)
                {
                    case MissionTargetType.reach_position:
                        return "You are at the pickup. A distant double-click may only bring the Arkhe " +
                               "into range. Once it stops, double-click Item Supply again to activate " +
                               "it; the SynSec container loads into Cargo automatically.";

                    case MissionTargetType.use_itemsupply:
                        return "Cargo confirmed. Follow objective C to Item Delivery. A distant " +
                               "double-click may only move the Arkhe; when it stops, double-click Item " +
                               "Delivery again. Open Robot Cargo, then drag the SynSec container into " +
                               "Submit items.";

                    default:
                        return null;
                }
            }

            if (!string.Equals(
                    missionName,
                    CombatCertificationMissionContract.MissionName,
                    StringComparison.Ordinal))
            {
                return null;
            }

            if (missionCompleted)
            {
                if (targetType == MissionTargetType.kill_definition)
                {
                    return "Range target destroyed. This earlier Target Acquisition run is complete " +
                           "and its 15,000 NIC reward has been issued. New runs also finish with a " +
                           "return to the training terminal.";
                }

                return "Returned to the training terminal. Target Acquisition is complete and its 15,000 " +
                       "NIC reward has been issued. You now have the essential combat loop: select, " +
                       "lock, then activate the appropriate module.";
            }

            switch (targetOrder)
            {
                case 0 when targetType == MissionTargetType.reach_position:
                    return "Shortcut reached. Double-click the teleporter again now that your Arkhe " +
                           "has stopped, then choose its Shooting Range destination. Walking there " +
                           "works too, but only this outbound channel completes the current step.";

                case 1 when targetType == MissionTargetType.teleport:
                    return "Correct outbound channel confirmed. The local teleport takes a few " +
                           "seconds; after arrival, move into the shooting-range marker.";

                case 2 when targetType == MissionTargetType.reach_position:
                    return "You are at the shooting range. Select a nearby training Drone, then press " +
                           "R to establish it as your primary locked target. Wait for the lock " +
                           "to finish before activating a weapon.";

                case 3 when targetType == MissionTargetType.lock_unit:
                case 1 when targetType == MissionTargetType.lock_unit:
                    return "Primary lock confirmed. Press Space to activate all fitted weapons at " +
                           "once, or click the autocannon module to toggle it individually. If it " +
                           "does not fire, check that the target is still " +
                           "locked and that the weapon is loaded and in range.";

                case 4 when targetType == MissionTargetType.kill_definition:
                    return "Target destroyed. Approach its loot container, open it, and transfer the " +
                           "small projectile ammunition into Cargo.";

                case 5 when targetType == MissionTargetType.loot_item:
                    return "Ammunition recovered. Return to the training terminal to report in. Any " +
                           "route is valid; the assignment does not require a particular return channel.";

                default:
                    return null;
            }
        }
    }
}
