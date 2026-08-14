using Perpetuum.Services.MissionEngine;
using Perpetuum.Services.Onboarding;
using Xunit;

namespace Perpetuum.Tests.Services.Onboarding
{
    public class CombatCertificationMissionContractTests
    {
        private readonly CombatCertificationMissionContract _contract =
            new CombatCertificationMissionContract();

        [Fact]
        public void AcceptsTargetAcquisitionMissionShape()
        {
            bool valid = _contract.TryValidate(
                CombatCertificationMissionContract.MissionName,
                FieldCertificationMissionContract.TrainingZoneId,
                15000,
                ExpectedTargets(),
                CombatCertificationMissionContract.OutboundShootingRangeChannel,
                ExpectedPresences(),
                CombatCertificationMissionContract.ShootingRangeLootDefinition,
                out string reason);

            Assert.True(valid);
            Assert.Null(reason);
        }

        [Theory]
        [InlineData("different_mission", 45, 15000, "mission_name_mismatch")]
        [InlineData("mission_syndicate_field_certification_combat", 1, 15000, "training_zone_mismatch")]
        [InlineData("mission_syndicate_field_certification_combat", 45, 0, "missing_verified_reward")]
        public void RejectsUnsafeContentChanges(
            string name,
            int zoneId,
            double reward,
            string expectedReason)
        {
            bool valid = _contract.TryValidate(
                name,
                zoneId,
                reward,
                ExpectedTargets(),
                CombatCertificationMissionContract.OutboundShootingRangeChannel,
                ExpectedPresences(),
                CombatCertificationMissionContract.ShootingRangeLootDefinition,
                out string reason);

            Assert.False(valid);
            Assert.Equal(expectedReason, reason);
        }

        [Fact]
        public void RejectsMissingLockObjective()
        {
            bool valid = _contract.TryValidate(
                CombatCertificationMissionContract.MissionName,
                FieldCertificationMissionContract.TrainingZoneId,
                15000,
                new[]
                {
                    MissionTargetType.reach_position,
                    MissionTargetType.kill_definition
                },
                CombatCertificationMissionContract.OutboundShootingRangeChannel,
                ExpectedPresences(),
                CombatCertificationMissionContract.ShootingRangeLootDefinition,
                out string reason);

            Assert.False(valid);
            Assert.Equal("objective_sequence_mismatch", reason);
        }

        [Fact]
        public void RejectsWrongOutboundTeleportChannel()
        {
            bool valid = _contract.TryValidate(
                CombatCertificationMissionContract.MissionName,
                FieldCertificationMissionContract.TrainingZoneId,
                15000,
                ExpectedTargets(),
                329,
                ExpectedPresences(),
                CombatCertificationMissionContract.ShootingRangeLootDefinition,
                out string reason);

            Assert.False(valid);
            Assert.Equal("teleport_channel_mismatch", reason);
        }

        [Theory]
        [InlineData(1560, 1567)]
        [InlineData(0, 1560)]
        public void RejectsWrongPersistentTargetPresence(int lockPresence, int killPresence)
        {
            bool valid = _contract.TryValidate(
                CombatCertificationMissionContract.MissionName,
                FieldCertificationMissionContract.TrainingZoneId,
                15000,
                ExpectedTargets(),
                CombatCertificationMissionContract.OutboundShootingRangeChannel,
                new[] { lockPresence, killPresence },
                CombatCertificationMissionContract.ShootingRangeLootDefinition,
                out string reason);

            Assert.False(valid);
            Assert.Equal("shooting_range_presence_mismatch", reason);
        }

        [Fact]
        public void RejectsWrongGuaranteedLootDefinition()
        {
            bool valid = _contract.TryValidate(
                CombatCertificationMissionContract.MissionName,
                FieldCertificationMissionContract.TrainingZoneId,
                15000,
                ExpectedTargets(),
                CombatCertificationMissionContract.OutboundShootingRangeChannel,
                ExpectedPresences(),
                3271,
                out string reason);

            Assert.False(valid);
            Assert.Equal("shooting_range_loot_mismatch", reason);
        }

        private static MissionTargetType[] ExpectedTargets()
        {
            return new[]
            {
                MissionTargetType.reach_position,
                MissionTargetType.teleport,
                MissionTargetType.reach_position,
                MissionTargetType.lock_unit,
                MissionTargetType.kill_definition,
                MissionTargetType.loot_item,
                MissionTargetType.reach_position
            };
        }

        private static int[] ExpectedPresences()
        {
            return new[]
            {
                CombatCertificationMissionContract.ShootingRangePresenceId,
                CombatCertificationMissionContract.ShootingRangePresenceId
            };
        }
    }
}
