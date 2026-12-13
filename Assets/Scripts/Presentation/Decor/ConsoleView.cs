using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Decor
{
    /// <summary>
    /// A console the controls of one job are mounted on: a raised steel body with a bevelled edge,
    /// screws in the corners and a brass nameplate at the top (BEARING, ELEVATION, FIRING).
    /// The controls' own plates sit on it.
    /// </summary>
    public sealed class ConsoleView : DecorView
    {
        public const int NameplateHeight = 11;

        [SerializeField, Min(16)] private int _width = 160;
        [SerializeField, Min(16)] private int _height = 200;
        [SerializeField] private string _title = "";

        protected override int SortingOrder => -20;

        protected override PixelCanvas Paint()
        {
            int w = _width, h = _height;
            var c = new PixelCanvas(w, h);
            // Shadow on the bulkhead, then the body with its bevel.
            c.Fill(2, 0, w - 2, h - 2, PlaceholderPalette.BulkheadDark);
            c.Fill(0, 2, w - 2, h - 2, PlaceholderPalette.PlateDark);
            c.Fill(1, 3, w - 4, h - 4, PlaceholderPalette.Console);
            c.Fill(1, h - 2, w - 4, 1, PlaceholderPalette.Plate);
            c.Fill(1, 3, 1, h - 5, PlaceholderPalette.Plate);
            c.Fill(w - 4, 3, 1, h - 5, PlaceholderPalette.PlateDark);
            c.Fill(2, 3, w - 6, 1, PlaceholderPalette.PlateDark);
            foreach (var (x, y) in new[] { (4, 6), (w - 7, 6), (4, h - 6), (w - 7, h - 6) }) Screw(c, x, y);

            if (!string.IsNullOrEmpty(_title))
            {
                int pw = PixelFont.Measure(_title) + 12;
                int px = (w - 2 - pw) / 2, py = h - 4 - NameplateHeight;
                c.Fill(px, py, pw, NameplateHeight, PlaceholderPalette.BrassDark);
                c.Fill(px + 1, py + 1, pw - 2, NameplateHeight - 2, PlaceholderPalette.Brass);
                c.Fill(px + 1, py + NameplateHeight - 2, pw - 2, 1, PlaceholderPalette.BrassLight);
                c.Set(px + 2, py + NameplateHeight / 2, PlaceholderPalette.BrassDark);
                c.Set(px + pw - 3, py + NameplateHeight / 2, PlaceholderPalette.BrassDark);
                c.Text(px + 6, py + 3, _title, PlaceholderPalette.Ink);
            }
            return c;
        }

        /// <summary>The body's middle is the object's position; the shadow hangs off the lower right.</summary>
        protected override Vector2Int Pivot(PixelCanvas c) => new Vector2Int((c.Width - 2) / 2, (c.Height + 2) / 2);

        private static void Screw(PixelCanvas c, int x, int y)
        {
            c.Fill(x - 1, y - 1, 3, 3, PlaceholderPalette.PlateDark);
            c.Set(x, y, PlaceholderPalette.Rivet);
            c.Set(x - 1, y, PlaceholderPalette.Plate);
            c.Set(x + 1, y, PlaceholderPalette.Plate);
        }
    }
}
