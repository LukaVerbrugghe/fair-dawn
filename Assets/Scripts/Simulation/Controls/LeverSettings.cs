using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// Tunable numbers for a <see cref="Lever"/>. Values are in the lever's own unit
    /// (degrees for a gun lever), times are in seconds.
    /// </summary>
    public sealed class LeverSettings
    {
        /// <summary>Lowest value (end stop).</summary>
        public double Min { get; set; } = 0;

        /// <summary>Highest value (end stop).</summary>
        public double Max { get; set; } = 45;

        /// <summary>Distance between two detents. Detents sit at Min, Min + step, ...</summary>
        public double DetentStep { get; set; } = 5;

        /// <summary>Spring that pulls the lever towards the hand (or towards the detent after release).
        /// Higher is snappier; the lever lags the hand by roughly 2 / sqrt(Stiffness) seconds.</summary>
        public double Stiffness { get; set; } = 300;

        /// <summary>Damping as a fraction of critical damping. 1 = no overshoot, below 1 = wobble.</summary>
        public double DampingRatio { get; set; } = 0.85;

        /// <summary>Highest speed the lever can move, in units per second. This is the "weight".</summary>
        public double MaxSpeed { get; set; } = 70;

        /// <summary>Extra spring towards the nearest detent while the lever is held,
        /// so it falls into notches. 0 = smooth slider.</summary>
        public double DetentPull { get; set; } = 120;

        /// <summary>After release, the lever locks once it is this close to its detent ...</summary>
        public double LockDistance { get; set; } = 0.05;

        /// <summary>... and moving slower than this.</summary>
        public double LockSpeed { get; set; } = 1.0;

        public int DetentCount => (int)Math.Floor((Max - Min) / DetentStep + 1e-9) + 1;

        public double DetentValue(int index) => Min + index * DetentStep;

        public void Validate()
        {
            if (!(Max > Min)) throw new ArgumentException("Max must be greater than Min.");
            if (!(DetentStep > 0)) throw new ArgumentException("DetentStep must be positive.");
            if (!(Stiffness > 0)) throw new ArgumentException("Stiffness must be positive.");
            if (DampingRatio < 0) throw new ArgumentException("DampingRatio cannot be negative.");
            if (!(MaxSpeed > 0)) throw new ArgumentException("MaxSpeed must be positive.");
            if (DetentPull < 0) throw new ArgumentException("DetentPull cannot be negative.");
        }
    }
}
