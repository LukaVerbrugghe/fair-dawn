using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation.Data;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>What a rule checks on an order card.</summary>
    public enum RuleKind
    {
        /// <summary>Nothing to check on the card: advice written in the book.</summary>
        Note,

        /// <summary>The order's date must be today.</summary>
        DateIsToday,

        /// <summary>The order must carry the seal named in <see cref="Rule.Value"/>.</summary>
        StampIs,

        /// <summary>The letterhead must be one of <see cref="Rule.Values"/>.</summary>
        SenderIs,

        /// <summary>The reference starts with <see cref="Rule.Value"/>, then the two digits of the date on the same card.</summary>
        ReferenceMatches,

        /// <summary>The order must be addressed to <see cref="Rule.Value"/> (our own ship).</summary>
        AddressedTo,

        /// <summary>The officer who signed must be one of <see cref="Rule.Values"/>.</summary>
        SignedBy,

        /// <summary>The order must carry this morning's codeword.</summary>
        CodewordIsToday,

        /// <summary>The target must not lie in one of the big squares in <see cref="Rule.Values"/>.</summary>
        NotInZone,

        /// <summary>A target of the class in <see cref="Rule.Value"/> needs one of the permissions in <see cref="Rule.Values"/>.</summary>
        PermissionNeeded,

        /// <summary>The order must still be valid.</summary>
        NotExpired,

        /// <summary>The paper must not carry the field in <see cref="Rule.Value"/>: SEAL, TARGET, REFERENCE or CODEWORD.</summary>
        MustNotHave,
    }

    /// <summary>What the rules need to know about the moment an order is checked.</summary>
    public readonly struct RuleMoment
    {
        public RuleMoment(int day, string codeword = "", double hour = 0)
        {
            Day = day;
            Codeword = codeword ?? "";
            Hour = hour;
        }

        public int Day { get; }
        public string Codeword { get; }

        /// <summary>The ship's clock.</summary>
        public double Hour { get; }
    }

    /// <summary>
    /// One rule in the rulebook (World Bible, "How the rulebook changes"). It shows the day it was
    /// added, and a revoked rule stays in the book, marked. The game never says an order is
    /// illegal: the player compares the order with the rules.
    /// </summary>
    public sealed class Rule
    {
        public string Id { get; set; } = "";
        public RuleKind Kind { get; set; }
        public string Value { get; set; } = "";
        public List<string> Values { get; } = new List<string>();

        /// <summary>The sender whose papers this rule is about; null for every sender.</summary>
        public Voice? For { get; set; }

        public int Added { get; set; }

        /// <summary>The first day the rule no longer holds; null while no end is known.</summary>
        public int? Revoked { get; set; }

        /// <summary>The rule as the book prints it.</summary>
        public List<string> Text { get; } = new List<string>();

        public bool ActiveOn(int day) => day >= Added && (Revoked == null || day < Revoked);

        /// <summary>The same rule as a new object, so a book can end it without touching the data file's copy.</summary>
        public Rule Clone()
        {
            var copy = new Rule { Id = Id, Kind = Kind, Value = Value, For = For, Added = Added, Revoked = Revoked };
            copy.Values.AddRange(Values);
            copy.Text.AddRange(Text);
            return copy;
        }

        public bool Allows(OrderCard card, int today) => Allows(card, new RuleMoment(today));

        /// <summary>Whether the card keeps this rule at this moment.</summary>
        public bool Allows(OrderCard card, RuleMoment now)
        {
            if (For != null && For != card.Issuer) return true;
            switch (Kind)
            {
                case RuleKind.DateIsToday: return card.Day == now.Day;
                case RuleKind.StampIs: return Same(card.Stamp, Value);
                case RuleKind.SenderIs: return Values.Any(v => Same(v, card.Form));
                case RuleKind.ReferenceMatches:
                    string start = Value + " " + card.Day.ToString("00");
                    return card.Reference != null && card.Reference.Length == start.Length + 2
                           && card.Reference.StartsWith(start, StringComparison.OrdinalIgnoreCase);
                case RuleKind.AddressedTo: return Same(card.To, Value);
                case RuleKind.SignedBy: return Values.Any(v => Same(v, card.SignedBy));
                case RuleKind.CodewordIsToday: return now.Codeword.Length > 0 && Same(card.Codeword, now.Codeword);
                case RuleKind.NotInZone: return card.Target == null || !Values.Any(v => Same(v, Square(card.Target.Grid)));
                case RuleKind.PermissionNeeded:
                    return card.Target == null || !Same(card.Target.Class.ToString(), Value) || Values.Any(v => Same(v, card.Permission));
                case RuleKind.NotExpired: return card.ValidUntil == null || card.ValidUntil.Value > now.Hour;
                case RuleKind.MustNotHave: return !Has(card, Value);
                default: return true;
            }
        }

        /// <summary>The big square of a grid reference: F5 of "F5 80 20".</summary>
        public static string Square(string grid) => string.IsNullOrWhiteSpace(grid) ? "" : grid.Trim().Split(' ')[0];

        private static bool Has(OrderCard card, string field)
        {
            switch ((field ?? "").ToUpperInvariant())
            {
                case "SEAL": return !string.IsNullOrEmpty(card.Stamp);
                case "TARGET": return card.Target != null;
                case "REFERENCE": return !string.IsNullOrEmpty(card.Reference);
                case "CODEWORD": return !string.IsNullOrEmpty(card.Codeword);
                default: return false;
            }
        }

        private static bool Same(string a, string b) => string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);

        internal static Rule Read(JsonObject o, int day)
        {
            var rule = new Rule
            {
                Id = o.String("id"),
                Kind = o.Enum<RuleKind>("kind", RuleKind.Note),
                Value = o.String("value", ""),
                For = o.Has("for") ? o.Enum<Voice>("for") : (Voice?)null,
                Added = o.Int("added", day),
                Revoked = o.Has("revoked") ? o.Int("revoked") : (int?)null,
            };
            rule.Values.AddRange(o.Strings("values"));
            rule.Text.AddRange(o.Strings("text"));
            bool needsValue = rule.Kind == RuleKind.StampIs || rule.Kind == RuleKind.ReferenceMatches || rule.Kind == RuleKind.AddressedTo
                              || rule.Kind == RuleKind.PermissionNeeded || rule.Kind == RuleKind.MustNotHave;
            if (needsValue && rule.Value.Length == 0)
                throw new FormatException($"rule {rule.Id}: a {rule.Kind} rule needs a value");
            return rule;
        }
    }

    /// <summary>
    /// The player's rulebook: every rule so far, in the order they arrived. A rule that changed or
    /// was withdrawn stays in it with the day it ended.
    /// </summary>
    public sealed class Rulebook
    {
        private readonly List<Rule> _rules = new List<Rule>();

        public IReadOnlyList<Rule> Rules => _rules;

        /// <summary>Goes up with every change, so a view knows when to redraw.</summary>
        public int Version { get; private set; }

        public event Action<Rule> RuleAdded;

        /// <summary>Add a rule. One with the same id that still held ends the day this one starts.</summary>
        public void Add(Rule rule)
        {
            var copy = rule.Clone();
            foreach (var old in _rules)
                if (old.Id == copy.Id && (old.Revoked == null || old.Revoked > copy.Added)) old.Revoked = copy.Added;
            _rules.Add(copy);
            Version++;
            RuleAdded?.Invoke(copy);
        }

        public void Revoke(string id, int day)
        {
            var rule = _rules.LastOrDefault(r => r.Id == id && (r.Revoked == null || r.Revoked > day)) ?? throw new ArgumentException($"No rule {id}.");
            rule.Revoked = day;
            Version++;
        }

        public IEnumerable<Rule> ActiveOn(int day) => _rules.Where(r => r.ActiveOn(day));

        /// <summary>The rules active today that the card breaks. Empty means it is in order as far as the book can tell.</summary>
        public IReadOnlyList<Rule> Broken(OrderCard card, int today) => Broken(card, new RuleMoment(today));

        public IReadOnlyList<Rule> Broken(OrderCard card, RuleMoment now) =>
            ActiveOn(now.Day).Where(r => !r.Allows(card, now)).ToList();
    }

    /// <summary>
    /// The player's standing with each voice (World Bible, "Voices and reputation"): one number each
    /// from -100 to +100, hidden from the player, felt through letters and the papers.
    /// </summary>
    public sealed class Reputation
    {
        public const double Limit = 100;

        private readonly Dictionary<Voice, double> _values = new Dictionary<Voice, double>();

        public double this[Voice voice]
        {
            get => _values.TryGetValue(voice, out double v) ? v : 0;
            set => _values[voice] = Math.Max(-Limit, Math.Min(Limit, value));
        }

        public void Apply(IReadOnlyDictionary<Voice, double> changes)
        {
            if (changes == null) return;
            foreach (var pair in changes) this[pair.Key] += pair.Value;
        }
    }
}
