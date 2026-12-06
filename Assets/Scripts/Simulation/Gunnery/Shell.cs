using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// A shell in flight. Where it lands is fixed the moment it leaves the muzzle (dispersion
    /// included); in flight it only counts down, so the chart can draw its track.
    /// </summary>
    public sealed class Shell
    {
        public Shell(int number, SeaPoint origin, SeaPoint impact, double bearing, double elevation, double flightTime,
            Load load = default)
        {
            Load = load.Charge == 0 ? Load.Default : load;
            Number = number;
            Origin = origin;
            Impact = impact;
            Bearing = bearing;
            Elevation = elevation;
            FlightTime = flightTime;
        }

        /// <summary>Counts shots fired by this gun, from 1.</summary>
        public int Number { get; }

        public SeaPoint Origin { get; }
        public SeaPoint Impact { get; }

        /// <summary>The gun's bearing and elevation when it fired (what the impact report names).</summary>
        public double Bearing { get; }
        public double Elevation { get; }

        /// <summary>What was actually fired (the impact report names it, GDD section 4).</summary>
        public Load Load { get; }

        public double FlightTime { get; }
        public double Elapsed { get; private set; }

        /// <summary>0 at the muzzle, 1 at the splash.</summary>
        public double Progress => FlightTime <= 0 ? 1 : System.Math.Min(1, Elapsed / FlightTime);

        public bool HasLanded => Elapsed >= FlightTime;

        /// <summary>Position over the sea right now (the shadow of the shell).</summary>
        public SeaPoint Position => new SeaPoint(
            Origin.X + (Impact.X - Origin.X) * Progress,
            Origin.Y + (Impact.Y - Origin.Y) * Progress);

        internal void Advance(double dt) => Elapsed += dt;
    }

    /// <summary>Where a shell came down, and how close it was to the target.</summary>
    public readonly struct Splash
    {
        public Splash(int shellNumber, SeaPoint point, double missDistance, bool hit)
        {
            ShellNumber = shellNumber;
            Point = point;
            MissDistance = missDistance;
            Hit = hit;
        }

        public int ShellNumber { get; }
        public SeaPoint Point { get; }

        /// <summary>Metres from the target's centre (NaN when there was no target).</summary>
        public double MissDistance { get; }

        public bool Hit { get; }
    }
}
