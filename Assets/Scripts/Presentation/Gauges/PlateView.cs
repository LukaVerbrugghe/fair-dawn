using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>A plain riveted plate with an engraved title, for lamps and small parts to sit on.</summary>
    public sealed class PlateView : MonoBehaviour
    {
        [SerializeField] private string _title = "";
        [SerializeField, Min(8)] private int _width = 30;
        [SerializeField, Min(8)] private int _height = 26;

        private Sprite _sprite;

        private void Awake()
        {
            var go = new GameObject("Plate");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 0;
            _sprite = PlateArt.Draw(_width, _height, _title).ToSprite(name + "_plate", _width / 2, _height / 2);
            renderer.sprite = _sprite;
        }

        private void OnDestroy()
        {
            if (_sprite != null) { Destroy(_sprite.texture); Destroy(_sprite); }
        }
    }
}
