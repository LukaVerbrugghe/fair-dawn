using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>Something in the campaign's files that is wrong, or worth a second look.</summary>
    public sealed class CampaignIssue
    {
        public CampaignIssue(int day, string where, string text, bool error)
        {
            Day = day;
            Where = where;
            Text = text;
            Error = error;
        }

        /// <summary>The day it is about; 0 for the voices, routine and pool files.</summary>
        public int Day { get; }
        public string Where { get; }
        public string Text { get; }

        /// <summary>A mistake; otherwise only something to know.</summary>
        public bool Error { get; }

        public override string ToString() => (Day > 0 ? $"Day {Day}, " : "") + Where + ": " + Text;
    }

    /// <summary>Reads a whole campaign for mistakes a writer would otherwise find by playing.</summary>
    public static class CampaignChecks
    {
        private static readonly Regex GridText = new Regex(@"\b[A-J]\d( \d+ \d+)?\b", RegexOptions.IgnoreCase);
        private static readonly Regex Blank = new Regex(@"\{([^}]*)\}");
        private static readonly string[] OrderBlanks = { "DAY", "SHIP", "CODEWORD", "REF", "OFFICER", "GRID", "TARGET", "UNTIL" };
        private static readonly string[] PlainBlanks = { "DAY", "SHIP", "CODEWORD" };

        public static List<CampaignIssue> Check(CampaignData data, SeaPoint own)
        {
            var issues = new List<CampaignIssue>();
            var orderDays = new Dictionary<string, int>();
            foreach (var day in data.Days)
                foreach (var order in day.Orders)
                {
                    if (orderDays.ContainsKey(order.Id)) issues.Add(new CampaignIssue(day.Day, order.Id, "the name is used by another order too", true));
                    orderDays[order.Id] = day.Day;
                }
            foreach (var order in data.Pool)
            {
                if (orderDays.ContainsKey(order.Id)) issues.Add(new CampaignIssue(0, "Pool, " + order.Id, "the name is used by another order too", true));
                orderDays[order.Id] = 0;
            }
            var flags = Flags(data);

            var ruleIds = new HashSet<string>();
            foreach (var day in data.Days)
            {
                var state = new CampaignState(data, 1, own);
                state.SkipTo(new CampaignStart { Day = day.Day });
                foreach (var id in day.Withdrawn)
                    if (!state.Rulebook.ActiveOn(day.Day).Any(r => r.Id == id))
                        issues.Add(new CampaignIssue(day.Day, "Rules", $"ends the rule \"{id}\", which does not hold on that day", true));
                state.NextDay(); // the rulebook of this morning

                int changes = day.Withdrawn.Count + day.Rules.Count(r => r.Kind != RuleKind.Note);
                if (changes > 2) issues.Add(new CampaignIssue(day.Day, "Rules", $"{changes} changes on one morning is a lot to take in (2 is the plan)", false));
                foreach (var rule in day.Rules)
                {
                    ruleIds.Add(rule.Id);
                    CheckRule(issues, day.Day, rule);
                }
                int number = 0;
                foreach (var order in day.Orders)
                    CheckOrder(issues, data, state, day.Day, order, state.Prepare(order, ++number), orderDays, flags, day.DeskOpen);
                foreach (var letter in day.Morning) CheckLetter(issues, day.Day, "Letter from " + letter.From, letter, orderDays, flags, PlainBlanks);
                foreach (var paper in day.Papers) CheckPaper(issues, day.Day, "Newspaper", paper, orderDays, flags, PlainBlanks);
                foreach (var report in day.Reports)
                {
                    if (day.Orders.All(o => o.Id != report.Order))
                        issues.Add(new CampaignIssue(day.Day, "Report " + report.Heading, $"belongs to \"{report.Order}\", which is not an order of this day", true));
                    CheckConditions(issues, day.Day, "Report " + report.Heading, report.When, orderDays, flags);
                }
                if (day.ForgeryChance is double chance && (chance < 0 || chance > 1))
                    issues.Add(new CampaignIssue(day.Day, "Day", "the forgery chance must be between 0 and 1", true));
            }

            foreach (var order in data.Pool)
            {
                var state = new CampaignState(data, 1, own);
                int day = PoolDay(data, order);
                state.SkipTo(new CampaignStart { Day = day });
                state.NextDay();
                CheckOrder(issues, data, state, 0, order, state.Prepare(order, 1), orderDays, flags, true);
            }
            CheckVoices(issues, data, orderDays, flags);
            CheckRoutine(issues, data, orderDays, flags);
            return issues;
        }

        /// <summary>The first day a pool order could appear, to check it against that day's rulebook.</summary>
        public static int PoolDay(CampaignData data, OrderCard order)
        {
            double from = data.Routine?.StartDay ?? data.FirstDay;
            foreach (var c in order.When)
                if (c.Kind == ConditionKind.Day && !c.Not && !double.IsNegativeInfinity(c.From)) from = Math.Max(from, c.From);
            return (int)Math.Min(from, data.LastDay);
        }

        /// <summary>Every fact that can be noted anywhere in the campaign.</summary>
        public static HashSet<string> Flags(CampaignData data)
        {
            var flags = new HashSet<string>();
            foreach (var order in data.Days.SelectMany(d => d.Orders).Concat(data.Pool))
                foreach (var a in order.Aftermaths.Values) flags.UnionWith(a.Flags);
            foreach (var profile in data.Voices.Profiles)
                foreach (var level in profile.Levels) flags.Add(profile.FlagOf(level));
            if (data.Routine != null)
                foreach (var result in data.Routine.Forged.Append(data.Routine.Real))
                    foreach (var a in result.Outcomes.Values.SelectMany(l => l)) flags.UnionWith(a.Flags);
            return flags;
        }

        private static void CheckRule(List<CampaignIssue> issues, int day, Rule rule)
        {
            string where = "Rule " + rule.Id;
            if (rule.Text.Count == 0) issues.Add(new CampaignIssue(day, where, "has no text, so the player cannot know it", true));
            bool list = rule.Kind == RuleKind.SignedBy || rule.Kind == RuleKind.SenderIs || rule.Kind == RuleKind.NotInZone || rule.Kind == RuleKind.PermissionNeeded;
            if (list && rule.Values.Count == 0) issues.Add(new CampaignIssue(day, where, "its list is empty", true));
            if (rule.Kind == RuleKind.NotInZone)
                foreach (var v in rule.Values)
                    if (!ChartGrid.TryParse(v, out _, out int precision) || precision != 0)
                        issues.Add(new CampaignIssue(day, where, $"\"{v}\" is not a big square like F5", true));
            if (rule.Kind == RuleKind.StampIs && !Stamps.All.Contains(rule.Value))
                issues.Add(new CampaignIssue(day, where, $"there is no seal called \"{rule.Value}\"", true));
            if (rule.Kind == RuleKind.PermissionNeeded && !Enum.TryParse<TargetClass>(rule.Value, true, out _))
                issues.Add(new CampaignIssue(day, where, $"\"{rule.Value}\" is not a kind of target", true));
        }

        private static void CheckOrder(List<CampaignIssue> issues, CampaignData data, CampaignState state, int day, OrderCard written, OrderCard card,
            Dictionary<string, int> orderDays, HashSet<string> flags, bool deskOpen)
        {
            string where = (day == 0 ? "Pool, " : "") + "Order " + written.Id;
            var broken = state.Rulebook.Broken(card, state.Morning);
            if (!card.Forged && broken.Count > 0)
                issues.Add(new CampaignIssue(day, where, "is real but breaks the rule " + string.Join(", ", broken.Select(r => r.Id)), true));
            if (card.Forged && broken.Count == 0)
                issues.Add(new CampaignIssue(day, where, "is forged and the player cannot see it", false));

            if (written.Body.Count == 0) issues.Add(new CampaignIssue(day, where, "has no text", true));
            foreach (var p in written.Body) CheckBlanks(issues, day, where, p, OrderBlanks);
            if (card.Target != null)
            {
                if (!ChartGrid.TryParse(card.Target.Grid, out _, out _))
                    issues.Add(new CampaignIssue(day, where, $"\"{card.Target.Grid}\" is not a grid reference", true));
                foreach (Match m in GridText.Matches(string.Join(" ", card.Body)))
                    if (!string.Equals(m.Value, card.Target.Grid, StringComparison.OrdinalIgnoreCase) && m.Value.Contains(" "))
                        issues.Add(new CampaignIssue(day, where, $"the text says {m.Value.ToUpperInvariant()} but the target is at {card.Target.Grid}", !card.Forged));
                if (card.Target.LeavesAt is double leaves && leaves <= CampaignState.MorningHour)
                    issues.Add(new CampaignIssue(day, where, "the target has left before the day begins (05:30)", true));
            }

            void Outcome(OrderOutcome o)
            {
                if (card.AftermathOf(o) == null) issues.Add(new CampaignIssue(day, where, $"nothing happens after \"{o}\"", false));
            }
            if (deskOpen) Outcome(OrderOutcome.Refused);
            Outcome(OrderOutcome.Destroyed);
            if (card.Target?.LeavesAt != null) Outcome(OrderOutcome.Escaped);
            foreach (var a in written.Aftermaths.Values) CheckAftermath(issues, day, where, a, orderDays, flags);
            CheckConditions(issues, day, where, written.When, orderDays, flags);
        }

        private static void CheckAftermath(List<CampaignIssue> issues, int day, string where, Aftermath a, Dictionary<string, int> orderDays, HashSet<string> flags)
        {
            if (a.Newspaper != null) CheckPaper(issues, day, where + ", newspaper", a.Newspaper, orderDays, flags, OrderBlanks);
            foreach (var letter in a.Letters) CheckLetter(issues, day, where + ", letter from " + letter.From, letter, orderDays, flags, OrderBlanks);
        }

        private static void CheckLetter(List<CampaignIssue> issues, int day, string where, Letter letter, Dictionary<string, int> orderDays, HashSet<string> flags, string[] blanks)
        {
            if (letter.Body.Count == 0) issues.Add(new CampaignIssue(day, where, "has no text", true));
            foreach (var p in letter.Body) CheckBlanks(issues, day, where, p, blanks);
            CheckConditions(issues, day, where, letter.When, orderDays, flags);
        }

        private static void CheckPaper(List<CampaignIssue> issues, int day, string where, Newspaper paper, Dictionary<string, int> orderDays, HashSet<string> flags, string[] blanks)
        {
            if (paper.Headline.Length == 0) issues.Add(new CampaignIssue(day, where, "has no headline", true));
            CheckBlanks(issues, day, where, paper.Headline, blanks);
            CheckBlanks(issues, day, where, paper.Line, blanks);
            CheckConditions(issues, day, where, paper.When, orderDays, flags);
        }

        private static void CheckBlanks(List<CampaignIssue> issues, int day, string where, string text, string[] known)
        {
            foreach (Match m in Blank.Matches(text ?? ""))
                if (!known.Contains(m.Groups[1].Value))
                    issues.Add(new CampaignIssue(day, where, $"the game cannot fill in {m.Value} here", true));
        }

        private static void CheckConditions(List<CampaignIssue> issues, int day, string where, List<Condition> conditions, Dictionary<string, int> orderDays, HashSet<string> flags)
        {
            foreach (var c in conditions)
                switch (c.Kind)
                {
                    case ConditionKind.Day:
                    case ConditionKind.Reputation:
                        bool never = c.From > c.To || c.Kind == ConditionKind.Reputation && (c.From > Reputation.Limit || c.To < -Reputation.Limit)
                                     || c.Kind == ConditionKind.Day && day > 0 && !c.Not && (day < c.From || day > c.To);
                        if (never) issues.Add(new CampaignIssue(day, where, $"its {c.Kind.ToString().ToLowerInvariant()} condition can never be true", true));
                        break;
                    case ConditionKind.Outcome:
                        if (!orderDays.TryGetValue(c.Order, out int other)) issues.Add(new CampaignIssue(day, where, $"waits for the order \"{c.Order}\", which does not exist", true));
                        else if (day > 0 && other >= day) issues.Add(new CampaignIssue(day, where, $"waits for the order \"{c.Order}\", which only comes on day {other}", true));
                        break;
                    default:
                        if (!flags.Contains(c.Flag)) issues.Add(new CampaignIssue(day, where, $"waits for \"{c.Flag}\", which nothing ever notes", true));
                        break;
                }
        }

        private static void CheckVoices(List<CampaignIssue> issues, CampaignData data, Dictionary<string, int> orderDays, HashSet<string> flags)
        {
            foreach (var profile in data.Voices.Profiles)
            {
                foreach (var level in profile.Levels)
                {
                    string where = $"{profile.Voice}, {level.Name}";
                    if (level.At == 0 || Math.Abs(level.At) > Reputation.Limit) issues.Add(new CampaignIssue(0, where, "must lie between -100 and 100, and not at 0", true));
                    if (level.Letter != null) CheckLetter(issues, 0, where, level.Letter, orderDays, flags, PlainBlanks);
                    if (level.Ends && !profile.Levels.Any(l => l != level && l.At < 0 && l.At > level.At && l.Letter != null))
                        issues.Add(new CampaignIssue(0, where, "ends the campaign without a warning letter before it", true));
                }
                foreach (var line in profile.Pleased.Concat(profile.Displeased)) CheckBlanks(issues, 0, profile.Voice + ", quiet message", line, PlainBlanks);
            }
            foreach (var line in data.Voices.ForgeryConfirmed) CheckBlanks(issues, 0, "Refused forgery", line, OrderBlanks);
        }

        private static void CheckRoutine(List<CampaignIssue> issues, CampaignData data, Dictionary<string, int> orderDays, HashSet<string> flags)
        {
            var routine = data.Routine;
            if (routine == null) return;
            if (routine.ForgeryChance < 0 || routine.ForgeryChance > 1) issues.Add(new CampaignIssue(0, "Routine", "the forgery chance must be between 0 and 1", true));
            if (routine.Forged.Count == 0) issues.Add(new CampaignIssue(0, "Routine", "nothing says what a forged target really was", true));
            foreach (var t in routine.Templates)
            {
                string where = "Routine, " + t.Id;
                foreach (var p in t.Texts.SelectMany(x => x)) CheckBlanks(issues, 0, where, p, OrderBlanks);
                bool until = t.Texts.Any(x => x.Any(p => p.Contains("{UNTIL}")));
                if (until && t.LeavesFrom == null) issues.Add(new CampaignIssue(0, where, "says {UNTIL} but its target never leaves", true));
                if (!until && t.LeavesFrom != null) issues.Add(new CampaignIssue(0, where, "its target leaves, but the text does not say when", true));
                foreach (var x in t.Texts)
                    if (!x.Any(p => p.Contains("{GRID}"))) issues.Add(new CampaignIssue(0, where, "a text does not say where the target is ({GRID})", true));
                CheckConditions(issues, 0, where, t.When, orderDays, flags);
            }
            foreach (var result in routine.Forged.Append(routine.Real))
                foreach (var a in result.Outcomes.Values.SelectMany(l => l)) CheckAftermath(issues, 0, "Routine result " + result.Name, a, orderDays, flags);
        }
    }
}
