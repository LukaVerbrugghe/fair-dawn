using System;
using System.Collections.Generic;

namespace FairDawn.Simulation.Intercom
{
    /// <summary>The intercom lamp colour (GDD section 4).</summary>
    public enum Urgency
    {
        /// <summary>Red: an order or request that needs a decision.</summary>
        Decision,

        /// <summary>Yellow: information, such as observations and wind readings.</summary>
        Information,

        /// <summary>Green: a result, such as a target destroyed.</summary>
        Result,
    }

    /// <summary>One printed intercom item: a heading and a few short lines.</summary>
    public sealed class IntercomMessage
    {
        public IntercomMessage(int number, Urgency urgency, string heading, IReadOnlyList<string> lines, object document = null, bool keep = false)
        {
            Number = number;
            Urgency = urgency;
            Heading = heading;
            Lines = lines;
            Document = document;
            Keep = keep;
        }

        /// <summary>
        /// A formal document printed with this item (an order card, a newspaper, the rulebook
        /// page), drawn in its own form on the desk. Null for a plain report.
        /// </summary>
        public object Document { get; }

        /// <summary>Needed later in the day (post, posts' positions, bearings): it is filed, not lost, when it runs off the paper.</summary>
        public bool Keep { get; }

        public int Number { get; }
        public Urgency Urgency { get; }
        public string Heading { get; }
        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>
    /// The intercom printer in the command post. It only receives: whatever the ship's other
    /// stations, observers and command send is printed here, newest last.
    /// </summary>
    public sealed class IntercomPrinter
    {
        private readonly List<IntercomMessage> _printed = new List<IntercomMessage>();

        public IReadOnlyList<IntercomMessage> Printed => _printed;

        public IntercomMessage Latest => _printed.Count > 0 ? _printed[_printed.Count - 1] : null;

        public event Action<IntercomMessage> MessagePrinted;

        /// <summary>Print a short item the player needs later in the day.</summary>
        public IntercomMessage PrintKept(Urgency urgency, string heading, params string[] lines) =>
            Add(urgency, heading, null, lines, true);

        public IntercomMessage Print(Urgency urgency, string heading, params string[] lines) =>
            Add(urgency, heading, null, lines, false);

        /// <summary>Print a formal document: the paper strip shows <paramref name="lines"/>, the desk shows the document.</summary>
        public IntercomMessage PrintDocument(Urgency urgency, string heading, object document, params string[] lines) =>
            Add(urgency, heading, document, lines, true);

        private IntercomMessage Add(Urgency urgency, string heading, object document, string[] lines, bool keep)
        {
            var message = new IntercomMessage(_printed.Count + 1, urgency, heading, lines, document, keep);
            _printed.Add(message);
            MessagePrinted?.Invoke(message);
            return message;
        }
    }
}
