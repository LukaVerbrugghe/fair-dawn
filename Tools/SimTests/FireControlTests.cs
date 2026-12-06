using System;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using Xunit;

namespace FairDawn.SimTests
{
    public class FireControlTests
    {
        private static BallisticsSettings Settings() => new BallisticsSettings();

        [Theory]
        [InlineData(10)]
        [InlineData(30)]
        [InlineData(45)]
        [InlineData(70)]
        public void WithoutWindOrDragTheFlightMatchesTheVacuumArc(double elevation)
        {
            var s = Settings();
            var flight = Trajectory.Fly(s, 0, elevation, Wind.Calm);
            Assert.Equal(Ballistics.Range(s, elevation), flight.Distance, 0);
            Assert.Equal(Ballistics.FlightTime(s, elevation), flight.Time, 2);
        }

        [Fact]
        public void FlightFollowsTheBearing()
        {
            var flight = Trajectory.Fly(Settings(), 90, 30, Wind.Calm);
            Assert.Equal(90, new SeaPoint(0, 0).BearingTo(flight.Offset), 6);
        }

        [Fact]
        public void CrosswindPushesTheShellDownwind()
        {
            var s = Settings();
            // Firing north, a wind from the west pushes the shell east.
            double elevation = Ballistics.ElevationFor(s, 15000, high: false);
            var calm = Trajectory.Fly(s, 0, elevation, Wind.Calm);
            var windy = Trajectory.Fly(s, 0, elevation, new Wind(10, 270));
            double drift = windy.Offset.X - calm.Offset.X;
            Assert.InRange(drift, 200, 400);
            Assert.Equal(calm.Offset.Y, windy.Offset.Y, 0);
        }

        [Fact]
        public void TailwindCarriesFurtherAndDragShortens()
        {
            var s = Settings();
            double calm = Trajectory.Downrange(s, 0, 30, Wind.Calm);
            Assert.True(Trajectory.Downrange(s, 0, 30, new Wind(10, 180)) > calm);
            s.Drag = 0.00001;
            Assert.True(Trajectory.Downrange(s, 0, 30, Wind.Calm) < calm);
        }

        [Fact]
        public void PeakElevationIs45WithoutDragAndLowerWithDrag()
        {
            var s = Settings();
            Assert.Equal(45, FireControl.PeakElevation(s, 0, Wind.Calm), 1);
            s.Drag = 0.00002;
            Assert.True(FireControl.PeakElevation(s, 0, Wind.Calm) < 44);
        }

        public static TheoryData<double, double, double, double, bool> Shots => new TheoryData<double, double, double, double, bool>
        {
            { 47.3, 12000, 0, 0, false },
            { 200, 6000, 8, 240, false },
            { 355, 18500, 12, 90, false },
            { 120, 9000, 6, 300, true },
            { 3, 15000, 15, 0, true },
        };

        [Theory]
        [MemberData(nameof(Shots))]
        public void SolutionLandsOnTheTargetWhenTheWindIsKnown(double bearing, double range, double windSpeed, double windFrom, bool high)
        {
            var s = Settings();
            var wind = new Wind(windSpeed, windFrom);
            var input = new FireInputs(bearing, range, wind, high);
            var solution = FireControl.Solve(s, input);
            Assert.True(solution.IsValid);

            // Fire exactly what the card says; the 0.1 degree rounding is the only error left.
            var flight = Trajectory.Fly(s, solution.Bearing, solution.Elevation, wind);
            Assert.True(flight.Offset.DistanceTo(input.AimPoint) < 60, $"missed by {flight.Offset.DistanceTo(input.AimPoint):0} m");
            Assert.Equal(Math.Round(flight.Time), solution.FlightTime);
        }

        [Fact]
        public void HighArcIsSteeperAndSlower()
        {
            var s = Settings();
            var low = FireControl.Solve(s, new FireInputs(0, 10000, Wind.Calm, false));
            var high = FireControl.Solve(s, new FireInputs(0, 10000, Wind.Calm, true));
            Assert.True(high.Elevation > 45 && low.Elevation < 45);
            Assert.True(high.FlightTime > low.FlightTime);
        }

        [Fact]
        public void CorrectionsMoveTheFallOfShot()
        {
            var s = Settings();
            var plain = new FireInputs(0, 10000, Wind.Calm, false);
            var corrected = new FireInputs(0, 10000, Wind.Calm, false, rangeCorrection: 200, lateralCorrection: 100);
            var a = Trajectory.Fly(s, FireControl.Solve(s, plain).Bearing, FireControl.Solve(s, plain).Elevation, Wind.Calm);
            var sol = FireControl.Solve(s, corrected);
            var b = Trajectory.Fly(s, sol.Bearing, sol.Elevation, Wind.Calm);
            Assert.InRange(b.Offset.Y - a.Offset.Y, 150, 250); // added 200 m
            Assert.InRange(b.Offset.X - a.Offset.X, 60, 140);  // 100 m right of a shot fired north
        }

        [Fact]
        public void OutOfReachIsRefused()
        {
            var s = Settings();
            Assert.Equal(SolutionProblem.OutOfRange, FireControl.Solve(s, new FireInputs(0, 20500, Wind.Calm, false)).Problem);
            Assert.Equal(SolutionProblem.TooClose, FireControl.Solve(s, new FireInputs(0, 3000, Wind.Calm, true)).Problem);
        }

        [Fact]
        public void PrinterNumbersNewCardsAndCopiesUnchangedOnes()
        {
            var printer = new CardPrinter(Settings());
            var inputs = new FireInputs(47.3, 12000, new Wind(5, 240), false);
            var first = printer.Print(inputs);
            Assert.Equal(1, first.Number);
            Assert.False(first.IsCopy);

            var copy = printer.Print(inputs);
            Assert.Equal(1, copy.Number);
            Assert.True(copy.IsCopy);

            var corrected = printer.Print(new FireInputs(47.3, 12000, new Wind(5, 240), false, rangeCorrection: -50));
            Assert.Equal(2, corrected.Number);
            Assert.False(corrected.IsCopy);

            Assert.Null(printer.Print(new FireInputs(0, 25000, Wind.Calm, false)));
            Assert.Same(corrected, printer.Last);
        }

        [Fact]
        public void GunFiresThroughTheTrueWind()
        {
            var s = Settings();
            s.RangeSpread = 0;
            s.BearingSpread = 0;
            var gun = new Gun(new GunAxisSettings(), new GunAxisSettings { Min = 0, Max = 80 }, s, new SeededRandom(1));
            gun.Wind = new Wind(10, 270);
            gun.Elevation.Coarse = 30;
            for (int i = 0; i < 60 * 15; i++) gun.Tick();
            Assert.Equal(30, gun.Elevation.Value, 6);
            var shell = gun.Fire();
            Assert.True(shell.Impact.X > 200); // pushed east by the west wind
            var expected = Trajectory.Fly(s, gun.Bearing.Value, gun.Elevation.Value, gun.Wind);
            Assert.Equal(expected.Offset.X, shell.Impact.X, 6);
            Assert.Equal(expected.Time, shell.FlightTime, 6);
        }

        [Fact]
        public void LimitsExplainARefusal()
        {
            var s = Settings();
            Assert.Equal(20000, FireControl.MaxRange(s, 0, Wind.Calm), 0);
            Assert.True(FireControl.MaxRange(s, 0, new Wind(10, 0)) < 20000); // into a head wind
            Assert.Equal(Ballistics.Range(s, 80), FireControl.MinHighArcRange(s, 0, Wind.Calm), 0);

            var printer = new CardPrinter(s);
            Assert.Null(printer.Print(new FireInputs(0, 3000, Wind.Calm, true)));
            Assert.Equal(SolutionProblem.TooClose, printer.LastProblem);
            Assert.NotNull(printer.Print(new FireInputs(0, 3000, Wind.Calm, false)));
            Assert.Equal(SolutionProblem.None, printer.LastProblem);
        }
    }
}