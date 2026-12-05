using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>
    /// A read-only number window behind glass, like the gun house's exact bearing and elevation.
    /// Something else sets the text (<see cref="Show"/>); the window only draws it.
    /// </summary>
    public sealed class NumberWindowView : MonoBehaviour
    {
        private const int GlassHeight = 11;

        [SerializeField] private string _title = "";
        [Tooltip("Width of the glass in native pixels.")]
        [SerializeField, Min(12)] private int _width = 29;

        private PixelCanvas _glass;
        private Sprite _glassSprite;
        private Sprite _plate;
        private string _shown;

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

        public void Show(string text)
        {
            if (text == _shown) return;
            _shown = text;
            _glass.Fill(0, 0, _width, GlassHeight, PlaceholderPalette.PlateDark);
            _glass.Fill(1, 1, _width - 2, GlassHeight - 2, PlaceholderPalette.WindowGlass);
            _glass.Text(_width - 3 - PixelFont.Measure(text), 3, text, PlaceholderPalette.WindowDigits);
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
