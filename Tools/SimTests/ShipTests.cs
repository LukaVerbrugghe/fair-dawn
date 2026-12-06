using System.Linq;
using FairDawn.Simulation;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;
using FairDawn.Simulation.Ships;
using Xunit;

namespace FairDawn.SimTests
{
    public class ShipTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);

        private static Ship Make(ulong seed = 7, bool spread = true)
        {
            var b = new BallisticsSettings();
            if (!spread) { b.RangeSpread = 0; b.BearingSpread = 0; }
            return new Ship(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), b,
                new AmmunitionSettings(), seed, Own);
        }

        private static void Run(ITickable t, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) t.Tick();
        }

        private static FireInputs Plot(Ship s)
        {
            var order = s.Intercom.Printed.Last(m => m.Heading == "ENGAGE TARGET");
            Assert.True(ChartGrid.TryParse(order.Lines[0].Substring(5), out var target, out _));
            var weather = s.Intercom.Printed.Last(m => m.Heading == "WEATHER");
            int point = System.Array.IndexOf(BracketingRange.CompassPoints, weather.Lines[0].Substring(10));
            double speed = double.Parse(weather.Lines[1].Split(' ')[0]);
            var measured = ChartBoard.Measure(Own, target);
            return new FireInputs(measured.BearingTenths / 10.0, measured.Range,
                new Wind(speed, BracketingRange.CompassBearing(point)), false);
        }

        private static Load Right(Ship s) =>
            new Load(s.Range.TargetKind == TargetKind.Armoured ? ShellKind.AP : ShellKind.HE, 3);

        /// <summary>The magazine player's hand sequence for the half in the holder, then Ready.</summary>
        private static void LoadFromHalf(Ship s)
        {
            var load = s.MagazineCard.Load;
            s.SetFlashDoor(true);
            s.SelectShell(load.Shell);
            s.PullTray();
            Run(s, 3);
            for (int i = 0; i < load.Charge; i++)
            {
                s.PressBag();
                Run(s, 1);
            }
            s.SetFlashDoor(false);
            s.PullHoist();
            Run(s, 13);
            s.PressReady();
            Run(s, 0.1);
        }

        /// <summary>The gun house player throws both coarse controls to the card.</summary>
        private static void LayToHalf(Ship s)
        {
            var card = s.GunHouseCard;
            s.Send(new SetTrim(GunAxisId.Bearing, 0));
            s.Send(new SetTrim(GunAxisId.Elevation, 0));
            s.Send(new SetCoarse(GunAxisId.Bearing, card.Solution.Bearing));
            s.Send(new SetCoarse(GunAxisId.Elevation, card.Solution.Elevation));
            for (int i = 0; i < 120 / SimClock.StepSeconds && !s.IsLaid; i++) s.Tick();
            Assert.True(s.IsLaid, "the gun did not lay within two minutes");
        }

        [Fact]
        public void APrintedCardWaitsAtThePrinterUntilEachHalfGoesInItsTube()
        {
            var s = Make();
            s.NewTarget();
            var card = s.Print(Plot(s), Right(s));
            Assert.NotNull(card);
            Assert.Equal(card.Number, s.AtPrinter(HalfKind.Gun).Value.Number);
            Assert.Equal(card.Number, s.AtPrinter(HalfKind.Magazine).Value.Number);
            Assert.Null(s.GunHouseCard);

            s.SendHalf(HalfKind.Gun);
            Run(s, 0.1);
            Assert.Null(s.AtPrinter(HalfKind.Gun));
            Assert.NotNull(s.AtPrinter(HalfKind.Magazine));
            Assert.True(s.GunTube.InTransit);
            Run(s, 2.5);
            Assert.Null(s.GunHouseCard);
            Run(s, 0.5);
            Assert.Same(card, s.GunHouseCard);
            Assert.False(s.GunTube.InTransit);
            Assert.Null(s.MagazineCard);
        }

        [Fact]
        public void TheGunNoLongerLaysItself()
        {
            var s = Make();
            s.NewTarget();
            var card = s.Print(Plot(s), Right(s));
            s.SendHalf(HalfKind.Gun);
            Run(s, 10);
            Assert.NotNull(card);
            Assert.Equal(0, s.Gun.Bearing.Coarse);
            Assert.False(s.IsLaid);
        }

        [Fact]
        public void TheGunHouseCannotFireUntilTheMagazineSendsALoadUp()
        {
            var s = Make();
            s.NewTarget();
            s.Print(Plot(s), Right(s));
            s.SendHalf(HalfKind.Gun);
            Run(s, 4);
            LayToHalf(s);
            s.Send(new FireGun());
            Run(s, 0.1);
            Assert.Equal(0, s.Gun.ShotsFired);
            Assert.False(s.ReadyLamp);
        }

        [Fact]
        public void OnePlayerRunsAWholeShotThroughAllThreeRooms()
        {
            var s = Make(spread: false);
            s.NewTarget();
            var card = s.Print(Plot(s), Right(s));
            s.SendHalf(HalfKind.Gun);
            s.SendHalf(HalfKind.Magazine);
            Run(s, 3.1);

            // The gun starts turning, then the player goes down to the magazine while it turns.
            s.Send(new SetCoarse(GunAxisId.Bearing, card.Solution.Bearing));
            s.Send(new SetCoarse(GunAxisId.Elevation, card.Solution.Elevation));
            LoadFromHalf(s);
            Assert.True(s.ReadyLamp);
            Assert.Equal(card.Load, s.Gun.Loaded);
            Assert.Equal(card.Number, s.Magazine.LoadedCard);

            LayToHalf(s);
            s.Send(new FireGun());
            Run(s, 0.1);
            Assert.Equal(1, s.Gun.ShotsFired);
            Assert.False(s.ReadyLamp);
            Assert.Equal(0, s.Magazine.LoadedCard);
            Run(s, 30);
            Assert.Single(s.Range.Splashes);
            var report = s.Intercom.Latest;
            // Either the target went down, or the splash report names the card that was fired.
            Assert.True(report.Heading == "TARGET DESTROYED" || report.Lines[0] == $"CARD {card.Number:000}",
                report.Heading + " " + string.Join("/", report.Lines));
        }

        [Fact]
        public void TheChecklistShowsWhichCardTheLoadWasSentUpFor()
        {
            var s = Make();
            s.NewTarget();
            var first = s.Print(Plot(s), Right(s));
            s.SendHalf(HalfKind.Magazine);
            Run(s, 3.1);
            LoadFromHalf(s);
            Assert.Equal(first.Number, s.Magazine.LoadedCard);

            // A correction prints card 2; the shell already up is still the one for card 1.
            var second = s.Print(new FireInputs(first.Inputs.TargetBearing, first.Inputs.TargetRange,
                first.Inputs.Wind, false, -200), Right(s));
            Assert.Equal(first.Number + 1, second.Number);
            s.SendHalf(HalfKind.Gun);
            Run(s, 3.1);
            Assert.Equal(second.Number, s.GunHouseCard.Number);
            Assert.Equal(first.Number, s.Magazine.LoadedCard);
        }

        [Fact]
        public void ANewPrintReplacesTheHalvesStillAtThePrinter()
        {
            var s = Make();
            s.NewTarget();
            var inputs = Plot(s);
            s.Print(inputs, Right(s));
            var second = s.Print(new FireInputs(inputs.TargetBearing, inputs.TargetRange, inputs.Wind, false, 100), Right(s));
            Assert.Equal(second.Number, s.AtPrinter(HalfKind.Gun).Value.Number);
            Assert.Equal(second.Number, s.AtPrinter(HalfKind.Magazine).Value.Number);
        }

        [Fact]
        public void TheClockRunsWithShipTime()
        {
            var s = Make();
            Assert.Equal(5.5, s.ClockHours, 6);
            Run(s, 90);
            Assert.Equal(5.525, s.ClockHours, 3);
        }

        [Fact]
        public void ARefusedPrintLeavesThePrinterAsItWas()
        {
            var s = Make();
            s.NewTarget();
            Assert.Null(s.Print(new FireInputs(10, 19000, Wind.Calm, false), new Load(ShellKind.HE, 1)));
            Assert.Null(s.AtPrinter(HalfKind.Gun));
        }
    }

    public class PneumaticTubeTests
    {
        private static FireOrderCard Card(int number) =>
            new FireOrderCard(number, false, new FireInputs(0, 10000, Wind.Calm, false), default, Load.Default);

        private static void Run(PneumaticTube t, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) t.Tick();
        }

        [Fact]
        public void AHalfArrivesAfterTheTravelTime()
        {
            var t = new PneumaticTube(HalfKind.Gun, 3);
            int arrived = 0;
            t.Arrived += _ => arrived++;
            Assert.True(t.Send(new CardHalf(Card(1), HalfKind.Gun)));
            Run(t, 2.9);
            Assert.Equal(0, arrived);
            Assert.True(t.InTransit);
            Run(t, 0.2);
            Assert.Equal(1, arrived);
            Assert.Equal(1, t.Delivered.Value.Number);
        }

        [Fact]
        public void TheWrongHalfDoesNotGoIn()
        {
            var t = new PneumaticTube(HalfKind.Gun);
            Assert.False(t.Send(new CardHalf(Card(1), HalfKind.Magazine)));
            Assert.False(t.InTransit);
        }

        [Fact]
        public void AnOlderNumberArrivingLateDoesNotReplaceANewerOne()
        {
            var t = new PneumaticTube(HalfKind.Magazine, 3);
            t.Send(new CardHalf(Card(2), HalfKind.Magazine));
            Run(t, 1);
            t.TravelSeconds = 1;
            t.Send(new CardHalf(Card(3), HalfKind.Magazine));
            Run(t, 1.1);
            Assert.Equal(3, t.Delivered.Value.Number);
            Run(t, 1.5);
            Assert.Equal(3, t.Delivered.Value.Number);
        }
    }
}
