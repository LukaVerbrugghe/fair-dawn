using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Intercom;
using FairDawn.Simulation.Ships;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>Where the day stands.</summary>
    public enum DayPhase
    {
        /// <summary>Orders lie on the desk waiting for ACCEPT or REFUSE.</summary>
        Orders,

        /// <summary>An accepted order's target is being engaged.</summary>
        Engaging,

        /// <summary>Every order is done; the watch ends and the next day follows.</summary>
        Evening,

        /// <summary>The last scripted day is over.</summary>
        Finished,
    }

    /// <summary>
    /// Runs campaign days on the ship (GDD sections 3 and 9; World Bible, campaign structure). Each
    /// morning prints yesterday's aftermath (the paper, letters), this morning's new rules and
    /// messages, then the orders. With the desk open the player stamps each order ACCEPT or REFUSE;
    /// closed, orders are carried out as they come. Accepted orders are engaged one after another:
    /// the target is destroyed, it gets away (a ship that sails at a set hour), or our ship is
    /// disabled. Each outcome changes reputation now and prints its aftermath the next morning.
    /// </summary>
    public sealed class CampaignRun : ITickable
    {
        private readonly Ship _ship;
        private readonly IReadOnlyList<DayScript> _days;
        private readonly Queue<Action> _commands = new Queue<Action>();
        private readonly List<OrderCard> _waiting = new List<OrderCard>();   // printed, not yet stamped
        private readonly Queue<OrderCard> _accepted = new Queue<OrderCard>();
        private readonly List<(ScriptedReport report, double at)> _reports = new List<(ScriptedReport, double)>();
        private readonly List<Aftermath> _tomorrow = new List<Aftermath>();
        private readonly Dictionary<string, OrderOutcome> _outcomes = new Dictionary<string, OrderOutcome>();
        private int _dayIndex = -1;
        private double _eveningLeft;
        private bool _destroyed;

        public CampaignRun(Ship ship, IReadOnlyList<DayScript> days)
        {
            _ship = ship ?? throw new ArgumentNullException(nameof(ship));
            _days = days ?? throw new ArgumentNullException(nameof(days));
            if (_days.Count == 0) throw new ArgumentException("A campaign needs at least one day.");
            _ship.Range.AutoNewTargets = false;
            _ship.Range.TargetDestroyed += () => _destroyed = true;
        }

        public Rulebook Rulebook { get; } = new Rulebook();
        public Reputation Reputation { get; } = new Reputation();

        public DayScript Today => _dayIndex >= 0 && _dayIndex < _days.Count ? _days[_dayIndex] : null;
        public int Day => Today?.Day ?? 0;
        public DayPhase Phase { get; private set; }

        /// <summary>The stamp drawer opens only on days the desk is in use.</summary>
        public bool DeskOpen => Today?.DeskOpen ?? false;

        /// <summary>Orders on the desk still waiting for a stamp.</summary>
        public IReadOnlyList<OrderCard> Waiting => _waiting;

        /// <summary>The order being engaged, or null.</summary>
        public OrderCard Active { get; private set; }

        /// <summary>The order is still in play: waiting for a stamp, accepted, or being engaged. Its paper must not get lost.</summary>
        public bool IsOpen(OrderCard order) =>
            order != null && (order == Active || _waiting.Contains(order) || _accepted.Contains(order));

        /// <summary>How each order ended so far, by reference.</summary>
        public IReadOnlyDictionary<string, OrderOutcome> Outcomes => _outcomes;

        /// <summary>The ship's clock when each day begins (05:30, just before dawn).</summary>
        public double MorningHour { get; set; } = 5.5;

        /// <summary>Seconds from the end of the watch to the next morning.</summary>
        public double EveningSeconds { get; set; } = 15;

        public event Action<int> DayStarted;
        public event Action<OrderCard, bool> Stamped;
        public event Action<OrderCard, OrderOutcome> OrderEnded;

        /// <summary>Begin the first day.</summary>
        public void Start() => _commands.Enqueue(NextDay);

        /// <summary>Stamp an order on the desk. Ignored when the desk is closed or the order was already stamped.</summary>
        public void Stamp(OrderCard order, bool accept) => _commands.Enqueue(() =>
        {
            if (!DeskOpen || !_waiting.Remove(order)) return;
            Stamped?.Invoke(order, accept);
            if (accept) _accepted.Enqueue(order);
            else End(order, OrderOutcome.Refused);
        });

        public void Tick(double dt = SimClock.StepSeconds)
        {
            while (_commands.Count > 0) _commands.Dequeue()();
            if (Today == null) return;

            double now = _ship.Range.Time;
            for (int i = 0; i < _reports.Count; i++)
            {
                if (now < _reports[i].at) continue;
                var r = _reports[i].report;
                _ship.Intercom.Print(r.Urgency, r.Heading, r.Lines.ToArray());
                _reports.RemoveAt(i--);
            }

            if (Active != null)
            {
                var target = Active.Target;
                if (_destroyed) End(Active, OrderOutcome.Destroyed);
                else if (_ship.Range.Disabled) End(Active, OrderOutcome.Lost);
                else if (target.LeavesAt != null && _ship.ClockHours >= target.LeavesAt.Value)
                {
                    _ship.Range.ClearTarget();
                    _ship.Intercom.Print(Urgency.Information, "TARGET UNDER WAY", target.Name, "OUT OF REACH");
                    End(Active, OrderOutcome.Escaped);
                }
            }

            // An order left unstamped too long: the target sails before anyone was sent after it.
            for (int i = 0; i < _waiting.Count; i++)
            {
                var order = _waiting[i];
                if (order.Target?.LeavesAt == null || _ship.ClockHours < order.Target.LeavesAt.Value) continue;
                _waiting.RemoveAt(i--);
                _ship.Intercom.Print(Urgency.Information, "TARGET UNDER WAY", order.Target.Name, "ORDER " + order.Reference + " LAPSED");
                End(order, OrderOutcome.Escaped);
            }

            if (Active == null && _accepted.Count > 0) Engage(_accepted.Dequeue());

            if (Phase != DayPhase.Evening && Phase != DayPhase.Finished && Active == null && _accepted.Count == 0 && _waiting.Count == 0)
            {
                Phase = DayPhase.Evening;
                _eveningLeft = EveningSeconds;
                bool last = _dayIndex >= _days.Count - 1;
                _ship.Intercom.Print(Urgency.Result, "END OF WATCH", $"DAY {Day} COMPLETE", last ? "NO FURTHER ORDERS" : "STAND DOWN");
            }
            else if (Phase == DayPhase.Evening)
            {
                _eveningLeft -= dt;
                if (_eveningLeft <= 0)
                {
                    if (_dayIndex >= _days.Count - 1) Phase = DayPhase.Finished;
                    else NextDay();
                }
            }
        }

        private void NextDay()
        {
            _dayIndex++;
            var day = Today;
            _waiting.Clear();
            _accepted.Clear();
            _reports.Clear();
            Active = null;
            _ship.Range.ClearTarget();
            _ship.SetClock(MorningHour);

            // Yesterday's aftermath first: the morning paper, then letters.
            foreach (var a in _tomorrow)
                if (a.Newspaper != null)
                    _ship.Intercom.PrintDocument(Urgency.Information, a.Newspaper.Masthead, a.Newspaper, a.Newspaper.Headline);
            foreach (var a in _tomorrow)
                foreach (var letter in a.Letters) PrintLetter(letter);
            _tomorrow.Clear();

            foreach (var letter in day.Morning) PrintLetter(letter);
            foreach (var rule in day.Rules) Rulebook.Add(rule);
            if (day.Rules.Count > 0)
                _ship.Intercom.PrintDocument(Urgency.Information, "RULEBOOK", Rulebook,
                    day.Rules.Select(r => $"NEW: {r.Text.FirstOrDefault()}").ToArray());

            _ship.Range.StartDay(); // observation posts at new spots each day (Luka), after the morning's reading
            Phase = DayPhase.Orders;
            foreach (var order in day.Orders)
            {
                _ship.Intercom.PrintDocument(Urgency.Decision, order.Form, order, OrderLines(order));
                if (day.DeskOpen) _waiting.Add(order);
                else _accepted.Enqueue(order); // no desk yet: the order is simply carried out
            }
            DayStarted?.Invoke(day.Day);
        }

        private void Engage(OrderCard order)
        {
            Active = order;
            Phase = DayPhase.Engaging;
            _destroyed = false;
            if (order.Target == null || !ChartGrid.TryParse(order.Target.Grid, out var point, out _))
            {
                End(order, OrderOutcome.Escaped); // nothing to engage: data error, treat as done
                return;
            }
            _ship.Range.AssignTarget(point, order.Target.Kind, order.Target.Name, false, false);
            foreach (var r in Today.Reports.Where(r => r.Order == order.Reference))
                _reports.Add((r, _ship.Range.Time + r.After));
        }

        private void End(OrderCard order, OrderOutcome outcome)
        {
            bool wasActive = Active == order;
            if (wasActive) Active = null;
            if (wasActive && outcome != OrderOutcome.Destroyed) _ship.Range.ClearTarget();
            _reports.RemoveAll(r => r.report.Order == order.Reference);
            _outcomes[order.Reference] = outcome;
            var aftermath = order.AftermathOf(outcome);
            if (aftermath != null)
            {
                Reputation.Apply(aftermath.Reputation);
                _tomorrow.Add(aftermath);
            }
            OrderEnded?.Invoke(order, outcome);
            if (Phase == DayPhase.Engaging && Active == null) Phase = DayPhase.Orders;
        }

        private void PrintLetter(Letter letter) =>
            _ship.Intercom.PrintDocument(letter.From == Voice.Superior ? Urgency.Information : Urgency.Decision,
                letter.Form, letter, letter.Heading.Length > 0 ? new[] { letter.Heading } : letter.Body.Take(1).ToArray());

        /// <summary>What the paper strip shows of an order; the full card lies on the desk.</summary>
        private static string[] OrderLines(OrderCard order)
        {
            var lines = new List<string> { "REF " + order.Reference, "DAY " + order.Day.ToString(CultureInfo.InvariantCulture) };
            if (order.Target != null) lines.Add("GRID " + order.Target.Grid);
            return lines.ToArray();
        }
    }
}
