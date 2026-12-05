using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>Tunable numbers for a <see cref="Needle"/>.</summary>
    public sealed class NeedleSettings
    {
        /// <summary>Spring towards the target. Higher = quicker.</summary>
        public double Stiffness { get; set; } = 120;

        /// <summary>Below 1 the needle overshoots and wobbles before it settles.</summary>
        public double DampingRatio { get; set; } = 0.45;

        /// <summary>Top speed in units per second (a gun turning, a hand sweeping).</summary>
        public double MaxSpeed { get; set; } = 400;

        /// <summary>For dial hands: the value wraps at this period (360 for degrees) and the needle
        /// takes the short way round. 0 = not cyclic.</summary>
        public double Period { get; set; }

        public void Validate()
        {
            if (!(Stiffness > 0)) throw new ArgumentException("Stiffness must be positive.");
            if (DampingRatio < 0) throw new ArgumentException("DampingRatio cannot be negative.");
            if (!(MaxSpeed > 0)) throw new ArgumentException("MaxSpeed must be positive.");
            if (Period < 0) throw new ArgumentException("Period cannot be negative.");
        }
    }
}
