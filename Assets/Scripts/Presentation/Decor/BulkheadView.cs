using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Decor
{
    /// <summary>
    /// The room's wall: riveted steel plates laid like bricks, each a shade apart, behind everything
    /// else. Fills the room so no bare black is left between the consoles.
    /// </summary>
    public sealed class BulkheadView : DecorView
    {
        [SerializeField, Min(8)] private int _width = 480;
        [SerializeField, Min(8)] private int _height = 270;
        [SerializeField, Min(16)] private int _plateWidth = 120;
        [SerializeField, Min(16)] private int _plateHeight = 68;
        [SerializeField] private int _seed = 1;

        protected override int SortingOrder => -30;

        protected override PixelCanvas Paint()
        {
            var c = new PixelCanvas(_width, _height);
            c.Fill(0, 0, _width, _height, PlaceholderPalette.Bulkhead);
            int rows = _height / _plateHeight + 2;
            for (int row = 0; row < rows; row++)
            {
                int y0 = _height - (row + 1) * _plateHeight; // from the top down, so the top row is whole
                int offset = row % 2 == 0 ? 0 : _plateWidth / 2;
                for (int x0 = -offset; x0 < _width; x0 += _plateWidth)
                {
                    int shade = Hash(x0, row, _seed) % 3; // -2..2
                    var fill = Shade(PlaceholderPalette.Bulkhead, shade);
                    c.Fill(x0, y0, _plateWidth, _plateHeight, fill);
                    // Seams: dark below and right, a lit edge above and left.
                    c.Fill(x0, y0, _plateWidth, 1, PlaceholderPalette.BulkheadDark);
                    c.Fill(x0 + _plateWidth - 1, y0, 1, _plateHeight, PlaceholderPalette.BulkheadDark);
                    c.Fill(x0, y0 + _plateHeight - 1, _plateWidth - 1, 1, PlaceholderPalette.BulkheadLight);
                    c.Fill(x0, y0 + 1, 1, _plateHeight - 1, PlaceholderPalette.BulkheadLight);
                    // Rivet rows along the top and bottom edges.
                    for (int x = x0 + 5; x < x0 + _plateWidth - 3; x += 8)
                    {
                        Rivet(c, x, y0 + _plateHeight - 4);
                        Rivet(c, x, y0 + 3);
                    }
                    // Now and then a weld scar or a streak of rust-dark under a rivet.
                    int mark = Hash(x0 + 7, row + 3, _seed);
                    if ((mark & 7) == 0)
                    {
                        int sx = x0 + 10 + (mark >> 4 & 63) % Mathf.Max(1, _plateWidth - 20);
                        c.Fill(sx, y0 + 4, 1, 10 + (mark >> 10 & 15), PlaceholderPalette.BulkheadDark);
                    }
                }
            }
            return c;
        }

        private static void Rivet(PixelCanvas c, int x, int y)
        {
            c.Set(x, y, PlaceholderPalette.BulkheadLight);
            c.Set(x + 1, y - 1, PlaceholderPalette.BulkheadDark);
        }
    }
}
