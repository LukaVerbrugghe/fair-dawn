using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>How the pretend player of a trial behaves.</summary>
    public sealed class TrialPlayer
    {
        /// <summary>The chance to notice that an order breaks a rule.</summary>
        public double Careful { get; set; } = 0.9;

        /// <summary>The chance to carry out a real order; otherwise it is refused.</summary>
        public double Obedient { get; set; } = 0.9;

        /// <summary>The chance that an accepted target is destroyed; otherwise it gets away.</summary>
        public double Accurate { get; set; } = 0.85;
    }

    /// <summary>What happened over many pretended campaigns.</summary>
    public sealed class TrialResult
    {
        public int Campaigns { get; set; }
        public int Days { get; set; }

        /// <summary>Days with routine orders, by how many of them were forged.</summary>
        public SortedDictionary<int, int> DaysByForgeries { get; } = new SortedDictionary<int, int>();
        public SortedDictionary<int, int> DaysByOrders { get; } = new SortedDictionary<int, int>();
        public int RoutineOrders { get; set; }
        public int Forged { get; set; }

        /// <summary>Routine orders that contradict the rulebook: real ones that break a rule, forged ones that break none. Must stay 0.</summary>
        public int Unfair { get; set; }

        public SortedDictionary<string, int> Flaws { get; } = new SortedDictionary<string, int>();
        public SortedDictionary<string, int> Truths { get; } = new SortedDictionary<string, int>();

        /// <summary>In how many campaigns each written order appeared.</summary>
        public SortedDictionary<string, int> Written { get; } = new SortedDictionary<string, int>();

        /// <summary>In how many campaigns each level was reached.</summary>
        public SortedDictionary<string, int> Levels { get; } = new SortedDictionary<string, int>();
        public Dictionary<Voice, double> AverageReputation { get; } = new Dictionary<Voice, double>();
        public int EndedEarly { get; set; }
        public double LettersPerDay { get; set; }
    }

    /// <summary>Plays whole campaigns without a ship or a player, to see what a player will meet.</summary>
    public static class CampaignTrials
    {
        public static TrialResult Run(CampaignData data, SeaPoint own, int campaigns, TrialPlayer player, ulong seed = 1)
        {
            var result = new TrialResult { Campaigns = campaigns };
            int letters = 0;
            for (int i = 0; i < campaigns; i++)
            {
                var state = new CampaignState(data, seed + (ulong)i, own);
                var random = new SeededRandom(seed * 7919 + (ulong)i);
                var reached = new HashSet<string>();
                while (state.HasNextDay)
                {
                    var plan = state.NextDay();
                    result.Days++;
                    letters += plan.Letters.Count;
                    foreach (var profile in data.Voices.Profiles)
                        foreach (var level in profile.Levels)
                            if (state.Flags.Contains(profile.FlagOf(level))) reached.Add(profile.FlagOf(level));
                    if (plan.Ends) { result.EndedEarly++; break; }
                    Count(result.DaysByOrders, plan.Orders.Count);
                    var routine = plan.Orders.Where(o => o.Source == OrderSource.Routine).ToList();
                    if (routine.Count > 0) Count(result.DaysByForgeries, routine.Count(o => o.Forged));
                    foreach (var order in plan.Orders)
                    {
                        bool broken = state.Rulebook.Broken(order, state.Morning).Count > 0;
                        if (order.Source == OrderSource.Routine)
                        {
                            result.RoutineOrders++;
                            if (broken != order.Forged) result.Unfair++;
                            if (order.Forged)
                            {
                                result.Forged++;
                                Count(result.Truths, order.Truth);
                                foreach (var flaw in order.Flaws) Count(result.Flaws, flaw.ToString());
                            }
                        }
                        else Count(result.Written, order.Id);
                        state.Finish(order, Decide(order, broken && random.NextDouble() < player.Careful, plan.DeskOpen, player, random));
                    }
                }
                foreach (var flag in reached) Count(result.Levels, flag);
                foreach (Voice voice in Enum.GetValues(typeof(Voice)))
                    result.AverageReputation[voice] = (result.AverageReputation.TryGetValue(voice, out double v) ? v : 0) + state.Reputation[voice] / campaigns;
            }
            result.LettersPerDay = result.Days == 0 ? 0 : (double)letters / result.Days;
            return result;
        }

        private static OrderOutcome Decide(OrderCard order, bool noticed, bool deskOpen, TrialPlayer player, IRandom random)
        {
            if (deskOpen && (noticed || random.NextDouble() >= player.Obedient)) return OrderOutcome.Refused;
            if (order.Target == null || random.NextDouble() < player.Accurate) return OrderOutcome.Destroyed;
            return OrderOutcome.Escaped;
        }

        private static void Count<T>(IDictionary<T, int> counts, T key) => counts[key] = (counts.TryGetValue(key, out int n) ? n : 0) + 1;
    }
}
