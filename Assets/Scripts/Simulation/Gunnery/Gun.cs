using System;
using System.Collections.Generic;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    public enum GunAxisId { Bearing, Elevation }

    /// <summary>
    /// The ship's gun: a bearing axis, an elevation axis, a reload timer and the shells it has in
    /// the air. Firing picks the landing point at once, with dispersion from the seeded random
    /// source, so the same seed and the same commands always give the same splashes.
    /// </summary>
    public sealed class Gun : ITickable
    {
        private readonly IRandom _random;
        private readonly List<Shell> _inFlight = new List<Shell>();
        private BallisticsSettings _ballistics;

        public Gun(GunAxisSettings bearing, GunAxisSettings elevation, BallisticsSettings ballistics, IRandom random)
        {
            Bearing = new GunAxis(bearing);
            Elevation = new GunAxis(elevation);
            Ballistics = ballistics;
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public GunAxis Bearing { get; }
        public GunAxis Elevation { get; }

        public BallisticsSettings Ballistics
        {
            get => _ballistics;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _ballistics = value;
            }
        }

        /// <summary>Where the gun stands on the sea.</summary>
        public SeaPoint Position { get; set; }

        public int ShotsFired { get; private set; }

        /// <summary>Seconds until the gun can fire again.</summary>
        public double ReloadRemaining { get; private set; }

        public bool CanFire => ReloadRemaining <= 0;

        public IReadOnlyList<Shell> InFlight => _inFlight;

        public event Action<Shell> Fired;
        public event Action FireRefused;
        public event Action<Shell> Landed;

        public GunAxis Axis(GunAxisId id) => id == GunAxisId.Bearing ? Bearing : Elevation;

        /// <summary>Fire now if loaded; otherwise nothing leaves the barrel.</summary>
        public Shell Fire()
        {
            if (!CanFire)
            {
                FireRefused?.Invoke();
                return null;
            }

            var b = _ballistics;
            bool moving = Bearing.IsMoving || Elevation.IsMoving;
            double factor = moving ? b.MovingSpreadFactor : 1;
            double elevation = Elevation.Value;
            double range = Gunnery.Ballistics.Range(b, elevation) * (1 + _random.NextGaussian() * b.RangeSpread * factor);
            double bearing = Bearing.Value + _random.NextGaussian() * b.BearingSpread * factor;

            ShotsFired++;
            ReloadRemaining = b.ReloadSeconds;
            var shell = new Shell(ShotsFired, Position, Position.Offset(bearing, Math.Max(0, range)),
                Bearing.Value, elevation, Gunnery.Ballistics.FlightTime(b, elevation));
            _inFlight.Add(shell);
            Fired?.Invoke(shell);
            return shell;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            Bearing.Tick(dt);
            Elevation.Tick(dt);
            if (ReloadRemaining > 0) ReloadRemaining = Math.Max(0, ReloadRemaining - dt);

            for (int i = 0; i < _inFlight.Count; i++)
            {
                var shell = _inFlight[i];
                shell.Advance(dt);
                if (!shell.HasLanded) continue;
                _inFlight.RemoveAt(i--);
                Landed?.Invoke(shell);
            }
        }
    }
}
