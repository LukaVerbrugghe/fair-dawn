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

        public List<Rule> Rules { get; } = new List<Rule>();
        public List<Letter> Morning { get; } = new List<Letter>();
        public List<OrderCard> Orders { get; } = new List<OrderCard>();
        public List<ScriptedReport> Reports { get; } = new List<ScriptedReport>();

        /// <summary>Read a day from its JSON data file. Errors name the field that is wrong.</summary>
        public static DayScript Parse(string json, string fileName = "day")
        {
            var o = new JsonObject(Json.Parse(json), fileName);
            int day = o.Int("day");
            var script = new DayScript { Day = day, DeskOpen = o.Bool("desk") };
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
                script.Reports.Add(report);
            }
            return script;
        }
    }
}
