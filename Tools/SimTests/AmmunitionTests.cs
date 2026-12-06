using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Intercom;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;
using Xunit;

namespace FairDawn.SimTests
{
    public class AmmunitionTests
    {
        private static readonly AmmunitionSettings Ammo = new AmmunitionSettings();

        private static Gun MakeGun() =>
            new Gun(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), new BallisticsSettings(), new SeededRandom(1));

        private static void Run(ITickable t, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) t.Tick();
        }

        [Theory]
        [InlineData(ShellKind.HE, 1, 8000)]
        [InlineData(ShellKind.HE, 2, 14000)]
        [InlineData(ShellKind.HE, 3, 20000)]
        [InlineData(ShellKind.AP, 3, 18000)]
        [InlineData(ShellKind.ILL, 3, 21000)]
        public void EachLoadReachesItsOwnMaximum(ShellKind shell, int charge, double expected)
        {
            var b = Ammo.For(new BallisticsSettings(), new Load(shell, charge));
            Assert.Equal(expected, b.MaxRange, 6);
            Assert.InRange(FireControl.MaxRange(b, 0, Wind.Calm), expected - 20, expected + 20); // flown, not just the formula
        }

        [Fact]
        public void ScalingKeepsGravity()
        {
            var b = new BallisticsSettings();
            Assert.Equal(b.Gravity, b.Scaled(0.4).Gravity, 9);
            Assert.True(b.Scaled(0.4).MuzzleVelocity < b.MuzzleVelocity);
        }

        [Theory]
        [InlineData(ShellKind.HE, 1, 10)]
        [InlineData(ShellKind.HE, 3, 14)]
        [InlineData(ShellKind.AP, 3, 18)]
        public void LoadTimesGrowWithBagsAndWeight(ShellKind shell, int charge, double seconds) =>
            Assert.Equal(seconds, Ammo.LoadSeconds(new Load(shell, charge)), 6);

        [Fact]
        public void TooFewBagsPrintsNoCard()
        {
            var printer = new CardPrinter(new BallisticsSettings(), Ammo);
            var inputs = new FireInputs(90, 12000, Wind.Calm, false);
            Assert.Null(printer.Print(inputs, new Load(ShellKind.HE, 1)));
            Assert.Equal(SolutionProblem.OutOfRange, printer.LastProblem);
            var card = printer.Print(inputs, new Load(ShellKind.HE, 2));
            Assert.NotNull(card);
            Assert.Equal(new Load(ShellKind.HE, 2), card.Load);
        }

        [Fact]
        public void ChangingTheLoadPrintsANewNumberAndAHigherArc()
        {
            var printer = new CardPrinter(new BallisticsSettings(), Ammo);
            var inputs = new FireInputs(90, 7000, Wind.Calm, false);
            var full = printer.Print(inputs, new Load(ShellKind.HE, 3));
            var weak = printer.Print(inputs, new Load(ShellKind.HE, 1));
            Assert.Equal(full.Number + 1, weak.Number);
            Assert.False(weak.IsCopy);
            Assert.True(weak.Solution.Elevation > full.Solution.Elevation);
        }

        [Fact]
        public void AGunWithAMagazineNeedsALoadForEveryShot()
        {
            var gun = MakeGun();
            Assert.True(gun.CanFire); // no magazine: loads itself (step 1)
            var magazine = new Magazine(gun, new Dictionary<ShellKind, int> { [ShellKind.HE] = 2 });
            Assert.False(gun.CanFire);
            Assert.Null(gun.Fire());

            Assert.True(magazine.StartHoist());
            Assert.Equal(1, magazine.Stock(ShellKind.HE));
            Run(magazine, 13.9);
            Assert.False(gun.IsLoaded);
            Run(magazine, 0.2);
            Assert.Equal(new Load(ShellKind.HE, 3), gun.Loaded);

            var shell = gun.Fire();
            Assert.Equal(new Load(ShellKind.HE, 3), shell.Load);
            Assert.False(gun.IsLoaded);
            Assert.Equal(1, magazine.FiredThisMission);
        }

        [Fact]
        public void TheHoistRefusesWhenBusyLoadedOrEmpty()
        {
            var gun = MakeGun();
            var magazine = new Magazine(gun, new Dictionary<ShellKind, int> { [ShellKind.HE] = 5 });
            magazine.SelectShell(ShellKind.AP);
            Assert.Equal("NO AP", magazine.HoistBlock);
            Assert.False(magazine.StartHoist());

            magazine.SelectShell(ShellKind.HE);
            Assert.True(magazine.StartHoist());
            Assert.Equal("HOIST BUSY", magazine.HoistBlock);
            Run(magazine, 20);
            Assert.Equal("GUN LOADED", magazine.HoistBlock);
            Assert.Equal(4, magazine.Stock(ShellKind.HE));
        }

        [Fact]
        public void TheHoistCarriesWhatWasSelectedWhenItStarted()
        {
            var gun = MakeGun();
            var magazine = new Magazine(gun, new Dictionary<ShellKind, int> { [ShellKind.HE] = 5, [ShellKind.AP] = 5 });
            magazine.SelectShell(ShellKind.AP);
            magazine.SelectCharge(2);
            magazine.StartHoist();
            magazine.SelectShell(ShellKind.HE); // too late for this load
            Run(magazine, 30);
            Assert.Equal(new Load(ShellKind.AP, 2), gun.Loaded);
        }

        [Fact]
        public void ReadyIsOnlyWhatTheOperatorPressed()
        {
            var gun = MakeGun();
            var magazine = new Magazine(gun, new Dictionary<ShellKind, int> { [ShellKind.HE] = 5 });
            magazine.PressReady();
            Assert.True(magazine.Ready); // pressed with nothing up: the gun house checklist must catch it
            magazine.StartHoist();
            Run(magazine, 20);
            gun.Fire();
            Assert.False(magazine.Ready);
        }

        [Theory]
        [InlineData(ShellKind.HE, TargetKind.Soft, true)]
        [InlineData(ShellKind.HE, TargetKind.Armoured, false)]
        [InlineData(ShellKind.AP, TargetKind.Armoured, true)]
        [InlineData(ShellKind.AP, TargetKind.Soft, false)]
        [InlineData(ShellKind.ILL, TargetKind.Soft, false)]
        public void OnlyTheRightShellDestroys(ShellKind shell, TargetKind target, bool destroys) =>
            Assert.Equal(destroys, ShellEffect.Destroys(shell, target));

        [Fact]
        public void TheWrongShellHitsWithNoEffect()
        {
            // Find a seed with an armoured target, then hit it squarely with HE.
            for (ulong seed = 1; seed < 50; seed++)
            {
                var b = new BallisticsSettings { RangeSpread = 0, BearingSpread = 0 };
                var r = new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), b, seed, new SeaPoint(45000, 45000));
                r.NewTarget();
                if (r.TargetKind != TargetKind.Armoured) continue;
                Assert.Contains("ARMOURED BARGE", r.Intercom.Printed[0].Lines);

                var from = r.OwnPosition;
                var inputs = new FireInputs(from.BearingTo(r.Target), from.DistanceTo(r.Target), r.Gun.Wind, false);
                r.PrintCard(inputs, new Load(ShellKind.HE, 3));
                Run(r, 60);
                r.Fire();
                Run(r, 30);
                var report = r.Intercom.Latest;
                Assert.True(r.Splashes.Last().Hit);
                Assert.True(r.HasTarget);
                Assert.Equal(new[] { "CARD 001", "FIRED HE CH3", "HIT", "NO EFFECT" }, report.Lines);
                return;
            }
            Assert.Fail("no armoured target in 50 seeds");
        }

        [Fact]
        public void TheStandInCrewLoadsWhatTheCardSays()
        {
            var r = new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), new BallisticsSettings(), 3, new SeaPoint(45000, 45000));
            r.NewTarget();
            r.PrintCard(new FireInputs(0, 10000, Wind.Calm, false), new Load(ShellKind.AP, 2));
            Run(r, 30);
            Assert.Equal(new Load(ShellKind.AP, 2), r.Gun.Loaded);
            Assert.Equal(19, r.Magazine.Stock(ShellKind.AP));
            Assert.True(r.Magazine.Ready);
        }
            [Fact]
        public void WheelTurnsAddToTheLastCardsCorrection()
        {
            var printer = new CardPrinter(new BallisticsSettings(), Ammo);
            var first = printer.PrintAdding(new FireInputs(90, 12000, Wind.Calm, false, -300, 40), Load.Default);
            Assert.Equal(-300, first.Inputs.RangeCorrection);
            // Splash report: 100 short, 20 right. Turn ADD 100 and LEFT 20, from a zeroed wheel.
            var second = printer.PrintAdding(new FireInputs(90, 12000, Wind.Calm, false, 100, -20), Load.Default);
            Assert.Equal(-200, second.Inputs.RangeCorrection);
            Assert.Equal(20, second.Inputs.LateralCorrection);
            // Nothing turned: the same card again, a copy.
            var copy = printer.PrintAdding(new FireInputs(90, 12000, Wind.Calm, false), Load.Default);
            Assert.True(copy.IsCopy);
            Assert.Equal(second.Number, copy.Number);
        }

        [Fact]
        public void NewTargetDataStartsWithoutCorrection()
        {
            var printer = new CardPrinter(new BallisticsSettings(), Ammo);
            printer.PrintAdding(new FireInputs(90, 12000, Wind.Calm, false, -300, 40), Load.Default);
            var next = printer.PrintAdding(new FireInputs(45, 9000, Wind.Calm, false), Load.Default);
            Assert.Equal(0, next.Inputs.RangeCorrection);
            Assert.Equal(0, next.Inputs.LateralCorrection);
        }
    }
}
