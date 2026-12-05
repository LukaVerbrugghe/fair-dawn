using FairDawn.Presentation.Audio;
using System.Globalization;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A straight lever moved by vertical drag: the gun's elevation lever, the print lever and
    /// the fire lever. Behaviour comes from <see cref="DetentControl"/>; a spring-return tuning
    /// (return and trigger detent) turns it into a print or fire lever.
    /// </summary>
    public sealed class LeverView : ControlView
    {
        public enum LabelMode { Numbers, None }
        public enum ReadoutMode { Value, TriggerCount, None }
        public enum HandleStyle { Brass, Red }
        public enum TriggerSound { None, Print, Fire }

        private const int TrackMarginPx = 10;
        private const int TitleRowPx = 10;

        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Min(0)] private int _startDetent;
        [Tooltip("Pixels per unit along the track.")]
        [SerializeField, Min(1)] private int _pixelsPerUnit = 4;
        [SerializeField] private LabelMode _labels = LabelMode.Numbers;
        [SerializeField] private ReadoutMode _readout = ReadoutMode.Value;
        [SerializeField] private HandleStyle _handleStyle = HandleStyle.Brass;
        [SerializeField] private TriggerSound _triggerSound = TriggerSound.None;
        [Tooltip("Optional: the lever is blocked while this cover is closed.")]
        [SerializeField] private SwitchView _safetyCover;
        [Tooltip("Optional: a latching button that is released when this lever triggers (fire resets Ready).")]
        [SerializeField] private ButtonView _resetOnTrigger;

        private DetentControl _control;
        private DetentSettings _builtFor;
        private int _triggerCount;
        private bool _hover;
        private float _rattleUntil;

        private SpriteRenderer _plate;
        private SpriteRenderer _handle;
        private SpriteRenderer _readoutRenderer;
        private Sprite _handleIdle;
        private Sprite _handleLit;
        private string _readoutText;

        public DetentControl Control => _control;

        /// <summary>How often this lever has triggered (cards printed, shots fired).</summary>
        public int TriggerCount => _triggerCount;

        /// <summary>A normal lever lights its lamp when locked in a notch; a spring-return lever only flashes.</summary>
        public override bool IndicatorOn => _control != null && _control.Settings.ReturnDetent < 0 && _control.IsLocked;

        private void Awake()
        {
            var settings = _tuning != null ? _tuning.ToSettings() : new DetentSettings();
            _control = new DetentControl(settings, _startDetent);
            _control.DetentPassed += _ => Play(ControlSounds.Tick, Volume(t => t.TickVolume, 0.6f));
            _control.Locked += _ =>
            {
                Play(ControlSounds.Clunk, Volume(t => t.LockVolume, 0.9f) * (_control.Settings.ReturnDetent >= 0 ? 0.6f : 1f));
                if (_control.Settings.ReturnDetent < 0) RaiseFlash();
            };
            _control.EndStopHit += speed => Play(ControlSounds.Thud,
                Volume(t => t.EndStopVolume, 0.8f) * Mathf.Clamp01((float)(speed / _control.Settings.MaxSpeed) + 0.2f));
            _control.Triggered += OnTriggered;
            RegisterSimulation(_control);

            _plate = CreateChild("Plate", 0);
            _readoutRenderer = CreateChild("Readout", 1);
            _handle = CreateChild("Handle", 3);
            _handleIdle = Own(DrawHandle(false));
            _handleLit = Own(DrawHandle(true));
            RebuildPlate(settings);
        }

        private void OnTriggered()
        {
            _triggerCount++;
            RaiseFlash();
            if (_triggerSound == TriggerSound.Print) Play(ControlSounds.Print, Volume(t => t.TriggerVolume, 1f));
            if (_triggerSound == TriggerSound.Fire) Play(ControlSounds.Fire, Volume(t => t.TriggerVolume, 1f));
            if (_resetOnTrigger != null) _resetOnTrigger.ResetLatch();
        }

        private float Volume(System.Func<DetentTuning, float> pick, float fallback) => _tuning != null ? pick(_tuning) : fallback;

        protected override bool HitTest(Vector2 p) =>
            Mathf.Abs(p.x) <= 15 && Mathf.Abs(p.y - ValueToPixel(_control.Position)) <= 8;

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            if (_safetyCover != null) _control.Blocked = !_safetyCover.IsOpen;
            if (_control.Blocked)
            {
                // Locked behind the cover: the lever knocks against it, so the player sees why.
                Play(ControlSounds.Rattle, Volume(t => t.EndStopVolume, 0.8f));
                _rattleUntil = Time.time + 0.25f;
                if (_safetyCover != null) _safetyCover.Nudge();
                return;
            }
            _control.Grab(PixelToValue(p.y));
        }

        protected override void OnDrag(Vector2 p) => _control.MoveHand(PixelToValue(p.y));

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

            if (_safetyCover != null) _control.Blocked = !_safetyCover.IsOpen;

            float shake = Time.time < _rattleUntil ? (Mathf.Repeat(Time.time * 30f, 2f) < 1f ? -1f : 1f) : 0f;
            _handle.transform.localPosition = ToLocal(new Vector2(0, ValueToPixel(_control.Position) + shake));
            _handle.sprite = (_control.IsHeld || _hover) && !_control.Blocked ? _handleLit : _handleIdle;

            if (_readout == ReadoutMode.None) return;
            string text = _readout == ReadoutMode.Value
                ? _control.Position.ToString("0.0", CultureInfo.InvariantCulture)
                : _triggerCount.ToString(CultureInfo.InvariantCulture);
            if (text != _readoutText)
            {
                _readoutText = text;
                Replace(_readoutRenderer, DrawReadout(text, 25));
            }
        }

        // --- Geometry (native pixels, origin = centre of the track) ---

        private int TrackLengthPx => Mathf.RoundToInt((float)(_builtFor.Max - _builtFor.Min) * _pixelsPerUnit);

        private float ValueToPixel(double value) => (float)(value - _builtFor.Min) * _pixelsPerUnit - TrackLengthPx / 2f;

        private double PixelToValue(float pixel) => (pixel + TrackLengthPx / 2f) / _pixelsPerUnit + _builtFor.Min;

        // --- Placeholder art ---

        private void RebuildPlate(DetentSettings settings)
        {
            _builtFor = settings;
            int track = TrackLengthPx;
            int left = _labels == LabelMode.Numbers ? 30 : 18;
            int right = _readout == ReadoutMode.None ? 18 : 46;
            int width = left + right;
            int height = track + TrackMarginPx * 2 + TitleRowPx;
            int cx = left;
            int bottom = TrackMarginPx + TitleRowPx;

            var sprite = DrawPlate(width, height, cx, bottom + track / 2, c =>
            {
                c.Fill(cx - 2, bottom - 3, 4, track + 6, PlaceholderPalette.Slot);
                c.Fill(cx + 2, bottom - 3, 1, track + 6, PlaceholderPalette.PlateLight);

                for (int i = 0; i < settings.DetentCount; i++)
                {
                    double value = settings.DetentValue(i);
                    int y = bottom + Mathf.RoundToInt((float)(value - settings.Min) * _pixelsPerUnit);
                    c.Fill(cx - 12, y, 7, 1, PlaceholderPalette.Engraving);
                    if (_labels == LabelMode.Numbers)
                    {
                        string label = value.ToString("0.##", CultureInfo.InvariantCulture);
                        c.Text(cx - 15 - PixelFont.Measure(label), y - 2, label, PlaceholderPalette.Engraving);
                    }
                }
            });
            Replace(_plate, sprite);
            _readoutRenderer.transform.localPosition = ToLocal(new Vector2(28, 0));
        }

        private Sprite DrawHandle(bool lit)
        {
            const int w = 26, h = 9;
            bool red = _handleStyle == HandleStyle.Red;
            Color32 dark = red ? PlaceholderPalette.RedDark : PlaceholderPalette.BrassDark;
            Color32 light = red ? PlaceholderPalette.RedLight : PlaceholderPalette.BrassLight;
            Color32 body = lit ? light : red ? PlaceholderPalette.Red : PlaceholderPalette.Brass;

            var c = new PixelCanvas(w, h);
            c.Fill(1, 0, w - 2, h, dark);
            c.Fill(1, 1, w - 2, h - 2, body);
            c.Fill(2, h - 2, w - 4, 1, light);
            for (int x = 5; x < w - 5; x += 3) c.Fill(x, 2, 1, h - 4, dark);
            c.Set(0, h / 2, dark);
            c.Set(w - 1, h / 2, dark);
            return c.ToSprite(lit ? "lever_handle_lit" : "lever_handle", w / 2, h / 2);
        }
    }
}
