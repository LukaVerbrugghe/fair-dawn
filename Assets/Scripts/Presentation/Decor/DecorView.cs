using System.Collections.Generic;
using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Decor
{
    /// <summary>
    /// Base for room dressing that is drawn once in Awake: bulkheads, consoles, pipes, stencils.
    /// It never takes the mouse. Sprites are freed with the object.
    /// </summary>
    public abstract class DecorView : MonoBehaviour
    {
        private readonly List<Sprite> _sprites = new List<Sprite>();

        protected abstract int SortingOrder { get; }

        protected abstract PixelCanvas Paint();

        /// <summary>Pixel of the canvas that sits on this object's position.</summary>
        protected virtual Vector2Int Pivot(PixelCanvas c) => new Vector2Int(c.Width / 2, c.Height / 2);

        private void Awake()
        {
            var c = Paint();
            var pivot = Pivot(c);
            var sprite = c.ToSprite(name + "_decor", pivot.x, pivot.y);
            _sprites.Add(sprite);
            var go = new GameObject("Art");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortingOrder;
        }

        private void OnDestroy()
        {
            foreach (var sprite in _sprites)
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        /// <summary>A small, fixed hash so the dressing looks the same on every run.</summary>
        protected static int Hash(int a, int b, int seed)
        {
            unchecked
            {
                int h = seed * 374761393 + a * 668265263 + b * 2147483647;
                h = (h ^ (h >> 13)) * 1274126177;
                return h ^ (h >> 16);
            }
        }

        protected static Color32 Shade(Color32 c, int delta) => new Color32(
            (byte)Mathf.Clamp(c.r + delta, 0, 255), (byte)Mathf.Clamp(c.g + delta, 0, 255), (byte)Mathf.Clamp(c.b + delta, 0, 255), c.a);
    }
}
