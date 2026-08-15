using System.Linq;
using Perpetuum.Services.Autonomous;
using SkiaSharp;
using Xunit;

namespace Perpetuum.Tests.Services.Autonomous
{
    public class AutonomousNavigationPathPolicyTests
    {
        [Fact]
        public void LocalPathCanRouteAroundAnObstacleWiderThanTheLegacyCorridor()
        {
            var start = new SKPointI(20, 50);
            var end = new SKPointI(56, 50);

            SKPointI[] path = AutonomousNavigationPathPolicy.FindLocalPath(
                start,
                end,
                100,
                100,
                (x, y) => !(x == 38 && y >= 20 && y <= 80));

            Assert.NotNull(path);
            Assert.Equal(start, path.First());
            Assert.Equal(end, path.Last());
            Assert.Contains(path, point => point.Y < 20 || point.Y > 80);
            Assert.Equal(48, AutonomousNavigationPathPolicy.SearchMargin);
            Assert.Equal(384, AutonomousNavigationPathPolicy.MaximumPathLength);
        }

        [Fact]
        public void LocalPathRemainsBoundedWhenNoRouteExistsInsideTheSearchEnvelope()
        {
            var start = new SKPointI(20, 50);
            var end = new SKPointI(56, 50);

            SKPointI[] path = AutonomousNavigationPathPolicy.FindLocalPath(
                start,
                end,
                100,
                100,
                (x, y) => x != 38);

            Assert.Null(path);
        }

        [Fact]
        public void LocalPathDoesNotCutDiagonallyThroughBlockedCorners()
        {
            var start = new SKPointI(1, 1);
            var end = new SKPointI(0, 2);

            SKPointI[] path = AutonomousNavigationPathPolicy.FindLocalPath(
                start,
                end,
                3,
                3,
                (x, y) => !(x == 0 && y == 1) && !(x == 1 && y == 2));

            Assert.Null(path);
        }
    }
}
