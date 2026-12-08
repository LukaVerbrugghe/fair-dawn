using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A rotary selector knob with a named position per detent (shell type: HE, AP, ILL).
    /// Grab the knob and point where you want it to go, click a label to send it there, or click
    /// the knob itself to step to the next position (after the last it goes back to the first).
    /// Behaviour comes from <see cref="DetentControl"/>; its value is the detent index.
    /// </summary>
    public sealed class KnobView : ControlView, ISelector
    {
        private const int Width = 64;
        private const int Height = 62;
        private const int CentreY = 34;
        private const int KnobRadius = 11;
        private const int LabelRadius = 19;
        private const float ClickPixels = 2f;

        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Min(0)] private int _startDetent;
        [Tooltip("Rotation per position, in degrees.")]
        [SerializeField, Min(1)] private float _degreesPerUnit = 60;
        [SerializeField] private string[] _positionNames = { "HE", "AP", "ILL" };
        [Tooltip("Turns the whole scale clockwise, degrees (a compass dial puts its first position, N, at the top).")]
        [SerializeField] private float _angleOffset;

        private DetentControl _control;
        private DetentSettings _builtFor;
        private SpriteRenderer _plate;
        private SpriteRenderer _knob;
        private PixelCanvas _knobCanvas;
        private Sprite _knobSprite;
        private float _drawnAngle = float.NaN;
        private bool _drawnLit;
        private int _pressedLabel = -1;
        private Vector2 _pressedAt;
        private float _dragged;
        private bool _hover;
        private bool _grabbed;

        public DetentControl Control => _control;

        public int Selection => _control != null && _control.IsLocked ? _control.LockedDetent : -1;

        /// <summary>Name of the selected position, or empty while turning.</summary>
        public string Selected => _control.IsLocked && _control.LockedDetent < _positionNames.Length
            ? _positionNames[_control.LockedDetent] : "";

        public override bool IndicatorOn => _control != null && _control.IsLocked;

        private void Awake()
        {
            var settings = _tuning != null ? _tuning.ToSettings() : DefaultSettings(_positionNames.Length);
            _control = new DetentControl(settings, _startDetent);
            _control.DetentPassed += _ => Play(ControlSounds.Tick, _tuning ? _tuning.TickVolume : 0.6f, 0.8f);
            _control.Locked += _ =>
            {
                Play(ControlSounds.Clunk, (_tuning ? _tuning.LockVolume : 0.9f) * 0.7f, 1.35f);
                RaiseFlash();
            };
            _control.EndStopHit += _ => Play(ControlSounds.Thud, _tuning ? _tuning.EndStopVolume : 0.8f, 1.2f);
            RegisterSimulation(_control);

            _plate = CreateChild("Plate", 0);
            _knob = CreateChild("Knob", 2);
            _knobCanvas = new PixelCanvas(KnobRadius * 2 + 1, KnobRadius * 2 + 1);
            DrawKnob(_knobCanvas, 0, false);
            _knobSprite = Own(_knobCanvas.ToDynamicSprite("knob", KnobRadius, KnobRadius));
            _knob.sprite = _knobSprite;
            RebuildPlate(settings);
        }

        /// <summary>A light notch and a quick knob: selecting should be fast, the click still felt.</summary>
        public static DetentSettings DefaultSettings(int positions) => new DetentSettings
        {
            Min = 0, Max = Mathf.Max(1, positions - 1), DetentStep = 1,
            Stiffness = 200, SnapStiffness = 900, DampingRatio = 0.85, MaxSpeed = 7,
            DetentPull = 150, DetentCapture = 0.2,
        };

        private float AngleOf(double value) => (float)(value - (_builtFor.Min + _builtFor.Max) / 2) * _degreesPerUnit + _angleOffset;

        private double ValueAt(Vector2 p) =>
            Mathf.DeltaAngle(0, ClockwiseAngle(p) - _angleOffset) / _degreesPerUnit + (_builtFor.Min + _builtFor.Max) / 2;

        private Vector2 LabelCentre(int i)
        {
            float a = AngleOf(_builtFor.DetentValue(i)) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * LabelRadius;
        }

        private int LabelAt(Vector2 p)
        {
            for (int i = 0; i < _builtFor.DetentCount; i++)
                if ((p - LabelCentre(i)).sqrMagnitude <= 7 * 7) return i;
            return -1;
        }

        protected override bool HitTest(Vector2 p) => p.sqrMagnitude <= (KnobRadius + 2) * (KnobRadius + 2) || LabelAt(p) >= 0;

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            _pressedAt = p;
            _dragged = 0;
            _pressedLabel = p.sqrMagnitude > (KnobRadius + 2) * (KnobRadius + 2) ? LabelAt(p) : -1;
            _grabbed = false; // grab only once the mouse moves, so a plain click can step instead
        }

        protected override void OnDrag(Vector2 p)
        {
            _dragged = Mathf.Max(_dragged, Vector2.Distance(p, _pressedAt));
            // Point at the target: the hand follows the mouse angle, without the knob jumping on grab.
            if (_pressedLabel >= 0 || p.sqrMagnitude < 9) return;
            if (!_grabbed)
            {
                if (_dragged < ClickPixels) return;
                _grabbed = true;
                _control.Grab(ValueAt(p));
            }
            _control.MoveHand(ValueAt(p));
        }

        protected override void OnRelease(Vector2 p)
        {
            if (_pressedLabel >= 0)
            {
                if (_dragged < ClickPixels * 3) _control.GoToDetent(_pressedLabel);
                _pressedLabel = -1;
                return;
            }
            if (_grabbed)
            {
                _control.Release();
                _grabbed = false;
                return;
            }
            // A click on the knob: one step on, wrapping round after the last position.
            int from = _control.IsLocked ? _control.LockedDetent : _control.NearestDetent;
            _control.GoToDetent((from + 1) % _builtFor.DetentCount);
        }

        protected override void Draw()
        {
            if (_tuning != null)
            {
                var settings = _tuning.ToSettings();
                _control.Settings = settings;
                if (settings.Min != _builtFor.Min || settings.Max != _builtFor.Max || settings.DetentStep != _builtFor.DetentStep)
                    RebuildPlate(settings);
            }

            float angle = AngleOf(_control.Position);
            bool lit = _hover || _control.IsHeld;
            if (lit != _drawnLit || float.IsNaN(_drawnAngle) || Mathf.Abs(angle - _drawnAngle) >= 0.5f)
            {
                _drawnAngle = angle;
                _drawnLit = lit;
                DrawKnob(_knobCanvas, angle, lit);
                _knobCanvas.WriteTo(_knobSprite.texture);
            }
        }

        private void RebuildPlate(DetentSettings settings)
        {
            _builtFor = settings;
            var sprite = DrawPlate(Width, Height, Width / 2, CentreY, c =>
            {
                c.Disc(Width / 2f + 0.5f, CentreY + 0.5f, KnobRadius + 2.5f, PlaceholderPalette.PlateDark);
                for (int i = 0; i < settings.DetentCount; i++)
                {
                    float a = AngleOf(settings.DetentValue(i)) * Mathf.Deg2Rad;
                    float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
                    c.Set(Width / 2 + Mathf.RoundToInt(sx * (KnobRadius + 4)), CentreY + Mathf.RoundToInt(sy * (KnobRadius + 4)), PlaceholderPalette.Engraving);
                    string label = i < _positionNames.Length ? _positionNames[i] : i.ToString();
                    Vector2 centre = LabelCentre(i);
                    int lx = Width / 2 + Mathf.RoundToInt(centre.x) - PixelFont.Measure(label) / 2;
                    int ly = CentreY + Mathf.RoundToInt(centre.y) - 2;
                    c.Text(lx, ly, label, PlaceholderPalette.Engraving);
                }
            });
            Replace(_plate, sprite);
        }

        /// <summary>Knob turned to <paramref name="angle"/> degrees clockwise, around its centre pixel.</summary>
        private static void DrawKnob(PixelCanvas c, float angle, bool lit)
        {
            const float centre = KnobRadius + 0.5f;
            c.Clear();
            c.Disc(centre, centre, KnobRadius + 0.5f, PlaceholderPalette.BrassDark);
            c.Disc(centre, centre, KnobRadius - 1f, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            c.Disc(centre, centre, KnobRadius - 4f, lit ? PlaceholderPalette.Brass : PlaceholderPalette.BrassDark);

            // Grip bar across the knob, with the pointer at one end.
            float a = angle * Mathf.Deg2Rad;
            float dx = Mathf.Sin(a), dy = Mathf.Cos(a);
            c.Line(KnobRadius - dx * 8, KnobRadius - dy * 8, KnobRadius + dx * 8, KnobRadius + dy * 8, PlaceholderPalette.PlateDark, 3);
            c.Line(KnobRadius + dx * 3, KnobRadius + dy * 3, KnobRadius + dx * 9, KnobRadius + dy * 9, PlaceholderPalette.Engraving);
        }
    }
}
