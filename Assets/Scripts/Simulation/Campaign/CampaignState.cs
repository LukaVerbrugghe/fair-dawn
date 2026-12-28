using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>Where a campaign begins: a day, and what happened before it (Play this day, and later a loaded save).</summary>
    public sealed class CampaignStart
    {
        public int Day { get; set; }
        public ulong Seed { get; set; }
        public Dictionary<Voice, double> Reputation { get; private set; } = new Dictionary<Voice, double>();
        public Dictionary<string, OrderOutcome> Outcomes { get; } = new Dictionary<string, OrderOutcome>();
        public List<string> Flags { get; } = new List<string>();

        public static CampaignStart Parse(string json)
        {
            var o = new JsonObject(Json.Parse(json), "start");
            var start = new CampaignStart
            {
                Day = o.Int("day"),
                Seed = (ulong)Math.Max(0, o.Number("seed", 0)),
                Reputation = OrderData.Reputation(o, "reputation"),
            };
            start.Flags.AddRange(o.Strings("flags"));
            foreach (var x in o.Objects("outcomes")) start.Outcomes[x.String("order")] = x.Enum<OrderOutcome>("outcome");
            return start;
        }
    }

    /// <summary>Everything that lies on the desk on one morning.</summary>
    public sealed class DayPlan
    {
        public int Day { get; set; }
        public bool DeskOpen { get; set; }

        /// <summary>The codeword to print this morning, or empty when no rule asks for one.</summary>
        public string Codeword { get; set; } = "";

        public List<Newspaper> Papers { get; } = new List<Newspaper>();
        public List<Letter> Letters { get; } = new List<Letter>();

        /// <summary>What changed in the rulebook this morning, one line each.</summary>
        public List<string> RuleChanges { get; } = new List<string>();

        public List<OrderCard> Orders { get; } = new List<OrderCard>();
        public List<ScriptedReport> Reports { get; } = new List<ScriptedReport>();

        /// <summary>A voice has ended the player's campaign: the letters are the last thing printed.</summary>
        public bool Ends { get; set; }
    }

    /// <summary>
    /// The campaign apart from the ship: what happened, what everyone thinks, the rulebook, and what
    /// lies on the desk each morning. The same seed and the same choices always give the same days
    /// (going back a day changes nothing but what the player knows). It needs no ship, so the
    /// editor can preview days and play thousands of campaigns with it.
    /// </summary>
    public sealed class CampaignState
    {
        /// <summary>The ship's clock when each day begins (05:30, just before dawn).</summary>
        public const double MorningHour = 5.5;

        private readonly OrderForger _forger;
        private readonly HashSet<string> _announced = new HashSet<string>(); // levels whose letter was sent
        private readonly HashSet<string> _usedPool = new HashSet<string>();
        private readonly HashSet<string> _usedLines = new HashSet<string>();
        private readonly List<(OrderCard order, Aftermath aftermath)> _tomorrow = new List<(OrderCard, Aftermath)>();
        private readonly List<OrderCard> _caught = new List<OrderCard>(); // forged orders refused yesterday
        private readonly Dictionary<Voice, double> _yesterday = new Dictionary<Voice, double>();
        private readonly List<string> _codewords;

        public CampaignState(CampaignData data, ulong seed, SeaPoint own)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            Seed = seed;
            _forger = data.Routine != null ? new OrderForger(data.Routine, own) : null;
            _codewords = Shuffled(data.Routine?.Codewords ?? new List<string>(), new SeededRandom(seed ^ 0xC0DE));
            Day = data.FirstDay - 1;
        }

        public CampaignData Data { get; }
        public ulong Seed { get; }
        public int Day { get; private set; }
        public Reputation Reputation { get; } = new Reputation();
        public Rulebook Rulebook { get; } = new Rulebook();
        public Dictionary<string, OrderOutcome> Outcomes { get; } = new Dictionary<string, OrderOutcome>();
        public HashSet<string> Flags { get; } = new HashSet<string>();
        public bool HasNextDay => Day < Data.LastDay;

        /// <summary>What the rules look at this morning.</summary>
        public RuleMoment Morning => new RuleMoment(Day, CodewordOf(Day), MorningHour);

        /// <summary>
        /// Jump to the evening before a day, with the rulebook as it would be. Levels already passed
        /// count as announced, so their letters do not all arrive at once.
        /// </summary>
        public void SkipTo(CampaignStart start)
        {
            for (int day = Data.FirstDay; day < start.Day; day++) ApplyRules(Data.Script(day), null);
            Day = start.Day - 1;
            foreach (var pair in start.Reputation) Reputation[pair.Key] = pair.Value;
            foreach (var pair in start.Outcomes) Outcomes[pair.Key] = pair.Value;
            foreach (var flag in start.Flags) Flags.Add(flag);
            foreach (var profile in Data.Voices.Profiles)
                foreach (var level in profile.Levels.Where(l => !l.Ends && l.ReachedAt(Reputation[profile.Voice])))
                {
                    _announced.Add(profile.FlagOf(level));
                    Flags.Add(profile.FlagOf(level));
                }
            Remember();
        }

        /// <summary>The codeword of a day: the one written for it, or one from the list that this campaign shuffled.</summary>
        public string CodewordOf(int day)
        {
            string written = Data.Script(day).Codeword;
            if (written != null) return written;
            return _codewords.Count == 0 ? "" : _codewords[((day % _codewords.Count) + _codewords.Count) % _codewords.Count];
        }

        /// <summary>The next morning.</summary>
        public DayPlan NextDay()
        {
            Day++;
            var script = Data.Script(Day);
            var random = new SeededRandom(unchecked(Seed * 1000003UL + (ulong)Day));
            var plan = new DayPlan { Day = Day, DeskOpen = script.DeskOpen };
            var wrote = new HashSet<Voice>();

            // Yesterday's consequences.
            foreach (var (order, aftermath) in _tomorrow)
                if (aftermath.Newspaper != null && Condition.All(aftermath.Newspaper.When, this)) plan.Papers.Add(Dated(aftermath.Newspaper, order));
            foreach (var paper in script.Papers.Where(p => Condition.All(p.When, this))) plan.Papers.Add(Dated(paper, null));
            foreach (var (order, aftermath) in _tomorrow)
                foreach (var letter in aftermath.Letters.Where(l => Condition.All(l.When, this))) Send(plan, wrote, letter, order);
            foreach (var order in _caught) Confirm(plan, order, random);
            ReachLevels(plan, wrote);
            foreach (var letter in script.Morning.Where(l => Condition.All(l.When, this))) Send(plan, wrote, letter, null);
            Quiet(plan, wrote, random);
            _tomorrow.Clear();
            _caught.Clear();
            Remember();
            if (plan.Ends) return plan;

            ApplyRules(script, plan);
            bool needsCodeword = Rulebook.ActiveOn(Day).Any(r => r.Kind == RuleKind.CodewordIsToday);
            if (needsCodeword || script.Codeword != null) plan.Codeword = CodewordOf(Day);
            PlaceOrders(plan, script, random);
            return plan;
        }

        /// <summary>An order ended: opinions change now, the letters and the paper follow in the morning.</summary>
        public void Finish(OrderCard order, OrderOutcome outcome)
        {
            Outcomes[order.Id] = outcome;
            if (order.Forged && outcome == OrderOutcome.Refused) _caught.Add(order);
            var aftermath = order.AftermathOf(outcome);
            if (aftermath == null) return;
            Reputation.Apply(aftermath.Reputation);
            foreach (var flag in aftermath.Flags) Flags.Add(flag);
            _tomorrow.Add((order, aftermath));
        }

        // ---- Orders -----------------------------------------------------------------------------

        private void PlaceOrders(DayPlan plan, DayScript script, IRandom random)
        {
            foreach (var order in script.Orders.Where(o => Condition.All(o.When, this)))
            {
                var card = Prepare(order, plan.Orders.Count + 1);
                plan.Orders.Add(card);
                foreach (var r in script.Reports.Where(r => r.Order == order.Id && Condition.All(r.When, this))) plan.Reports.Add(r);
            }
            var routine = Data.Routine;
            if (routine == null || (Day < routine.StartDay && script.Places == null)) return;

            int places = script.Places ?? Roll(routine.OrdersPerDay, random);
            double chance = script.ForgeryChance ?? routine.ForgeryChance;
            var now = Morning;
            bool pooled = false;
            while (plan.Orders.Count < places)
            {
                OrderCard card = null;
                if (!pooled && random.NextDouble() < routine.PoolChance)
                {
                    var pool = Data.Pool.Where(o => !_usedPool.Contains(o.Id) && Condition.All(o.When, this)).ToList();
                    if (pool.Count > 0)
                    {
                        var picked = OrderForger.Pick(pool, random);
                        _usedPool.Add(picked.Id);
                        pooled = true; // one a day at most
                        card = Prepare(picked, plan.Orders.Count + 1);
                    }
                }
                card ??= _forger.Make(this, now, random.NextDouble() < chance, plan.Orders.Count + 1, random);
                if (card == null) break; // no template fits today
                plan.Orders.Insert((int)(random.NextDouble() * (plan.Orders.Count + 1)), card);
            }
        }

        /// <summary>A written order made ready for today: the fields it leaves out are filled in correctly.</summary>
        public OrderCard Prepare(OrderCard written, int number)
        {
            var card = written.Clone();
            if (card.Source == OrderSource.Pool) card.Day = Day;
            // Its own source of chance, so an order looks the same whatever else is on the desk.
            var random = new SeededRandom(unchecked(Seed * 31UL + (ulong)Day * 131UL + (ulong)number));
            Complete(card, Morning, number, random);
            var body = card.Body.Select(p => Fill(p, card)).ToList();
            card.Body.Clear();
            card.Body.AddRange(body);
            return card;
        }

        /// <summary>Fill every field that was left out (null) with what a real paper of this sender carries today.</summary>
        internal void Complete(OrderCard card, RuleMoment now, int number, IRandom random)
        {
            var profile = Data.Voices[card.Issuer];
            var rules = Rulebook.ActiveOn(now.Day).Where(r => r.For == null || r.For == card.Issuer).ToList();
            bool fleet = card.Issuer == Voice.Superior;
            card.Form ??= profile.Form;
            card.Signature ??= profile.Signature;
            card.Stamp ??= rules.LastOrDefault(r => r.Kind == RuleKind.StampIs)?.Value ?? profile.Seal;
            card.To ??= rules.LastOrDefault(r => r.Kind == RuleKind.AddressedTo)?.Value ?? (fleet ? Data.Routine?.Ship ?? "IBS 43-B" : "GUNNERY COMMANDER");
            card.Reference ??= fleet
                ? (rules.LastOrDefault(r => r.Kind == RuleKind.ReferenceMatches)?.Value ?? Data.Routine?.ReferencePrefix ?? "FC-S")
                  + " " + card.Day.ToString("00") + (10 + number).ToString("00")
                : "";
            var officers = rules.LastOrDefault(r => r.Kind == RuleKind.SignedBy)?.Values ?? Data.Routine?.Officers;
            card.SignedBy ??= fleet && officers != null && officers.Count > 0 ? OrderForger.Pick(officers, random) : "";
            card.Codeword ??= fleet && rules.Any(r => r.Kind == RuleKind.CodewordIsToday) ? now.Codeword : "";
            var permission = card.Target == null ? null : rules.LastOrDefault(r => r.Kind == RuleKind.PermissionNeeded
                && string.Equals(r.Value, card.Target.Class.ToString(), StringComparison.OrdinalIgnoreCase));
            card.Permission ??= permission != null && permission.Values.Count > 0 ? OrderForger.Pick(permission.Values, random) : "";
            if (card.ValidUntil == null && fleet && rules.Any(r => r.Kind == RuleKind.NotExpired))
                card.ValidUntil = card.Target?.LeavesAt ?? MorningHour + 2.5;
        }

        // ---- Text -------------------------------------------------------------------------------

        /// <summary>Fill the blanks in a text: {REF}, {GRID}, {TARGET}, {UNTIL}, {SHIP}, {OFFICER}, {CODEWORD}, {DAY}.</summary>
        public string Fill(string text, OrderCard order)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            text = text.Replace("{DAY}", Day.ToString(CultureInfo.InvariantCulture))
                .Replace("{SHIP}", Data.Routine?.Ship ?? "IBS 43-B")
                .Replace("{CODEWORD}", CodewordOf(Day));
            if (order == null) return text;
            return text.Replace("{REF}", order.Reference)
                .Replace("{OFFICER}", order.SignedBy)
                .Replace("{GRID}", order.Target?.Grid ?? "")
                .Replace("{TARGET}", order.Target?.Name ?? "")
                .Replace("{UNTIL}", order.Target?.LeavesAt != null ? Clock(order.Target.LeavesAt.Value) : "");
        }

        public static string Clock(double hour)
        {
            int minutes = (int)Math.Round(hour * 60);
            return (minutes / 60 % 24).ToString("00") + ":" + (minutes % 60).ToString("00");
        }

        internal Aftermath Fill(Aftermath a, OrderCard order)
        {
            var copy = new Aftermath();
            foreach (var pair in a.Reputation) copy.Reputation[pair.Key] = pair.Value;
            copy.Flags.AddRange(a.Flags);
            // Only the words now: the date and the voice's seal are those of the morning it is printed.
            if (a.Newspaper != null) copy.Newspaper = Filled(a.Newspaper, order, a.Newspaper.Day);
            foreach (var letter in a.Letters)
            {
                var words = new Letter { From = letter.From, Form = letter.Form, Signature = letter.Signature, Stamp = letter.Stamp, Heading = Fill(letter.Heading, order) };
                words.Body.AddRange(letter.Body.Select(p => Fill(p, order)));
                words.When.AddRange(letter.When);
                copy.Letters.Add(words);
            }
            return copy;
        }

        private Newspaper Dated(Newspaper paper, OrderCard order) => Filled(paper, order, Day);

        private Newspaper Filled(Newspaper paper, OrderCard order, int day)
        {
            var copy = new Newspaper { Masthead = paper.Masthead, Day = day, Headline = Fill(paper.Headline, order), Line = Fill(paper.Line, order) };
            copy.When.AddRange(paper.When);
            return copy;
        }

        /// <summary>A letter in its voice's own form, with the blanks filled in.</summary>
        public Letter Ready(Letter letter, OrderCard order)
        {
            var profile = Data.Voices[letter.From];
            var seal = Rulebook.ActiveOn(Day).LastOrDefault(r => r.Kind == RuleKind.StampIs && r.For == letter.From)?.Value ?? profile.Seal;
            var copy = new Letter
            {
                From = letter.From,
                Form = letter.Form ?? profile.Form,
                Signature = letter.Signature ?? profile.Signature,
                Stamp = letter.Stamp ?? seal,
                Heading = Fill(letter.Heading, order),
            };
            copy.Body.AddRange(letter.Body.Select(p => Fill(p, order)));
            copy.When.AddRange(letter.When);
            return copy;
        }

        // ---- Morning post -----------------------------------------------------------------------

        private void Send(DayPlan plan, HashSet<Voice> wrote, Letter letter, OrderCard order)
        {
            plan.Letters.Add(Ready(letter, order));
            wrote.Add(letter.From);
        }

        /// <summary>Fleet Command confirms a refused forgery in one line, unless the story already says more about it.</summary>
        private void Confirm(DayPlan plan, OrderCard order, IRandom random)
        {
            var lines = Data.Voices.ForgeryConfirmed;
            var own = order.AftermathOf(OrderOutcome.Refused);
            if (order.Issuer != Voice.Superior || lines.Count == 0 || own != null && own.Letters.Count > 0) return;
            var letter = new Letter { From = Voice.Superior };
            letter.Body.Add(NewLine(lines, random));
            plan.Letters.Add(Ready(letter, order));
        }

        /// <summary>Each voice moves at most one level a day, mildest first, so a warning always comes before an end.</summary>
        private void ReachLevels(DayPlan plan, HashSet<Voice> wrote)
        {
            foreach (var profile in Data.Voices.Profiles)
            {
                double value = Reputation[profile.Voice];
                bool moved = false;
                foreach (var level in profile.Levels)
                {
                    string flag = profile.FlagOf(level);
                    if (Flags.Contains(flag))
                    {
                        if (level.LeftAt(value)) Flags.Remove(flag);
                        continue;
                    }
                    if (moved || !level.ReachedAt(value)) continue;
                    Flags.Add(flag);
                    if (!_announced.Add(flag)) continue; // came back to a level: no second letter
                    moved = true;
                    if (level.Letter != null) Send(plan, wrote, level.Letter, null);
                    if (level.Ends) plan.Ends = true;
                }
            }
        }

        /// <summary>At most one quiet message: from the voice whose opinion moved most, unless it already wrote.</summary>
        private void Quiet(DayPlan plan, HashSet<Voice> wrote, IRandom random)
        {
            VoiceProfile loudest = null;
            double most = 0;
            foreach (var profile in Data.Voices.Profiles)
            {
                double moved = Reputation[profile.Voice] - (_yesterday.TryGetValue(profile.Voice, out double y) ? y : 0);
                if (Math.Abs(moved) <= Math.Abs(most) || (moved > 0 ? profile.Pleased : profile.Displeased).Count == 0) continue;
                most = moved;
                loudest = profile;
            }
            if (loudest == null || Math.Abs(most) < Data.Voices.QuietFrom || wrote.Contains(loudest.Voice)) return;
            var letter = new Letter { From = loudest.Voice };
            letter.Body.Add(NewLine(most > 0 ? loudest.Pleased : loudest.Displeased, random));
            Send(plan, wrote, letter, null);
        }

        /// <summary>A line that has not been used yet; when all have, start over.</summary>
        private string NewLine(List<string> lines, IRandom random)
        {
            var fresh = lines.Where(l => !_usedLines.Contains(l)).ToList();
            if (fresh.Count == 0)
            {
                foreach (var l in lines) _usedLines.Remove(l);
                fresh = lines;
            }
            string line = OrderForger.Pick(fresh, random);
            _usedLines.Add(line);
            return line;
        }

        private void ApplyRules(DayScript script, DayPlan plan)
        {
            foreach (var id in script.Withdrawn)
            {
                var rule = Rulebook.ActiveOn(script.Day).LastOrDefault(r => r.Id == id);
                if (rule == null) continue;
                Rulebook.Revoke(id, script.Day);
                plan?.RuleChanges.Add("ENDED: " + rule.Text.FirstOrDefault());
            }
            foreach (var rule in script.Rules)
            {
                bool changed = Rulebook.ActiveOn(script.Day).Any(r => r.Id == rule.Id);
                Rulebook.Add(rule);
                plan?.RuleChanges.Add((changed ? "CHANGED: " : "NEW: ") + rule.Text.FirstOrDefault());
            }
        }

        private void Remember()
        {
            foreach (Voice voice in Enum.GetValues(typeof(Voice))) _yesterday[voice] = Reputation[voice];
        }

        private static int Roll(IReadOnlyList<double> weights, IRandom random)
        {
            double at = random.NextDouble() * weights.Sum();
            for (int i = 0; i < weights.Count; i++)
                if ((at -= weights[i]) < 0) return i + 1;
            return weights.Count;
        }

        private static List<string> Shuffled(List<string> list, IRandom random)
        {
            var result = new List<string>(list);
            for (int i = result.Count - 1; i > 0; i--)
            {
                int j = (int)(random.NextDouble() * (i + 1));
                (result[i], result[j]) = (result[j], result[i]);
            }
            return result;
        }
    }
}
