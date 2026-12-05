using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// Version 0 ballistics: a shell in a vacuum over a flat sea. R = v^2 sin(2e) / g. Every range
    /// below the maximum has a low and a high elevation that add up to 90 degrees.
    /// Step 2 replaces this with a numerical trajectory with drag and wind.
    /// </summary>
    public static class Ballistics
    {
        /// <summary>Range in metres for an elevation in degrees.</summary>
        public static double Range(BallisticsSettings s, double elevation) =>
            s.MaxRange * Math.Sin(Angles.ToRadians(2 * elevation));

        /// <summary>Seconds from muzzle to splash.</summary>
        public static double FlightTime(BallisticsSettings s, double elevation) =>
            2 * s.MuzzleVelocity * Math.Sin(Angles.ToRadians(elevation)) / s.Gravity;

        /// <summary>Height above the sea, metres, <paramref name="time"/> seconds after firing.</summary>
        public static double Height(BallisticsSettings s, double elevation, double time) =>
            Math.Max(0, s.MuzzleVelocity * Math.Sin(Angles.ToRadians(elevation)) * time - s.Gravity * time * time / 2);

        /// <summary>
        /// Elevation in degrees that reaches <paramref name="range"/>, on the low or the high arc.
        /// NaN when the range is beyond the gun.
        /// </summary>
        public static double ElevationFor(BallisticsSettings s, double range, bool high)
        {
            if (range < 0 || range > s.MaxRange) return double.NaN;
            double low = Angles.ToDegrees(Math.Asin(range / s.MaxRange)) / 2;
            return high ? 90 - low : low;
        }
    }
}
