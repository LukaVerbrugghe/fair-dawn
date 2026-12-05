using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// A lever with end stops and detents (notches). The hand never sets the value
    /// directly: it pulls the lever through a damped spring with a speed limit, so the
    /// lever lags behind and feels heavy. When released it settles into the nearest
    /// detent and locks there.
    ///
    /// Call <see cref="Tick"/> once per simulation step (<see cref="SimClock.StepSeconds"/>).
    /// </summary>
    public sealed class Lever
    {
        private LeverSettings _settings;
        private double _handOffset;
        private double _hand;

        public Lever(LeverSettings settings, int startDetent = 0)
        {
            Settings = settings;
            int index = Math.Max(0, Math.Min(startDetent, settings.DetentCount - 1));
            Position = settings.DetentValue(index);
            LockedDetent = index;
        }

        /// <summary>Raised when the lever passes over (or arrives at) a detent. Argument: detent index.</summary>
        public event Action<int> DetentPassed;

        /// <summary>Raised when the released lever comes to rest in a detent. Argument: detent index.</summary>
        public event Action<int> Locked;

        /// <summary>Raised when the lever runs into an end stop. Argument: impact speed (units per second).</summary>
        public event Action<double> EndStopHit;

        public LeverSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        public double Position { get; private set; }
        public double Velocity { get; private set; }
        public bool IsHeld { get; private set; }

        /// <summary>The detent the lever is locked in, or -1 while it moves.</summary>
        public int LockedDetent { get; private set; }

        public bool IsLocked => LockedDetent >= 0;

        public int NearestDetent
        {
            get
            {
                int index = (int)Math.Round((Position - _settings.Min) / _settings.DetentStep);
                return Math.Max(0, Math.Min(index, _settings.DetentCount - 1));
            }
        }

        /// <summary>Take hold of the lever. <paramref name="handValue"/> is where the hand is, in lever
        /// units; the offset to the lever is kept, so grabbing never makes the lever jump.</summary>
        public void Grab(double handValue)
        {
            IsHeld = true;
            LockedDetent = -1;
            _handOffset = Position - handValue;
            _hand = Position;
        }

        /// <summary>Move the hand while holding the lever.</summary>
        public void MoveHand(double handValue)
        {
            if (!IsHeld) return;
            _hand = handValue + _handOffset;
        }

        public void Release()
        {
            IsHeld = false;
        }

        /// <summary>Advance the lever by one fixed step.</summary>
        public void Tick(double dt = SimClock.StepSeconds)
        {
            if (IsLocked) return;

            var s = _settings;
            double nearest = s.DetentValue(NearestDetent);
            // A hand past the end stop keeps pushing the lever into the stop, a little.
            double target = IsHeld ? Clamp(_hand, s.Min - s.DetentStep, s.Max + s.DetentStep) : nearest;

            double damping = 2.0 * s.DampingRatio * Math.Sqrt(s.Stiffness + (IsHeld ? s.DetentPull : 0));
            double accel = s.Stiffness * (target - Position) - damping * Velocity;
            if (IsHeld) accel += s.DetentPull * (nearest - Position);

            // Semi-implicit Euler: stable for these stiffnesses at 60 Hz.
            double velocity = Clamp(Velocity + accel * dt, -s.MaxSpeed, s.MaxSpeed);
            double previous = Position;
            double position = previous + velocity * dt;

            if (position <= s.Min || position >= s.Max)
            {
                double impact = Math.Abs(velocity);
                position = Clamp(position, s.Min, s.Max);
                velocity = 0;
                if (impact > 0 && position != previous) EndStopHit?.Invoke(impact);
            }

            Position = position;
            Velocity = velocity;
            RaiseDetentsBetween(previous, position);

            if (!IsHeld
                && Math.Abs(Position - nearest) <= s.LockDistance
                && Math.Abs(Velocity) <= s.LockSpeed)
            {
                Position = nearest;
                Velocity = 0;
                LockedDetent = NearestDetent;
                Locked?.Invoke(LockedDetent);
            }
        }

        /// <summary>Fires DetentPassed for every detent in (from, to]: arriving counts, leaving does not.</summary>
        private void RaiseDetentsBetween(double from, double to)
        {
            if (DetentPassed == null || from == to) return;

            double a = ToDetentSpace(from);
            double b = ToDetentSpace(to);
            int last = _settings.DetentCount - 1;

            if (b > a)
            {
                for (int k = (int)Math.Floor(a) + 1; k <= (int)Math.Floor(b) && k <= last; k++)
                    if (k >= 0) DetentPassed(k);
            }
            else
            {
                for (int k = (int)Math.Ceiling(a) - 1; k >= (int)Math.Ceiling(b) && k >= 0; k--)
                    if (k <= last) DetentPassed(k);
            }
        }

        private double ToDetentSpace(double value)
        {
            double f = (value - _settings.Min) / _settings.DetentStep;
            double rounded = Math.Round(f);
            return Math.Abs(f - rounded) < 1e-9 ? rounded : f;
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}
