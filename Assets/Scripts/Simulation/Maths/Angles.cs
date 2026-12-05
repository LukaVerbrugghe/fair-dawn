using System;

namespace FairDawn.Simulation.Maths
{
    /// <summary>Angle helpers. Bearings are degrees clockwise from north.</summary>
    public static class Angles
    {
        public static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

        public static double ToDegrees(double radians) => radians * 180.0 / Math.PI;

        /// <summary>Into [0, 360).</summary>
        public static double Wrap360(double degrees)
        {
            double wrapped = degrees % 360.0;
            if (wrapped < 0) wrapped += 360.0;
            return wrapped >= 360.0 ? 0 : wrapped;
        }

        /// <summary>Signed shortest turn from <paramref name="from"/> to <paramref name="to"/>, in (-180, 180].</summary>
        public static double Delta(double from, double to)
        {
            double delta = Wrap360(to - from);
            return delta > 180.0 ? delta - 360.0 : delta;
        }
    }
}
