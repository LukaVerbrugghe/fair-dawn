using System.Linq;
using FairDawn.Simulation;
using FairDawn.Simulation.Detection;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;
using Xunit;

namespace FairDawn.SimTests
{
    public class ReturnFireTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);

        /// <summary>A range whose current target is of the wanted kind (draws targets until it is).</summary>
        private static BracketingRange WithTarget(TargetKind kind, ulong seed = 7)
        {
            var r = new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(),
                new BallisticsSettings(), seed, Own);
            do r.NewTarget(); while (r.TargetKind != kind);
            return r;
        }

        private static void Run(BracketingRange r, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) r.Tick();
        }

        /// <summary>Fire a deliberately wild shot (straight up the line, far short) and wait out the reload.</summary>
        private static void WildShot(BracketingRange r)
        {
            r.PrintCard(new FireInputs(Own.BearingTo(r.Target), 3000, Wind.Calm, false));
            for (int i = 0; i < 60 / SimClock.StepSeconds && !(r.IsLaid && r.Gun.CanFire); i++) r.Tick();
            r.Fire();
            Run(r, 1);
        }

        [Fact]
        public void AnOilPlatformNeverNoticesUs()
        {
            var r = WithTarget(TargetKind.Soft);
            Assert.Null(r.Enemy);
            for (int i = 0; i < 6; i++) WildShot(r);
            Assert.Equal(AlertLevel.Unseen, r.Alert);
            Run(r, 120);
            Assert.Empty(r.Incoming);
            Assert.Equal(100, r.Hull);
        }

        [Fact]
        public void AFortTakesALinePerShotAndFiresBackOncePlotted()
        {
            var r = WithTarget(TargetKind.Armoured);
            Assert.Equal(AlertLevel.Unseen, r.Alert);
            WildShot(r);
            Assert.Equal(AlertLevel.Searching, r.Alert);
            int shots = 1;
            while (r.Alert != AlertLevel.Plotted && shots < 15)
            {
                WildShot(r);
                shots++;
            }
            Assert.Equal(AlertLevel.Plotted, r.Alert);
            Assert.InRange(shots, 3, 12);
            Assert.Empty(r.Incoming);
            Run(r, r.ReturnFireDelay + 0.5);
            Assert.Single(r.Incoming);
        }

        [Fact]
        public void EnemyShellsLandNearUsAndHitsCostHull()
        {
            var r = WithTarget(TargetKind.Armoured);
            r.EnemySpread = 0;
            r.Detection.PlottedMetres = 5000;  // plotted at once, to test the shooting
            r.Detection.BaseRangeError = 0.02; // and almost exactly
            r.Detection.MinRangeError = 0.01;
            r.Detection.BaseBearingError = 0.2;
            r.Detection.MinBearingError = 0.1;
            WildShot(r);
            bool hit = false;
            r.IncomingLanded += (p, h) => hit |= h;
            Run(r, r.ReturnFireDelay + 60);
            Assert.True(hit || r.Intercom.Printed.Any(m => m.Heading == "ENEMY SPLASH"));
            Assert.Contains(r.Intercom.Printed, m => m.Heading == "HIT ON SHIP" || m.Heading == "ENEMY SPLASH");
        }

        [Theory]
        [InlineData(1UL)]
        [InlineData(2UL)]
        [InlineData(3UL)]
        [InlineData(4UL)]
        [InlineData(5UL)]
        public void StayingPutOncePlottedGetsTheShipDisabled(ulong seed)
        {
            // The fort walks its fall of shot onto us: sitting still under its fire is fatal within minutes.
            var r = WithTarget(TargetKind.Armoured, seed);
            int shots = 0;
            while (r.Alert != AlertLevel.Plotted && shots++ < 15) WildShot(r);
            Assert.Equal(AlertLevel.Plotted, r.Alert);
            double misses = 0;
            r.IncomingLanded += (p, h) => { if (!h) misses++; };
            for (int i = 0; i < 6 * 60 / SimClock.StepSeconds && !r.Disabled; i++) r.Tick();
            Assert.True(r.Disabled, $"hull {r.Hull} after six minutes, {misses} misses");
        }

        [Fact]
        public void ThePlotHoldsWhileWeStopFiring()
        {
            var r = WithTarget(TargetKind.Armoured);
            int shots = 0;
            while (r.Alert != AlertLevel.Plotted && shots++ < 15) WildShot(r);
            Run(r, 30);
            Assert.Equal(AlertLevel.Plotted, r.Alert);
            Assert.True(r.Hull < 100 || r.Incoming.Count > 0 || r.Intercom.Printed.Any(m => m.Heading == "ENEMY SPLASH"));
        }

        [Fact]
        public void ThreeHitsDisableTheShipAndANewDayFollows()
        {
            var r = WithTarget(TargetKind.Armoured);
            r.EnemySpread = 0;
            r.HitDamage = 35;
            r.Gun.Ballistics.HitRadius = 100000; // every enemy shell counts as a hit
            r.Detection.PlottedMetres = 5000;
            WildShot(r);
            Run(r, r.ReturnFireDelay + 3 * r.ReturnFireInterval + 30);
            Assert.Contains(r.Intercom.Printed, m => m.Heading == "SHIP DISABLED");
            Assert.False(r.Disabled && r.HasTarget);
            Run(r, r.NextTargetDelay + 1);
            Assert.Equal(100, r.Hull);
            Assert.True(r.HasTarget);
        }
    }
}
