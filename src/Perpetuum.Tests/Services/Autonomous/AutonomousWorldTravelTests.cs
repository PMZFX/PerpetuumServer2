using System;
using System.Linq;
using Perpetuum.Services.Autonomous;
using Xunit;

namespace Perpetuum.Tests.Services.Autonomous
{
    public class AutonomousWorldTravelTests
    {
        [Fact]
        public void LongRangeLegsAdvanceWithinTheLocalNavigationEnvelope()
        {
            var current = new Position(100, 100);
            var destination = new Position(300, 100);

            Position candidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                current,
                destination,
                36,
                0);

            Assert.InRange(current.TotalDistance2D(candidate), 35.9, 36.1);
            Assert.True(candidate.TotalDistance2D(destination) < current.TotalDistance2D(destination));
            Assert.True(current.TotalDistance2D(candidate) < AutonomousNavigationService.MaximumLocalLegDistance);
        }

        [Fact]
        public void NearbyDestinationIsExactBeforeDetourCandidatesFanOut()
        {
            var current = new Position(100, 100);
            var destination = new Position(120, 110);

            Assert.Equal(
                destination,
                AutonomousWorldTravelLegPolicy.GetCandidate(current, destination, 36, 0));

            Position[] detours = Enumerable.Range(
                    1,
                    AutonomousWorldTravelLegPolicy.CandidateCount - 1)
                .Select(attempt => AutonomousWorldTravelLegPolicy.GetCandidate(
                    current,
                    destination,
                    36,
                    attempt))
                .ToArray();
            Assert.All(detours, candidate =>
                Assert.InRange(current.TotalDistance2D(candidate), 4.9, 36.1));
            Assert.Equal(
                AutonomousWorldTravelLegPolicy.CandidateCount - 1,
                detours.Distinct().Count());
        }

        [Fact]
        public void ExhaustiveDetoursCoverTheRearHalfCircle()
        {
            var current = new Position(100, 100);
            var destination = new Position(300, 100);

            Position finalCandidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                current,
                destination,
                36,
                AutonomousWorldTravelLegPolicy.CandidateCount - 1);

            Assert.Equal(48, AutonomousWorldTravelLegPolicy.CandidateCount);
            Assert.True(
                finalCandidate.TotalDistance2D(destination) > current.TotalDistance2D(destination));
        }

        [Fact]
        public void ExhaustiveDetoursTryShorterRingsAfterEveryDirection()
        {
            var current = new Position(100, 100);
            var destination = new Position(300, 100);

            Position longCandidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                current,
                destination,
                36,
                0);
            Position mediumCandidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                current,
                destination,
                36,
                16);
            Position shortCandidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                current,
                destination,
                36,
                32);

            Assert.InRange(current.TotalDistance2D(longCandidate), 35.9, 36.1);
            Assert.InRange(current.TotalDistance2D(mediumCandidate), 23.9, 24.1);
            Assert.InRange(current.TotalDistance2D(shortCandidate), 11.9, 12.1);
        }

        [Fact]
        public void TeleportApproachStopsOutsideTheOccupiedSourceCell()
        {
            var current = new Position(100, 100);
            var source = new Position(200, 100);

            Position approach = AutonomousWorldTravelLegPolicy.GetApproachPosition(
                current,
                source,
                8);

            Assert.InRange(approach.TotalDistance2D(source), 5.1, 5.3);
            Assert.True(current.TotalDistance2D(approach) < current.TotalDistance2D(source));
            Assert.NotEqual(source, approach);
        }

        [Fact]
        public void TeleportEntryGraceWaitsOnlyForTheBoundedTransitionWindow()
        {
            TimeSpan timeout = TimeSpan.FromSeconds(20);

            Assert.True(AutonomousWorldEntryPolicy.ShouldWaitForTeleportEntry(
                true,
                TimeSpan.FromSeconds(19.5),
                timeout));
            Assert.False(AutonomousWorldEntryPolicy.ShouldWaitForTeleportEntry(
                true,
                timeout,
                timeout));
            Assert.False(AutonomousWorldEntryPolicy.ShouldWaitForTeleportEntry(
                false,
                TimeSpan.Zero,
                timeout));
        }

        [Fact]
        public void PositionTravelRecognizesAnObjectiveReachedDuringALeg()
        {
            var target = new Position(100, 100);

            Assert.True(AutonomousPositionTravelPolicy.HasArrived(
                8,
                new Position(102.3, 100),
                8,
                target,
                2.4));
            Assert.False(AutonomousPositionTravelPolicy.HasArrived(
                8,
                new Position(102.5, 100),
                8,
                target,
                2.4));
            Assert.False(AutonomousPositionTravelPolicy.HasArrived(
                7,
                new Position(100, 100),
                8,
                target,
                2.4));
        }

        [Fact]
        public void PositionTravelRequiresObjectiveProgressAcrossDetourLegs()
        {
            Assert.True(AutonomousPositionTravelPolicy.HasMeaningfulProgress(
                double.PositiveInfinity,
                100));
            Assert.True(AutonomousPositionTravelPolicy.HasMeaningfulProgress(100, 99.75));
            Assert.False(AutonomousPositionTravelPolicy.HasMeaningfulProgress(100, 99.76));
            Assert.False(AutonomousPositionTravelPolicy.HasMeaningfulProgress(100, 105));
            Assert.Equal(
                TimeSpan.FromSeconds(90),
                AutonomousPositionTravelPolicy.ObjectiveStallTimeout);
        }

        [Fact]
        public void PositionTravelSelectsAWalkableCellInsideTheInteractionCircle()
        {
            var current = new Position(810.5, 948.5);
            var target = new Position(800.5, 948.5);

            Position? approach = AutonomousPositionTravelPolicy.FindWalkableApproach(
                current,
                target,
                2.4,
                (x, y) => !(x == 800 && y == 948));

            Assert.True(approach.HasValue);
            Assert.Equal(new Position(802.5, 948.5), approach.Value);
            Assert.InRange(
                AutonomousPositionTravelPolicy.Distance2D(approach.Value, target),
                0,
                2.4);
        }

        [Fact]
        public void PositionTravelRejectsUnwalkableInteractionCells()
        {
            var current = new Position(810.5, 948.5);
            var target = new Position(800.5, 948.5);

            Position? approach = AutonomousPositionTravelPolicy.FindWalkableApproach(
                current,
                target,
                2.4,
                (x, y) => x == 798 && y == 948);

            Assert.True(approach.HasValue);
            Assert.Equal(new Position(798.5, 948.5), approach.Value);
            Assert.Null(AutonomousPositionTravelPolicy.FindWalkableApproach(
                current,
                target,
                2.4,
                (x, y) => false));
        }

        [Fact]
        public void PositionTravelUsesFractionalTargetCoordinatesForArrival()
        {
            var target = new Position(800.5, 948.5);

            Assert.True(AutonomousPositionTravelPolicy.HasArrived(
                0,
                new Position(802.5, 948.5),
                0,
                target,
                2.4));
            Assert.False(AutonomousPositionTravelPolicy.HasArrived(
                0,
                new Position(803, 948.5),
                0,
                target,
                2.4));
        }

        [Fact]
        public void PositionTravelApproachIncludesTheNormalDestinationTolerance()
        {
            double approachRange = AutonomousPositionTravelPolicy.GetApproachRange(
                2.4,
                AutonomousPathFollower.DestinationTolerance);

            Assert.Equal(1.65, approachRange, 6);
            Position? approach = AutonomousPositionTravelPolicy.FindWalkableApproach(
                new Position(810.5, 948.5),
                new Position(800.5, 948.5),
                approachRange,
                (x, y) => true);
            Assert.Equal(new Position(801.5, 948.5), approach);
        }
    }
}
