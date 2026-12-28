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
        private readonly CampaignState _state;
        private readonly Queue<Action> _commands = new Queue<Action>();
        private readonly List<OrderCard> _waiting = new List<OrderCard>();   // printed, not yet stamped
        private readonly Queue<OrderCard> _accepted = new Queue<OrderCard>();
        private readonly List<(ScriptedReport report, double at)> _reports = new List<(ScriptedReport, double)>();
        private double _eveningLeft;
        private bool _destroyed;

        /// <summary>A campaign of written days only.</summary>
        public CampaignRun(Ship ship, IReadOnlyList<DayScript> days) : this(ship, new CampaignData(days ?? throw new ArgumentNullException(nameof(days))), 1) { }

        /// <param name="start">Begin on a later day, with what happened before it; null = the first day.</param>
        public CampaignRun(Ship ship, CampaignData data, ulong seed, CampaignStart start = null)
        {
            _ship = ship ?? throw new ArgumentNullException(nameof(ship));
            _state = new CampaignState(data, seed, ship.Range.OwnPosition);
            if (start != null) _state.SkipTo(start);
            _ship.Range.AutoNewTargets = false;
            _ship.Range.TargetDestroyed += () => _destroyed = true;
        }

        public Rulebook Rulebook => _state.Rulebook;
        public Reputation Reputation => _state.Reputation;

        /// <summary>This morning's desk; null before the first day.</summary>
        public DayPlan Today { get; private set; }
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
        public IReadOnlyDictionary<string, OrderOutcome> Outcomes => _state.Outcomes;

        /// <summary>The ship's clock when each day begins (05:30, just before dawn).</summary>
        public double MorningHour { get; set; } = CampaignState.MorningHour;

        /// <summary>Seconds from the end of the watch to the next morning.</summary>
        public double EveningSeconds { get; set; } = 15;

        /// <summary>A day is over and the next morning is about to print: time to clear the desk.</summary>
        public event Action DayEnded;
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
                bool last = !_state.HasNextDay;
                _ship.Intercom.Print(Urgency.Result, "END OF WATCH", $"DAY {Day} COMPLETE", last ? "NO FURTHER ORDERS" : "STAND DOWN");
            }
            else if (Phase == DayPhase.Evening)
            {
                _eveningLeft -= dt;
                if (_eveningLeft <= 0)
                {
                    if (!_state.HasNextDay) Phase = DayPhase.Finished;
                    else NextDay();
                }
            }
        }

        private void NextDay()
        {
            if (Today != null) DayEnded?.Invoke();
            Today = _state.NextDay();
            var day = Today;
            _waiting.Clear();
            _accepted.Clear();
            _reports.Clear();
            Active = null;
            _ship.Range.ClearTarget();
            _ship.SetClock(MorningHour);

            // The morning's reading: the papers, the letters, the codeword, what changed in the rulebook.
            foreach (var paper in day.Papers)
                _ship.Intercom.PrintDocument(Urgency.Information, paper.Masthead, paper, paper.Headline);
            foreach (var letter in day.Letters) PrintLetter(letter);
            if (day.Ends)
            {
                _ship.Intercom.Print(Urgency.Result, "END OF COMMAND", $"DAY {Day}");
                Phase = DayPhase.Finished;
                DayStarted?.Invoke(day.Day);
                return;
            }
            if (day.Codeword.Length > 0) _ship.Intercom.PrintKept(Urgency.Information, "CODEWORD TODAY", day.Codeword);
            if (day.RuleChanges.Count > 0)
                _ship.Intercom.PrintKept(Urgency.Information, "RULEBOOK", day.RuleChanges.ToArray());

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
            if (order.Target == null)
            {
                End(order, OrderOutcome.Destroyed); // a request without a target is done once it is accepted
                return;
            }
            if (!ChartGrid.TryParse(order.Target.Grid, out var point, out _))
            {
                End(order, OrderOutcome.Escaped); // nothing to engage: data error, treat as done
                return;
            }
            _ship.Range.AssignTarget(point, order.Target.Kind, order.Target.Name, false, false);
            foreach (var r in Today.Reports.Where(r => r.Order == order.Id))
                _reports.Add((r, _ship.Range.Time + r.After));
        }

        private void End(OrderCard order, OrderOutcome outcome)
        {
            bool wasActive = Active == order;
            if (wasActive) Active = null;
            if (wasActive && outcome != OrderOutcome.Destroyed) _ship.Range.ClearTarget();
            _reports.RemoveAll(r => r.report.Order == order.Id);
            _state.Finish(order, outcome);
            OrderEnded?.Invoke(order, outcome);
            if (Phase == DayPhase.Engaging && Active == null) Phase = DayPhase.Orders;
        }

        private void PrintLetter(Letter letter) =>
            _ship.Intercom.PrintDocument(letter.From == Voice.Superior ? Urgency.Information : Urgency.Decision,
                letter.Form, letter, letter.Heading.Length > 0 ? new[] { letter.Heading } : letter.Body.Take(1).ToArray());

        /// <summary>What the paper strip shows of an order; the full card lies on the desk.</summary>
        private static string[] OrderLines(OrderCard order)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(order.Reference)) lines.Add("REF " + order.Reference);
            lines.Add("DAY " + order.Day.ToString(CultureInfo.InvariantCulture));
            if (order.Target != null) lines.Add("GRID " + order.Target.Grid);
            return lines.ToArray();
        }
    }
}
