using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Maths;
using Xunit;

namespace FairDawn.SimTests
{
    public class ChartBoardTests
    {
        private static readonly SeaPoint Ship = new SeaPoint(40000, 40000);

        [Fact]
        public void MarkersArePlacedMovedAndErased()
        {
            var board = new ChartBoard();
            var ship = board.PlaceMarker(MarkerKind.Ship, Ship);
            var target = board.PlaceMarker(MarkerKind.Target, new SeaPoint(50000, 52000));
            Assert.Equal(2, board.Markers.Count);
            Assert.NotEqual(ship.Id, target.Id);

            Assert.True(board.MoveMarker(target.Id, new SeaPoint(51000, 52000)));
            Assert.Equal(51000, target.Position.X);

            Assert.True(board.Erase(ship.Id));
            Assert.Single(board.Markers);
            Assert.False(board.Erase(ship.Id));
        }

        [Fact]
        public void MarkersStayOnTheChart()
        {
            var board = new ChartBoard();
            Assert.Null(board.PlaceMarker(MarkerKind.Ship, new SeaPoint(-5, 100)));
            var marker = board.PlaceMarker(MarkerKind.Ship, Ship);
            board.MoveMarker(marker.Id, new SeaPoint(-300, ChartGrid.Size + 300));
            Assert.True(ChartGrid.Contains(marker.Position));
        }

        [Fact]
        public void EveryChangeBumpsTheVersion()
        {
            var board = new ChartBoard();
            int v = board.Version;
            var marker = board.PlaceMarker(MarkerKind.Observer, Ship);
            Assert.True(board.Version > v);
            v = board.Version;
            board.DrawRuler(Ship, new SeaPoint(41000, 40000));
            Assert.True(board.Version > v);
            v = board.Version;
            board.Erase(marker.Id);
            Assert.True(board.Version > v);
        }

        [Fact]
        public void RulerCopiesBearingAndRangeToTheScratchPad()
        {
            var board = new ChartBoard();
            // 6 km east and 8 km north: 10 km at 036.87 degrees.
            var line = board.DrawRuler(Ship, new SeaPoint(46000, 48000));
            Assert.Equal(LineKind.Ruler, line.Kind);
            Assert.Equal(36.87, line.Bearing, 2);
            var entry = Assert.Single(board.Scratch);
            Assert.Equal(1, entry.Number);
            Assert.Equal(369, entry.BearingTenths);
            Assert.Equal(36.9, entry.Bearing, 6);
            Assert.Equal(10000, entry.Range);
            Assert.Equal("01 BRG 036.9 RNG 10000", entry.ToString());
        }

        [Theory]
        [InlineData(0, 1000, 0)]
        [InlineData(1000, 0, 900)]
        [InlineData(0, -1000, 1800)]
        [InlineData(-1000, 0, 2700)]
        [InlineData(1000, 1000, 450)]
        [InlineData(-10, 1000, 3594)] // 359.43
        [InlineData(-0.5, 1000, 0)] // 359.97 rounds up to 360.0, which the rings show as 000.0
        public void ScratchBearingIsInTenthsFrom0000To3599(double dx, double dy, int expected) =>
            Assert.Equal(expected, ChartBoard.Measure(Ship, Ship + new SeaPoint(dx, dy)).BearingTenths);

        [Fact]
        public void TenthsKeepTheBearingErrorInsideTheHitRadiusAtFullRange()
        {
            // Why the pad has tenths: half a tenth of a degree at 20 km is about 17 m sideways.
            for (double x = 1; x < 20000; x += 137)
            {
                var target = Ship + new SeaPoint(x, System.Math.Sqrt(20000.0 * 20000 - x * x));
                var measured = ChartBoard.Measure(Ship, target);
                var aimed = Ship.Offset(measured.BearingTenths / 10.0, measured.Range);
                Assert.True(aimed.DistanceTo(target) < 25);
            }
        }

        [Theory]
        [InlineData(12344, 12340)]
        [InlineData(12345, 12350)]
        [InlineData(19996, 20000)]
        public void ScratchRangeRoundsToTenMetres(double metres, int expected) =>
            Assert.Equal(expected, ChartBoard.Measure(Ship, Ship + new SeaPoint(0, metres)).Range);

        [Fact]
        public void ScratchPadKeepsTheNewestLines()
        {
            var board = new ChartBoard();
            for (int i = 1; i <= ChartBoard.ScratchLines + 2; i++)
                board.DrawRuler(Ship, Ship + new SeaPoint(0, i * 1000));
            Assert.Equal(ChartBoard.ScratchLines, board.Scratch.Count);
            Assert.Equal(3, board.Scratch[0].Number);
            Assert.Equal((ChartBoard.ScratchLines + 2) * 1000, board.Scratch[ChartBoard.ScratchLines - 1].Range);

            board.ClearScratch();
            Assert.Empty(board.Scratch);
            Assert.Equal(ChartBoard.ScratchLines + 2, board.Lines.Count); // the pencil lines stay
        }

        [Fact]
        public void RulerNeedsLengthAndBothEndsOnTheChart()
        {
            var board = new ChartBoard();
            Assert.Null(board.DrawRuler(Ship, Ship));
            Assert.Null(board.DrawRuler(Ship, new SeaPoint(-100, 0)));
            Assert.Empty(board.Scratch);
            Assert.Empty(board.Lines);
        }

        [Theory]
        [InlineData(0, 60000)]
        [InlineData(90, 60000)]
        [InlineData(180, 40000)]
        [InlineData(270, 40000)]
        [InlineData(45, 84852.81)]
        public void BearingLineRunsToTheChartEdge(double bearing, double length)
        {
            var board = new ChartBoard();
            var line = board.DrawBearingLine(Ship, bearing);
            Assert.Equal(LineKind.Bearing, line.Kind);
            Assert.Equal(length, line.Length, 1);
            Assert.Equal(bearing, line.Bearing, 6);
            Assert.Empty(board.Scratch);

            bool onEdge = System.Math.Abs(line.To.X) < 0.01 || System.Math.Abs(line.To.Y) < 0.01
                || System.Math.Abs(line.To.X - ChartGrid.Size) < 0.01 || System.Math.Abs(line.To.Y - ChartGrid.Size) < 0.01;
            Assert.True(onEdge);
        }

        [Fact]
        public void BearingLineWrapsItsBearing()
        {
            var line = new ChartBoard().DrawBearingLine(Ship, 370);
            Assert.Equal(10, line.Bearing, 6);
        }

        [Fact]
        public void MarkerNearFindsTheClosestWithinTheRadius()
        {
            var board = new ChartBoard();
            var far = board.PlaceMarker(MarkerKind.Ship, Ship + new SeaPoint(80, 0));
            var near = board.PlaceMarker(MarkerKind.Target, Ship + new SeaPoint(30, 0));
            Assert.Same(near, board.MarkerNear(Ship, 100));
            Assert.Null(board.MarkerNear(Ship, 20));
            board.Erase(near.Id);
            Assert.Same(far, board.MarkerNear(Ship, 100));
        }

        [Fact]
        public void ItemNearPrefersMarkersThenLines()
        {
            var board = new ChartBoard();
            var line = board.DrawRuler(Ship, Ship + new SeaPoint(10000, 0));
            Assert.Equal(line.Id, board.ItemNear(Ship + new SeaPoint(5000, 40), 50));
            Assert.Equal(0, board.ItemNear(Ship + new SeaPoint(5000, 400), 50));
            Assert.Equal(0, board.ItemNear(Ship + new SeaPoint(10200, 0), 50)); // past the end

            var marker = board.PlaceMarker(MarkerKind.Target, Ship + new SeaPoint(5000, 45));
            Assert.Equal(marker.Id, board.ItemNear(Ship + new SeaPoint(5000, 30), 50));
        }

        [Fact]
        public void TwoBearingLinesCrossWhereTheTargetIs()
        {
            // The step 5 use: two observers' lines to the same point meet at that point.
            var board = new ChartBoard();
            var target = new SeaPoint(55000, 61000);
            var a = new SeaPoint(30000, 40000);
            var b = new SeaPoint(70000, 35000);
            var la = board.DrawBearingLine(a, a.BearingTo(target));
            var lb = board.DrawBearingLine(b, b.BearingTo(target));
            Assert.Equal(la.Id, board.ItemNear(target, 1));
            Assert.NotEqual(0, board.ItemNear(target, 1));
            board.Erase(la.Id);
            Assert.Equal(lb.Id, board.ItemNear(target, 1));
        }

        [Fact]
        public void OwnShipIsFixedButRulersSnapToIt()
        {
            var board = new ChartBoard();
            var own = board.PlaceMarker(MarkerKind.OwnShip, Ship, isFixed: true);
            Assert.False(board.MoveMarker(own.Id, Ship + new SeaPoint(500, 0)));
            Assert.False(board.Erase(own.Id));
            Assert.Equal(Ship, own.Position);
            Assert.Same(own, board.MarkerNear(Ship, 10));

            // Erasing near the ship takes the line under it, not the ship.
            var line = board.DrawRuler(Ship, Ship + new SeaPoint(0, 5000));
            Assert.Equal(line.Id, board.ItemNear(Ship + new SeaPoint(0, 20), 50));
        }
    
        [Fact]
        public void MarkingATargetLaysTheLineOfFireAndWritesThePad()
        {
            var board = new ChartBoard();
            board.PlaceMarker(MarkerKind.OwnShip, Ship, isFixed: true);
            var target = board.PlaceMarker(MarkerKind.Target, Ship + new SeaPoint(0, 12000));
            var shot = board.ShotLine;
            Assert.NotNull(shot);
            Assert.Equal(LineKind.Shot, shot.Kind);
            Assert.Equal(0, shot.Bearing, 6);
            Assert.Single(board.Scratch);
            Assert.Equal(0, board.Scratch[0].BearingTenths);
            Assert.Equal(12000, board.Scratch[0].Range);

            // Dragging the target: the line follows, the pad waits for the end of the move.
            board.MoveMarker(target.Id, Ship + new SeaPoint(12000, 0));
            Assert.Equal(90, board.ShotLine.Bearing, 6);
            Assert.Single(board.Scratch);
            board.LayShot(target.Id);
            Assert.Equal(2, board.Scratch.Count);
            Assert.Equal(900, board.Scratch[1].BearingTenths);

            // The same reading is not written twice; erasing the target takes the line away.
            board.LayShot(target.Id);
            Assert.Equal(2, board.Scratch.Count);
            board.Erase(target.Id);
            Assert.Null(board.ShotLine);
        }

        [Fact]
        public void TheLineOfFireGoesToTheNewestTargetOnly()
        {
            var board = new ChartBoard();
            board.PlaceMarker(MarkerKind.OwnShip, Ship, isFixed: true);
            board.PlaceMarker(MarkerKind.Target, Ship + new SeaPoint(0, 8000));
            board.PlaceMarker(MarkerKind.Target, Ship + new SeaPoint(8000, 0));
            Assert.Single(board.Lines, l => l.Kind == LineKind.Shot);
            Assert.Equal(90, board.ShotLine.Bearing, 6);
        }

        [Fact]
        public void WithoutOurShipOnTheChartATargetLaysNoLine()
        {
            var board = new ChartBoard();
            board.PlaceMarker(MarkerKind.Target, Ship);
            Assert.Null(board.ShotLine);
            Assert.Empty(board.Scratch);
        }
}
}