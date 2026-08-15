using System;
using Perpetuum.Log;
using Perpetuum.Players;
using Perpetuum.Services.Actions;

namespace Perpetuum.Services.Autonomous
{
    public enum AutonomousPositionTravelStatus
    {
        Idle,
        WorldTravel,
        SurfaceTravel,
        Arrived,
        RouteUnavailable,
        Blocked,
        TransitionTimedOut
    }

    public interface IAutonomousPositionTravelService
    {
        AutonomousPositionTravelStatus Status { get; }
        int TargetZoneId { get; }
        Position TargetPosition { get; }

        bool TryStart(
            GameActionContext context,
            int targetZoneId,
            Position targetPosition,
            double targetRange,
            double throttle);
        AutonomousPositionTravelStatus Update(GameActionContext context, TimeSpan elapsed);
        void Stop(GameActionContext context);
    }

    public static class AutonomousPositionTravelPolicy
    {
        public const double MeaningfulProgressDistance = 0.25;
        public static readonly TimeSpan ObjectiveStallTimeout = TimeSpan.FromSeconds(90);

        public static bool HasArrived(
            int currentZoneId,
            Position currentPosition,
            int targetZoneId,
            Position targetPosition,
            double arrivalRange)
        {
            if (double.IsNaN(arrivalRange) || double.IsInfinity(arrivalRange) || arrivalRange <= 0)
                throw new ArgumentOutOfRangeException(nameof(arrivalRange));
            return currentZoneId == targetZoneId &&
                   Distance2D(currentPosition, targetPosition) <= arrivalRange;
        }

        public static bool HasMeaningfulProgress(double bestDistance, double currentDistance)
        {
            if (double.IsNaN(bestDistance) || double.IsNaN(currentDistance) ||
                bestDistance < 0 || currentDistance < 0)
                throw new ArgumentOutOfRangeException();
            return double.IsPositiveInfinity(bestDistance) ||
                   currentDistance <= bestDistance - MeaningfulProgressDistance;
        }

        public static double GetApproachRange(double arrivalRange, double destinationTolerance)
        {
            if (double.IsNaN(arrivalRange) || double.IsInfinity(arrivalRange) || arrivalRange <= 0)
                throw new ArgumentOutOfRangeException(nameof(arrivalRange));
            if (double.IsNaN(destinationTolerance) || double.IsInfinity(destinationTolerance) ||
                destinationTolerance < 0)
                throw new ArgumentOutOfRangeException(nameof(destinationTolerance));
            return Math.Max(0.25, arrivalRange - destinationTolerance);
        }

        /// <summary>
        /// Selects the closest ordinary walkable cell center that is already
        /// inside an objective's interaction circle. The target itself may be
        /// occupied by a structure or unit, so surface travel must approach a
        /// usable neighboring cell rather than ask A* to enter the target cell.
        /// </summary>
        public static Position? FindWalkableApproach(
            Position currentPosition,
            Position targetPosition,
            double arrivalRange,
            Func<int, int, bool> isWalkable)
        {
            if (double.IsNaN(arrivalRange) || double.IsInfinity(arrivalRange) || arrivalRange <= 0)
                throw new ArgumentOutOfRangeException(nameof(arrivalRange));
            if (isWalkable == null)
                throw new ArgumentNullException(nameof(isWalkable));

            int searchRadius = (int)Math.Ceiling(arrivalRange);
            Position? selected = null;
            double selectedDistance = double.PositiveInfinity;
            for (int x = targetPosition.intX - searchRadius;
                 x <= targetPosition.intX + searchRadius;
                 x++)
            {
                for (int y = targetPosition.intY - searchRadius;
                     y <= targetPosition.intY + searchRadius;
                     y++)
                {
                    var candidate = new Position(x + 0.5, y + 0.5, targetPosition.Z);
                    if (Distance2D(candidate, targetPosition) > arrivalRange ||
                        !isWalkable(x, y))
                        continue;

                    double currentDistance = Distance2D(currentPosition, candidate);
                    if (currentDistance >= selectedDistance)
                        continue;
                    selected = candidate;
                    selectedDistance = currentDistance;
                }
            }

            return selected;
        }

        public static double Distance2D(Position first, Position second)
        {
            double dx = second.X - first.X;
            double dy = second.Y - first.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }

    /// <summary>
    /// Composes public teleport routing and normal steering into bounded legs
    /// toward a player-visible map objective. It neither teleports directly nor
    /// completes the objective; ordinary zone simulation remains authoritative.
    /// </summary>
    public sealed class AutonomousPositionTravelService : IAutonomousPositionTravelService
    {
        private const double LegDistance = 36;
        private const int MaximumLegs = 1024;

        private readonly IAutonomousWorldTravelService _worldTravel;
        private readonly IAutonomousNavigationService _navigation;
        private double _targetRange;
        private double _throttle;
        private int _legCount;
        private int _legAttempt;
        private bool _directRouteAttempted;
        private bool _usingDirectRoute;
        private double _bestTargetDistance = double.PositiveInfinity;
        private TimeSpan _objectiveStallElapsed;

        public AutonomousPositionTravelService(
            IAutonomousWorldTravelService worldTravel,
            IAutonomousNavigationService navigation)
        {
            _worldTravel = worldTravel ?? throw new ArgumentNullException(nameof(worldTravel));
            _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        }

        public AutonomousPositionTravelStatus Status { get; private set; } =
            AutonomousPositionTravelStatus.Idle;
        public int TargetZoneId { get; private set; }
        public Position TargetPosition { get; private set; }

        public bool TryStart(
            GameActionContext context,
            int targetZoneId,
            Position targetPosition,
            double targetRange,
            double throttle)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            if (targetZoneId < 0)
                throw new ArgumentOutOfRangeException(nameof(targetZoneId));
            if (double.IsNaN(targetRange) || double.IsInfinity(targetRange) || targetRange <= 0)
                throw new ArgumentOutOfRangeException(nameof(targetRange));
            if (double.IsNaN(throttle) || double.IsInfinity(throttle) || throttle <= 0 || throttle > 1)
                throw new ArgumentOutOfRangeException(nameof(throttle));

            Stop(context);
            TargetZoneId = targetZoneId;
            TargetPosition = targetPosition;
            _targetRange = Math.Max(0.75, targetRange * 0.8);
            _throttle = throttle;
            _bestTargetDistance = double.PositiveInfinity;
            _objectiveStallElapsed = TimeSpan.Zero;
            _directRouteAttempted = false;
            _usingDirectRoute = false;

            Player player = context.Actor.GetPlayerRobotFromZone();
            if (player?.Zone == null)
            {
                Status = AutonomousPositionTravelStatus.Blocked;
                return false;
            }
            return player.Zone.Id == TargetZoneId
                ? BeginSurfaceLeg(context)
                : BeginWorldTravel(context);
        }

        public AutonomousPositionTravelStatus Update(GameActionContext context, TimeSpan elapsed)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            if (elapsed < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(elapsed));

            if (Status == AutonomousPositionTravelStatus.WorldTravel)
                UpdateWorldTravel(context, elapsed);
            else if (Status == AutonomousPositionTravelStatus.SurfaceTravel)
                UpdateSurfaceTravel(context, elapsed);
            return Status;
        }

        public void Stop(GameActionContext context)
        {
            _worldTravel.Stop(context);
            _navigation.Stop(context);
            TargetZoneId = 0;
            TargetPosition = default(Position);
            _targetRange = 0;
            _legCount = 0;
            _legAttempt = 0;
            _directRouteAttempted = false;
            _usingDirectRoute = false;
            _bestTargetDistance = double.PositiveInfinity;
            _objectiveStallElapsed = TimeSpan.Zero;
            Status = AutonomousPositionTravelStatus.Idle;
        }

        private bool BeginWorldTravel(GameActionContext context)
        {
            bool started = _worldTravel.TryStart(context, TargetZoneId, _throttle);
            if (_worldTravel.Status == AutonomousWorldTravelStatus.Arrived)
                return BeginSurfaceLeg(context);
            Status = started
                ? AutonomousPositionTravelStatus.WorldTravel
                : Map(_worldTravel.Status);
            return started;
        }

        private void UpdateWorldTravel(GameActionContext context, TimeSpan elapsed)
        {
            AutonomousWorldTravelStatus status = _worldTravel.Update(context, elapsed);
            if (status == AutonomousWorldTravelStatus.Arrived)
            {
                _worldTravel.Stop(context);
                BeginSurfaceLeg(context);
            }
            else if (status != AutonomousWorldTravelStatus.Travelling &&
                     status != AutonomousWorldTravelStatus.WaitingForTeleportAccess &&
                     status != AutonomousWorldTravelStatus.Teleporting)
            {
                Status = Map(status);
            }
        }

        private bool BeginSurfaceLeg(GameActionContext context)
        {
            Player player = context.Actor.GetPlayerRobotFromZone();
            if (player?.Zone == null || player.Zone.Id != TargetZoneId)
            {
                Status = AutonomousPositionTravelStatus.Blocked;
                return false;
            }
            if (AutonomousPositionTravelPolicy.HasArrived(
                    player.Zone.Id,
                    player.CurrentPosition,
                    TargetZoneId,
                    TargetPosition,
                    _targetRange))
            {
                _navigation.Stop(context);
                Status = AutonomousPositionTravelStatus.Arrived;
                return true;
            }
            if (_legCount >= MaximumLegs)
            {
                Status = AutonomousPositionTravelStatus.Blocked;
                return false;
            }

            double approachRange = AutonomousPositionTravelPolicy.GetApproachRange(
                _targetRange,
                AutonomousPathFollower.DestinationTolerance);
            Position approach = AutonomousPositionTravelPolicy.FindWalkableApproach(
                                    player.CurrentPosition,
                                    TargetPosition,
                                    approachRange,
                                    player.IsWalkable) ??
                                AutonomousWorldTravelLegPolicy.GetApproachPosition(
                                    player.CurrentPosition,
                                    TargetPosition,
                                    _targetRange);
            if (!_directRouteAttempted)
            {
                _directRouteAttempted = true;
                if (_navigation.TryStart(context, approach, _throttle))
                {
                    _usingDirectRoute = true;
                    Status = AutonomousPositionTravelStatus.SurfaceTravel;
                    return true;
                }
            }

            while (_legAttempt < AutonomousWorldTravelLegPolicy.CandidateCount)
            {
                Position candidate = AutonomousWorldTravelLegPolicy.GetCandidate(
                    player.CurrentPosition,
                    approach,
                    LegDistance,
                    _legAttempt++);
                if (!_navigation.TryStart(context, candidate, _throttle))
                    continue;
                _usingDirectRoute = false;
                Status = AutonomousPositionTravelStatus.SurfaceTravel;
                return true;
            }

            Status = AutonomousPositionTravelStatus.Blocked;
            return false;
        }

        private void UpdateSurfaceTravel(GameActionContext context, TimeSpan elapsed)
        {
            Player player = context.Actor.GetPlayerRobotFromZone();
            if (player?.Zone == null || player.Zone.Id != TargetZoneId)
            {
                _navigation.Stop(context);
                Status = AutonomousPositionTravelStatus.Blocked;
                return;
            }
            if (AutonomousPositionTravelPolicy.HasArrived(
                    player.Zone.Id,
                    player.CurrentPosition,
                    TargetZoneId,
                    TargetPosition,
                    _targetRange))
            {
                _navigation.Stop(context);
                Status = AutonomousPositionTravelStatus.Arrived;
                return;
            }

            double targetDistance = AutonomousPositionTravelPolicy.Distance2D(
                player.CurrentPosition,
                TargetPosition);
            if (AutonomousPositionTravelPolicy.HasMeaningfulProgress(
                    _bestTargetDistance,
                    targetDistance))
            {
                _bestTargetDistance = targetDistance;
                _objectiveStallElapsed = TimeSpan.Zero;
            }
            else
            {
                _objectiveStallElapsed += elapsed;
                if (_objectiveStallElapsed >= AutonomousPositionTravelPolicy.ObjectiveStallTimeout)
                {
                    Logger.Info($"[AUTONOMOUS_NAVIGATION] event=position_objective_stalled" +
                                $" actor={context.Actor.Id} zone={player.Zone.Id}" +
                                $" position={player.CurrentPosition.ToDoubleString2D()}" +
                                $" target={TargetPosition.ToDoubleString2D()}" +
                                $" best_distance={_bestTargetDistance:F2}" +
                                $" current_distance={targetDistance:F2} direct={_usingDirectRoute}");
                    _navigation.Stop(context);
                    Status = AutonomousPositionTravelStatus.Blocked;
                    return;
                }
            }

            AutonomousNavigationStatus status = _navigation.Update(context, elapsed);
            if (status == AutonomousNavigationStatus.Arrived)
            {
                _navigation.Stop(context);
                _legCount++;
                _legAttempt = 0;
                _directRouteAttempted = false;
                _usingDirectRoute = false;
                BeginSurfaceLeg(context);
            }
            else if (status == AutonomousNavigationStatus.Blocked ||
                     status == AutonomousNavigationStatus.Stuck)
            {
                _navigation.Stop(context);
                BeginSurfaceLeg(context);
            }
        }

        private static AutonomousPositionTravelStatus Map(AutonomousWorldTravelStatus status)
        {
            switch (status)
            {
                case AutonomousWorldTravelStatus.RouteUnavailable:
                    return AutonomousPositionTravelStatus.RouteUnavailable;
                case AutonomousWorldTravelStatus.TransitionTimedOut:
                    return AutonomousPositionTravelStatus.TransitionTimedOut;
                default:
                    return AutonomousPositionTravelStatus.Blocked;
            }
        }
    }
}
