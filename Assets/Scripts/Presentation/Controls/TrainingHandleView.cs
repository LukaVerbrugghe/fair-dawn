using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// The coarse bearing control in the gun house: a crank handle on a round scale that goes all
    /// the way round, with a notch every few degrees. Grab it and point where the gun should go;
    /// it follows the mouse round the dial and drops into the nearest notch when released.
    /// Behaviour comes from a cyclic <see cref="DetentControl"/> counted in notches.
    /// </summary>
    public sealed class TrainingHandleView : ControlView
    {
        private const int Radius = 34;
        private const int Width = Radius * 2 + 10;
        private const int Height = Radius * 2 + 20;
        private const int CentreY = Height - 5 - Radius - 1;
        private const int ArmLength = 22;
        private const float ClickPixels = 2f;

        [SerializeField] private DetentTuning _tuning;
        [Tooltip("Degrees per notch.")]
        [SerializeField, Min(1)] private int _degreesPerNotch = 10;
        [Tooltip("A number on the scale every this many degrees, written in tens (3 = 30).")]
        [SerializeField, Min(1)] private int _labelEvery = 30;
        [SerializeField, Min(0)] private int _startNotch;

        private DetentControl _control;
        private SpriteRenderer _handle;
        private PixelCanvas _handleCanvas;
        private Sprite _handleSprite;
        private float _drawnAngle = float.NaN;
        private bool _drawnLit;
        private bool _hover;
        private float _lastAngle;
        private double _hand;
        private Vector2 _pressedAt;
        private float _dragged;

        public DetentControl Control => _control;

        /// <summary>Where the handle points, in degrees (follows it between notches too).</summary>
        public double Degrees => _control.Position * _degreesPerNotch;

        public override bool IndicatorOn => _control != null && _control.IsLocked;

        private int Notches => 360 / _degreesPerNotch;

        private void Awake()
        {
            var settings = _tuning != null ? _tuning.ToSettings() : DefaultSettings(Notches);
            _control = new DetentControl(settings, _startNotch);
            _control.DetentPassed += _ => Play(ControlSounds.Tick, _tuning ? _tuning.TickVolume : 0.6f, 0.75f);
            _control.Locked += _ =>
            {
                Play(ControlSounds.Clunk, _tuning ? _tuning.LockVolume : 0.9f, 1.1f);
                RaiseFlash();
            };
            RegisterSimulation(_control);

            Replace(CreateChild("Plate", 0), DrawPlate(Width, Height, Width / 2, CentreY, DrawScale));
            _handle = CreateChild("Handle", 2);
            _handleCanvas = new PixelCanvas(Radius * 2 + 1, Radius * 2 + 1);
            _handleSprite = Own(_handleCanvas.ToDynamicSprite("training_handle", Radius, Radius));
            _handle.sprite = _handleSprite;
        }

        /// <summary>Heavy and notchy like the elevation lever, but a little quicker: it has further to go.</summary>
        public static DetentSettings DefaultSettings(int notches) => new DetentSettings
        {
            Min = 0, Max = notches, DetentStep = 1, Cyclic = true,
            Stiffness = 260, SnapStiffness = 900, DampingRatio = 0.9, MaxSpeed = 12,
            DetentPull = 550, DetentCapture = 0.2,
        };

        protected override bool HitTest(Vector2 p) => p.sqrMagnitude <= (Radius + 2) * (Radius + 2);

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            _pressedAt = p;
            _dragged = 0;
            _lastAngle = ClockwiseAngle(p);
            // Point to select: the hand starts where the mouse points, the short way round from the
            // handle, so grabbing anywhere on the dial sends the handle there.
            double position = _control.Position;
            _hand = position + Mathf.DeltaAngle((float)(position * _degreesPerNotch), _lastAngle) / _degreesPerNotch;
            _control.Grab(_hand);
        }

        protected override void OnDrag(Vector2 p)
        {
            _dragged = Mathf.Max(_dragged, Vector2.Distance(p, _pressedAt));
            if (p.sqrMagnitude < 25) return; // near the hub the angle jumps around
            float angle = ClockwiseAngle(p);
            _hand += Mathf.DeltaAngle(_lastAngle, angle) / _degreesPerNotch;
            _lastAngle = angle;
            _control.MoveHand(_hand);
        }

        protected override void OnRelease(Vector2 p)
        {
            _control.Release();
            // A plain click on the scale sends the handle to the notch under the mouse.
            if (_dragged < ClickPixels && p.sqrMagnitude >= 25)
                _control.GoToDetent(Mathf.RoundToInt(Mathf.Repeat(ClockwiseAngle(p), 360f) / _degreesPerNotch) % Notches);
        }

        protected override void Draw()
        {
            if (_tuning != null) _control.Settings = _tuning.ToSettings();
            float angle = Mathf.Repeat((float)Degrees, 360f);
            bool lit = _hover || _control.IsHeld;
            if (lit == _drawnLit && !float.IsNaN(_drawnAngle) && Mathf.Abs(Mathf.DeltaAngle(angle, _drawnAngle)) < 0.5f) return;
            _drawnAngle = angle;
            _drawnLit = lit;
            DrawHandle(angle, lit);
            _handleCanvas.WriteTo(_handleSprite.texture);
        }

        private void DrawScale(PixelCanvas c)
        {
            float cx = Width / 2 + 0.5f, cy = CentreY + 0.5f;
            c.Disc(cx, cy, Radius + 0.5f, PlaceholderPalette.PlateDark);
            c.Disc(cx, cy, Radius - 0.5f, PlaceholderPalette.Plate);
            for (int notch = 0; notch < Notches; notch++)
            {
                int degrees = notch * _degreesPerNotch;
                float a = degrees * Mathf.Deg2Rad;
                float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
                bool major = degrees % _labelEvery == 0;
                float inner = major ? Radius - 5 : Radius - 3;
                c.Line(cx - 0.5f + sx * inner, cy - 0.5f + sy * inner, cx - 0.5f + sx * (Radius - 1), cy - 0.5f + sy * (Radius - 1),
                    major ? PlaceholderPalette.Engraving : PlaceholderPalette.PlateLight);
                if (!major) continue;
                string label = (degrees / 10).ToString();
                float lr = Radius - 11;
                int lx = Mathf.RoundToInt(cx + sx * lr - PixelFont.Measure(label) / 2f - 0.5f);
                int ly = Mathf.RoundToInt(cy + sy * lr - 3f);
                c.Text(lx, ly, label, PlaceholderPalette.Engraving);
            }
        }

        /// <summary>A heavy crank arm from the hub to a knob near the scale, pointing at the bearing.</summary>
        private void DrawHandle(float angle, bool lit)
        {
            var c = _handleCanvas;
            const float centre = Radius + 0.5f;
            c.Clear();
            float a = angle * Mathf.Deg2Rad;
            float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
            Color32 body = lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass;

            c.Line(Radius - sx * 6, Radius - sy * 6, Radius + sx * ArmLength, Radius + sy * ArmLength, PlaceholderPalette.BrassDark, 4);
            c.Line(Radius - sx * 5, Radius - sy * 5, Radius + sx * (ArmLength - 1), Radius + sy * (ArmLength - 1), body, 2);
            // Pointer tip reaching into the scale.
            c.Line(Radius + sx * ArmLength, Radius + sy * ArmLength, Radius + sx * (Radius - 4), Radius + sy * (Radius - 4), PlaceholderPalette.Engraving);
            c.Disc(centre, centre, 6.5f, PlaceholderPalette.BrassDark);
            c.Disc(centre, centre, 5f, body);
            c.Disc(centre, centre, 2f, PlaceholderPalette.BrassDark);
            // Crank knob on the arm.
            float kx = centre + sx * (ArmLength - 4), ky = centre + sy * (ArmLength - 4);
            c.Disc(kx, ky, 3.5f, PlaceholderPalette.PlateDark);
            c.Disc(kx, ky, 2.5f, lit ? PlaceholderPalette.Engraving : PlaceholderPalette.BrassLight);
        }
    }
}
