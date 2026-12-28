using System;
using System.Collections.Generic;
using FairDawn.Simulation.Data;

namespace FairDawn.Simulation.Campaign
{
    public enum ConditionKind
    {
        /// <summary>The day lies between From and To.</summary>
        Day,

        /// <summary>The reputation with a voice lies between From and To.</summary>
        Reputation,

        /// <summary>An earlier order ended a certain way.</summary>
        Outcome,

        /// <summary>A fact was noted earlier: by an aftermath, or by a voice reaching a level ("Empress.Cold").</summary>
        Flag,
    }

    /// <summary>
    /// One condition for an order, letter, newspaper or report to appear. Written in a data file as
    /// a list under "when"; all of them must hold.
    /// </summary>
    public sealed class Condition
    {
        public ConditionKind Kind { get; set; }
        public double From { get; set; } = double.NegativeInfinity;
        public double To { get; set; } = double.PositiveInfinity;
        public Voice Voice { get; set; }
        public string Order { get; set; } = "";
        public OrderOutcome Outcome { get; set; }
        public string Flag { get; set; } = "";

        /// <summary>The condition must not hold.</summary>
        public bool Not { get; set; }

        public bool Holds(CampaignState state)
        {
            bool holds;
            switch (Kind)
            {
                case ConditionKind.Day: holds = state.Day >= From && state.Day <= To; break;
                case ConditionKind.Reputation: holds = state.Reputation[Voice] >= From && state.Reputation[Voice] <= To; break;
                case ConditionKind.Outcome: holds = state.Outcomes.TryGetValue(Order, out var outcome) && outcome == Outcome; break;
                default: holds = state.Flags.Contains(Flag); break;
            }
            return holds != Not;
        }

        public static bool All(IEnumerable<Condition> conditions, CampaignState state)
        {
            foreach (var c in conditions) if (!c.Holds(state)) return false;
            return true;
        }

        internal static IEnumerable<Condition> Read(JsonObject owner)
        {
            var result = new List<Condition>();
            foreach (var o in owner.Objects("when"))
            {
                var c = new Condition
                {
                    Kind = o.Enum<ConditionKind>("kind"),
                    From = o.Number("from", double.NegativeInfinity),
                    To = o.Number("to", double.PositiveInfinity),
                    Not = o.Bool("not"),
                };
                if (c.Kind == ConditionKind.Reputation) c.Voice = o.Enum<Voice>("voice");
                if (c.Kind == ConditionKind.Outcome)
                {
                    c.Order = o.String("order");
                    c.Outcome = o.Enum<OrderOutcome>("outcome");
                }
                if (c.Kind == ConditionKind.Flag) c.Flag = o.String("flag");
                result.Add(c);
            }
            return result;
        }
    }
}
