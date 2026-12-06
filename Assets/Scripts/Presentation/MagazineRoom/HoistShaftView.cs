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
        private ShellKind? _cageShell;
        private int _cageBags;
        private bool _doorOpen;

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

        /// <summary>
        /// The load on its way up (null when the cage is down) and how far it has come, 0 to 1; what
        /// the gun holds; what is in the cage while it waits at the bottom; the flash door.
        /// </summary>
        public void Show(Load? rising, float progress, Load? loaded, ShellKind? cageShell, int cageBags, bool doorOpen)
        {
            _rising = rising;
            _progress = Mathf.Clamp01(progress);
            _loaded = loaded;
            _cageShell = cageShell;
            _cageBags = cageBags;
            _doorOpen = doorOpen;
        }

        private void LateUpdate() => Redraw();

        private void Redraw()
        {
            int cageY = ShaftBottom + Mathf.RoundToInt(_progress * (ShaftTop - ShaftBottom - CageHeight));
            string key = $"{_rising}|{cageY}|{_loaded}|{_cageShell}|{_cageBags}|{_doorOpen}";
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
            if (_rising != null) DrawShell(c, ShaftLeft + 6, cageY + 2, _rising.Value.Shell, _rising.Value.Charge);
            else DrawShell(c, ShaftLeft + 6, cageY + 2, _cageShell, _cageBags);

            // The flash door across the bottom of the trunk: hazard stripes when shut.
            int dy = ShaftBottom + CageHeight + 2;
            if (_doorOpen)
            {
                c.Fill(ShaftLeft - 3, dy, 2, 3, PlaceholderPalette.Hazard);
            }
            else
            {
                for (int x = 0; x < ShaftWidth; x++)
                    c.Fill(ShaftLeft + x, dy, 1, 3, (x / 3) % 2 == 0 ? PlaceholderPalette.Hazard : PlaceholderPalette.PlateDark);
            }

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

        /// <summary>A shell standing in the cage (brass body, colour band) and one bag per charge beside it.</summary>
        private static void DrawShell(PixelCanvas c, int x, int y, ShellKind? shell, int bags)
        {
            if (shell != null)
            {
                c.Fill(x + 1, y + 2, 6, 11, PlaceholderPalette.Brass);
                c.Fill(x + 2, y + 13, 4, 1, PlaceholderPalette.BrassLight);
                c.Fill(x + 1, y + 8, 6, 2, ShellColours.Of(shell.Value));
            }
            for (int i = 0; i < bags; i++) c.Fill(x - 1 + i * 4, y, 3, 2, PlaceholderPalette.Paper);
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
