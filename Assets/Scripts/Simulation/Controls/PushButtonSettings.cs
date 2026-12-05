using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>Tunable numbers for a <see cref="PushButton"/>. Depth runs from 0 (up) to 1 (bottomed).</summary>
    public sealed class PushButtonSettings
    {
        /// <summary>Depth per second while pressed.</summary>
        public double PressSpeed { get; set; } = 14;

        /// <summary>Depth per second while springing back.</summary>
        public double ReturnSpeed { get; set; } = 7;

        /// <summary>A latching button stays in (at <see cref="LatchDepth"/>) after a press, until pressed again.</summary>
        public bool Latching { get; set; }

        public double LatchDepth { get; set; } = 0.45;

        public void Validate()
        {
            if (!(PressSpeed > 0) || !(ReturnSpeed > 0)) throw new ArgumentException("Speeds must be positive.");
            if (LatchDepth < 0 || LatchDepth >= 1) throw new ArgumentException("LatchDepth must be in [0, 1).");
        }
    }
}
