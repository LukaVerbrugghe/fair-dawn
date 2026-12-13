using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Decor
{
    /// <summary>
    /// Lettering painted straight onto the bulkhead through a stencil ("No 1 TURRET", "NO NAKED
    /// LIGHTS"): the placeholder font at twice the size, with the stencil's bridges left unpainted
    /// and a little worn. Optionally a band of hazard stripes under it.
    /// </summary>
    public sealed class StencilView : DecorView
    {
        [SerializeField] private string _text = "";
        [SerializeField, Range(1, 3)] private int _scale = 2;
        [SerializeField] private bool _hazardStripe;
        [SerializeField] private bool _red;

        protected override int SortingOrder => -24;

        protected override PixelCanvas Paint()
        {
            int textWidth = Mathf.Max(1, PixelFont.Measure(_text) * _scale);
            int stripe = _hazardStripe ? 6 : 0;
            var c = new PixelCanvas(textWidth + 2, 5 * _scale + 2 + stripe + (_hazardStripe ? 3 : 0));
            var paint = _red ? PlaceholderPalette.Red : PlaceholderPalette.Stencil;
            int x = 1;
            int baseY = 1 + (_hazardStripe ? stripe + 3 : 0);
            int n = 0;
            foreach (char ch in _text)
            {
                var glyph = PixelFont.Glyph(ch);
                if (glyph != null)
                    for (int row = 0; row < 5; row++)
                    for (int col = 0; col < glyph[row].Length; col++)
                    {
                        if (glyph[row][col] != '#') continue;
                        for (int sy = 0; sy < _scale; sy++)
                        for (int sx = 0; sx < _scale; sx++)
                        {
                            // The bridge: the middle row of every letter stays bare at its left pixel.
                            if (row == 2 && col == 0 && sx == 0 && _scale > 1) continue;
                            if ((Hash(n, sy * 7 + sx, row * 13 + col) & 15) == 0) continue; // worn paint
                            c.Set(x + col * _scale + sx, baseY + (4 - row) * _scale + sy, paint);
                        }
                    }
                x += PixelFont.Advance(ch) * _scale;
                n++;
            }
            if (_hazardStripe)
                for (int i = 0; i < c.Width; i++)
                for (int j = 0; j < stripe; j++)
                    c.Set(i, 1 + j, (i + j) / 4 % 2 == 0 ? PlaceholderPalette.Hazard : PlaceholderPalette.BulkheadDark);
            return c;
        }
    }
}
