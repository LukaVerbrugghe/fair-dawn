using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// A mechanical push button. It acts when it bottoms out, not when the finger touches it,
    /// so a short tap still has travel. A latching button toggles <see cref="IsOn"/> per press.
    /// </summary>
    public sealed class PushButton : ITickable
    {
        private PushButtonSettings _settings;
        private bool _armed = true;
        private bool _returning;

        public PushButton(PushButtonSettings settings)
        {
            Settings = settings;
        }

        /// <summary>The button bottomed out. Argument: the new <see cref="IsOn"/> state.</summary>
        public event Action<bool> Clicked;

        /// <summary>The released button came back to rest (fully up, or at the latch).</summary>
        public event Action Returned;

        public PushButtonSettings Settings
        {
            get => _settings;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                value.Validate();
                _settings = value;
            }
        }

        public double Depth { get; private set; }
        public bool IsPressed { get; private set; }

        /// <summary>Latched state. Always false for a momentary button.</summary>
        public bool IsOn { get; private set; }

        public void Press() => IsPressed = true;

        public void Release() => IsPressed = false;

        /// <summary>Unlatch from outside, for example when the gun has fired and the Ready lamp resets.</summary>
        public void Reset()
        {
            if (!IsOn) return;
            IsOn = false;
            _returning = true;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            var s = _settings;
            if (IsPressed)
            {
                Depth = Math.Min(1, Depth + s.PressSpeed * dt);
                if (Depth >= 1 && _armed)
                {
                    _armed = false;
                    if (s.Latching) IsOn = !IsOn;
                    _returning = true;
                    Clicked?.Invoke(IsOn);
                }
                return;
            }

            _armed = true;
            double rest = s.Latching && IsOn ? s.LatchDepth : 0;
            Depth = Depth > rest ? Math.Max(rest, Depth - s.ReturnSpeed * dt) : rest;
            if (_returning && Depth <= rest)
            {
                _returning = false;
                Returned?.Invoke();
            }
        }
    }
}
