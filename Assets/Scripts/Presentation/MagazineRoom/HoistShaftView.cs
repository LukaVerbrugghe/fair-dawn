using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Gunnery;
using UnityEngine;

namespace FairDawn.Presentation.MagazineRoom
{
    /// <summary>
    /// The hoist shaft seen through a slot in the bulkhead: the cage climbs from the magazine to the
    /// breech with the shell's colour band on it, and the breech window at the top shows what is in
    /// the gun. Only shows state; the hoist lever starts the lift.
    /// </summary>
    public sealed class HoistShaftView : MonoBehaviour
    {
        private const int Width = 44;
        private const int Height = 132;
        private const int ShaftLeft = 12, ShaftWidth = 20;
        private const int ShaftBottom = 16, ShaftTop = 98;
        private const int CageHeight = 18;

        private PixelCanvas _canvas;
        private PixelCanvas _plate;
        private Sprite _sprite;
        private string _drawnKey;
        private Load? _rising;
        private float _progress;
        private Load? _loaded;

        private void Awake()
        {
            _canvas = new PixelCanvas(Width, Height);
            _plate = PlateArt.Draw(Width, Height, "HOIST");
            _sprite = _canvas.ToDynamicSprite(name + "_hoist", Width / 2, Height / 2);
            var child = new GameObject("Shaft");
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = _sprite;
            renderer.sortingOrder = 1;
            Redraw();
        }

        private void OnDestroy()
        {
            if (_sprite == null) return;
            Destroy(_sprite.texture);
            Destroy(_sprite);
        }

        /// <summary>The load on its way up (null when the cage is down) and how far it has come, 0 to 1.</summary>
        public void Show(Load? rising, float progress, Load? loaded)
        {
            _rising = rising;
            _progress = Mathf.Clamp01(progress);
            _loaded = loaded;
        }

        private void LateUpdate() => Redraw();

        private void Redraw()
        {
            int cageY = ShaftBottom + Mathf.RoundToInt(_progress * (ShaftTop - ShaftBottom - CageHeight));
            string key = $"{_rising}|{cageY}|{_loaded}";
            if (key == _drawnKey) return;
            _drawnKey = key;

            var c = _canvas;
            c.CopyFrom(_plate);

            // Shaft slot with two guide rails and depth marks.
            c.Fill(ShaftLeft - 1, ShaftBottom - 1, ShaftWidth + 2, ShaftTop - ShaftBottom + 2, PlaceholderPalette.PlateDark);
            c.Fill(ShaftLeft, ShaftBottom, ShaftWidth, ShaftTop - ShaftBottom, PlaceholderPalette.Slot);
            c.Fill(ShaftLeft + 1, ShaftBottom, 1, ShaftTop - ShaftBottom, PlaceholderPalette.PlateDark);
            c.Fill(ShaftLeft + ShaftWidth - 2, ShaftBottom, 1, ShaftTop - ShaftBottom, PlaceholderPalette.PlateDark);
            for (int y = ShaftBottom + 8; y < ShaftTop; y += 10) c.Fill(ShaftLeft + ShaftWidth + 2, y, 3, 1, PlaceholderPalette.Rivet);

            // The cage, empty when no load rides it.
            c.Fill(ShaftLeft + 2, cageY, ShaftWidth - 4, CageHeight, PlaceholderPalette.PlateLight);
            c.Fill(ShaftLeft + 3, cageY + 1, ShaftWidth - 6, CageHeight - 2, PlaceholderPalette.Plate);
            if (_rising != null) DrawShell(c, ShaftLeft + 6, cageY + 2, _rising.Value);

            // Breech window at the top: what the gun holds.
            int by = ShaftTop + 4;
            c.Fill(4, by, Width - 8, 22, PlaceholderPalette.PlateDark);
            c.Fill(5, by + 1, Width - 10, 20, PlaceholderPalette.WindowGlass);
            if (_loaded != null)
            {
                var load = _loaded.Value;
                c.Fill(7, by + 13, Width - 14, 5, ShellColours.Of(load.Shell));
                string text = $"{load.Shell} {load.Charge}";
                c.Text((Width - PixelFont.Measure(text)) / 2, by + 3, text, PlaceholderPalette.WindowDigits);
            }
            else
            {
                c.Text((Width - PixelFont.Measure("EMPTY")) / 2, by + 7, "EMPTY", PlaceholderPalette.PlateLight);
            }
            c.WriteTo(_sprite.texture);
        }

        /// <summary>A shell standing in the cage: brass body, colour band, and one bag per charge.</summary>
        private static void DrawShell(PixelCanvas c, int x, int y, Load load)
        {
            c.Fill(x + 1, y, 6, 12, PlaceholderPalette.Brass);
            c.Fill(x + 2, y + 12, 4, 2, PlaceholderPalette.BrassLight);
            c.Fill(x + 1, y + 7, 6, 2, ShellColours.Of(load.Shell));
            for (int i = 0; i < load.Charge; i++) c.Fill(x - 1 + i * 3, y - 1, 2, 1, PlaceholderPalette.PaperDark);
        }
    }

    /// <summary>The colour band painted on each shell type (also on the knob and the stock counters).</summary>
    public static class ShellColours
    {
        public static Color32 Of(ShellKind shell) => shell switch
        {
            ShellKind.AP => PlaceholderPalette.RedLight,
            ShellKind.ILL => PlaceholderPalette.Green,
            _ => PlaceholderPalette.Hazard,
        };
    }
}
