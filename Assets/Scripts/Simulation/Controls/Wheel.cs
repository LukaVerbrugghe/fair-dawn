using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// A hand wheel turned by circular drag. The hand drives the wheel through a spring, so it
    /// lags and carries momentum: flick it and let go, and it coasts until friction stops it.
    /// The value it sets is proportional to the angle (for example 1 unit per full turn).
    /// </summary>
    public sealed class Wheel : ITickable
    {
        private WheelSettings _settings;
        private double _hand;
        private double _handOffset;

        public Wheel(WheelSettings settings, double startValue = 0)
        {
            Settings = settings;
            Angle = ValueToAngle(startValue);
        }

        /// <summary>A ratchet tick. Argument: +1 turning up (clockwise), -1 turning down.</summary>
        public event Action<int> Ticked;

        /// <summary>The wheel ran into an end stop. Argument: impact speed in degrees per second.</summary>
        public event Action<double> EndStopHit;

        public WheelSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        /// <summary>Wheel angle in degrees, clockwise, unwrapped (several turns add up).</summary>
        public double Angle { get; private set; }

        public double AngularVelocity { get; private set; }
        public bool IsHeld { get; private set; }

        public double Value => Angle / 360.0 * _settings.UnitsPerTurn;

        public void Grab(double handAngle)
        {
            IsHeld = true;
            _handOffset = Angle - handAngle;
            _hand = Angle;
        }

        public void MoveHand(double handAngle)
        {
            if (IsHeld) _hand = handAngle + _handOffset;
        }

        public void Release()
        {
            IsHeld = false;
        }

        /// <summary>Set the wheel to a value at once and stop it (a counter that zeroes, for example).</summary>
        public void ResetTo(double value)
        {
            Angle = ValueToAngle(value);
            _hand = Angle;
            AngularVelocity = 0;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            var s = _settings;
            double velocity = AngularVelocity;

            if (IsHeld)
            {
                double accel = s.Stiffness * (_hand - Angle) - 2.0 * s.DampingRatio * Math.Sqrt(s.Stiffness) * velocity;
                velocity += accel * dt;
            }
            else
            {
                double slow = s.Friction * dt;
                velocity = Math.Abs(velocity) <= slow ? 0 : velocity - Math.Sign(velocity) * slow;
            }

            velocity = Math.Max(-s.MaxSpeed, Math.Min(s.MaxSpeed, velocity));
            double previous = Angle;
            double angle = previous + velocity * dt;

            if (s.Limited)
            {
                double min = ValueToAngle(Math.Min(s.MinValue, s.MaxValue));
                double max = ValueToAngle(Math.Max(s.MinValue, s.MaxValue));
                if (min > max) (min, max) = (max, min);
                if (angle <= min || angle >= max)
                {
                    double impact = Math.Abs(velocity);
                    angle = Math.Max(min, Math.Min(max, angle));
                    velocity = 0;
                    if (impact > 0 && angle != previous) EndStopHit?.Invoke(impact);
                }
            }

            Angle = angle;
            AngularVelocity = velocity;

            long a = (long)Math.Floor(previous / s.TickEvery);
            long b = (long)Math.Floor(angle / s.TickEvery);
            int direction = b > a ? 1 : -1;
            for (long i = Math.Min(Math.Abs(b - a), 8); i > 0; i--) Ticked?.Invoke(direction);
        }

        private double ValueToAngle(double value) => value / _settings.UnitsPerTurn * 360.0;
    }
}
