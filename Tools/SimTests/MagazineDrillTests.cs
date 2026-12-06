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

        private static void SendUp(MagazineDrill d, Load load)
        {
            d.SelectShell(load.Shell);
            d.SelectCharge(load.Charge);
            d.PullHoist();
            Run(d, 25);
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
            Assert.InRange(d.Records[0].Seconds, 25, 30);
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
    }
}
