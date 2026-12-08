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

        /// <summary>The order must carry the stamp named in <see cref="Rule.Value"/>.</summary>
        StampIs,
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
        public int Added { get; set; }
        public int? Revoked { get; set; }

        /// <summary>The rule as the book prints it, a few short lines.</summary>
        public List<string> Text { get; } = new List<string>();

        public bool ActiveOn(int day) => day >= Added && (Revoked == null || day < Revoked);

        /// <summary>Whether the card keeps this rule on <paramref name="today"/>.</summary>
        public bool Allows(OrderCard card, int today) => Kind switch
        {
            RuleKind.DateIsToday => card.Day == today,
            RuleKind.StampIs => string.Equals(card.Stamp, Value, StringComparison.OrdinalIgnoreCase),
            _ => true,
        };

        internal static Rule Read(JsonObject o, int day)
        {
            var rule = new Rule
            {
                Id = o.String("id"),
                Kind = o.Enum<RuleKind>("kind", RuleKind.Note),
                Value = o.String("value", ""),
                Added = o.Int("added", day),
                Revoked = o.Has("revoked") ? o.Int("revoked") : (int?)null,
            };
            rule.Text.AddRange(o.Strings("text"));
            if (rule.Kind == RuleKind.StampIs && rule.Value.Length == 0)
                throw new FormatException($"rule {rule.Id}: a StampIs rule needs a value");
            return rule;
        }
    }

    /// <summary>The player's rulebook: every rule so far, in the order they arrived.</summary>
    public sealed class Rulebook
    {
        private readonly List<Rule> _rules = new List<Rule>();

        public IReadOnlyList<Rule> Rules => _rules;

        public event Action<Rule> RuleAdded;

        /// <summary>Add a rule, or replace one with the same id (a changed requirement).</summary>
        public void Add(Rule rule)
        {
            int existing = _rules.FindIndex(r => r.Id == rule.Id);
            if (existing >= 0) _rules[existing] = rule;
            else _rules.Add(rule);
            RuleAdded?.Invoke(rule);
        }

        public void Revoke(string id, int day)
        {
            var rule = _rules.FirstOrDefault(r => r.Id == id) ?? throw new ArgumentException($"No rule {id}.");
            rule.Revoked = day;
        }

        public IEnumerable<Rule> ActiveOn(int day) => _rules.Where(r => r.ActiveOn(day));

        /// <summary>The rules active today that the card breaks. Empty means it is in order as far as the book can tell.</summary>
        public IReadOnlyList<Rule> Broken(OrderCard card, int today) =>
            ActiveOn(today).Where(r => !r.Allows(card, today)).ToList();
    }

    /// <summary>
    /// The player's standing with each voice (World Bible, "Voices and reputation"): one number each,
    /// hidden from the player, felt through letters and the papers.
    /// </summary>
    public sealed class Reputation
    {
        private readonly Dictionary<Voice, double> _values = new Dictionary<Voice, double>();

        public double this[Voice voice] => _values.TryGetValue(voice, out double v) ? v : 0;

        public void Apply(IReadOnlyDictionary<Voice, double> changes)
        {
            if (changes == null) return;
            foreach (var pair in changes) _values[pair.Key] = this[pair.Key] + pair.Value;
        }
    }
}
