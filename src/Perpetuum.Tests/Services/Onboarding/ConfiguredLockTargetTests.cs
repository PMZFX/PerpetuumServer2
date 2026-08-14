using Perpetuum.Services.MissionEngine.MissionTargets;
using Xunit;

namespace Perpetuum.Tests.Services.Onboarding
{
    public class ConfiguredLockTargetTests
    {
        [Fact]
        public void MatchesPersistentNpcByDefinitionAndPosition()
        {
            Assert.True(LockUnitZoneTarget.IsConfiguredNpcMatch(
                true,
                5334,
                5334,
                true));
        }

        [Theory]
        [InlineData(1473)]
        [InlineData(5334)]
        public void ShootingRangePresenceAcceptsEveryApprovedDefinitionForLockAndKill(int npcDefinition)
        {
            bool lockMatches = ConfiguredNpcTargetMatcher.IsMatch(
                true,
                1473,
                true,
                1560,
                npcDefinition,
                1560,
                true);
            bool killMatches = ConfiguredNpcTargetMatcher.IsMatch(
                true,
                1473,
                true,
                1560,
                npcDefinition,
                1560,
                true);

            Assert.True(lockMatches);
            Assert.True(killMatches);
        }

        [Theory]
        [InlineData(1473, 1567, true)]
        [InlineData(5334, 1567, true)]
        [InlineData(1488, 0, true)]
        [InlineData(2398, 1560, false)]
        public void ShootingRangePresenceRejectsWrongPresenceOrPosition(
            int npcDefinition,
            int npcPresenceId,
            bool positionMatches)
        {
            Assert.False(ConfiguredNpcTargetMatcher.IsMatch(
                false,
                0,
                true,
                1560,
                npcDefinition,
                npcPresenceId,
                positionMatches));
        }

        [Theory]
        [InlineData(false, 5334, 5334, true)]
        [InlineData(true, 5334, 1473, true)]
        [InlineData(true, 5334, 5334, false)]
        public void RejectsUnconfiguredWrongOrDistantNpc(
            bool hasDefinition,
            int targetDefinition,
            int npcDefinition,
            bool positionMatches)
        {
            Assert.False(LockUnitZoneTarget.IsConfiguredNpcMatch(
                hasDefinition,
                targetDefinition,
                npcDefinition,
                positionMatches));
        }
    }
}
