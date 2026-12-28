using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation.Data;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>Everything a campaign is made of: the day files, the voices, the routine orders and the pool.</summary>
    public sealed class CampaignData
    {
        public CampaignData(IEnumerable<DayScript> days, VoiceBook voices = null, RoutineBook routine = null, IEnumerable<OrderCard> pool = null)
        {
            Days = days.OrderBy(d => d.Day).ToList();
            if (Days.Count == 0) throw new ArgumentException("A campaign needs at least one day.");
            for (int i = 1; i < Days.Count; i++)
                if (Days[i].Day == Days[i - 1].Day) throw new FormatException($"Day {Days[i].Day} is written twice.");
            Voices = voices ?? new VoiceBook();
            Routine = routine;
            Pool = pool?.ToList() ?? new List<OrderCard>();
        }

        public IReadOnlyList<DayScript> Days { get; }
        public VoiceBook Voices { get; }

        /// <summary>Null for a campaign of written days only.</summary>
        public RoutineBook Routine { get; }

        public IReadOnlyList<OrderCard> Pool { get; }

        public int FirstDay => Days[0].Day;
        public int LastDay => Math.Max(Days[Days.Count - 1].Day, Routine?.LastDay ?? 0);

        /// <summary>The day's file, or an empty day (the desk as it was the day before) where none is written.</summary>
        public DayScript Script(int day)
        {
            DayScript before = null;
            foreach (var d in Days)
            {
                if (d.Day == day) return d;
                if (d.Day < day) before = d;
            }
            return new DayScript { Day = day, DeskOpen = before?.DeskOpen ?? false };
        }

        /// <summary>Read the campaign's files. Any but the days may be null.</summary>
        public static CampaignData Parse(IEnumerable<(string name, string json)> days, string voices, string routine, string pool)
        {
            var scripts = days.Select(d => DayScript.Parse(d.json, d.name)).ToList();
            return Read(scripts,
                voices == null ? null : new JsonObject(Json.Parse(voices), "voices"),
                routine == null ? null : new JsonObject(Json.Parse(routine), "routine"),
                pool == null ? null : new JsonObject(Json.Parse(pool), "pool"));
        }

        public static CampaignData Read(IEnumerable<DayScript> days, JsonObject voices, JsonObject routine, JsonObject pool)
        {
            var cards = new List<OrderCard>();
            if (pool != null)
                foreach (var o in pool.Objects("orders"))
                {
                    var card = OrderData.Card(o, 0);
                    card.Source = OrderSource.Pool;
                    cards.Add(card);
                }
            return new CampaignData(days, voices == null ? null : VoiceBook.Read(voices), routine == null ? null : RoutineBook.Read(routine), cards);
        }
    }
}
