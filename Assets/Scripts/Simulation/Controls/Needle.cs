using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// Something that follows a target value with mass: a gauge needle that swings and wobbles
    /// into place, or (critically damped, slow) a gun that turns towards its set value.
    /// </summary>
    public sealed class Needle : ITickable
    {
        private NeedleSettings _settings;
        private double _raw;

        public Needle(NeedleSettings settings, double start = 0)
        {
            Settings = settings;
            _raw = start;
            Target = start;
        }

        public NeedleSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        /// <summary>The value the needle is heading for.</summary>
        public double Target { get; set; }

        /// <summary>Where the needle is now. Wrapped into [0, Period) when cyclic.</summary>
        public double Value => _settings.Period > 0 ? Wrap(_raw) : _raw;

        public double Velocity { get; private set; }

        /// <summary>True when the needle sits on its target and has stopped.</summary>
        public bool IsSettled(double tolerance = 0.05) => Math.Abs(Error()) <= tolerance && Math.Abs(Velocity) <= tolerance;

        /// <summary>Put the needle on a value at once, without swinging.</summary>
        public void Snap(double value)
        {
            _raw = value;
            Target = value;
            Velocity = 0;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            var s = _settings;
            double accel = s.Stiffness * Error() - 2.0 * s.DampingRatio * Math.Sqrt(s.Stiffness) * Velocity;
            Velocity = Math.Max(-s.MaxSpeed, Math.Min(s.MaxSpeed, Velocity + accel * dt));
            _raw += Velocity * dt;
            if (s.Period > 0 && Math.Abs(_raw) > s.Period * 1000) _raw = Wrap(_raw);
        }

        /// <summary>Signed distance to the target; the short way round for a cyclic needle.</summary>
        private double Error()
        {
            double error = Target - _raw;
            double p = _settings.Period;
            if (p > 0)
            {
                error %= p;
                if (error > p / 2) error -= p;
                if (error < -p / 2) error += p;
            }
            return error;
        }

        private double Wrap(double v)
        {
            double p = _settings.Period;
            double w = v % p;
            return w < 0 ? w + p : w;
        }
    }
}
