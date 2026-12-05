using System.Linq;
using FairDawn.Simulation;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Intercom;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;
using Xunit;

namespace FairDawn.SimTests
{
    public class BracketingRangeTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);

        private static BracketingRange Make(ulong seed = 7, bool spread = true)
        {
            var b = new BallisticsSettings();
            if (!spread) { b.RangeSpread = 0; b.BearingSpread = 0; }
            return new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), b, seed, Own);
        }

        private static void Run(BracketingRange r, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) r.Tick();
        }

        /// <summary>Fire and run until that shell splashes; returns the splash.</summary>
        private static Splash FireAndWait(BracketingRange r)
        {
            int before = r.Splashes.Count;
            r.Fire();
            for (int i = 0; i < 60 / SimClock.StepSeconds && r.Splashes.Count == before; i++) r.Tick();
            Assert.True(r.Splashes.Count > before, "no splash within a minute");
            return r.Splashes[r.Splashes.Count - 1];
        }

        /// <summary>What a perfect player does: read the order and weather, plot, set the computer.</summary>
        private static FireInputs PlotFromIntercom(BracketingRange r, bool useWind = true)
        {
            var order = r.Intercom.Printed.Last(m => m.Heading == "ENGAGE TARGET");
            Assert.True(ChartGrid.TryParse(order.Lines[0].Substring(5), out var target, out int precision));
            Assert.Equal(2, precision);
            var weather = r.Intercom.Printed.Last(m => m.Heading == "WEATHER");
            int point = System.Array.IndexOf(BracketingRange.CompassPoints, weather.Lines[0].Substring(10));
            double speed = double.Parse(weather.Lines[1].Split(' ')[0]);
            var measured = ChartBoard.Measure(Own, target);
            var wind = useWind ? new Wind(speed, BracketingRange.CompassBearing(point)) : Wind.Calm;
            return new FireInputs(measured.BearingTenths / 10.0, measured.Range, wind, false);
        }

        [Fact]
        public void NewTargetPrintsAnOrderAndAWeatherReport()
        {
            var r = Make();
            r.NewTarget();
            Assert.True(r.HasTarget);
            var order = r.Intercom.Printed[0];
            Assert.Equal(Urgency.Decision, order.Urgency);
            Assert.Equal("GRID " + ChartGrid.Reference(r.Target, 2), order.Lines[0]);
            Assert.Equal(Urgency.Information, r.Intercom.Printed[1].Urgency);
            double range = Own.DistanceTo(r.Target);
            Assert.InRange(range, r.MinTargetRange - 1, r.MaxTargetRange + 1);
        }

        [Fact]
        public void TheSameSeedGivesTheSameTargetsAndWind()
        {
            var a = Make(11);
            var b = Make(11);
            a.NewTarget();
            b.NewTarget();
            Assert.Equal(a.Target, b.Target);
            Assert.Equal(a.Gun.Wind.From, b.Gun.Wind.From);
        }

        [Fact]
        public void CrewLaysTheGunToThePrintedCard()
        {
            var r = Make();
            r.NewTarget();
            var card = r.PrintCard(PlotFromIntercom(r));
            Assert.NotNull(card);
            Assert.False(r.IsLaid);
            Run(r, 60);
            Assert.True(r.IsLaid);
            Assert.Same(card, r.GunCard);
            Assert.Equal(card.Solution.Bearing, r.Gun.Bearing.Value, 6);
        }

        [Fact]
        public void PlottingTheGridReferenceAndWindLandsCloseToTheTarget()
        {
            // No spread: what is left is the 100 m reference, the rounded wind and the card rounding.
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var r = Make(seed, spread: false);
                r.NewTarget();
                r.PrintCard(PlotFromIntercom(r));
                Run(r, 60);
                var splash = FireAndWait(r);
                Assert.True(splash.MissDistance < 400, $"seed {seed}: missed by {splash.MissDistance:0} m");
            }
        }

        [Fact]
        public void IgnoringTheWindMissesByMore()
        {
            double withWind = 0, without = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                foreach (bool useWind in new[] { true, false })
                {
                    var r = Make(seed, spread: false);
                    r.MinTargetRange = 14000; // wind drift grows with flight time squared: test it on long shots
                    r.NewTarget();
                    r.PrintCard(PlotFromIntercom(r, useWind));
                    Run(r, 60);
                    var splash = FireAndWait(r);
                    if (useWind) withWind += splash.MissDistance;
                    else without += splash.MissDistance;
                }
            }
            Assert.True(without > withWind * 1.5, $"with wind {withWind / 12:0} m, without {without / 12:0} m");
        }

        [Fact]
        public void BracketingWithCorrectionsDestroysTheTarget()
        {
            // A simple spotter: after each splash, correct by the miss measured along and across the line of fire.
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var r = Make(seed);
                r.NewTarget();
                var baseInputs = PlotFromIntercom(r);
                double add = 0, right = 0;
                int shots = 0;
                bool destroyed = false;
                r.TargetDestroyed += () => destroyed = true;
                while (!destroyed && shots < 15)
                {
                    r.PrintCard(new FireInputs(baseInputs.TargetBearing, baseInputs.TargetRange, baseInputs.Wind, false, add, right));
                    Run(r, 60);
                    var splash = FireAndWait(r);
                    shots++;
                    if (destroyed) break;
                    var miss = r.Target - splash.Point;
                    double b = Angles.ToRadians(baseInputs.TargetBearing);
                    add += System.Math.Round((miss.X * System.Math.Sin(b) + miss.Y * System.Math.Cos(b)) / 25) * 25;
                    right += System.Math.Round((miss.X * System.Math.Cos(b) - miss.Y * System.Math.Sin(b)) / 25) * 25;
                }
                Assert.True(destroyed, $"seed {seed}: not destroyed after {shots} shots");
                Assert.Equal(Urgency.Result, r.Intercom.Latest.Urgency);
            }
        }

        [Fact]
        public void ANewTargetFollowsAfterTheDelay()
        {
            var r = Make(3, spread: false);
            r.NewTarget();
            var first = r.Target;
            // Cheat the hit: put the target where the shell will land.
            r.PrintCard(PlotFromIntercom(r));
            Run(r, 60);
            r.Fire();
            Run(r, 1);
            typeof(BracketingRange).GetProperty("Target").SetValue(r, r.Gun.InFlight[0].Impact);
            Assert.True(FireAndWaitForLanding(r).Hit);
            Assert.False(r.HasTarget);
            Run(r, r.NextTargetDelay + 1);
            Assert.True(r.HasTarget);
            Assert.NotEqual(first, r.Target);
        }

        private static Splash FireAndWaitForLanding(BracketingRange r)
        {
            for (int i = 0; i < 60 / SimClock.StepSeconds && r.Splashes.Count == 0; i++) r.Tick();
            return r.Splashes[0];
        }

        [Theory]
        [InlineData(0, "N")]
        [InlineData(22, "N")]
        [InlineData(23, "NE")]
        [InlineData(250, "W")]
        [InlineData(350, "N")]
        public void WindIsReportedToTheNearestCompassPoint(double bearing, string expected) =>
            Assert.Equal(expected, BracketingRange.CompassPoint(bearing));
    }
}
