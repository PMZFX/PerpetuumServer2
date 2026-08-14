using System;
using System.Collections.Generic;
using System.Linq;
using Perpetuum.Services.MissionEngine;

namespace Perpetuum.Services.Onboarding
{
    /// <summary>
    /// Guards the authored target-acquisition mission before onboarding presentation relies on it.
    /// The SQL overlay performs the stricter definition and coordinate checks at deployment time.
    /// </summary>
    public sealed class CombatCertificationMissionContract
    {
        public const string MissionName = "mission_syndicate_field_certification_combat";
        public const int OutboundShootingRangeChannel = 328;
        public const int ShootingRangePresenceId = 1560;
        public const int ShootingRangeLootDefinition = 259;

        private static readonly MissionTargetType[] ExpectedTargets =
        {
            MissionTargetType.reach_position,
            MissionTargetType.teleport,
            MissionTargetType.reach_position,
            MissionTargetType.lock_unit,
            MissionTargetType.kill_definition,
            MissionTargetType.loot_item,
            MissionTargetType.reach_position
        };

        public bool TryValidate(
            string missionName,
            int zoneId,
            double rewardFee,
            IReadOnlyList<MissionTargetType> targets,
            int? outboundTeleportChannel,
            IReadOnlyList<int> persistentTargetPresenceIds,
            int? lootDefinition,
            out string failureReason)
        {
            if (!string.Equals(missionName, MissionName, StringComparison.Ordinal))
            {
                failureReason = "mission_name_mismatch";
                return false;
            }

            if (zoneId != FieldCertificationMissionContract.TrainingZoneId)
            {
                failureReason = "training_zone_mismatch";
                return false;
            }

            if (rewardFee <= 0)
            {
                failureReason = "missing_verified_reward";
                return false;
            }

            if (targets == null || !targets.SequenceEqual(ExpectedTargets))
            {
                failureReason = "objective_sequence_mismatch";
                return false;
            }

            if (outboundTeleportChannel != OutboundShootingRangeChannel)
            {
                failureReason = "teleport_channel_mismatch";
                return false;
            }

            if (persistentTargetPresenceIds == null ||
                persistentTargetPresenceIds.Count != 2 ||
                persistentTargetPresenceIds.Any(id => id != ShootingRangePresenceId))
            {
                failureReason = "shooting_range_presence_mismatch";
                return false;
            }

            if (lootDefinition != ShootingRangeLootDefinition)
            {
                failureReason = "shooting_range_loot_mismatch";
                return false;
            }

            failureReason = null;
            return true;
        }
    }
}
