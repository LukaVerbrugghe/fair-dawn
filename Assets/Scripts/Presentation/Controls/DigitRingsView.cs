using System;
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
    /// The drum rolls: the next digit comes up from below the window. A ring can carry ten other
    /// symbols (the grid's column letters), and the row can end in a key (PLOT) that acts on it.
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
        [Tooltip("Per ring: ten symbols instead of the digits 0-9 (\"ABCDEFGHIJ\"); empty = digits.")]
        [SerializeField] private string[] _ringSymbols = new string[0];
        [Tooltip("Rings after which a small engraved gap separates groups (a grid reference: 1, 3).")]
        [SerializeField] private int[] _groupAfter = new int[0];
        [Tooltip("A key at the end of the row (PLOT); empty = none.")]
        [SerializeField] private string _keyLabel = "";

        private const int KeyWidth = 20;
        private const float KeyPressSeconds = 0.15f;
        private SpriteRenderer _key;
        private Sprite _keyUp, _keyHover, _keyDown;
        private bool _keyHeld;
        private float _keyDownUntil;
        private bool _hoverKey;
        private Vector2 _mouse;

        /// <summary>Raised when the key at the end of the row is pressed.</summary>
        public event Action KeyPressed;

        /// <summary>The digit (0-9) ring <paramref name="ring"/> shows, or -1 while it is between digits.</summary>
        public int Digit(int ring) => _controls[ring].IsLocked ? _controls[ring].LockedDetent : -1;

        public int Rings => _rings;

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

            int ringsWidth = Mathf.RoundToInt(RingX(_rings - 1) - RingX(0)) + RingSpacing + 14;
            bool key = !string.IsNullOrEmpty(_keyLabel);
            int width = ringsWidth + (key ? KeyWidth + 4 : 0);
            int left = ringsWidth / 2 - Mathf.RoundToInt((RingX(0) + RingX(_rings - 1)) / 2f);
            if (key)
            {
                _keyUp = Own(DrawKey(false, false));
                _keyHover = Own(DrawKey(false, true));
                _keyDown = Own(DrawKey(true, true));
                _key = CreateChild("Key", 1, new Vector2(KeyX, 0));
                _key.sprite = _keyUp;
            }
            Replace(CreateChild("Plate", 0), DrawPlate(width, RingHeight + 22, left, 16 + RingHeight / 2, c =>
            {
                foreach (int after in _groupAfter)
                {
                    if (after < 0 || after >= _rings - 1) continue;
                    int gx = left + Mathf.RoundToInt((RingX(after) + RingX(after + 1)) / 2f);
                    c.Fill(gx, 14, 1, RingHeight + 4, PlaceholderPalette.PlateDark);
                }
                if (_decimals <= 0 || _decimals >= _rings) return;
                // A decimal point engraved between the whole and the fractional rings, at the drums' foot.
                int x = left + Mathf.RoundToInt((RingX(_rings - _decimals - 1) + RingX(_rings - _decimals)) / 2f);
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

        private float RingX(int i)
        {
            float x = (i - (_rings - 1) / 2f) * RingSpacing;
            if (_groupAfter == null) return x;
            foreach (int after in _groupAfter) if (after >= 0 && after < _rings - 1 && i > after) x += GroupGap;
            return x;
        }

        private const int GroupGap = 1;

        private float KeyX => RingX(_rings - 1) + RingSpacing / 2f + 4 + KeyWidth / 2f;

        private bool OnKey(Vector2 p) => _key != null && Mathf.Abs(p.x - KeyX) <= KeyWidth / 2f && Mathf.Abs(p.y) <= RingHeight / 2f + 1;

        private int RingAt(Vector2 p)
        {
            for (int i = 0; i < _rings; i++)
                if (Mathf.Abs(p.x - RingX(i)) <= RingSpacing / 2f && Mathf.Abs(p.y) <= RingHeight / 2f + 2) return i;
            return -1;
        }

        protected override bool HitTest(Vector2 p)
        {
            _mouse = p;
            return RingAt(p) >= 0 || OnKey(p);
        }

        protected override void OnHover(bool hover) => _hoverKey = hover && OnKey(_mouse);

        protected override void OnPress(Vector2 p)
        {
            if (OnKey(p))
            {
                _keyHeld = true;
                _keyDownUntil = Time.time + KeyPressSeconds;
                Play(ControlSounds.Press, 0.7f, 0.9f);
                KeyPressed?.Invoke();
                return;
            }
            _active = RingAt(p);
            if (_active >= 0) _controls[_active].Grab(p.y / _pixelsPerDigit);
        }

        protected override void OnDrag(Vector2 p)
        {
            if (_active >= 0) _controls[_active].MoveHand(p.y / _pixelsPerDigit);
        }

        protected override void OnRelease(Vector2 p)
        {
            if (_keyHeld)
            {
                _keyHeld = false;
                Play(ControlSounds.Unpress, 0.5f, 1.1f);
            }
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

            if (_key != null)
                _key.sprite = _keyHeld || Time.time < _keyDownUntil ? _keyDown : _hoverKey ? _keyHover : _keyUp;

            for (int i = 0; i < _rings; i++)
            {
                double position = _controls[i].Position;
                bool lit = i == _active;
                string key = position.ToString("0.00", CultureInfo.InvariantCulture) + (lit ? "*" : "");
                if (key == _drawnKeys[i]) continue;
                _drawnKeys[i] = key;
                Replace(_windows[i], DrawRing(position, lit, Symbols(i)));
            }
        }

        private string Symbols(int ring) =>
            _ringSymbols != null && ring < _ringSymbols.Length && _ringSymbols[ring] != null && _ringSymbols[ring].Length == 10 ? _ringSymbols[ring] : null;

        /// <summary>A square brass key with its word on it; pressed, it sits a pixel lower and darker.</summary>
        private Sprite DrawKey(bool down, bool lit)
        {
            const int h = RingHeight;
            var c = new PixelCanvas(KeyWidth, h);
            c.Fill(0, 0, KeyWidth, h, PlaceholderPalette.Slot);
            int top = down ? h - 3 : h - 2;
            c.Fill(1, 1, KeyWidth - 2, top - 1, PlaceholderPalette.BrassDark);
            c.Fill(2, 2, KeyWidth - 4, top - 3, down ? PlaceholderPalette.Brass : lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            if (!down) c.Fill(2, top - 2, KeyWidth - 4, 1, PlaceholderPalette.BrassLight);
            c.Text((KeyWidth - PixelFont.Measure(_keyLabel)) / 2, h / 2 - 3 - (down ? 1 : 0), _keyLabel, PlaceholderPalette.Ink);
            return c.ToSprite(name + (down ? "_key_down" : lit ? "_key_lit" : "_key"), KeyWidth / 2, h / 2);
        }

        private Sprite DrawRing(double position, bool lit, string symbols)
        {
            var c = new PixelCanvas(Drum.Width, Drum.Height);
            Drum.Draw(c, 0, position, lit, symbols: symbols);
            return c.ToSprite(name + "_ring", Drum.Width / 2, Drum.Height / 2);
        }
    }
}
