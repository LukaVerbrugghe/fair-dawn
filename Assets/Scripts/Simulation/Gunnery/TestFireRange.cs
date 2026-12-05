using System;
using System.Collections.Generic;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>The order the gun house works from in step 1: where to point the gun.</summary>
    public readonly struct TestFireCard
    {
        public TestFireCard(int number, double bearing, double elevation, double range)
        {
            Number = number;
            Bearing = bearing;
            Elevation = elevation;
            Range = range;
        }

        public int Number { get; }

        /// <summary>Degrees, rounded to 0.1 as printed.</summary>
        public double Bearing { get; }

        /// <summary>Degrees on the low arc, rounded to 0.1 as printed.</summary>
        public double Elevation { get; }

        /// <summary>Metres to the target, for the chart.</summary>
        public double Range { get; }
    }

    /// <summary>
    /// Step 1 scenario, the test fire: our ship lies still at the origin, a static target lies
    /// somewhere within range, and a card tells the gun house where to point. Commands go in,
    /// splashes come out. Replaced by the full ship state and missions in later steps.
    /// </summary>
    public sealed class TestFireRange : ITickable
    {
        private readonly IRandom _random;
        private readonly Queue<IGunCommand> _commands = new Queue<IGunCommand>();
        private readonly List<Splash> _splashes = new List<Splash>();

        public TestFireRange(GunAxisSettings bearing, GunAxisSettings elevation, BallisticsSettings ballistics, ulong seed)
        {
            _random = new SeededRandom(seed);
            // The target and the gun draw from separate streams, so a new target does not change
            // the spread of the next shots (and the other way round).
            Gun = new Gun(bearing, elevation, ballistics, new SeededRandom(seed ^ 0x5DEECE66DUL));
            Gun.Landed += OnLanded;
        }

        public Gun Gun { get; }

        public SeaPoint Target { get; private set; }

        public bool HasTarget { get; private set; }

        public TestFireCard Card { get; private set; }

        /// <summary>Splashes since the current target was set, oldest first.</summary>
        public IReadOnlyList<Splash> Splashes => _splashes;

        /// <summary>Closest a target may be placed, metres.</summary>
        public double MinTargetRange { get; set; } = 4000;

        /// <summary>Furthest a target may be placed, as a fraction of maximum range.</summary>
        public double MaxTargetRangeFraction { get; set; } = 0.8;

        public event Action<TestFireCard> CardIssued;
        public event Action<Splash> Splashed;

        /// <summary>Queue a player action; it is applied at the start of the next tick.</summary>
        public void Send(IGunCommand command) => _commands.Enqueue(command);

        /// <summary>Place a new target at a random bearing and range, and print its card.</summary>
        public TestFireCard NewTarget()
        {
            var b = Gun.Ballistics;
            double maxRange = b.MaxRange * MaxTargetRangeFraction;
            double range = MinTargetRange + _random.NextDouble() * Math.Max(0, maxRange - MinTargetRange);
            double bearing = _random.NextDouble() * 360.0;
            return PlaceTarget(Gun.Position.Offset(bearing, range));
        }

        /// <summary>Put the target at a known point (tests and hand-made scenarios).</summary>
        public TestFireCard PlaceTarget(SeaPoint target)
        {
            Target = target;
            HasTarget = true;
            _splashes.Clear();

            double range = Gun.Position.DistanceTo(target);
            double elevation = Ballistics.ElevationFor(Gun.Ballistics, range, high: false);
            Card = new TestFireCard(Card.Number + 1,
                Angles.Wrap360(Math.Round(Gun.Position.BearingTo(target), 1)),
                Math.Round(elevation, 1),
                range);
            CardIssued?.Invoke(Card);
            return Card;
        }

        /// <summary>The gun points at the card's values within <paramref name="tolerance"/> degrees and has stopped.</summary>
        public bool IsLaid(double tolerance = 0.2) =>
            HasTarget
            && !Gun.Bearing.IsMoving && !Gun.Elevation.IsMoving
            && Math.Abs(Angles.Delta(Gun.Bearing.Value, Card.Bearing)) <= tolerance
            && Math.Abs(Gun.Elevation.Value - Card.Elevation) <= tolerance;

        public void Tick(double dt = SimClock.StepSeconds)
        {
            while (_commands.Count > 0) _commands.Dequeue().Apply(Gun);
            Gun.Tick(dt);
        }

        private void OnLanded(Shell shell)
        {
            double miss = HasTarget ? shell.Impact.DistanceTo(Target) : double.NaN;
            var splash = new Splash(shell.Number, shell.Impact, miss, HasTarget && miss <= Gun.Ballistics.HitRadius);
            _splashes.Add(splash);
            Splashed?.Invoke(splash);
        }
    }
}
