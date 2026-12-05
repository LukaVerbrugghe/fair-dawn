using System;

namespace FairDawn.Simulation.Maths
{
    /// <summary>
    /// A position on the north-up sea grid, in metres: X runs east, Y runs north.
    /// </summary>
    public readonly struct SeaPoint : IEquatable<SeaPoint>
    {
        public readonly double X;
        public readonly double Y;

        public SeaPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public static SeaPoint operator +(SeaPoint a, SeaPoint b) => new SeaPoint(a.X + b.X, a.Y + b.Y);
        public static SeaPoint operator -(SeaPoint a, SeaPoint b) => new SeaPoint(a.X - b.X, a.Y - b.Y);

        public double DistanceTo(SeaPoint other) => Math.Sqrt((other.X - X) * (other.X - X) + (other.Y - Y) * (other.Y - Y));

        /// <summary>Bearing to the other point in degrees, clockwise from north, in [0, 360).</summary>
        public double BearingTo(SeaPoint other) => Angles.Wrap360(Angles.ToDegrees(Math.Atan2(other.X - X, other.Y - Y)));

        /// <summary>The point at <paramref name="distance"/> metres along <paramref name="bearing"/> degrees.</summary>
        public SeaPoint Offset(double bearing, double distance)
        {
            double radians = Angles.ToRadians(bearing);
            return new SeaPoint(X + Math.Sin(radians) * distance, Y + Math.Cos(radians) * distance);
        }

        public bool Equals(SeaPoint other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is SeaPoint other && Equals(other);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Y.GetHashCode();
        public override string ToString() => $"({X:0.0}, {Y:0.0})";
    }
}
