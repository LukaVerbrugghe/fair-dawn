using System;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>How one axis of the gun (bearing or elevation) moves. All values are tunable.</summary>
    public sealed class GunAxisSettings
    {
        /// <summary>Top turning speed, degrees per second.</summary>
        public double MaxSpeed { get; set; } = 6;

        /// <summary>How quickly the axis speeds up and slows down, degrees per second squared (inertia).</summary>
        public double Acceleration { get; set; } = 4;

        /// <summary>Lowest value. Ignored for a cyclic axis.</summary>
        public double Min { get; set; } = 0;

        /// <summary>Highest value. Ignored for a cyclic axis.</summary>
        public double Max { get; set; } = 360;

        /// <summary>Goes round the full circle (bearing): values wrap into [0, 360).</summary>
        public bool Cyclic { get; set; }

        /// <summary>How far the fine wheel can trim the coarse setting, plus or minus, in degrees.</summary>
        public double TrimRange { get; set; } = 5;

        public void Validate()
        {
            if (MaxSpeed <= 0) throw new ArgumentException("MaxSpeed must be positive.");
            if (Acceleration <= 0) throw new ArgumentException("Acceleration must be positive.");
            if (!Cyclic && Max <= Min) throw new ArgumentException("Max must be above Min.");
            if (TrimRange < 0) throw new ArgumentException("TrimRange cannot be negative.");
        }

        public static GunAxisSettings DefaultBearing() => new GunAxisSettings
        {
            MaxSpeed = 6, Acceleration = 4, Cyclic = true, TrimRange = 5,
        };

        public static GunAxisSettings DefaultElevation() => new GunAxisSettings
        {
            MaxSpeed = 4, Acceleration = 4, Min = 0, Max = 80, TrimRange = 3,
        };
    }
}
