using FairDawn.Presentation.Audio;
using System.Globalization;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A row of digit rings, like a combination lock, for entering numbers such as a bearing.
    /// Each ring is a cyclic <see cref="DetentControl"/> from 0 to 10; drag a ring up to count up.
    /// The drum rolls: the next digit comes up from below the window.
    /// </summary>
    public sealed class DigitRingsView : ControlView
    {
        private const int RingHeight = Drum.Height;
        private const int RingSpacing = 14;

        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Range(1, 6)] private int _rings = 3;
        [Tooltip("Drag distance per digit, in native pixels.")]
        [SerializeField, Min(2)] private float _pixelsPerDigit = 10;
        [SerializeField] private int _startValue;
        [Tooltip("Rings after the decimal point (a bearing in tenths: 4 rings, 1 decimal).")]
        [SerializeField, Min(0)] private int _decimals;

        private DetentControl[] _controls;
        private SpriteRenderer[] _windows;
        private string[] _drawnKeys;
        private int _active = -1;

        /// <summary>The number the rings show; -1 while any ring is between digits.</summary>
        public int Value
        {
            get
            {
                int value = 0;
                foreach (var ring in _controls)
                {
                    if (!ring.IsLocked) return -1;
                    value = value * 10 + ring.LockedDetent;
                }
                return value;
            }
        }

        /// <summary>The value with the decimal point applied (047.3); -1 while any ring is between digits.</summary>
        public double Number
        {
            get
            {
                int value = Value;
                return value < 0 ? -1 : value / System.Math.Pow(10, _decimals);
            }
        }

        public override bool IndicatorOn => Value >= 0;

        private void Awake()
        {
            var settings = Settings();
            _controls = new DetentControl[_rings];
            _windows = new SpriteRenderer[_rings];
            _drawnKeys = new string[_rings];

            int digits = _startValue;
            for (int i = _rings - 1; i >= 0; i--)
            {
                _controls[i] = new DetentControl(settings, digits % 10);
                digits /= 10;
                _controls[i].DetentPassed += _ => Play(ControlSounds.Tick, _tuning ? _tuning.TickVolume : 0.6f, 1.35f);
                _controls[i].Locked += _ => Play(ControlSounds.Clunk, (_tuning ? _tuning.LockVolume : 0.9f) * 0.35f, 1.8f);
                RegisterSimulation(_controls[i]);
                _windows[i] = CreateChild("Ring " + i, 1, new Vector2(RingX(i), 0));
            }

            int width = _rings * RingSpacing + 14;
            Replace(CreateChild("Plate", 0), DrawPlate(width, RingHeight + 22, width / 2, 16 + RingHeight / 2, c =>
            {
                if (_decimals <= 0 || _decimals >= _rings) return;
                // A decimal point engraved between the whole and the fractional rings, at the drums' foot.
                int x = width / 2 + Mathf.RoundToInt((RingX(_rings - _decimals - 1) + RingX(_rings - _decimals)) / 2f);
                int y = 17;
                c.Fill(x - 1, y, 2, 2, PlaceholderPalette.Engraving);
            }));
        }

        private DetentSettings Settings() => _tuning != null ? _tuning.ToSettings() : new DetentSettings
        {
            Min = 0, Max = 10, DetentStep = 1, Cyclic = true,
            Stiffness = 160, SnapStiffness = 700, DampingRatio = 0.9, MaxSpeed = 18,
            DetentPull = 400, DetentCapture = 0.2,
        };

        private float RingX(int i) => (i - (_rings - 1) / 2f) * RingSpacing;

        private int RingAt(Vector2 p)
        {
            for (int i = 0; i < _rings; i++)
                if (Mathf.Abs(p.x - RingX(i)) <= RingSpacing / 2f && Mathf.Abs(p.y) <= RingHeight / 2f + 2) return i;
            return -1;
        }

        protected override bool HitTest(Vector2 p) => RingAt(p) >= 0;

        protected override void OnPress(Vector2 p)
        {
            _active = RingAt(p);
            if (_active >= 0) _controls[_active].Grab(p.y / _pixelsPerDigit);
        }

        protected override void OnDrag(Vector2 p)
        {
            if (_active >= 0) _controls[_active].MoveHand(p.y / _pixelsPerDigit);
        }

        protected override void OnRelease(Vector2 p)
        {
            if (_active >= 0) _controls[_active].Release();
            _active = -1;
        }

        protected override void Draw()
        {
            if (_tuning != null)
            {
                var settings = _tuning.ToSettings();
                foreach (var ring in _controls) ring.Settings = settings;
            }

            for (int i = 0; i < _rings; i++)
            {
                double position = _controls[i].Position;
                bool lit = i == _active;
                string key = position.ToString("0.00", CultureInfo.InvariantCulture) + (lit ? "*" : "");
                if (key == _drawnKeys[i]) continue;
                _drawnKeys[i] = key;
                Replace(_windows[i], DrawRing(position, lit));
            }
        }

        private Sprite DrawRing(double position, bool lit)
        {
            var c = new PixelCanvas(Drum.Width, Drum.Height);
            Drum.Draw(c, 0, position, lit);
            return c.ToSprite(name + "_ring", Drum.Width / 2, Drum.Height / 2);
        }
    }
}
