using System.Collections.Generic;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Intercom;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>A report printed on the intercom a while after an order is engaged (an observation post's second look).</summary>
    public sealed class ScriptedReport
    {
        /// <summary>The order whose engagement starts the wait.</summary>
        public string Order { get; set; } = "";

        /// <summary>Seconds after the order is engaged.</summary>
        public double After { get; set; }

        public Urgency Urgency { get; set; } = Urgency.Information;
        public string Heading { get; set; } = "";
        public List<string> Lines { get; } = new List<string>();
        public List<Condition> When { get; } = new List<Condition>();
    }

    /// <summary>
    /// One campaign day, read from a data file (GDD section 8, "Authoring tool"; section 9, days are
    /// data, not code): the rules that arrive this morning, the morning messages, whether the
    /// orders desk is open, the orders, and reports that follow them. What happens after an order
    /// (reputation, the next morning's paper and letters) is written on the order itself.
    /// </summary>
    public sealed class DayScript
    {
        public int Day { get; set; }

        /// <summary>The stamp drawer and the rulebook are open; orders wait for ACCEPT or REFUSE. Closed, orders are simply carried out.</summary>
        public bool DeskOpen { get; set; }

        /// <summary>The codeword in this morning's message; null = the game picks one.</summary>
        public string Codeword { get; set; }

        /// <summary>How many orders the day has together; null = the routine file's usual number. Routine orders fill what the story leaves free.</summary>
        public int? Places { get; set; }

        /// <summary>The chance that a routine order is forged today; null = the routine file's usual chance.</summary>
        public double? ForgeryChance { get; set; }

        /// <summary>Ids of rules that end this morning.</summary>
        public List<string> Withdrawn { get; } = new List<string>();

        public List<Newspaper> Papers { get; } = new List<Newspaper>();
        public List<Rule> Rules { get; } = new List<Rule>();
        public List<Letter> Morning { get; } = new List<Letter>();
        public List<OrderCard> Orders { get; } = new List<OrderCard>();
        public List<ScriptedReport> Reports { get; } = new List<ScriptedReport>();

        /// <summary>Read a day from its JSON data file. Errors name the field that is wrong.</summary>
        public static DayScript Parse(string json, string fileName = "day") => Read(new JsonObject(Json.Parse(json), fileName));

        public static DayScript Read(JsonObject o)
        {
            int day = o.Int("day");
            var script = new DayScript
            {
                Day = day,
                DeskOpen = o.Bool("desk"),
                Codeword = o.Has("codeword") ? o.String("codeword") : null,
                Places = o.Has("places") ? o.Int("places") : (int?)null,
                ForgeryChance = o.Has("forgeryChance") ? o.Number("forgeryChance") : (double?)null,
            };
            script.Withdrawn.AddRange(o.Strings("withdraw"));
            foreach (var p in o.Objects("newspapers")) script.Papers.Add(OrderData.Paper(p, day));
            foreach (var r in o.Objects("rules")) script.Rules.Add(Rule.Read(r, day));
            foreach (var m in o.Objects("morning")) script.Morning.Add(OrderData.Letter(m));
            foreach (var c in o.Objects("orders")) script.Orders.Add(OrderData.Card(c, day));
            foreach (var e in o.Objects("reports"))
            {
                var report = new ScriptedReport
                {
                    Order = e.String("order"),
                    After = e.Number("after"),
                    Urgency = e.Enum<Urgency>("urgency", Urgency.Information),
                    Heading = e.String("heading"),
                };
                report.Lines.AddRange(e.Strings("lines"));
                report.When.AddRange(Condition.Read(e));
                script.Reports.Add(report);
            }
            return script;
        }
    }
}
