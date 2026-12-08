using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>Something that has one of a few positions chosen (a knob, a row of latching buttons).</summary>
    public interface ISelector
    {
        /// <summary>The chosen position, or -1 while none is chosen (a knob between detents).</summary>
        int Selection { get; }
    }

    /// <summary>
    /// A row of latching push buttons, like the preset keys on an old radio: pressing one drives it
    /// down with a clunk and pops the one that was down back up. Exactly one is down. Small enough
    /// for the chart's tool drawer, where a full knob does not fit.
    /// </summary>
    public sealed class LatchButtonsView : ControlView, ISelector
    {
        private const int ButtonWidth = 22;
        private const int ButtonHeight = 13;
        private const int Gap = 2;
        private const int Margin = 4;
        private const int TitleRow = 10;

        [SerializeField] private string[] _labels = { "A", "B", "C" };
        [SerializeField] private int _startSelection;

        private PixelCanvas _canvas;
        private Sprite _sprite;
        private int _selection;
        private int _hover = -1;
        private int _pressed = -1;
        private bool _dirty = true;

        public int Selection => _selection;

        private int Width => Margin * 2 + _labels.Length * ButtonWidth + (_labels.Length - 1) * Gap;
        private int Height => TitleRow + ButtonHeight + Margin + 2;

        private void Awake()
        {
            _selection = Mathf.Clamp(_startSelection, 0, Mathf.Max(0, _labels.Length - 1));
            _canvas = new PixelCanvas(Width, Height);
            _sprite = Own(_canvas.ToDynamicSprite(name + "_latch", Width / 2, Height / 2));
            CreateChild("Buttons", 1).sprite = _sprite;
        }

        protected override bool HitTest(Vector2 p) => ButtonAt(p) >= 0;

        private int ButtonAt(Vector2 p)
        {
            float x = p.x + Width / 2f - Margin, y = p.y + Height / 2f - TitleRow;
            if (y < 0 || y > ButtonHeight || x < 0) return -1;
            int i = (int)(x / (ButtonWidth + Gap));
            if (i >= _labels.Length || x - i * (ButtonWidth + Gap) > ButtonWidth) return -1;
            return i;
        }

        protected override void OnHover(bool hover)
        {
            int h = -1;
            if (hover)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                var camera = Camera.main;
                if (mouse != null && camera != null)
                {
                    Vector3 local = transform.InverseTransformPoint(camera.ScreenToWorldPoint(mouse.position.ReadValue())) * PixelCanvas.PixelsPerUnit;
                    h = ButtonAt(new Vector2(local.x, local.y));
                }
            }
            if (h != _hover) _dirty = true;
            _hover = h;
        }

        protected override void OnPress(Vector2 p)
        {
            _pressed = ButtonAt(p);
            if (_pressed < 0) return;
            _dirty = true;
            if (_pressed == _selection) { Play(ControlSounds.Tick, 0.4f, 1.3f); return; }
            _selection = _pressed;
            Play(ControlSounds.Clunk, 0.7f, 1.4f); // the old key springs up as the new one latches
            RaiseFlash();
        }

        protected override void OnDrag(Vector2 p) { }

        protected override void OnRelease(Vector2 p)
        {
            _pressed = -1;
            _dirty = true;
        }

        protected override void Draw()
        {
            if (!_dirty) return;
            _dirty = false;
            _canvas.CopyFrom(PlateArt.Draw(Width, Height, Title));
            for (int i = 0; i < _labels.Length; i++)
            {
                int x = Margin + i * (ButtonWidth + Gap), y = TitleRow;
                bool down = i == _selection || i == _pressed;
                _canvas.Fill(x, y, ButtonWidth, ButtonHeight, PlaceholderPalette.Slot);
                // A key that is up shows its lit top face and a dark front; a latched key sits low and dim.
                int lift = down ? 0 : 2;
                var face = down ? PlaceholderPalette.Brass : (i == _hover ? PlaceholderPalette.BrassLight : PlaceholderPalette.PlateLight);
                _canvas.Fill(x + 1, y + 1, ButtonWidth - 2, ButtonHeight - 2 - (down ? 1 : 0), PlaceholderPalette.PlateDark);
                _canvas.Fill(x + 1, y + 1 + lift, ButtonWidth - 2, ButtonHeight - 3 - lift, face);
                string label = _labels[i];
                _canvas.Text(x + (ButtonWidth - PixelFont.Measure(label)) / 2, y + 3 + lift / 2, label,
                    down ? PlaceholderPalette.Ink : PlaceholderPalette.Engraving);
            }
            _canvas.WriteTo(_sprite.texture);
        }
    }
}
