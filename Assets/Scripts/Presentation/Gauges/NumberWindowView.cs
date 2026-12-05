using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>
    /// A read-only number window behind glass, like the gun house's exact bearing and elevation.
    /// One line, or two labelled lines (SET above GUN). Something else sets the text
    /// (<see cref="Show(string)"/>); the window only draws it.
    /// </summary>
    public sealed class NumberWindowView : MonoBehaviour
    {
        private const int LineHeight = 8;

        [SerializeField] private string _title = "";
        [Tooltip("Width of the glass in native pixels.")]
        [SerializeField, Min(12)] private int _width = 29;
        [Tooltip("Labels for two lines, e.g. SET and GUN. Empty = one unlabelled line.")]
        [SerializeField] private string[] _lineLabels = { };

        private PixelCanvas _glass;
        private Sprite _glassSprite;
        private Sprite _plate;
        private string _shown;

        private int Lines => Mathf.Max(1, _lineLabels.Length);
        private int GlassHeight => Lines * LineHeight + 3;

        private void Awake()
        {
            int plateWidth = Mathf.Max(_width + 10, PixelFont.Measure(_title) + 10);
            int plateHeight = GlassHeight + 20;
            var plate = PlateArt.Draw(plateWidth, plateHeight, _title);
            _plate = plate.ToSprite(name + "_plate", plateWidth / 2, 14 + GlassHeight / 2);
            CreateChild("Plate", 0).sprite = _plate;

            _glass = new PixelCanvas(_width, GlassHeight);
            _glassSprite = _glass.ToDynamicSprite(name + "_glass", _width / 2, GlassHeight / 2);
            CreateChild("Glass", 1).sprite = _glassSprite;
            Show("");
        }

        private void OnDestroy()
        {
            foreach (var sprite in new[] { _plate, _glassSprite })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        public void Show(string text) => Show(new[] { text });

        /// <summary>One value per line, top line first.</summary>
        public void Show(params string[] values)
        {
            string key = string.Join("|", values);
            if (key == _shown) return;
            _shown = key;
            _glass.Fill(0, 0, _width, GlassHeight, PlaceholderPalette.PlateDark);
            _glass.Fill(1, 1, _width - 2, GlassHeight - 2, PlaceholderPalette.WindowGlass);
            for (int i = 0; i < Lines && i < values.Length; i++)
            {
                int y = GlassHeight - (i + 1) * LineHeight;
                if (i < _lineLabels.Length) _glass.Text(3, y, _lineLabels[i], PlaceholderPalette.SeaMark);
                _glass.Text(_width - 3 - PixelFont.Measure(values[i]), y, values[i], PlaceholderPalette.WindowDigits);
            }
            _glass.WriteTo(_glassSprite.texture);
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
