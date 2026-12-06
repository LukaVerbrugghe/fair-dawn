using FairDawn.Simulation;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Scenarios;
using Xunit;

namespace FairDawn.SimTests
{
    public class MagazineDrillTests
    {
        private static MagazineDrill Make(ulong seed = 4) =>
            new MagazineDrill(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(),
                new BallisticsSettings(), new AmmunitionSettings(), seed);

        private static void Run(MagazineDrill d, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++) d.Tick();
        }

        /// <summary>The whole hand sequence, with time for each step.</summary>
        private static void SendUp(MagazineDrill d, Load load)
        {
            d.SetFlashDoor(true);
            d.SelectShell(load.Shell);
            d.PullTray();
            Run(d, 3);
            for (int i = 0; i < load.Charge; i++)
            {
                d.PressBag();
                Run(d, 1);
            }
            d.SetFlashDoor(false);
            d.PullHoist();
            Run(d, 15);
            d.PressReady();
            Run(d, 3);
        }

        [Fact]
        public void TheRightLoadIsRecordedAsCorrectAndANewCardFollows()
        {
            var d = Make();
            var order = d.NewOrder();
            SendUp(d, order.Load);
            Assert.Single(d.Records);
            Assert.Equal(DrillResult.Correct, d.Records[0].Result);
            Assert.InRange(d.Records[0].Seconds, 18, 24);
            Assert.Null(d.Order);
            Run(d, 4);
            Assert.Equal(2, d.Order.Value.Number);
        }

        [Fact]
        public void AWrongChargeIsCaught()
        {
            var d = Make();
            var order = d.NewOrder();
            int wrong = order.Load.Charge == 3 ? 2 : 3;
            SendUp(d, new Load(order.Load.Shell, wrong));
            Assert.Equal(DrillResult.WrongLoad, d.Records[0].Result);
            Assert.Equal(new Load(order.Load.Shell, wrong), d.Records[0].Fired);
        }

        [Fact]
        public void ReadyWithAnEmptyGunKeepsTheCard()
        {
            var d = Make();
            var order = d.NewOrder();
            d.PressReady();
            Run(d, 1);
            Assert.Equal(DrillResult.Empty, d.Records[0].Result);
            Assert.Equal(order.Number, d.Order.Value.Number);

            SendUp(d, order.Load);
            Assert.Equal(DrillResult.Correct, d.Records[1].Result);
        }

        [Fact]
        public void CardsUseAllThreeShellsAndCharges()
        {
            var d = Make(9);
            var shells = new System.Collections.Generic.HashSet<ShellKind>();
            var charges = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                var o = d.NewOrder();
                shells.Add(o.Load.Shell);
                charges.Add(o.Load.Charge);
            }
            Assert.Equal(3, shells.Count);
            Assert.Equal(new[] { 1, 2, 3 }, new System.Collections.Generic.SortedSet<int>(charges));
        }
    
        [Fact]
        public void HandStepsNeedTheFlashDoorInTheRightState()
        {
            var d = Make();
            var m = d.Magazine;
            d.NewOrder();
            d.PullTray();
            Run(d, 0.1);
            Assert.Equal("DOOR SHUT", m.LastRefusal);

            d.SetFlashDoor(true);
            d.PullTray();
            Run(d, 0.5);
            d.PressBag(); // hands still on the tray
            Run(d, 0.1);
            Assert.Equal("HANDS BUSY", m.LastRefusal);
            Run(d, 2);
            Assert.Equal(ShellKind.HE, m.CageShell);

            d.PressBag();
            Run(d, 1);
            d.PullHoist();
            Run(d, 0.1);
            Assert.Equal("DOOR OPEN", m.LastRefusal);
            Assert.Equal(HoistState.Down, m.Hoist);

            d.SetFlashDoor(false);
            d.PullHoist();
            Run(d, 0.1);
            Assert.Equal(HoistState.Rising, m.Hoist);
            d.SetFlashDoor(true); // not while the hoist runs
            Run(d, 0.1);
            Assert.False(m.FlashDoorOpen);
        }

        [Fact]
        public void EmptyingTheCagePutsTheShellBack()
        {
            var d = Make();
            var m = d.Magazine;
            d.NewOrder();
            int ap = m.Stock(ShellKind.AP);
            d.SetFlashDoor(true);
            d.SelectShell(ShellKind.AP);
            d.PullTray();
            Run(d, 3);
            d.PressBag();
            Run(d, 1);
            Assert.Equal(ap - 1, m.Stock(ShellKind.AP));
            d.EmptyCage();
            Run(d, 3.5);
            Assert.Null(m.CageShell);
            Assert.Equal(0, m.CageBags);
            Assert.Equal(ap, m.Stock(ShellKind.AP));
        }

        [Fact]
        public void NoMoreThanThreeBags()
        {
            var d = Make();
            d.NewOrder();
            d.SetFlashDoor(true);
            for (int i = 0; i < 4; i++)
            {
                d.PressBag();
                Run(d, 1);
            }
            Assert.Equal(3, d.Magazine.CageBags);
            Assert.Equal("BAGS FULL", d.Magazine.LastRefusal);
        }
    }
}
