using Perpetuum.Services.MissionEngine;
using Perpetuum.Services.Onboarding;
using Xunit;

namespace Perpetuum.Tests.Services.Onboarding
{
    public class FieldCertificationProgressGuidanceTests
    {
        [Fact]
        public void ReachingPickupExplainsTheInteractionSequence()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                FieldCertificationMissionContract.MissionName,
                MissionTargetType.reach_position,
                0,
                true,
                false);

            Assert.Contains("distant double-click", message);
            Assert.Contains("double-click Item Supply again", message);
            Assert.Contains("automatically", message);
        }

        [Fact]
        public void LoadingCargoExplainsHowToSubmitIt()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                FieldCertificationMissionContract.MissionName,
                MissionTargetType.use_itemsupply,
                1,
                true,
                false);

            Assert.Contains("objective C", message);
            Assert.Contains("distant double-click", message);
            Assert.Contains("double-click Item Delivery again", message);
            Assert.Contains("Robot Cargo", message);
            Assert.Contains("Submit items", message);
        }

        [Fact]
        public void MissionCompletionExplainsRewardAndStarterRobotOwnership()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                FieldCertificationMissionContract.MissionName,
                MissionTargetType.submit_item,
                2,
                true,
                true);

            Assert.Contains("10,000 NIC", message);
            Assert.Contains("starter robot", message);
            Assert.Contains("Target Acquisition", message);
        }

        [Fact]
        public void ReachingTheOutboundTeleporterExplainsTheRequiredChannel()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.reach_position,
                0,
                true,
                false);

            Assert.Contains("Shooting Range", message);
            Assert.Contains("Walking", message);
        }

        [Fact]
        public void UsingTheOutboundTeleporterExplainsDelayedArrival()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.teleport,
                1,
                true,
                false);

            Assert.Contains("Correct outbound channel", message);
            Assert.Contains("few seconds", message);
        }

        [Fact]
        public void ReachingTheRangeUsesTheVerifiedPrimaryLockBinding()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.reach_position,
                2,
                true,
                false);

            Assert.Contains("press R", message);
            Assert.Contains("primary locked target", message);
            Assert.Contains("training Drone", message);
        }

        [Fact]
        public void LockingTheTargetExplainsTheCombatAction()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.lock_unit,
                3,
                true,
                false);

            Assert.Contains("Primary lock confirmed", message);
            Assert.Contains("Press Space", message);
            Assert.Contains("click the autocannon module", message);
            Assert.Contains("autocannon", message);
        }

        [Fact]
        public void DestroyingTheTargetExplainsHowToLootTheWreck()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.kill_definition,
                4,
                true,
                false);

            Assert.Contains("loot container", message);
            Assert.Contains("ammunition", message);
            Assert.Contains("Cargo", message);
        }

        [Fact]
        public void LootingTheTargetAllowsAnyReturnRoute()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.loot_item,
                5,
                true,
                false);

            Assert.Contains("Ammunition recovered", message);
            Assert.Contains("Return to the training terminal", message);
            Assert.Contains("Any route", message);
        }

        [Fact]
        public void ReturningToTerminalCompletesTheCombatCertification()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.reach_position,
                6,
                true,
                true);

            Assert.Contains("Returned to the training terminal", message);
            Assert.Contains("15,000 NIC", message);
            Assert.Contains("select, lock", message);
        }

        [Fact]
        public void ExistingThreeStepRunDoesNotClaimThePlayerReturnedToTerminal()
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                CombatCertificationMissionContract.MissionName,
                MissionTargetType.kill_definition,
                2,
                true,
                true);

            Assert.Contains("earlier Target Acquisition run", message);
            Assert.DoesNotContain("Returned to the training terminal", message);
        }

        [Theory]
        [InlineData("different_mission", MissionTargetType.reach_position, true)]
        [InlineData(FieldCertificationMissionContract.MissionName, MissionTargetType.reach_position, false)]
        [InlineData(FieldCertificationMissionContract.MissionName, MissionTargetType.lock_unit, true)]
        public void IgnoresUnrelatedOrIncompleteProgress(
            string missionName,
            MissionTargetType targetType,
            bool targetCompleted)
        {
            string message = FieldCertificationProgressGuidance.SelectMessage(
                missionName,
                targetType,
                0,
                targetCompleted,
                false);

            Assert.Null(message);
        }
    }
}
