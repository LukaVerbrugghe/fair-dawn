using System.Globalization;
using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>
    /// A rolling number drum seen through a window, shared by the digit rings and the mechanical
    /// counters. <c>position</c> runs from 0 to 10; the next digit comes up from below.
    /// </summary>
    public static class Drum
    {
        public const int Width = 11;
        public const int Height = 21;
        private const int RowPx = 8;

        public static void Draw(PixelCanvas c, int x0, double position, bool lit, bool dark = false)
        {
            Color32 face = dark ? PlaceholderPalette.Slot : lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Engraving;
            Color32 ink = dark ? PlaceholderPalette.Engraving : PlaceholderPalette.Slot;
            Color32 faint = dark ? PlaceholderPalette.Plate : PlaceholderPalette.BrassDark;
            Color32 shade = dark ? PlaceholderPalette.PlateDark : PlaceholderPalette.Brass;

            c.Fill(x0, 0, Width, Height, PlaceholderPalette.PlateDark);
            c.Fill(x0 + 1, 1, Width - 2, Height - 2, face);

            int centre = Height / 2 - 2;
            int baseDigit = Mathf.FloorToInt((float)position);
            for (int k = baseDigit - 2; k <= baseDigit + 3; k++)
            {
                float offset = (float)(position - k) * RowPx;
                int y = centre + Mathf.RoundToInt(offset);
                int digit = ((k % 10) + 10) % 10;
                var digitInk = Mathf.Abs(offset) < RowPx * 0.6f ? ink : faint;
                // Clip to the window so a digit never draws over the frame of the next drum.
                for (int row = 0; row < 5; row++)
                {
                    int py = y + 4 - row;
                    if (py < 1 || py >= Height - 1) continue;
                    string line = PixelFont.Glyph(digit.ToString(CultureInfo.InvariantCulture)[0])[row];
                    for (int col = 0; col < line.Length; col++)
                        if (line[col] == '#') c.Set(x0 + 4 + col, py, digitInk);
                }
            }

            // Drum curvature: shade the top and bottom rows, and keep the frame on top.
            c.Fill(x0 + 1, 1, Width - 2, 2, shade);
            c.Fill(x0 + 1, Height - 3, Width - 2, 2, shade);
            c.Outline(x0, 0, Width, Height, PlaceholderPalette.PlateDark);
        }
    }
}
