using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A rotary selector knob turned by circular drag, with a named position per detent
    /// (shell type: HE, AP, ILL). Behaviour comes from <see cref="DetentControl"/>; its value
    /// is the detent index.
    /// </summary>
    public sealed class KnobView : ControlView
    {
        private const int Width = 64;
        private const int Height = 62;
        private const int KnobRadius = 11;
        private const int LabelRadius = 19;

        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Min(0)] private int _startDetent;
        [Tooltip("Rotation per unit of value, in degrees.")]
        [SerializeField, Min(1)] private float _degreesPerUnit = 60;
        [SerializeField] private string[] _positionNames = { "HE", "AP", "ILL" };

        private DetentControl _control;
        private DetentSettings _builtFor;
        private SpriteRenderer _plate;
        private SpriteRenderer _knob;
        private Sprite _knobIdle;
        private Sprite _knobLit;
        private float _lastAngle;
        private float _handAngle;
        private bool _hover;

        public DetentControl Control => _control;

        /// <summary>Name of the selected position, or empty while turning.</summary>
        public string Selected => _control.IsLocked && _control.LockedDetent < _positionNames.Length
            ? _positionNames[_control.LockedDetent] : "";

        public override bool IndicatorOn => _control != null && _control.IsLocked;

        private void Awake()
        {
            var settings = _tuning != null ? _tuning.ToSettings() : DefaultSettings(_positionNames.Length);
            _control = new DetentControl(settings, _startDetent);
            _control.DetentPassed += _ => Play(PlaceholderSounds.Tick, _tuning ? _tuning.TickVolume : 0.6f, 0.8f);
            _control.Locked += _ =>
            {
                Play(PlaceholderSounds.Clunk, (_tuning ? _tuning.LockVolume : 0.9f) * 0.7f, 1.35f);
                RaiseFlash();
            };
            _control.EndStopHit += _ => Play(PlaceholderSounds.Thud, _tuning ? _tuning.EndStopVolume : 0.8f, 1.2f);
            RegisterSimulation(_control);

            _plate = CreateChild("Plate", 0);
            _knob = CreateChild("Knob", 2);
            _knobIdle = Own(DrawKnob(false));
            _knobLit = Own(DrawKnob(true));
            RebuildPlate(settings);
        }

        public static DetentSettings DefaultSettings(int positions) => new DetentSettings
        {
            Min = 0, Max = Mathf.Max(1, positions - 1), DetentStep = 1,
            Stiffness = 160, SnapStiffness = 700, DampingRatio = 0.9, MaxSpeed = 4,
            DetentPull = 400, DetentCapture = 0.25,
        };

        private int CentreY => Height - 28;

        protected override bool HitTest(Vector2 p) => (p - new Vector2(0, 0)).sqrMagnitude <= (KnobRadius + 2) * (KnobRadius + 2);

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            _lastAngle = ClockwiseAngle(p);
            _handAngle = 0;
            _control.Grab(0);
        }

        protected override void OnDrag(Vector2 p)
        {
            if (p.sqrMagnitude < 9) return; // Too close to the centre: the angle jumps around.
            float angle = ClockwiseAngle(p);
            _handAngle += Mathf.DeltaAngle(_lastAngle, angle);
            _lastAngle = angle;
            _control.MoveHand(_handAngle / _degreesPerUnit);
        }

        protected override void OnRelease(Vector2 p) => _control.Release();

        protected override void Draw()
        {
            if (_tuning != null)
            {
                var settings = _tuning.ToSettings();
                _control.Settings = settings;
                if (settings.Min != _builtFor.Min || settings.Max != _builtFor.Max || settings.DetentStep != _builtFor.DetentStep)
                    RebuildPlate(settings);
            }

            _knob.transform.localRotation = Quaternion.Euler(0, 0, -AngleOf(_control.Position));
            _knob.sprite = _hover || _control.IsHeld ? _knobLit : _knobIdle;
        }

        private float AngleOf(double value) => (float)(value - (_builtFor.Min + _builtFor.Max) / 2) * _degreesPerUnit;

        private void RebuildPlate(DetentSettings settings)
        {
            _builtFor = settings;
            var sprite = DrawPlate(Width, Height, Width / 2, CentreY, c =>
            {
                c.Disc(Width / 2f, CentreY + 0.5f, KnobRadius + 2.5f, PlaceholderPalette.PlateDark);
                for (int i = 0; i < settings.DetentCount; i++)
                {
                    float a = AngleOf(settings.DetentValue(i)) * Mathf.Deg2Rad;
                    float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
                    c.Set(Width / 2 + Mathf.RoundToInt(sx * (KnobRadius + 4)), CentreY + Mathf.RoundToInt(sy * (KnobRadius + 4)), PlaceholderPalette.Engraving);
                    string label = i < _positionNames.Length ? _positionNames[i] : i.ToString();
                    int lx = Width / 2 + Mathf.RoundToInt(sx * LabelRadius) - PixelFont.Measure(label) / 2;
                    int ly = CentreY + Mathf.RoundToInt(sy * LabelRadius) - 2;
                    if (sy > 0.3f) ly += 2;
                    c.Text(lx, ly, label, PlaceholderPalette.Engraving);
                }
            });
            Replace(_plate, sprite);
        }

        private static Sprite DrawKnob(bool lit)
        {
            const int size = 23;
            var c = new PixelCanvas(size, size);
            c.Disc(11.5f, 11.5f, 11.5f, PlaceholderPalette.BrassDark);
            c.Disc(11.5f, 11.5f, 10f, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            c.Disc(11.5f, 11.5f, 7f, lit ? PlaceholderPalette.Brass : PlaceholderPalette.BrassDark);
            // Grip bar with the pointer at its top end.
            c.Fill(10, 3, 3, 17, PlaceholderPalette.PlateDark);
            c.Fill(11, 15, 1, 6, PlaceholderPalette.Engraving);
            return c.ToSprite(lit ? "knob_lit" : "knob", 11, 11);
        }
    }
}
