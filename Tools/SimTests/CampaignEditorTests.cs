using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Maths;
using Xunit;
using Xunit.Abstractions;

namespace FairDawn.SimTests
{
    /// <summary>The whole campaign as the editor writes it: conditions, levels, routine orders, forgeries.</summary>
    public class CampaignEditorTests
    {
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);
        private readonly ITestOutputHelper _out;

        public CampaignEditorTests(ITestOutputHelper output) => _out = output;

        private static string Folder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "Data", "Campaign"))) dir = dir.Parent;
            return Path.Combine(dir.FullName, "Assets", "Data", "Campaign");
        }

        private static string Text(string file) => File.ReadAllText(Path.Combine(Folder(), file));

        private static CampaignData Real() => CampaignData.Parse(
            Directory.GetFiles(Folder(), "day*.json").Select(f => (Path.GetFileName(f), File.ReadAllText(f))),
            Text("voices.json"), Text("routine.json"), Text("pool.json"));

        private static CampaignData Small(string day1, string day2 = null, string voices = null) => CampaignData.Parse(
            new[] { ("day1", day1), ("day2", day2 ?? "{\"day\":2,\"desk\":true}"), ("day3", "{\"day\":3,\"desk\":true}") }, voices, null, null);

        private static string Order(string extra = "", string aftermath = "") =>
            "{\"id\":\"A\",\"issuer\":\"Superior\",\"body\":[\"x\"],\"target\":{\"grid\":\"E5 20 70\",\"name\":\"SHIP\"}" + extra + ",\"aftermath\":{" + aftermath + "}}";

        [Fact]
        public void TheCampaignFilesHaveNoMistakes()
        {
            var issues = CampaignChecks.Check(Real(), Own);
            foreach (var i in issues) _out.WriteLine((i.Error ? "ERROR " : "note  ") + i);
            Assert.DoesNotContain(issues, i => i.Error);
        }

        [Fact]
        public void EveryGeneratedOrderIsFairAndAboutOneInFourIsForged()
        {
            var r = CampaignTrials.Run(Real(), Own, 400, new TrialPlayer());
            _out.WriteLine($"orders {r.RoutineOrders} forged {r.Forged} unfair {r.Unfair} letters/day {r.LettersPerDay:0.00} ended {r.EndedEarly}");
            foreach (var x in r.Flaws) _out.WriteLine($"  flaw {x.Key} {x.Value}");
            foreach (var x in r.Truths) _out.WriteLine($"  truth {x.Key} {x.Value}");
            foreach (var x in r.Written) _out.WriteLine($"  written {x.Key} {x.Value}");
            foreach (var x in r.Levels) _out.WriteLine($"  level {x.Key} {x.Value}");
            foreach (var x in r.DaysByForgeries) _out.WriteLine($"  days with {x.Key} forged: {x.Value}");
            foreach (var x in r.DaysByOrders) _out.WriteLine($"  days with {x.Key} orders: {x.Value}");
            foreach (var x in r.AverageReputation) _out.WriteLine($"  {x.Key} {x.Value:0.0}");
            Assert.Equal(0, r.Unfair);
            Assert.InRange((double)r.Forged / r.RoutineOrders, 0.21, 0.29);
            Assert.True(r.DaysByForgeries.ContainsKey(2)); // no daily limit
            Assert.True(r.Flaws.Count >= 5);
        }

        [Fact]
        public void TheSameSeedAndChoicesGiveTheSameDays()
        {
            string Play(ulong seed)
            {
                var state = new CampaignState(Real(), seed, Own);
                var log = new List<string>();
                while (state.HasNextDay)
                {
                    var plan = state.NextDay();
                    foreach (var l in plan.Letters) log.Add(l.From + string.Join(" ", l.Body));
                    foreach (var o in plan.Orders)
                    {
                        log.Add($"{plan.Day} {o.Reference} {o.SignedBy} {o.Codeword} {o.Stamp} {string.Join(" ", o.Body)}");
                        state.Finish(o, OrderOutcome.Refused);
                    }
                }
                return string.Join("\n", log);
            }
            Assert.Equal(Play(5), Play(5));
            Assert.NotEqual(Play(5), Play(6));
        }

        [Fact]
        public void StartingOnALaterDayHasTheRulebookOfThatDay()
        {
            var state = new CampaignState(Real(), 3, Own);
            state.SkipTo(new CampaignStart { Day = 10 });
            Assert.Contains(state.Rulebook.ActiveOn(9), r => r.Id == "merchant");
            var plan = state.NextDay();
            Assert.Equal(10, plan.Day);
            Assert.DoesNotContain(state.Rulebook.ActiveOn(10), r => r.Id == "merchant");
            Assert.Contains(state.Rulebook.Rules, r => r.Id == "merchant" && r.Revoked == 10); // struck out, still in the book
            Assert.True(plan.Codeword.Length > 0);
            Assert.NotEqual(state.CodewordOf(9), state.CodewordOf(10));
        }

        [Fact]
        public void AChangedRuleKeepsTheOldOneInTheBook()
        {
            var book = new Rulebook();
            book.Add(new Rule { Id = "stamp", Kind = RuleKind.StampIs, Value = Stamps.Anchor, Added = 1 });
            book.Add(new Rule { Id = "stamp", Kind = RuleKind.StampIs, Value = Stamps.AnchorStar, Added = 4 });
            Assert.Equal(2, book.Rules.Count);
            Assert.Equal(Stamps.AnchorStar, Assert.Single(book.ActiveOn(4)).Value);
            Assert.Equal(Stamps.Anchor, Assert.Single(book.ActiveOn(3)).Value);
        }

        [Fact]
        public void ARuleOnlyLooksAtItsOwnSender()
        {
            var rule = new Rule { Kind = RuleKind.MustNotHave, Value = "SEAL", For = Voice.Aurora };
            Assert.False(rule.Allows(new OrderCard { Issuer = Voice.Aurora, Stamp = Stamps.Sun }, 1));
            Assert.True(rule.Allows(new OrderCard { Issuer = Voice.Aurora, Stamp = "" }, 1));
            Assert.True(rule.Allows(new OrderCard { Issuer = Voice.Empress, Stamp = Stamps.Sun }, 1));
        }

        [Fact]
        public void TheReferenceMustFitTheDateOnTheSameCard()
        {
            var rule = new Rule { Kind = RuleKind.ReferenceMatches, Value = "FC-S" };
            bool Ok(string reference) => rule.Allows(new OrderCard { Reference = reference, Day = 6 }, 6);
            Assert.True(Ok("FC-S 0613"));
            Assert.False(Ok("FC-S 0513"));
            Assert.False(Ok("FC-N 0613"));
            Assert.False(Ok(""));
        }

        [Fact]
        public void ALetterCanWaitForHowAnOrderEnded()
        {
            var data = Small("{\"day\":1,\"desk\":true,\"orders\":[" + Order() + "]}",
                "{\"day\":2,\"desk\":true,\"morning\":[{\"from\":\"Empress\",\"body\":[\"sunk\"],\"when\":[{\"kind\":\"Outcome\",\"order\":\"A\",\"outcome\":\"Destroyed\"}]}," +
                "{\"from\":\"Empress\",\"body\":[\"spared\"],\"when\":[{\"kind\":\"Outcome\",\"order\":\"A\",\"outcome\":\"Destroyed\",\"not\":true}]}]}");
            foreach (var (outcome, text) in new[] { (OrderOutcome.Destroyed, "sunk"), (OrderOutcome.Refused, "spared") })
            {
                var state = new CampaignState(data, 1, Own);
                state.Finish(state.NextDay().Orders[0], outcome);
                Assert.Equal(text, Assert.Single(state.NextDay().Letters).Body[0]);
            }
        }

        private const string Voices = "{\"quietFrom\":5,\"voices\":[{\"voice\":\"Empress\",\"form\":\"E\",\"levels\":[" +
            "{\"name\":\"Cold\",\"at\":-25,\"letter\":{\"from\":\"Empress\",\"body\":[\"cold\"]}},{\"name\":\"Out\",\"at\":-45,\"ends\":true,\"letter\":{\"from\":\"Empress\",\"body\":[\"out\"]}}]}," +
            "{\"voice\":\"Superior\",\"form\":\"S\",\"pleased\":[\"p1\",\"p2\"],\"displeased\":[\"d1\"]}]}";

        [Fact]
        public void AVoiceWarnsBeforeItEndsTheCampaign()
        {
            var data = Small("{\"day\":1,\"desk\":true,\"orders\":[" + Order("", "\"Destroyed\":{\"reputation\":{\"Empress\":-90}}") + "]}", null, Voices);
            var state = new CampaignState(data, 1, Own);
            state.Finish(state.NextDay().Orders[0], OrderOutcome.Destroyed);
            var second = state.NextDay();
            Assert.Equal("cold", Assert.Single(second.Letters).Body[0]);
            Assert.False(second.Ends);
            var third = state.NextDay();
            Assert.Equal("out", Assert.Single(third.Letters).Body[0]);
            Assert.True(third.Ends);
        }

        [Fact]
        public void AQuietMessageComesOnlyWhenTheVoiceDidNotWriteAlready()
        {
            string quiet = "\"Destroyed\":{\"reputation\":{\"Superior\":8}}";
            string specific = "\"Destroyed\":{\"reputation\":{\"Superior\":8},\"letters\":[{\"from\":\"Superior\",\"body\":[\"about A\"]}]}";
            foreach (var (aftermath, expected) in new[] { (quiet, "p"), (specific, "about A") })
            {
                var state = new CampaignState(Small("{\"day\":1,\"desk\":true,\"orders\":[" + Order("", aftermath) + "]}", null, Voices), 1, Own);
                state.Finish(state.NextDay().Orders[0], OrderOutcome.Destroyed);
                Assert.StartsWith(expected, Assert.Single(state.NextDay().Letters).Body[0]);
                Assert.Empty(state.NextDay().Letters); // nothing changed since
            }
        }

        [Fact]
        public void TheWholeCampaignRunsOnTheShipToItsLastDay()
        {
            var b = new Simulation.Gunnery.BallisticsSettings { RangeSpread = 0, BearingSpread = 0 };
            var ship = new Simulation.Ships.Ship(Simulation.Gunnery.GunAxisSettings.DefaultBearing(), Simulation.Gunnery.GunAxisSettings.DefaultElevation(), b,
                new Simulation.Gunnery.AmmunitionSettings(), 7, Own);
            var run = new CampaignRun(ship, Real(), 11, new CampaignStart { Day = 5 }) { EveningSeconds = 1 };
            var days = new List<int>();
            run.DayStarted += d => days.Add(d);
            run.Start();
            for (int i = 0; i < 60000 && run.Phase != DayPhase.Finished; i++)
            {
                if (run.Phase == DayPhase.Orders && run.Waiting.Count > 0 && i % 10 == 0) run.Stamp(run.Waiting[0], false);
                ship.Tick();
                run.Tick();
            }
            Assert.Equal(DayPhase.Finished, run.Phase);
            Assert.Equal(new[] { 5, 6, 7, 8, 9, 10 }, days);
            Assert.Equal(OrderOutcome.Refused, run.Outcomes["DAY 9 FERRY"]);
        }

        [Fact]
        public void ReputationStaysWithinItsLimits()
        {
            var r = new Reputation();
            r.Apply(new Dictionary<Voice, double> { [Voice.Senate] = 250 });
            Assert.Equal(100, r[Voice.Senate]);
        }

        [Fact]
        public void ChecksFindTheMistakesTheyPromise()
        {
            var data = CampaignData.Parse(new[] { ("day1", "{\"day\":1,\"desk\":true,\"rules\":[{\"id\":\"date\",\"kind\":\"DateIsToday\",\"text\":[\"t\"]}]," +
                "\"withdraw\":[\"nothing\"],\"orders\":[{\"id\":\"A\",\"day\":4,\"body\":[\"At grid E5 20 71. {BLA}\"],\"target\":{\"grid\":\"E5 20 70\",\"name\":\"S\"}," +
                "\"when\":[{\"kind\":\"Flag\",\"flag\":\"never\"}]},{\"id\":\"A\",\"body\":[\"x\"],\"target\":{\"grid\":\"Z9\",\"name\":\"S\"}}]}") }, null, null, null);
            var text = string.Join("\n", CampaignChecks.Check(data, Own).Where(i => i.Error));
            Assert.Contains("breaks the rule date", text);
            Assert.Contains("E5 20 71", text);
            Assert.Contains("{BLA}", text);
            Assert.Contains("\"nothing\"", text);
            Assert.Contains("\"never\"", text);
            Assert.Contains("\"Z9\"", text);
            Assert.Contains("used by another order", text);
        }

        [Fact]
        public void WritingAndReadingADataFileChangesNothing()
        {
            foreach (var file in Directory.GetFiles(Folder(), "*.json"))
            {
                string once = JsonWriter.Write(Json.Parse(File.ReadAllText(file)));
                Assert.Equal(once, JsonWriter.Write(Json.Parse(once)));
            }
        }
    }
}
