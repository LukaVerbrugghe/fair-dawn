using System.Globalization;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using UnityEngine;

namespace FairDawn.Presentation.Chart
{
    /// <summary>
    /// Step 1 only: a small north-up chart next to the gun house showing our ship, the target,
    /// shells in flight and every splash, so a shot can be judged. The real gridded chart on the
    /// command post replaces it in step 0 and step 4.
    /// </summary>
    public sealed class TestChartView : MonoBehaviour
    {
        [SerializeField, Min(40)] private int _width = 124;
        [SerializeField, Min(40)] private int _height = 196;
        [Tooltip("Metres from our ship to the edge of the chart's narrow side.")]
        [SerializeField, Min(1000)] private float _radiusMetres = 17000;
        [Tooltip("Distance between range rings, metres.")]
        [SerializeField, Min(500)] private float _ringEvery = 5000;

        private TestFireRange _range;
        private PixelCanvas _sea;
        private Sprite _seaSprite;
        private Sprite _plate;
        private float _lastSplashTime = float.NegativeInfinity;

        private float MetresPerPixel => _radiusMetres / (Mathf.Min(_width, _height) / 2f - 3);

        private void Awake()
        {
            int plateWidth = _width + 8, plateHeight = _height + 22;
            var plate = PlateArt.Draw(plateWidth, plateHeight, "TEST CHART");
            _plate = plate.ToSprite(name + "_plate", plateWidth / 2, 14 + _height / 2);
            CreateChild("Plate", 0).sprite = _plate;
            _sea = new PixelCanvas(_width, _height);
            _seaSprite = _sea.ToDynamicSprite(name + "_sea", _width / 2, _height / 2);
            CreateChild("Sea", 1).sprite = _seaSprite;
        }

        private void OnDestroy()
        {
            if (_range != null) _range.Splashed -= OnSplash;
            foreach (var sprite in new[] { _plate, _seaSprite })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        public void Bind(TestFireRange range)
        {
            if (_range != null) _range.Splashed -= OnSplash;
            _range = range;
            if (_range != null) _range.Splashed += OnSplash;
        }

        private void OnSplash(Splash splash) => _lastSplashTime = Time.time;

        private void LateUpdate()
        {
            var c = _sea;
            c.Fill(0, 0, _width, _height, PlaceholderPalette.Sea);
            DrawGrid(c);
            if (_range == null)
            {
                c.WriteTo(_seaSprite.texture);
                return;
            }

            var origin = _range.Gun.Position;
            if (_range.HasTarget) DrawTarget(c, ToPixel(_range.Target, origin));

            var splashes = _range.Splashes;
            for (int i = 0; i < splashes.Count; i++)
            {
                var p = ToPixel(splashes[i].Point, origin);
                bool latest = i == splashes.Count - 1;
                Color32 colour = splashes[i].Hit ? PlaceholderPalette.RedLight : PlaceholderPalette.SeaMark;
                if (latest)
                {
                    // The newest splash ripples out for a moment so the eye finds it.
                    float age = Time.time - _lastSplashTime;
                    if (age < 1.2f) c.Ring(p.x + 0.5f, p.y + 0.5f, 1.5f + age * 6f, 2.5f + age * 6f, PlaceholderPalette.Engraving);
                    c.Disc(p.x + 0.5f, p.y + 0.5f, 1.6f, colour);
                }
                else c.Set(p.x, p.y, colour);
            }

            foreach (var shell in _range.Gun.InFlight)
            {
                var p = ToPixel(shell.Position, origin);
                c.Set(p.x, p.y, PlaceholderPalette.LampGlow);
            }

            DrawShip(c, ToPixel(origin, origin));
            DrawResult(c);
            c.WriteTo(_seaSprite.texture);
        }

        private Vector2Int ToPixel(SeaPoint point, SeaPoint origin)
        {
            float mpp = MetresPerPixel;
            return new Vector2Int(
                Mathf.FloorToInt(_width / 2f + (float)(point.X - origin.X) / mpp),
                Mathf.FloorToInt(_height / 2f + (float)(point.Y - origin.Y) / mpp));
        }

        private void DrawGrid(PixelCanvas c)
        {
            float cx = _width / 2f, cy = _height / 2f;
            float ring = _ringEvery / MetresPerPixel;
            for (float r = ring; r < Mathf.Max(_width, _height); r += ring)
                c.Ring(cx, cy, r - 0.5f, r + 0.5f, PlaceholderPalette.SeaLine);
            // North line and east-west line through our ship.
            c.Fill(Mathf.FloorToInt(cx), 0, 1, _height, PlaceholderPalette.SeaLine);
            c.Fill(0, Mathf.FloorToInt(cy), _width, 1, PlaceholderPalette.SeaLine);
            c.Text(Mathf.FloorToInt(cx) + 2, _height - 7, "N", PlaceholderPalette.SeaMark);
        }

        private static void DrawShip(PixelCanvas c, Vector2Int p)
        {
            c.Fill(p.x - 1, p.y - 3, 3, 7, PlaceholderPalette.BrassDark);
            c.Fill(p.x, p.y - 2, 1, 5, PlaceholderPalette.BrassLight);
            c.Set(p.x, p.y + 4, PlaceholderPalette.BrassDark);
        }

        private static void DrawTarget(PixelCanvas c, Vector2Int p)
        {
            for (int i = -2; i <= 2; i++)
            {
                c.Set(p.x + i, p.y + i, PlaceholderPalette.Red);
                c.Set(p.x + i, p.y - i, PlaceholderPalette.Red);
            }
        }

        /// <summary>The last shot's result along the bottom: HIT, or how far it missed.</summary>
        private void DrawResult(PixelCanvas c)
        {
            var splashes = _range.Splashes;
            if (splashes.Count == 0) return;
            var last = splashes[splashes.Count - 1];
            string text = last.Hit
                ? "HIT"
                : "MISS " + Mathf.RoundToInt((float)last.MissDistance).ToString(CultureInfo.InvariantCulture) + " M";
            int w = PixelFont.Measure(text);
            c.Fill(1, 1, w + 4, 8, PlaceholderPalette.Slot);
            c.Text(3, 2, text, last.Hit ? PlaceholderPalette.RedLight : PlaceholderPalette.Engraving);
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
