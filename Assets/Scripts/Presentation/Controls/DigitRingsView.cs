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
        private const int RingWidth = 11;
        private const int RingHeight = 21;
        private const int RingSpacing = 14;
        private const int RowPx = 8;

        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Range(1, 6)] private int _rings = 3;
        [Tooltip("Drag distance per digit, in native pixels.")]
        [SerializeField, Min(2)] private float _pixelsPerDigit = 10;
        [SerializeField] private int _startValue;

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
                _controls[i].DetentPassed += _ => Play(PlaceholderSounds.Tick, _tuning ? _tuning.TickVolume : 0.6f, 1.35f);
                _controls[i].Locked += _ => Play(PlaceholderSounds.Clunk, (_tuning ? _tuning.LockVolume : 0.9f) * 0.35f, 1.8f);
                RegisterSimulation(_controls[i]);
                _windows[i] = CreateChild("Ring " + i, 1, new Vector2(RingX(i), 0));
            }

            int width = _rings * RingSpacing + 14;
            Replace(CreateChild("Plate", 0), DrawPlate(width, RingHeight + 22, width / 2, 16 + RingHeight / 2));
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
            var c = new PixelCanvas(RingWidth, RingHeight);
            c.Fill(0, 0, RingWidth, RingHeight, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, RingWidth - 2, RingHeight - 2, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Engraving);

            int centre = RingHeight / 2 - 2;
            int baseDigit = Mathf.FloorToInt((float)position);
            for (int k = baseDigit - 2; k <= baseDigit + 3; k++)
            {
                float offset = (float)(position - k) * RowPx;
                int y = centre + Mathf.RoundToInt(offset);
                int digit = ((k % 10) + 10) % 10;
                Color32 ink = Mathf.Abs(offset) < RowPx * 0.6f ? PlaceholderPalette.Slot : PlaceholderPalette.BrassDark;
                c.Text(4, y, digit.ToString(CultureInfo.InvariantCulture), ink);
            }

            // Drum curvature: shade the top and bottom rows, and keep the frame on top.
            c.Fill(1, 1, RingWidth - 2, 2, PlaceholderPalette.Brass);
            c.Fill(1, RingHeight - 3, RingWidth - 2, 2, PlaceholderPalette.Brass);
            c.Outline(0, 0, RingWidth, RingHeight, PlaceholderPalette.PlateDark);
            return c.ToSprite(name + "_ring", RingWidth / 2, RingHeight / 2);
        }
    }
}
