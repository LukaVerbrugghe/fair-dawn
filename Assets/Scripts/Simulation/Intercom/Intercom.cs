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
        public IntercomMessage(int number, Urgency urgency, string heading, IReadOnlyList<string> lines)
        {
            Number = number;
            Urgency = urgency;
            Heading = heading;
            Lines = lines;
        }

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

        public IntercomMessage Print(Urgency urgency, string heading, params string[] lines)
        {
            var message = new IntercomMessage(_printed.Count + 1, urgency, heading, lines);
            _printed.Add(message);
            MessagePrinted?.Invoke(message);
            return message;
        }
    }
}
