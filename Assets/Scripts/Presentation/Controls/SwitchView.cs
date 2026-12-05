using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A two-position control: a toggle switch (LOW / HIGH trajectory) or the hinged safety cover
    /// over the fire lever. Drag it, or click to flip it. It is a <see cref="DetentControl"/> with
    /// two detents and a wide, strong notch, so it snaps over centre.
    /// </summary>
    public sealed class SwitchView : ControlView
    {
        public enum Style { Toggle, Cover }

        private const int PlateWidth = 44;
        private const int PlateHeight = 60;
        private const int NutY = 33;
        private const float ClickPixels = 2f;

        [SerializeField] private Style _style = Style.Toggle;
        [SerializeField] private DetentTuning _tuning;
        [SerializeField, Range(0, 1)] private int _startDetent;
        [Tooltip("Names of position 0 (down) and 1 (up).")]
        [SerializeField] private string _downName = "LOW";
        [SerializeField] private string _upName = "HIGH";
        [Tooltip("Drag distance from one position to the other, in native pixels.")]
        [SerializeField, Min(2)] private float _throwPixels = 14;

        private DetentControl _control;
        private SpriteRenderer _part;
        private Sprite _idle;
        private Sprite _lit;
        private Vector2 _pressedAt;
        private float _dragged;
        private bool _hover;
        private float _nudgeUntil;

        public DetentControl Control => _control;

        /// <summary>Locked in the up position (HIGH, or cover open).</summary>
        public bool IsOpen => _control != null && _control.IsLocked && _control.LockedDetent == 1;

        public override bool IndicatorOn => IsOpen;

        private void Awake()
        {
            _control = new DetentControl(_tuning != null ? _tuning.ToSettings() : DefaultSettings(), _startDetent);
            _control.Locked += _ =>
            {
                Play(_style == Style.Cover ? ControlSounds.Clunk : ControlSounds.Clack,
                    _tuning ? _tuning.LockVolume : 0.9f, _style == Style.Cover ? 1.5f : 1f);
                RaiseFlash();
            };
            RegisterSimulation(_control);

            if (_style == Style.Toggle)
            {
                Replace(CreateChild("Plate", 0), DrawPlate(PlateWidth, PlateHeight, PlateWidth / 2, NutY, c =>
                {
                    c.Text((PlateWidth - PixelFont.Measure(_upName)) / 2, PlateHeight - 10, _upName, PlaceholderPalette.Engraving);
                    c.Text((PlateWidth - PixelFont.Measure(_downName)) / 2, 13, _downName, PlaceholderPalette.Engraving);
                    c.Disc(PlateWidth / 2f, NutY + 0.5f, 5.5f, PlaceholderPalette.BrassDark);
                    c.Disc(PlateWidth / 2f, NutY + 0.5f, 4f, PlaceholderPalette.Brass);
                    c.Disc(PlateWidth / 2f, NutY + 0.5f, 2f, PlaceholderPalette.Slot);
                }));
                _part = CreateChild("Bat", 2);
                _idle = Own(DrawBat(false));
                _lit = Own(DrawBat(true));
            }
            else
            {
                _part = CreateChild("Flap", 5);
                _idle = Own(DrawFlap(false));
                _lit = Own(DrawFlap(true));
            }
        }

        public static DetentSettings DefaultSettings() => new DetentSettings
        {
            Min = 0, Max = 1, DetentStep = 1,
            Stiffness = 160, SnapStiffness = 900, DampingRatio = 0.75, MaxSpeed = 12,
            DetentPull = 260, DetentCapture = 0.4,
        };

        protected override int Priority => _style == Style.Cover ? 10 : 0;

        /// <summary>A short jolt, when something knocks against the cover.</summary>
        public void Nudge() => _nudgeUntil = Time.time + 0.25f;

        protected override bool HitTest(Vector2 p)
        {
            float pos = (float)_control.Position;
            if (_style == Style.Toggle) return Mathf.Abs(p.x) <= 7 && Mathf.Abs(p.y) <= 13;
            // The flap hangs from a hinge at the origin: closed it covers 18 px below it, open only 5.
            float height = Mathf.Lerp(18, 5, pos);
            return Mathf.Abs(p.x) <= 16 && p.y <= 1 && p.y >= -height;
        }

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            _pressedAt = p;
            _dragged = 0;
            _control.Grab(p.y / _throwPixels);
        }

        protected override void OnDrag(Vector2 p)
        {
            // Pulling down on a closed cover is trying to pull the lever under it: knock, don't open.
            if (_style == Style.Cover && _control.NearestDetent == 0 && p.y < _pressedAt.y - 4 && Time.time >= _nudgeUntil)
            {
                Play(ControlSounds.Rattle, _tuning ? _tuning.EndStopVolume : 0.8f);
                Nudge();
            }
            _dragged = Mathf.Max(_dragged, Vector2.Distance(p, _pressedAt));
            _control.MoveHand(p.y / _throwPixels);
        }

        protected override void OnRelease(Vector2 p)
        {
            bool click = _dragged < ClickPixels;
            int from = _control.NearestDetent;
            _control.Release();
            if (click) _control.GoToDetent(1 - from);
        }

        protected override void Draw()
        {
            if (_tuning != null) _control.Settings = _tuning.ToSettings();
            float pos = (float)_control.Position;
            _part.sprite = _hover || _control.IsHeld ? _lit : _idle;

            if (_style == Style.Toggle)
            {
                // The bat pivots on the nut and swings through the face of the panel: seen from the
                // front it shortens, passes the nut and grows on the other side.
                _part.transform.localScale = new Vector3(1, Mathf.Lerp(-1f, 1f, pos), 1);
            }
            else
            {
                // The flap folds up around its hinge: squash it towards the top edge.
                _part.transform.localScale = new Vector3(1, Mathf.Lerp(1f, 0.25f, pos), 1);
                bool jolt = Time.time < _nudgeUntil && Mathf.Repeat(Time.time * 30f, 2f) < 1f;
                _part.transform.localPosition = ToLocal(new Vector2(0, jolt ? 1 : 0));
                if (Time.time < _nudgeUntil) _part.sprite = _lit;
            }
        }

        private static Sprite DrawBat(bool lit)
        {
            const int w = 5, h = 11;
            var c = new PixelCanvas(w, h);
            c.Fill(1, 0, 3, h, PlaceholderPalette.BrassDark);
            c.Fill(0, h - 4, w, 4, PlaceholderPalette.BrassDark);
            c.Fill(1, h - 3, 3, 2, lit ? PlaceholderPalette.Engraving : PlaceholderPalette.BrassLight);
            c.Fill(2, 1, 1, h - 5, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            return c.ToSprite(lit ? "switch_bat_lit" : "switch_bat", 2, 0); // pivot at the nut
        }

        /// <summary>
        /// The guard over the fire lever: hazard-striped rim, a red lid that says LIFT with an
        /// arrow, and a hinge along the top, so it reads as a cover and not as the handle.
        /// </summary>
        private static Sprite DrawFlap(bool lit)
        {
            const int w = 32, h = 18;
            var c = new PixelCanvas(w, h);
            Color32 stripe = lit ? PlaceholderPalette.HazardLight : PlaceholderPalette.Hazard;
            // Hazard rim: diagonal yellow and black bands.
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    c.Set(x, y, ((x + y) / 3) % 2 == 0 ? stripe : PlaceholderPalette.Slot);
            // Red lid inside the rim.
            c.Fill(3, 3, w - 6, h - 7, PlaceholderPalette.RedDark);
            c.Fill(4, 4, w - 8, h - 9, lit ? PlaceholderPalette.RedLight : PlaceholderPalette.Red);
            c.Text(5, 6, "LIFT", PlaceholderPalette.Engraving);
            // Up arrow next to the text.
            int ax = 24;
            c.Fill(ax, 5, 1, 6, PlaceholderPalette.Engraving);
            c.Fill(ax - 2, 9, 5, 1, PlaceholderPalette.Engraving);
            c.Fill(ax - 1, 10, 3, 1, PlaceholderPalette.Engraving);
            c.Set(ax, 11, PlaceholderPalette.Engraving);
            // Hinge along the top edge, with knuckles.
            c.Fill(0, h - 3, w, 3, PlaceholderPalette.BrassDark);
            c.Fill(1, h - 2, w - 2, 1, PlaceholderPalette.Brass);
            for (int x = 3; x < w - 2; x += 7) c.Fill(x, h - 3, 3, 3, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            return c.ToSprite(lit ? "cover_lit" : "cover", w / 2, h); // pivot on the hinge (top edge)
        }
    }
}
