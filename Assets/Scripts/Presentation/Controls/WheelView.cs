using System.Globalization;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A hand wheel turned by circular drag (fine laying, corrections, wind speed). It carries
    /// momentum: flick it and let go, and it coasts. Behaviour comes from <see cref="Wheel"/>.
    /// </summary>
    public sealed class WheelView : ControlView
    {
        private const int Width = 72;
        private const int Height = 86;
        private const int Radius = 20;

        [SerializeField] private WheelTuning _tuning;
        [SerializeField] private float _startValue;
        [Tooltip("Number format of the readout, e.g. +0.00")]
        [SerializeField] private string _format = "+0.00;-0.00;0.00";

        private Wheel _wheel;
        private SpriteRenderer _rim;
        private SpriteRenderer _readout;
        private Sprite _rimIdle;
        private Sprite _rimLit;
        private string _readoutText;
        private float _lastAngle;
        private float _handAngle;
        private bool _hover;

        public Wheel Wheel => _wheel;

        private void Awake()
        {
            _wheel = new Wheel(_tuning != null ? _tuning.ToSettings() : new WheelSettings { Limited = true }, _startValue);
            _wheel.Ticked += _ => Play(PlaceholderSounds.Tick, _tuning ? _tuning.TickVolume : 0.35f, 0.7f);
            _wheel.EndStopHit += speed => Play(PlaceholderSounds.Thud,
                (_tuning ? _tuning.EndStopVolume : 0.8f) * Mathf.Clamp01((float)(speed / _wheel.Settings.MaxSpeed) + 0.3f));
            RegisterSimulation(_wheel);

            Replace(CreateChild("Plate", 0), DrawPlate(Width, Height, Width / 2, Height - 32, c =>
            {
                c.Disc(Width / 2f, Height - 32 + 0.5f, Radius + 2.5f, PlaceholderPalette.PlateDark);
                for (int a = 0; a < 360; a += 30)
                {
                    float r = a * Mathf.Deg2Rad;
                    c.Set(Width / 2 + Mathf.RoundToInt(Mathf.Sin(r) * (Radius + 4)), Height - 32 + Mathf.RoundToInt(Mathf.Cos(r) * (Radius + 4)), PlaceholderPalette.Engraving);
                }
            }));
            _rim = CreateChild("Wheel", 2);
            _readout = CreateChild("Readout", 1, new Vector2(0, -Radius - 14));
            _rimIdle = Own(DrawWheel(false));
            _rimLit = Own(DrawWheel(true));
        }

        protected override bool HitTest(Vector2 p) => p.sqrMagnitude <= (Radius + 2) * (Radius + 2);

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            _lastAngle = ClockwiseAngle(p);
            _handAngle = 0;
            _wheel.Grab(0);
        }

        protected override void OnDrag(Vector2 p)
        {
            if (p.sqrMagnitude < 16) return; // Near the hub the angle jumps around.
            float angle = ClockwiseAngle(p);
            _handAngle += Mathf.DeltaAngle(_lastAngle, angle);
            _lastAngle = angle;
            _wheel.MoveHand(_handAngle);
        }

        protected override void OnRelease(Vector2 p) => _wheel.Release();

        protected override void Draw()
        {
            if (_tuning != null) _wheel.Settings = _tuning.ToSettings();

            _rim.transform.localRotation = Quaternion.Euler(0, 0, -(float)_wheel.Angle);
            _rim.sprite = _hover || _wheel.IsHeld ? _rimLit : _rimIdle;

            string text = _wheel.Value.ToString(_format, CultureInfo.InvariantCulture);
            if (text != _readoutText)
            {
                _readoutText = text;
                Replace(_readout, DrawReadout(text, 29));
            }
        }

        private static Sprite DrawWheel(bool lit)
        {
            const int size = Radius * 2 + 1;
            const float c0 = Radius + 0.5f;
            var c = new PixelCanvas(size, size);
            Color32 rim = lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass;

            c.Disc(c0, c0, Radius + 0.5f, PlaceholderPalette.BrassDark);
            c.Disc(c0, c0, Radius - 0.5f, rim);
            c.Disc(c0, c0, Radius - 3.5f, PlaceholderPalette.Clear);
            for (int s = 0; s < 3; s++)
            {
                float a = s * 120f * Mathf.Deg2Rad;
                for (float r = 3; r < Radius - 2; r += 0.5f)
                {
                    int x = Mathf.RoundToInt(c0 - 0.5f + Mathf.Sin(a) * r);
                    int y = Mathf.RoundToInt(c0 - 0.5f + Mathf.Cos(a) * r);
                    c.Set(x, y, PlaceholderPalette.BrassDark);
                    c.Set(x + 1, y, rim);
                }
            }
            c.Disc(c0, c0, 4.5f, PlaceholderPalette.BrassDark);
            c.Disc(c0, c0, 3f, rim);
            // Crank handle on the rim, so the rotation is easy to see.
            c.Disc(c0, size - 3.5f, 2.6f, PlaceholderPalette.PlateDark);
            c.Disc(c0, size - 3.5f, 1.6f, PlaceholderPalette.Engraving);
            return c.ToSprite(lit ? "wheel_lit" : "wheel", Radius, Radius);
        }
    }
}
