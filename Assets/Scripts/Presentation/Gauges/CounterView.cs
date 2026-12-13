using System;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>
    /// A mechanical counter with rolling drums, like an odometer: the units drum turns, and each
    /// higher drum only turns while the one below it goes from 9 to 0. Used for shell stock,
    /// shells fired and cards printed.
    /// </summary>
    public sealed class CounterView : MonoBehaviour
    {
        private const int Spacing = Drum.Width + 1;

        [SerializeField] private string _title = "";
        [SerializeField, Range(1, 6)] private int _digits = 3;
        [Tooltip("How fast the drums roll to a new count, in counts per second.")]
        [SerializeField, Min(0.1f)] private float _rollSpeed = 4;
        [Tooltip("Not in use yet: a striped shutter covers the drums (a shell type still to come).")]
        [SerializeField] private bool _locked;

        private Needle _needle;
        private PixelCanvas _canvas;
        private Sprite _drums;
        private Sprite _plate;
        private string _drawnKey;

        public int Count { get; private set; }

        private void Awake()
        {
            _needle = new Needle(new NeedleSettings { Stiffness = 300, DampingRatio = 1, MaxSpeed = _rollSpeed });
            int width = _digits * Spacing - 1;
            _canvas = new PixelCanvas(width, Drum.Height);
            _drums = _canvas.ToDynamicSprite(name + "_drums", width / 2, Drum.Height / 2);

            int plateWidth = Mathf.Max(width + 12, PixelFont.Measure(_title) + 10);
            var plate = PlateArt.Draw(plateWidth, Drum.Height + 20, _title);
            _plate = plate.ToSprite(name + "_plate", plateWidth / 2, 14 + Drum.Height / 2);
            CreateChild("Plate", 0).sprite = _plate;
            CreateChild("Drums", 1).sprite = _drums;
            Redraw();
        }

        private void OnEnable() => SimulationRunner.Register(_needle);

        private void OnDisable() => SimulationRunner.Unregister(_needle);

        private void OnDestroy()
        {
            foreach (var sprite in new[] { _plate, _drums })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        /// <summary>Roll the drums to a new count.</summary>
        public void Show(int count)
        {
            Count = Math.Max(0, count);
            _needle.Target = Count;
        }

        private void LateUpdate() => Redraw();

        private void Redraw()
        {
            double v = Math.Max(0, _needle.Value);
            string key = v.ToString("0.00");
            if (key == _drawnKey) return;
            _drawnKey = key;
            if (_locked)
            {
                // A shutter with dark stripes over the window, held by two rivets.
                _canvas.Fill(0, 0, _canvas.Width, _canvas.Height, PlaceholderPalette.PlateDark);
                for (int y = 1; y < _canvas.Height - 1; y++)
                    for (int x = 1; x < _canvas.Width - 1; x++)
                        _canvas.Set(x, y, ((x + y) / 3) % 2 == 0 ? PlaceholderPalette.Plate : PlaceholderPalette.PlateDark);
                _canvas.Set(2, _canvas.Height / 2, PlaceholderPalette.PlateLight);
                _canvas.Set(_canvas.Width - 3, _canvas.Height / 2, PlaceholderPalette.PlateLight);
                _canvas.WriteTo(_drums.texture);
                return;
            }

            for (int i = 0; i < _digits; i++)
            {
                // Drum i from the right: it rolls only while everything below it shows 9.
                double scale = Math.Pow(10, i);
                double below = v % scale;
                double roll = i == 0 ? v % 10 : (Math.Floor(v / scale) + Math.Max(0, below - (scale - 1))) % 10;
                Drum.Draw(_canvas, (_digits - 1 - i) * Spacing, roll, lit: false, dark: true);
            }
            _canvas.WriteTo(_drums.texture);
        }

        private SpriteRenderer CreateChild(string childName, int order)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
