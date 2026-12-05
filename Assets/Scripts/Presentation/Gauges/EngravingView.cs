using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>A few lines of engraved text, centred on the object (instructions on a plate).</summary>
    public sealed class EngravingView : MonoBehaviour
    {
        private const int LineHeight = 8;

        [SerializeField] private string[] _lines = { };

        private Sprite _sprite;

        private void Awake()
        {
            int width = 1;
            foreach (var line in _lines) width = Mathf.Max(width, PixelFont.Measure(line) + 2);
            int height = Mathf.Max(1, _lines.Length * LineHeight);
            var c = new PixelCanvas(width, height);
            for (int i = 0; i < _lines.Length; i++)
                c.Text(1, height - (i + 1) * LineHeight + 2, _lines[i], PlaceholderPalette.Engraving);
            _sprite = c.ToSprite(name + "_engraving", width / 2, height / 2);
            var renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 1;
            renderer.sprite = _sprite;
        }

        private void OnDestroy()
        {
            if (_sprite != null) { Destroy(_sprite.texture); Destroy(_sprite); }
        }
    }
}
