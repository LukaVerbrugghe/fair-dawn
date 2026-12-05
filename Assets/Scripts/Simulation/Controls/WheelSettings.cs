using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>Tunable numbers for a <see cref="Wheel"/>. Angles in degrees, times in seconds.</summary>
    public sealed class WheelSettings
    {
        /// <summary>Spring between hand and wheel. Lower = the wheel lags more, feels heavier.</summary>
        public double Stiffness { get; set; } = 220;

        /// <summary>Damping as a fraction of critical damping, while held.</summary>
        public double DampingRatio { get; set; } = 0.8;

        /// <summary>Top speed in degrees per second.</summary>
        public double MaxSpeed { get; set; } = 600;

        /// <summary>Deceleration when let go, in degrees per second squared. Low = long coast (flywheel).</summary>
        public double Friction { get; set; } = 700;

        /// <summary>A ratchet tick every this many degrees.</summary>
        public double TickEvery { get; set; } = 30;

        /// <summary>How much the value changes per full turn.</summary>
        public double UnitsPerTurn { get; set; } = 1;

        /// <summary>Whether the value has end stops.</summary>
        public bool Limited { get; set; }

        public double MinValue { get; set; } = -5;
        public double MaxValue { get; set; } = 5;

        public void Validate()
        {
            if (!(Stiffness > 0)) throw new ArgumentException("Stiffness must be positive.");
            if (DampingRatio < 0) throw new ArgumentException("DampingRatio cannot be negative.");
            if (!(MaxSpeed > 0)) throw new ArgumentException("MaxSpeed must be positive.");
            if (Friction < 0) throw new ArgumentException("Friction cannot be negative.");
            if (!(TickEvery > 0)) throw new ArgumentException("TickEvery must be positive.");
            if (UnitsPerTurn == 0) throw new ArgumentException("UnitsPerTurn cannot be zero.");
            if (Limited && !(MaxValue > MinValue)) throw new ArgumentException("MaxValue must be greater than MinValue.");
        }
    }
}
