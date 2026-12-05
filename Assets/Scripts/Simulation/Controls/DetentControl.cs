using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// A control that moves between detents (notches): a lever, a selector knob, a digit ring,
    /// a toggle switch, a spring-return print or fire lever. The hand never sets the value
    /// directly. It pulls the control through a soft spring with a speed limit, so the control
    /// lags and feels heavy. Near a detent a much stronger spring holds it in the notch until
    /// the hand pulls hard enough; leaving and entering a notch therefore happens with a snap.
    /// When released, the control drops into its detent (or springs back to its return detent)
    /// and locks.
    ///
    /// Call <see cref="Tick"/> once per simulation step (<see cref="SimClock.StepSeconds"/>).
    /// </summary>
    public sealed class DetentControl : ITickable
    {
        private DetentSettings _settings;
        private double _raw;          // Unwrapped position; equals Position unless cyclic.
        private double _hand;
        private double _handOffset;
        private int _forcedDetent = -1;
        private bool _triggerArmed = true;
        private bool _blocked;

        public DetentControl(DetentSettings settings, int startDetent = 0)
        {
            Settings = settings;
            int index = Math.Max(0, Math.Min(startDetent, settings.DetentCount - 1));
            _raw = settings.DetentValue(index);
            LockedDetent = index;
        }

        /// <summary>Raised when the control passes over (or arrives at) a detent. Argument: detent index.</summary>
        public event Action<int> DetentPassed;

        /// <summary>Raised when the released control comes to rest in a detent. Argument: detent index.</summary>
        public event Action<int> Locked;

        /// <summary>Raised when the held control reaches its trigger detent. Fires once per pull.</summary>
        public event Action Triggered;

        /// <summary>Raised when the control runs into an end stop. Argument: impact speed.</summary>
        public event Action<double> EndStopHit;

        public DetentSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        /// <summary>Current value. A cyclic control wraps into [Min, Max).</summary>
        public double Position => _settings.Cyclic ? Wrap(_raw) : _raw;

        public double Velocity { get; private set; }
        public bool IsHeld { get; private set; }

        /// <summary>The detent the control is locked in, or -1 while it moves.</summary>
        public int LockedDetent { get; private set; }

        public bool IsLocked => LockedDetent >= 0;

        public int NearestDetent => ToIndex(NearestRawIndex());

        /// <summary>A blocked control cannot be grabbed (a fire lever under its safety cover).</summary>
        public bool Blocked
        {
            get => _blocked;
            set
            {
                _blocked = value;
                if (value && IsHeld) Release();
            }
        }

        /// <summary>Take hold of the control. <paramref name="handValue"/> is where the hand is, in
        /// control units; the offset is kept, so grabbing never makes the control jump.</summary>
        public void Grab(double handValue)
        {
            if (_blocked) return;
            IsHeld = true;
            LockedDetent = -1;
            _forcedDetent = -1;
            _handOffset = _raw - handValue;
            _hand = _raw;
        }

        /// <summary>Move the hand while holding the control.</summary>
        public void MoveHand(double handValue)
        {
            if (!IsHeld) return;
            _hand = handValue + _handOffset;
        }

        public void Release()
        {
            IsHeld = false;
        }

        /// <summary>Send the released control to a detent by itself, as a click on a switch does.</summary>
        public void GoToDetent(int index)
        {
            if (IsHeld || _blocked) return;
            _forcedDetent = Math.Max(0, Math.Min(index, _settings.DetentCount - 1));
            LockedDetent = -1;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            if (IsLocked) return;

            var s = _settings;
            double accel;
            double nearest = s.Min + NearestRawIndex() * s.DetentStep;

            if (IsHeld)
            {
                double target = s.Cyclic ? _hand : Clamp(_hand, s.Min - s.DetentStep, s.Max + s.DetentStep);
                double toDetent = nearest - _raw;
                bool inNotch = Math.Abs(toDetent) <= s.DetentCapture * s.DetentStep;
                double stiffness = s.Stiffness + (inNotch ? s.DetentPull : 0);
                accel = s.Stiffness * (target - _raw) + (inNotch ? s.DetentPull * toDetent : 0)
                        - 2.0 * s.DampingRatio * Math.Sqrt(stiffness) * Velocity;
            }
            else
            {
                double target = RestTarget();
                accel = s.SnapStiffness * (target - _raw) - 2.0 * s.DampingRatio * Math.Sqrt(s.SnapStiffness) * Velocity;
            }

            // Semi-implicit Euler: stable for these stiffnesses at 60 Hz.
            double velocity = Clamp(Velocity + accel * dt, -s.MaxSpeed, s.MaxSpeed);
            double previous = _raw;
            double raw = previous + velocity * dt;

            if (!s.Cyclic && (raw <= s.Min || raw >= s.Max))
            {
                double impact = Math.Abs(velocity);
                raw = Clamp(raw, s.Min, s.Max);
                velocity = 0;
                if (impact > 0 && raw != previous) EndStopHit?.Invoke(impact);
            }

            _raw = raw;
            Velocity = velocity;
            RaiseDetentsBetween(previous, raw);

            if (!IsHeld)
            {
                double rest = RestTarget();
                if (Math.Abs(_raw - rest) <= s.LockDistance && Math.Abs(Velocity) <= s.LockSpeed)
                {
                    _raw = rest;
                    Velocity = 0;
                    if (s.Cyclic) _raw = Wrap(_raw);
                    LockedDetent = NearestDetent;
                    _forcedDetent = -1;
                    _triggerArmed = true;
                    Locked?.Invoke(LockedDetent);
                }
            }
        }

        /// <summary>Where a released control is heading, in raw (unwrapped) units.</summary>
        private double RestTarget()
        {
            int detent = _forcedDetent >= 0 ? _forcedDetent : _settings.ReturnDetent;
            if (detent < 0) return _settings.Min + NearestRawIndex() * _settings.DetentStep;
            if (!_settings.Cyclic) return _settings.DetentValue(detent);

            // Nearest raw value that wraps to that detent.
            double span = _settings.Max - _settings.Min;
            double value = _settings.DetentValue(detent);
            return value + Math.Round((_raw - value) / span) * span;
        }

        private int NearestRawIndex()
        {
            int index = (int)Math.Round((_raw - _settings.Min) / _settings.DetentStep);
            return _settings.Cyclic ? index : Math.Max(0, Math.Min(index, _settings.DetentCount - 1));
        }

        private int ToIndex(int rawIndex)
        {
            if (!_settings.Cyclic) return rawIndex;
            int count = _settings.DetentCount;
            return ((rawIndex % count) + count) % count;
        }

        /// <summary>Fires DetentPassed for every detent in (from, to]: arriving counts, leaving does not.</summary>
        private void RaiseDetentsBetween(double from, double to)
        {
            if (from == to) return;

            double a = ToDetentSpace(from);
            double b = ToDetentSpace(to);
            int last = _settings.DetentCount - 1;

            if (b > a)
            {
                for (int k = (int)Math.Floor(a) + 1; k <= (int)Math.Floor(b); k++) Passed(k, last);
            }
            else
            {
                for (int k = (int)Math.Ceiling(a) - 1; k >= (int)Math.Ceiling(b); k--) Passed(k, last);
            }
        }

        private void Passed(int rawIndex, int last)
        {
            if (!_settings.Cyclic && (rawIndex < 0 || rawIndex > last)) return;
            int index = ToIndex(rawIndex);
            DetentPassed?.Invoke(index);

            if (IsHeld && _triggerArmed && index == _settings.TriggerDetent)
            {
                _triggerArmed = false;
                Triggered?.Invoke();
            }
        }

        private double ToDetentSpace(double value)
        {
            double f = (value - _settings.Min) / _settings.DetentStep;
            double rounded = Math.Round(f);
            return Math.Abs(f - rounded) < 1e-9 ? rounded : f;
        }

        private double Wrap(double value)
        {
            double span = _settings.Max - _settings.Min;
            double w = (value - _settings.Min) % span;
            if (w < 0) w += span;
            if (span - w < 1e-9) w = 0;
            return _settings.Min + w;
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}
