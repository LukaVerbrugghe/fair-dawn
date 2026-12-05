using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// Wind over the sea, as a weather card gives it: speed in metres per second and the bearing it
    /// blows from (a wind from 270 pushes shells east).
    /// </summary>
    public readonly struct Wind
    {
        public Wind(double speed, double from)
        {
            Speed = speed;
            From = Angles.Wrap360(from);
        }

        public static Wind Calm => new Wind(0, 0);

        public double Speed { get; }
        public double From { get; }

        /// <summary>Where the air moves to, metres per second east (X) and north (Y).</summary>
        public SeaPoint Velocity => new SeaPoint(0, 0).Offset(From + 180, Speed);

        public override string ToString() => $"{From:000} AT {Speed:0}";
    }
}
