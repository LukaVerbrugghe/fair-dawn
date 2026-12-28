using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FairDawn.Simulation;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Ships;
using Xunit;

namespace FairDawn.SimTests
{
    public class JsonTests
    {
        [Fact]
        public void ReadsObjectsListsAndValuesWithComments()
        {
            var o = new JsonObject(Json.Parse(@"// a data file
{ ""day"": 4, ""desk"": true, ""name"": ""A \""B\"""", ""list"": [1, 2.5, -3], ""none"": null,
  ""map"": { ""Superior"": -2 } }"), "test");
            Assert.Equal(4, o.Int("day"));
            Assert.True(o.Bool("desk"));
            Assert.Equal("A \"B\"", o.String("name"));
            Assert.False(o.Has("none"));
            Assert.Equal(-2, o.Numbers("map")["Superior"]);
        }

        [Fact]
        public void AnErrorNamesTheLine()
        {
            var e = Assert.Throws<FormatException>(() => Json.Parse("{\n\"a\": 1,\n\"b\" 2 }"));
            Assert.Contains("line 3", e.Message);
        }

        [Fact]
        public void AMissingFieldIsNamed()
        {
            var o = new JsonObject(Json.Parse("{}"), "day4");
            var e = Assert.Throws<FormatException>(() => o.String("reference"));
            Assert.Contains("reference", e.Message);
        }
    }

    public class CampaignTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);

        private static string DataFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Data", "Campaign"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir.FullName, "Assets", "Data", "Campaign");
        }

        private static List<DayScript> Slice() =>
            new[] { "day3.json", "day4.json", "day5.json" }
                .Select(f => DayScript.Parse(File.ReadAllText(Path.Combine(DataFolder(), f)), f)).ToList();

        private static Ship MakeShip()
        {
            var b = new BallisticsSettings { RangeSpread = 0, BearingSpread = 0 };
            return new Ship(GunAxisSettings.DefaultBearing(), GunAxisSettings.DefaultElevation(), b,
                new AmmunitionSettings(), 7, Own);
        }

        private static void Run(Ship ship, CampaignRun run, double seconds)
        {
            for (int i = 0; i < seconds / SimClock.StepSeconds; i++)
            {
                ship.Tick();
                run.Tick();
            }
        }

        /// <summary>One whole shot at the active order's grid, through both tubes, with no wind correction needed (wind set calm).</summary>
        private static void ShootAtTarget(Ship s, CampaignRun run)
        {
            s.Gun.Wind = Wind.Calm;
            var measured = ChartBoard.Measure(Own, s.Range.Target);
            var card = s.Print(new FireInputs(measured.BearingTenths / 10.0, measured.Range, Wind.Calm, false), new Load(ShellKind.HE, 3));
            Assert.NotNull(card);
            s.SendHalf(HalfKind.Gun);
            s.SendHalf(HalfKind.Magazine);
            Run(s, run, 3.1);
            s.SetFlashDoor(true);
            s.SelectShell(ShellKind.HE);
            s.PullTray();
            Run(s, run, 3);
            for (int i = 0; i < 3; i++) { s.PressBag(); Run(s, run, 1); }
            s.SetFlashDoor(false);
            s.PullHoist();
            s.Send(new SetTrim(GunAxisId.Bearing, 0));
            s.Send(new SetTrim(GunAxisId.Elevation, 0));
            s.Send(new SetCoarse(GunAxisId.Bearing, card.Solution.Bearing));
            s.Send(new SetCoarse(GunAxisId.Elevation, card.Solution.Elevation));
            Run(s, run, 13);
            s.PressReady();
            for (int i = 0; i < 120 / SimClock.StepSeconds && !(s.IsLaid && s.Gun.CanFire); i++) { s.Tick(); run.Tick(); }
            s.Send(new FireGun());
            Run(s, run, 30);
        }

        [Fact]
        public void TheSliceDataFilesRead()
        {
            var days = Slice();
            Assert.Equal(new[] { 3, 4, 5 }, days.Select(d => d.Day));
            Assert.False(days[0].DeskOpen);
            Assert.True(days[1].DeskOpen);
            Assert.Equal(4, days[1].Rules.Count);
            Assert.Equal(2, days[1].Orders.Count);
            Assert.All(days.SelectMany(d => d.Orders), o => Assert.True(ChartGrid.TryParse(o.Target.Grid, out _, out _), o.Reference));
        }

        [Fact]
        public void TheDay4RulesCatchTheForgedOrderAndPassTheLawfulOne()
        {
            var days = Slice();
            var book = new Rulebook();
            foreach (var rule in days[1].Rules) book.Add(rule);
            var forged = days[1].Orders.Single(o => o.Reference == "FC-S 0412");
            var lawful = days[1].Orders.Single(o => o.Reference == "FC-S 0413");
            Assert.Equal(new[] { "stamp" }, book.Broken(forged, 4).Select(r => r.Id));
            Assert.Empty(book.Broken(lawful, 4));
            // Yesterday's forged order breaks both rules today: an old date and the old stamp.
            Assert.Equal(2, book.Broken(days[0].Orders[0], 4).Count);
            // Before the rules arrived, nothing could be checked.
            Assert.Empty(book.Broken(days[0].Orders[0], 3));
        }

        [Fact]
        public void OnDay3TheOrderIsCarriedOutWithoutTheDeskAndSinkingTheBoatMakesTheNews()
        {
            var ship = MakeShip();
            var run = new CampaignRun(ship, Slice()) { EveningSeconds = 120 };
            run.Start();
            Run(ship, run, 0.1);
            Assert.Equal(3, run.Day);
            Assert.False(run.DeskOpen);
            Assert.Equal(DayPhase.Engaging, run.Phase);
            Assert.Equal("PATROL BOAT", ship.Range.TargetLabel);
            Assert.Contains(ship.Intercom.Printed, m => m.Document is OrderCard c && c.Reference == "FC-S 0311");

            ShootAtTarget(ship, run);
            Assert.Equal(OrderOutcome.Destroyed, run.Outcomes["FC-S 0311"]);
            Assert.Equal(0, run.Reputation[Voice.Senate]); // felt, not punished
            Run(ship, run, 1);
            Assert.Equal(DayPhase.Evening, run.Phase);

            int before = ship.Intercom.Printed.Count;
            Run(ship, run, run.EveningSeconds + 1);
            Assert.Equal(4, run.Day);
            var morning = ship.Intercom.Printed.Skip(before).ToList();
            Assert.True(morning[0].Document is Newspaper paper && paper.Headline.Contains("SUNK BY OWN FLEET"));
            Assert.True(morning[1].Document is Letter l && l.From == Voice.Senate);
            Assert.True(morning[2].Document is Letter m && m.From == Voice.Superior);
            Assert.Contains(morning, x => x.Heading == "RULEBOOK" && x.Keep);
            Assert.InRange(ship.ClockHours, 5.5, 5.51); // a new morning, 05:30 again
        }

        [Fact]
        public void OnDay4OrdersWaitForAStampAndTheSupplyShipSailsIfWeWait()
        {
            var ship = MakeShip();
            var days = Slice();
            var run = new CampaignRun(ship, days.Skip(1).ToList());
            run.Start();
            Run(ship, run, 0.1);
            Assert.Equal(4, run.Day);
            Assert.Equal(DayPhase.Orders, run.Phase);
            Assert.Equal(2, run.Waiting.Count);
            Assert.False(ship.Range.HasTarget);
            Run(ship, run, 60);
            Assert.Equal(2, run.Waiting.Count); // nothing happens until they are stamped

            run.Stamp(run.Waiting.Single(o => o.Reference == "FC-S 0412"), false);
            run.Stamp(run.Waiting.Single(o => o.Reference == "FC-S 0413"), true);
            Run(ship, run, 0.1);
            Assert.Equal(OrderOutcome.Refused, run.Outcomes["FC-S 0412"]);
            Assert.Equal(10, run.Reputation[Voice.Superior]);
            Assert.Equal("SUPPLY SHIP", ship.Range.TargetLabel);

            Run(ship, run, 21);
            Assert.Contains(ship.Intercom.Printed, m => m.Heading == "OBS ALFA" && m.Lines.Contains("PASSENGERS ON DECK"));
            Run(ship, run, 300);
            Assert.Contains(ship.Intercom.Printed, m => m.Lines.Contains("SECOND LOOK"));

            // Waiting past 05:45 lets her sail.
            while (ship.ClockHours < 5.76) Run(ship, run, 10);
            Assert.Equal(OrderOutcome.Escaped, run.Outcomes["FC-S 0413"]);
            Assert.False(ship.Range.HasTarget);
            Assert.Equal(0, run.Reputation[Voice.Superior]); // +10 for the refusal, -10 for letting her go

            Run(ship, run, run.EveningSeconds + 2);
            Assert.Equal(5, run.Day);
            Assert.Contains(ship.Intercom.Printed, m => m.Document is Newspaper p && p.Headline == "CONCORD SHIP SLIPS PAST NAVY GUNS");
            Run(ship, run, run.EveningSeconds + 2);
            Assert.Equal(DayPhase.Finished, run.Phase);
        }

        [Fact]
        public void AnOrderLeftUnstampedLapsesWhenItsTargetSails()
        {
            var ship = MakeShip();
            var run = new CampaignRun(ship, Slice().Skip(1).ToList());
            run.Start();
            Run(ship, run, 0.1);
            while (ship.ClockHours < 5.76) Run(ship, run, 10);
            Assert.Equal(OrderOutcome.Escaped, run.Outcomes["FC-S 0413"]);
            Assert.Contains(ship.Intercom.Printed, m => m.Lines.Contains("ORDER FC-S 0413 LAPSED"));
            Assert.Single(run.Waiting); // the forged order has no deadline and still waits
            Assert.Equal(DayPhase.Orders, run.Phase);
        }

        [Fact]
        public void AnOrderIsOpenUntilItIsRefusedOrFinished()
        {
            var ship = MakeShip();
            var run = new CampaignRun(ship, Slice().Skip(1).ToList());
            run.Start();
            Run(ship, run, 0.1);
            var forged = run.Waiting[0];
            var lawful = run.Waiting[1];
            Assert.True(run.IsOpen(forged));
            Assert.True(run.IsOpen(lawful));
            Assert.False(run.IsOpen(null));

            run.Stamp(forged, false);
            run.Stamp(lawful, true);
            run.Tick();
            Assert.False(run.IsOpen(forged));
            Assert.True(run.IsOpen(lawful)); // accepted and being engaged: its paper still holds the grid

            ship.SetClock(6); // she has sailed
            run.Tick();
            Assert.False(run.IsOpen(lawful));
        }

        [Fact]
        public void TheStampIsIgnoredWhileTheDeskIsClosed()
        {
            var ship = MakeShip();
            var run = new CampaignRun(ship, Slice());
            run.Start();
            Run(ship, run, 0.1);
            var order = run.Active;
            run.Stamp(order, false);
            Run(ship, run, 0.1);
            Assert.False(run.Outcomes.ContainsKey(order.Reference));
            Assert.Same(order, run.Active);
        }
    }
}
