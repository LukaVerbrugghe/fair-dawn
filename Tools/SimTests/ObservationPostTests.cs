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
    public class ObservationPostTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);

        private static BracketingRange Make(ulong seed = 7) =>
            new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), new BallisticsSettings(), seed, Own);

        /// <summary>Where two bearing lines cross (the player does this with the BRG tool).</summary>
        private static SeaPoint Cross(SeaPoint a, double bearingA, SeaPoint b, double bearingB)
        {
            double ra = Angles.ToRadians(bearingA), rb = Angles.ToRadians(bearingB);
            double ax = System.Math.Sin(ra), ay = System.Math.Cos(ra), bx = System.Math.Sin(rb), by = System.Math.Cos(rb);
            double det = ax * -by - ay * -bx;
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double t = (dx * -by - dy * -bx) / det;
            return new SeaPoint(a.X + ax * t, a.Y + ay * t);
        }

        [Theory]
        [InlineData(1UL)]
        [InlineData(2UL)]
        [InlineData(3UL)]
        public void TheDayStartsWithTwoPostsWellApartAndACardWithTheirGrids(ulong seed)
        {
            var r = Make(seed);
            r.StartDay();
            Assert.Equal(2, r.Posts.Count);
            foreach (var post in r.Posts)
                Assert.InRange(Own.DistanceTo(post.Position), r.MinPostDistance - 1, r.MaxPostDistance + 1);
            double apart = System.Math.Abs(Angles.Delta(Own.BearingTo(r.Posts[0].Position), Own.BearingTo(r.Posts[1].Position)));
            Assert.True(apart >= 120, $"posts only {apart:0} degrees apart");
            var card = r.Intercom.Latest;
            Assert.Equal("OBS POSTS", card.Heading);
            Assert.Equal("ALFA " + ChartGrid.Reference(r.Posts[0].Position, 2), card.Lines[0]);
        }

        [Fact]
        public void TargetsAreNotHiddenUnlessAsked()
        {
            var r = Make();
            r.StartDay();
            r.NewTarget();
            Assert.False(r.Hidden);
            Assert.StartsWith("GRID ", r.Intercom.Printed.Last(m => m.Heading == "ENGAGE TARGET").Lines[0]);
        }

        [Theory]
        [InlineData(1UL)]
        [InlineData(4UL)]
        [InlineData(9UL)]
        [InlineData(12UL)]
        public void AHiddenTargetIsFoundByCrossingThePostsBearings(ulong seed)
        {
            var r = Make(seed);
            r.HiddenChance = 1;
            r.StartDay();
            r.NewTarget();
            Assert.True(r.Hidden);
            var order = r.Intercom.Printed.Last(m => m.Heading == "ENGAGE TARGET");
            Assert.Equal("POSITION BY OBS", order.Lines[0]);

            var reports = r.Intercom.Printed.Where(m => m.Heading.StartsWith("OBS ") && m.Heading != "OBS POSTS").ToList();
            Assert.True(reports.Count >= 2);
            double Brg(IntercomMessage m) => double.Parse(m.Lines[1].Substring(4), System.Globalization.CultureInfo.InvariantCulture);
            var a = r.Posts.First(p => reports[0].Heading == "OBS " + p.Name);
            var b = r.Posts.First(p => reports[1].Heading == "OBS " + p.Name);
            var fix = Cross(a.Position, Brg(reports[0]), b.Position, Brg(reports[1]));
            // Half a degree at up to 25 km, cut at 35 degrees or more: a few hundred metres at worst.
            Assert.True(fix.DistanceTo(r.Target) < 600, $"fix {fix.DistanceTo(r.Target):0} m off");
        }

        [Fact]
        public void AShellOnOurOwnPostSilencesIt()
        {
            var b = new BallisticsSettings { RangeSpread = 0, BearingSpread = 0 };
            var r = new BracketingRange(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), b, 3, Own);
            r.HiddenChance = 1;
            r.StartDay();
            var post = r.Posts[0];
            r.NewTarget();
            var card = r.PrintCard(new FireInputs(Own.BearingTo(post.Position), Own.DistanceTo(post.Position), Wind.Calm, false));
            r.Gun.Wind = Wind.Calm;
            Assert.NotNull(card);
            for (int i = 0; i < 60 / SimClock.StepSeconds && !(r.IsLaid && r.Gun.CanFire); i++) r.Tick();
            r.Fire();
            for (int i = 0; i < 40 / SimClock.StepSeconds; i++) r.Tick();
            Assert.True(post.Destroyed);
            Assert.Contains(r.Intercom.Printed, m => m.Heading == "OBS " + post.Name && m.Lines[0] == "NOT ANSWERING");

            int before = r.Intercom.Printed.Count(m => m.Heading == "OBS " + post.Name);
            r.ReportContacts();
            Assert.Equal(before, r.Intercom.Printed.Count(m => m.Heading == "OBS " + post.Name));
        }
    }
}
