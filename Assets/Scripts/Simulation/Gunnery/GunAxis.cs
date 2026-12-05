using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// One axis of the gun. The crew sets a value with a coarse control plus a fine trim; the
    /// heavy gun then drives there by itself, speeding up and slowing down at a fixed rate and
    /// never overshooting. Keeps running whether or not anyone watches it.
    /// </summary>
    public sealed class GunAxis : ITickable
    {
        private GunAxisSettings _settings;
        private double _coarse;
        private double _trim;

        public GunAxis(GunAxisSettings settings, double start = 0)
        {
            Settings = settings;
            _coarse = Limit(start);
            Value = _coarse;
        }

        public GunAxisSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        /// <summary>Coarse setting (lever or training handle), degrees.</summary>
        public double Coarse
        {
            get => _coarse;
            set => _coarse = Limit(value);
        }

        /// <summary>Fine trim from the wheel, degrees, limited to plus or minus TrimRange.</summary>
        public double Trim
        {
            get => _trim;
            set => _trim = Math.Max(-_settings.TrimRange, Math.Min(_settings.TrimRange, value));
        }

        /// <summary>Where the crew wants the gun: coarse plus trim.</summary>
        public double SetValue => Limit(_coarse + _trim);

        /// <summary>Where the gun actually points, degrees.</summary>
        public double Value { get; private set; }

        /// <summary>Degrees per second; positive = clockwise or up.</summary>
        public double Velocity { get; private set; }

        public bool IsMoving => Velocity != 0;

        /// <summary>Signed distance from the gun to the set value (the short way round for bearing).</summary>
        public double Error => _settings.Cyclic ? Angles.Delta(Value, SetValue) : SetValue - Value;

        public void Tick(double dt = SimClock.StepSeconds)
        {
            if (dt <= 0) return;
            var s = _settings;
            double error = Error;
            if (Math.Abs(error) < 1e-9 && Velocity == 0) return;

            // The fastest speed from which the gun can still brake to a stop exactly on the set value.
            // This is the stepwise form of sqrt(2 a d): it accounts for moving a whole step before
            // the next speed change, so the gun does not overshoot at 60 Hz.
            double change = s.Acceleration * dt;
            double brakeSpeed = change * (Math.Sqrt(2 * Math.Abs(error) / (change * dt) + 0.25) - 0.5);
            double wanted = Math.Sign(error) * Math.Min(s.MaxSpeed, brakeSpeed);
            double velocity = Velocity + Math.Max(-change, Math.Min(change, wanted - Velocity));

            // Arrived: this step reaches the set value at a speed it could have braked from. A gun that
            // is going much faster (the set value was moved right in front of it) runs past and returns.
            double step = velocity * dt;
            bool slow = Math.Abs(velocity) <= brakeSpeed + change * 2 + 1e-9;
            bool reaches = Math.Sign(step) == Math.Sign(error) && Math.Abs(step) >= Math.Abs(error);
            if (slow && (reaches || Math.Abs(error) < 1e-6))
            {
                Value = SetValue;
                Velocity = 0;
                return;
            }

            Value = Limit(Value + step);
            Velocity = velocity;
        }

        /// <summary>Put the gun on its set value at once (scenario start).</summary>
        public void SnapToSet()
        {
            Value = SetValue;
            Velocity = 0;
        }

        private double Limit(double value) => _settings.Cyclic
            ? Angles.Wrap360(value)
            : Math.Max(_settings.Min, Math.Min(_settings.Max, value));
    }
}
