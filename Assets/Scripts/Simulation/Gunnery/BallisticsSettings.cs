using System;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// Tunable ballistics. Version 0 has no drag and no wind. Instead of gravity and muzzle velocity
    /// we tune what the player feels: the maximum range and how long a shell flies to reach it.
    /// Gravity is scaled to match (the GDD allows that), so shots stay short enough to wait for.
    /// </summary>
    public sealed class BallisticsSettings
    {
        /// <summary>Range at 45 degrees, metres.</summary>
        public double MaxRange { get; set; } = 20000;

        /// <summary>Flight time of a shot at maximum range, seconds.</summary>
        public double FlightTimeAtMaxRange { get; set; } = 20;

        /// <summary>
        /// Air drag: deceleration per (metre per second) squared. 0 = vacuum, as the GDD suggests for
        /// the first prototype; then <see cref="MaxRange"/> is the real maximum range.
        /// </summary>
        public double Drag { get; set; }

        /// <summary>
        /// How hard the wind pushes a shell: acceleration in m/s^2 per m/s of wind. Tuned for play:
        /// 0.4 moves a 15 km shot about 300 m in a 10 m/s crosswind.
        /// </summary>
        public double WindDrift { get; set; } = 0.4;

        /// <summary>Spread along the line of fire: standard deviation as a fraction of the range.</summary>
        public double RangeSpread { get; set; } = 0.004;

        /// <summary>Spread across the line of fire: standard deviation in degrees of bearing.</summary>
        public double BearingSpread { get; set; } = 0.1;

        /// <summary>Spread is multiplied by this when the gun is still moving as it fires.</summary>
        public double MovingSpreadFactor { get; set; } = 3;

        /// <summary>Seconds after a shot before the gun can fire again.</summary>
        public double ReloadSeconds { get; set; } = 4;

        /// <summary>A splash this close to a target's centre counts as a hit, metres.</summary>
        public double HitRadius { get; set; } = 60;

        /// <summary>Derived: R = v^2 / g and t = sqrt(2) v / g at 45 degrees give g = 2R / t^2.</summary>
        public double Gravity => 2 * MaxRange / (FlightTimeAtMaxRange * FlightTimeAtMaxRange);

        /// <summary>Derived: v = sqrt(R g).</summary>
        public double MuzzleVelocity => Math.Sqrt(MaxRange * Gravity);

        /// <summary>
        /// The same gun firing a weaker or stronger load: the maximum range times
        /// <paramref name="rangeFactor"/> under the same gravity. Since g = 2R / t^2, keeping g means
        /// the flight time at maximum range scales with the square root of the factor.
        /// </summary>
        public BallisticsSettings Scaled(double rangeFactor)
        {
            if (rangeFactor <= 0) throw new ArgumentOutOfRangeException(nameof(rangeFactor));
            var copy = (BallisticsSettings)MemberwiseClone();
            copy.MaxRange = MaxRange * rangeFactor;
            copy.FlightTimeAtMaxRange = FlightTimeAtMaxRange * Math.Sqrt(rangeFactor);
            return copy;
        }

        public void Validate()
        {
            if (MaxRange <= 0) throw new ArgumentException("MaxRange must be positive.");
            if (FlightTimeAtMaxRange <= 0) throw new ArgumentException("FlightTimeAtMaxRange must be positive.");
            if (RangeSpread < 0 || BearingSpread < 0) throw new ArgumentException("Spread cannot be negative.");
            if (MovingSpreadFactor < 1) throw new ArgumentException("MovingSpreadFactor must be at least 1.");
            if (ReloadSeconds < 0) throw new ArgumentException("ReloadSeconds cannot be negative.");
            if (Drag < 0 || WindDrift < 0) throw new ArgumentException("Drag and wind drift cannot be negative.");
            if (HitRadius <= 0) throw new ArgumentException("HitRadius must be positive.");
        }
    }
}
