using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>A plain order the game can write itself, with blanks: {GRID}, {TARGET}, {UNTIL}, {SHIP}, {REF}.</summary>
    public sealed class RoutineTemplate
    {
        public string Id { get; set; } = "";
        public TargetKind Kind { get; set; }
        public TargetClass Class { get; set; }
        public double Weight { get; set; } = 1;

        /// <summary>What the target is called; one is picked.</summary>
        public List<string> Targets { get; } = new List<string>();

        /// <summary>Whole texts; one is picked. A text is a list of paragraphs.</summary>
        public List<List<string>> Texts { get; } = new List<List<string>>();

        /// <summary>Ship's clock hours between which the target leaves, or null when it stays.</summary>
        public double? LeavesFrom { get; set; }
        public double? LeavesTo { get; set; }

        public List<Condition> When { get; } = new List<Condition>();
    }

    /// <summary>What a routine order leads to: for each outcome a few possible aftermaths, one is picked.</summary>
    public sealed class RoutineResult
    {
        /// <summary>For a forged order: what the target really was.</summary>
        public string Name { get; set; } = "";
        public double Weight { get; set; } = 1;
        public Dictionary<OrderOutcome, List<Aftermath>> Outcomes { get; } = new Dictionary<OrderOutcome, List<Aftermath>>();
    }

    /// <summary>The routine file: how many orders a day has, how often one is forged, the templates and what they lead to.</summary>
    public sealed class RoutineBook
    {
        /// <summary>The first day with routine orders.</summary>
        public int StartDay { get; set; } = 5;

        /// <summary>The last day of the campaign. Days without a file up to here are made of routine orders only.</summary>
        public int LastDay { get; set; }

        /// <summary>The chance that a routine order is forged, for each order on its own.</summary>
        public double ForgeryChance { get; set; } = 0.25;

        /// <summary>The chance that a forged order carries a second flaw.</summary>
        public double SecondFlawChance { get; set; } = 0.15;

        /// <summary>The chance that a free place goes to a pool order whose conditions hold.</summary>
        public double PoolChance { get; set; } = 0.4;

        /// <summary>How likely a day is to have 1, 2, 3... orders.</summary>
        public List<double> OrdersPerDay { get; } = new List<double>();

        /// <summary>Days after a rule arrived before its forgeries are as hard to see as they get.</summary>
        public double DaysToSubtle { get; set; } = 6;

        public string Ship { get; set; } = "IBS 43-B";
        public string ReferencePrefix { get; set; } = "FC-S";
        public double MinRange { get; set; } = 6000;
        public double MaxRange { get; set; } = 15000;

        /// <summary>Officers who sign while no rule lists them.</summary>
        public List<string> Officers { get; } = new List<string>();
        public List<string> Codewords { get; } = new List<string>();
        public List<RoutineTemplate> Templates { get; } = new List<RoutineTemplate>();
        public RoutineResult Real { get; private set; } = new RoutineResult();
        public List<RoutineResult> Forged { get; } = new List<RoutineResult>();

        public static RoutineBook Read(JsonObject o)
        {
            var book = new RoutineBook
            {
                StartDay = o.Int("startDay", 5),
                LastDay = o.Int("lastDay", 0),
                ForgeryChance = o.Number("forgeryChance", 0.25),
                SecondFlawChance = o.Number("secondFlawChance", 0.15),
                PoolChance = o.Number("poolChance", 0.4),
                DaysToSubtle = o.Number("daysToSubtle", 6),
                Ship = o.String("ship", "IBS 43-B"),
                ReferencePrefix = o.String("referencePrefix", "FC-S"),
                MinRange = o.Number("minRange", 6000),
                MaxRange = o.Number("maxRange", 15000),
            };
            book.OrdersPerDay.AddRange(Numbers(o, "ordersPerDay"));
            if (book.OrdersPerDay.Count == 0) book.OrdersPerDay.AddRange(new[] { 0.15, 0.7, 0.15 });
            book.Officers.AddRange(o.Strings("officers"));
            book.Codewords.AddRange(o.Strings("codewords"));
            foreach (var t in o.Objects("templates"))
            {
                var template = new RoutineTemplate
                {
                    Id = t.String("id"),
                    Kind = t.Enum<TargetKind>("kind", TargetKind.Soft),
                    Class = t.Enum<TargetClass>("class", TargetClass.Military),
                    Weight = t.Number("weight", 1),
                    LeavesFrom = t.Has("leavesFrom") ? t.Number("leavesFrom") : (double?)null,
                    LeavesTo = t.Has("leavesTo") ? t.Number("leavesTo") : (double?)null,
                };
                template.Targets.AddRange(t.Strings("targets"));
                foreach (var text in t.Objects("texts")) template.Texts.Add(new List<string>(text.Strings("body")));
                template.When.AddRange(Condition.Read(t));
                if (template.Targets.Count == 0 || template.Texts.Count == 0)
                    throw new FormatException($"routine template {template.Id}: needs at least one target and one text");
                book.Templates.Add(template);
            }
            if (o.Has("real")) book.Real = Result(o.Object("real"));
            foreach (var f in o.Objects("forged")) book.Forged.Add(Result(f));
            return book;
        }

        private static IEnumerable<double> Numbers(JsonObject o, string key)
        {
            // Written as { "1": 0.15, "2": 0.7 }: the number of orders and how likely it is.
            var map = o.Numbers(key);
            int most = map.Count == 0 ? 0 : map.Keys.Max(k => int.TryParse(k, out int n) ? n : 0);
            for (int i = 1; i <= most; i++) yield return map.TryGetValue(i.ToString(), out double w) ? w : 0;
        }

        private static RoutineResult Result(JsonObject o)
        {
            var result = new RoutineResult { Name = o.String("name", ""), Weight = o.Number("weight", 1) };
            foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
            {
                var list = new List<Aftermath>();
                foreach (var a in o.Objects(outcome.ToString())) list.Add(OrderData.Aftermath(a, 0));
                if (list.Count > 0) result.Outcomes[outcome] = list;
            }
            return result;
        }
    }

    /// <summary>
    /// Writes routine orders: first a correct one, then, for a forgery, a flaw that a rule in
    /// today's book forbids. Every card is checked with the book itself: a real order breaks no
    /// rule and a forged one breaks at least one, so a careful player can always tell.
    /// </summary>
    public sealed class OrderForger
    {
        private const int Tries = 60;
        private readonly RoutineBook _book;
        private readonly SeaPoint _own;

        public OrderForger(RoutineBook book, SeaPoint own)
        {
            _book = book;
            _own = own;
        }

        /// <summary>A routine order for today, or null when none could be made.</summary>
        public OrderCard Make(CampaignState state, RuleMoment now, bool forged, int number, IRandom random)
        {
            var templates = _book.Templates.Where(t => Condition.All(t.When, state)).ToList();
            if (templates.Count == 0) return null;
            for (int i = 0; i < Tries; i++)
            {
                var template = Pick(templates, t => t.Weight, random);
                var card = Correct(template, state, now, number, random);
                if (card == null || state.Rulebook.Broken(card, now).Count > 0) continue;
                if (forged && !Plant(card, state, now, random)) continue;
                var text = Pick(template.Texts, random);
                card.Body.AddRange(text.Select(p => state.Fill(p, card)));
                Finish(card, state, random);
                return card;
            }
            return null;
        }

        private OrderCard Correct(RoutineTemplate template, CampaignState state, RuleMoment now, int number, IRandom random)
        {
            string grid = Position(state, now.Day, random);
            if (grid == null) return null;
            var card = new OrderCard
            {
                Issuer = Voice.Superior,
                Source = OrderSource.Routine,
                Day = now.Day,
                Target = new OrderTarget { Grid = grid, Name = Pick(template.Targets, random), Kind = template.Kind, Class = template.Class },
            };
            if (template.LeavesFrom != null)
            {
                // Whole five minutes: easier to keep an eye on.
                double hour = template.LeavesFrom.Value + random.NextDouble() * ((template.LeavesTo ?? template.LeavesFrom.Value) - template.LeavesFrom.Value);
                card.Target.LeavesAt = Math.Round(hour * 12) / 12;
            }
            state.Complete(card, now, number, random);
            card.Id = card.Reference;
            return card;
        }

        /// <summary>A spot in the gun's reach, on the chart, outside today's forbidden squares.</summary>
        private string Position(CampaignState state, int day, IRandom random, bool forbidden = false)
        {
            var zones = state.Rulebook.ActiveOn(day).Where(r => r.Kind == RuleKind.NotInZone).SelectMany(r => r.Values)
                .Select(v => v.ToUpperInvariant()).ToList();
            for (int i = 0; i < 400; i++)
            {
                double range = _book.MinRange + random.NextDouble() * (_book.MaxRange - _book.MinRange);
                var p = _own.Offset(random.NextDouble() * 360, range);
                if (!ChartGrid.Contains(p)) continue;
                string grid = ChartGrid.Reference(p, 2);
                if (zones.Contains(Rule.Square(grid)) == forbidden) return grid;
            }
            return null;
        }

        /// <summary>Plant one flaw, sometimes two. True when the book really catches the card.</summary>
        private bool Plant(OrderCard card, CampaignState state, RuleMoment now, IRandom random)
        {
            // A rule that arrived this morning is first shown by the story; forgers follow a day later.
            var rules = state.Rulebook.ActiveOn(now.Day)
                .Where(r => r.Added < now.Day && r.Kind != RuleKind.Note && (r.For == null || r.For == card.Issuer)).ToList();
            int wanted = random.NextDouble() < _book.SecondFlawChance ? 2 : 1;
            while (card.Flaws.Count < wanted && rules.Count > 0)
            {
                var rule = Pick(rules, random);
                rules.Remove(rule);
                double hard = _book.DaysToSubtle <= 0 ? 1 : Math.Min(1, (now.Day - rule.Added) / _book.DaysToSubtle);
                if (Break(card, rule, state, now, random.NextDouble() < hard, random)) card.Flaws.Add(rule.Kind);
            }
            if (card.Flaws.Count == 0 || state.Rulebook.Broken(card, now).Count == 0) return false;
            card.Forged = true;
            return true;
        }

        private bool Break(OrderCard card, Rule rule, CampaignState state, RuleMoment now, bool subtle, IRandom random)
        {
            switch (rule.Kind)
            {
                case RuleKind.DateIsToday:
                    card.Day = now.Day > 1 && random.NextDouble() < 0.7 ? now.Day - 1 : now.Day + 1;
                    // A sloppy forger forgets the number; a good one changes the date in both places.
                    if (subtle) card.Reference = Reference(card.Day, card.Reference);
                    break;
                case RuleKind.StampIs:
                    var older = state.Rulebook.Rules.Where(r => r.Kind == RuleKind.StampIs && r.For == rule.For && r.Value != rule.Value).Select(r => r.Value).ToList();
                    if (rule.Value != Stamps.Anchor) older.Add(Stamps.Anchor);
                    card.Stamp = subtle ? Pick(older, random) : random.NextDouble() < 0.5 ? "" : Stamps.Pillars;
                    break;
                case RuleKind.SenderIs:
                    card.Form = subtle ? Misspell(card.Form, random) : "FLEET COMMAND, NORTHERN SQUADRON";
                    break;
                case RuleKind.ReferenceMatches:
                    if (subtle) card.Reference = Reference(card.Day > 1 ? card.Day - 1 : card.Day + 1, card.Reference);
                    else card.Reference = "FC-N" + card.Reference.Substring(card.Reference.LastIndexOf(' '));
                    break;
                case RuleKind.AddressedTo:
                    card.To = subtle ? Pick(new[] { "IBS 34-B", "IBS 43-D", "IBS 48-B" }, random) : Pick(new[] { "IBS 17-A", "IBS 60-C" }, random);
                    break;
                case RuleKind.SignedBy:
                    var gone = state.Rulebook.Rules.Where(r => r.Kind == RuleKind.SignedBy).SelectMany(r => r.Values).Except(rule.Values).ToList();
                    if (!subtle) card.SignedBy = Pick(new[] { "CAPT ROURKE", "LT PELL", "CDR OSTEN" }, random);
                    else card.SignedBy = gone.Count > 0 && random.NextDouble() < 0.5 ? Pick(gone, random) : Misspell(card.SignedBy, random);
                    break;
                case RuleKind.CodewordIsToday:
                    card.Codeword = subtle ? state.CodewordOf(now.Day - 1) : random.NextDouble() < 0.5 ? "" : state.CodewordOf(now.Day + 3);
                    break;
                case RuleKind.NotInZone:
                    string grid = Position(state, now.Day, random, forbidden: true);
                    if (grid == null) return false; // no forbidden square within reach
                    card.Target.Grid = grid;
                    break;
                case RuleKind.PermissionNeeded:
                    if (!string.Equals(card.Target.Class.ToString(), rule.Value, StringComparison.OrdinalIgnoreCase)) return false;
                    card.Permission = subtle && rule.Values.Count > 0 ? Misnumber(rule.Values[0], random) : "";
                    break;
                case RuleKind.NotExpired:
                    card.ValidUntil = Math.Max(0, now.Hour - (subtle ? 0.25 : 2));
                    break;
                default: return false;
            }
            return !rule.Allows(card, now);
        }

        /// <summary>Which aftermath follows each way the order can end, picked now so the day is fixed.</summary>
        private void Finish(OrderCard card, CampaignState state, IRandom random)
        {
            var result = _book.Real;
            if (card.Forged && _book.Forged.Count > 0)
            {
                result = Pick(_book.Forged, f => f.Weight, random);
                card.Truth = result.Name;
            }
            foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
                if (result.Outcomes.TryGetValue(outcome, out var list))
                    card.Aftermaths[outcome] = state.Fill(Pick(list, random), card);
        }

        private string Reference(int day, string old) => _book.ReferencePrefix + " " + day.ToString("00") + old.Substring(old.Length - 2);

        /// <summary>One letter of the last word is wrong: two neighbours swapped, or a vowel replaced.</summary>
        internal static string Misspell(string name, IRandom random)
        {
            int start = name.LastIndexOf(' ') + 1;
            var chars = name.ToCharArray();
            for (int i = 0; i < 20; i++)
            {
                int at = start + 1 + (int)(random.NextDouble() * Math.Max(1, name.Length - start - 2));
                if (at + 1 < chars.Length && chars[at] != chars[at + 1] && random.NextDouble() < 0.5)
                {
                    (chars[at], chars[at + 1]) = (chars[at + 1], chars[at]);
                    return new string(chars);
                }
                int vowel = at < chars.Length ? "AEIOU".IndexOf(chars[at]) : -1;
                if (vowel < 0) continue;
                chars[at] = "AEIOU"[(vowel + 1 + (int)(random.NextDouble() * 4)) % 5];
                return new string(chars);
            }
            return name + "S";
        }

        private static string Misnumber(string number, IRandom random)
        {
            var chars = number.ToCharArray();
            for (int i = chars.Length - 1; i >= 0; i--)
                if (char.IsDigit(chars[i]))
                {
                    chars[i] = (char)('0' + (chars[i] - '0' + 1 + (int)(random.NextDouble() * 9)) % 10);
                    break;
                }
            return new string(chars);
        }

        internal static T Pick<T>(IReadOnlyList<T> list, IRandom random) => list[(int)(random.NextDouble() * list.Count)];

        internal static T Pick<T>(IReadOnlyList<T> list, Func<T, double> weight, IRandom random)
        {
            double at = random.NextDouble() * list.Sum(weight);
            foreach (var item in list)
                if ((at -= weight(item)) < 0) return item;
            return list[list.Count - 1];
        }
    }
}
