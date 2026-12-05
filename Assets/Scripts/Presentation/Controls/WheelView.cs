using FairDawn.Presentation.Audio;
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
        [Tooltip("Show the value in a window under the wheel (test aid; real panels read gauges).")]
        [SerializeField] private bool _showReadout = true;

        private Wheel _wheel;
        private SpriteRenderer _rim;
        private SpriteRenderer _readout;
        private PixelCanvas _rimCanvas;
        private Sprite _rimSprite;
        private float _drawnAngle = float.NaN;
        private bool _drawnLit;
        private string _readoutText;
        private float _lastAngle;
        private float _handAngle;
        private bool _hover;

        public Wheel Wheel => _wheel;

        private void Awake()
        {
            _wheel = new Wheel(_tuning != null ? _tuning.ToSettings() : new WheelSettings { Limited = true }, _startValue);
            _wheel.Ticked += _ => Play(ControlSounds.Tick, _tuning ? _tuning.TickVolume : 0.35f, 0.7f);
            _wheel.EndStopHit += speed => Play(ControlSounds.Thud,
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
            _rimCanvas = new PixelCanvas(Radius * 2 + 1, Radius * 2 + 1);
            DrawWheel(_rimCanvas, 0, false);
            _rimSprite = Own(_rimCanvas.ToDynamicSprite("wheel", Radius, Radius));
            _rim.sprite = _rimSprite;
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

            // The rotation is drawn into the texture around the exact centre pixel, rather than
            // rotating the sprite: a rotated pixel sprite wobbles around its pivot and looks loose.
            float angle = Mathf.Repeat((float)_wheel.Angle, 360f);
            bool lit = _hover || _wheel.IsHeld;
            if (lit != _drawnLit || float.IsNaN(_drawnAngle) || Mathf.Abs(Mathf.DeltaAngle(angle, _drawnAngle)) >= 0.5f)
            {
                _drawnAngle = angle;
                _drawnLit = lit;
                DrawWheel(_rimCanvas, angle, lit);
                _rimCanvas.WriteTo(_rimSprite.texture);
            }

            if (!_showReadout) return;
            string text = _wheel.Value.ToString(_format, CultureInfo.InvariantCulture);
            if (text != _readoutText)
            {
                _readoutText = text;
                Replace(_readout, DrawReadout(text, 29));
            }
        }

        /// <summary>Wheel turned clockwise by <paramref name="angle"/> degrees, around pixel (Radius, Radius).</summary>
        private static void DrawWheel(PixelCanvas c, float angle, bool lit)
        {
            const float centre = Radius + 0.5f; // the middle of the centre pixel
            Color32 rim = lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass;
            c.Clear();

            c.Ring(centre, centre, Radius - 3.5f, Radius + 0.5f, PlaceholderPalette.BrassDark);
            c.Ring(centre, centre, Radius - 2.5f, Radius - 0.5f, rim);
            for (int s = 0; s < 3; s++)
            {
                float a = (angle + s * 120f) * Mathf.Deg2Rad;
                float ex = Radius + Mathf.Sin(a) * (Radius - 2), ey = Radius + Mathf.Cos(a) * (Radius - 2);
                c.Line(Radius, Radius, ex, ey, PlaceholderPalette.BrassDark, 2);
                c.Line(Radius, Radius, ex, ey, rim);
            }
            c.Disc(centre, centre, 4.5f, PlaceholderPalette.BrassDark);
            c.Disc(centre, centre, 3f, rim);
            c.Set(Radius, Radius, PlaceholderPalette.BrassDark);

            // Crank handle on the rim, so the rotation is easy to see.
            float h = angle * Mathf.Deg2Rad;
            float hx = centre + Mathf.Sin(h) * (Radius - 1.5f), hy = centre + Mathf.Cos(h) * (Radius - 1.5f);
            c.Disc(hx, hy, 2.6f, PlaceholderPalette.PlateDark);
            c.Disc(hx, hy, 1.6f, PlaceholderPalette.Engraving);
        }
    }
}
