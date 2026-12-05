using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// A push button with its own lamp (the magazine's Ready button). It acts when it bottoms
    /// out. A latching button stays in and keeps its lamp lit until pressed again or reset.
    /// Behaviour comes from <see cref="PushButton"/>.
    /// </summary>
    public sealed class ButtonView : ControlView
    {
        private const int PlateWidth = 40;
        private const int PlateHeight = 58;
        private const int Radius = 7;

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
                Play(PlaceholderSounds.Press, _volume);
                _flashUntil = Time.time + 0.12f;
                RaiseFlash();
            };
            _button.Returned += () => Play(PlaceholderSounds.Unpress, _volume * 0.7f);
            RegisterSimulation(_button);

            Replace(CreateChild("Plate", 0), DrawPlate(PlateWidth, PlateHeight, PlateWidth / 2, 24, c =>
            {
                c.Disc(PlateWidth / 2f, 24.5f, Radius + 2.5f, PlaceholderPalette.BrassDark);
                c.Disc(PlateWidth / 2f, 24.5f, Radius + 1f, PlaceholderPalette.Slot);
            }));
            _cap = CreateChild("Cap", 2);
            _lamp = CreateChild("Lamp", 2, new Vector2(0, 21));
            _caps = new Sprite[4];
            for (int i = 0; i < _caps.Length; i++) _caps[i] = Own(DrawCap(i));
        }

        private PushButtonSettings Settings() => new PushButtonSettings
        {
            Latching = _latching, PressSpeed = _pressSpeed, ReturnSpeed = _returnSpeed,
        };

        /// <summary>Release the latch from outside (the gun has fired).</summary>
        public void ResetLatch() => _button?.Reset();

        protected override bool HitTest(Vector2 p) => p.sqrMagnitude <= (Radius + 1) * (Radius + 1);

        protected override void OnPress(Vector2 p) => _button.Press();

        protected override void OnDrag(Vector2 p) { }

        protected override void OnRelease(Vector2 p) => _button.Release();

        protected override void Draw()
        {
            _button.Settings = Settings();
            int step = Mathf.Clamp(Mathf.RoundToInt((float)_button.Depth * 3), 0, 3);
            _cap.sprite = _caps[step];
            _lamp.sprite = Time.time < _flashUntil ? LampSprites.Flash : _button.IsOn ? LampSprites.On : LampSprites.Off;
        }

        /// <summary>The cap seen from the front: pressing it in hides its side and darkens it.</summary>
        private static Sprite DrawCap(int depth)
        {
            const int size = Radius * 2 + 1;
            var c = new PixelCanvas(size, size + 3);
            float cx = Radius + 0.5f;
            float cy = Radius + 0.5f + (3 - depth);
            if (depth < 3) c.Disc(cx, cy - 1, Radius, PlaceholderPalette.BrassDark); // side of the cap
            Color32 face = depth >= 2 ? PlaceholderPalette.Brass : PlaceholderPalette.BrassLight;
            c.Disc(cx, cy, Radius - 0.5f, face);
            c.Disc(cx, cy, Radius - 2.5f, depth >= 2 ? PlaceholderPalette.BrassDark : PlaceholderPalette.Brass);
            c.Set(Radius - 2, Mathf.RoundToInt(cy) + 2, PlaceholderPalette.Engraving);
            return c.ToSprite("button_cap_" + depth, Radius, Radius + 3);
        }
    }
}
