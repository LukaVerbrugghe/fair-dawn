using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A square industrial push button in a riveted bezel, with its own lamp (the magazine's
    /// Ready button). It acts when it bottoms out. A latching button stays in and keeps its lamp
    /// lit until pressed again or reset. Behaviour comes from <see cref="PushButton"/>.
    /// </summary>
    public sealed class ButtonView : ControlView
    {
        private const int PlateWidth = 40;
        private const int PlateHeight = 60;
        private const int ButtonY = 26;
        private const int Bezel = 21;
        private const int Cap = 13;

        [SerializeField] private bool _latching = true;
        [Tooltip("Depth per second while pressed.")]
        [SerializeField, Min(0.1f)] private float _pressSpeed = 14;
        [Tooltip("Depth per second while springing back.")]
        [SerializeField, Min(0.1f)] private float _returnSpeed = 7;
        [SerializeField, Range(0, 1)] private float _volume = 0.8f;

        private PushButton _button;
        private SpriteRenderer _cap;
        private SpriteRenderer _lamp;
        private Sprite[] _caps;
        private float _flashUntil;

        public PushButton Button => _button;

        public override bool IndicatorOn => _button != null && _button.IsOn;

        private void Awake()
        {
            _button = new PushButton(Settings());
            _button.Clicked += _ =>
            {
                Play(ControlSounds.Press, _volume);
                _flashUntil = Time.time + 0.12f;
                RaiseFlash();
            };
            _button.Returned += () => Play(ControlSounds.Unpress, _volume * 0.7f);
            RegisterSimulation(_button);

            Replace(CreateChild("Plate", 0), DrawPlate(PlateWidth, PlateHeight, PlateWidth / 2, ButtonY, c =>
            {
                // Square bezel with four screws, sunk into the plate.
                int x = (PlateWidth - Bezel) / 2, y = ButtonY - Bezel / 2;
                c.Fill(x, y, Bezel, Bezel, PlaceholderPalette.PlateDark);
                c.Fill(x + 1, y + 1, Bezel - 2, Bezel - 2, PlaceholderPalette.BrassDark);
                c.Fill(x + 3, y + 3, Bezel - 6, Bezel - 6, PlaceholderPalette.Slot);
                foreach (var (sx, sy) in new[] { (x + 1, y + 1), (x + Bezel - 2, y + 1), (x + 1, y + Bezel - 2), (x + Bezel - 2, y + Bezel - 2) })
                    c.Set(sx, sy, PlaceholderPalette.Rivet);
                // Lamp housing above the button.
                c.Fill(PlateWidth / 2 - 9, ButtonY + 13, 19, 19, PlaceholderPalette.PlateDark);
            }));
            _cap = CreateChild("Cap", 2);
            _lamp = CreateChild("Lamp", 2, new Vector2(0, 22));
            _caps = new Sprite[4];
            for (int i = 0; i < _caps.Length; i++) _caps[i] = Own(DrawCap(i));
        }

        private PushButtonSettings Settings() => new PushButtonSettings
        {
            Latching = _latching, PressSpeed = _pressSpeed, ReturnSpeed = _returnSpeed,
        };

        /// <summary>Release the latch from outside (the gun has fired).</summary>
        public void ResetLatch() => _button?.Reset();

        protected override bool HitTest(Vector2 p) => Mathf.Abs(p.x) <= Cap / 2f + 2 && Mathf.Abs(p.y) <= Cap / 2f + 2;

        protected override void OnPress(Vector2 p) => _button.Press();

        protected override void OnDrag(Vector2 p) { }

        protected override void OnRelease(Vector2 p) => _button.Release();

        protected override void Draw()
        {
            _button.Settings = Settings();
            _cap.sprite = _caps[Mathf.Clamp(Mathf.RoundToInt((float)_button.Depth * 3), 0, 3)];
            _lamp.sprite = Time.time < _flashUntil ? LampSprites.Flash : _button.IsOn ? LampSprites.On : LampSprites.Off;
        }

        /// <summary>
        /// The cap seen from the front. Up: lit top-left edge, shadow bottom-right (it stands out).
        /// Pressed in: the edges swap and the face darkens (it sits in the bezel).
        /// </summary>
        private static Sprite DrawCap(int depth)
        {
            var c = new PixelCanvas(Cap, Cap);
            bool sunk = depth >= 2;
            Color32 face = depth switch { 0 => PlaceholderPalette.BrassLight, 1 => PlaceholderPalette.Brass, 2 => PlaceholderPalette.Brass, _ => PlaceholderPalette.BrassDark };
            Color32 lightEdge = sunk ? PlaceholderPalette.BrassDark : PlaceholderPalette.Engraving;
            Color32 darkEdge = sunk ? PlaceholderPalette.Brass : PlaceholderPalette.PlateDark;

            c.Fill(0, 0, Cap, Cap, face);
            c.Fill(0, Cap - 1, Cap, 1, lightEdge);
            c.Fill(0, 0, 1, Cap, lightEdge);
            c.Fill(0, 0, Cap, 1, darkEdge);
            c.Fill(Cap - 1, 0, 1, Cap, darkEdge);
            if (depth == 0)
            {
                c.Fill(1, 1, Cap - 2, 1, PlaceholderPalette.BrassDark);
                c.Fill(Cap - 2, 1, 1, Cap - 2, PlaceholderPalette.BrassDark);
            }
            // Embossed ring in the middle of the cap.
            c.Outline(4, 4, Cap - 8, Cap - 8, sunk ? PlaceholderPalette.BrassDark : PlaceholderPalette.Brass);
            return c.ToSprite("button_cap_" + depth, Cap / 2, Cap / 2);
        }
    }
}
