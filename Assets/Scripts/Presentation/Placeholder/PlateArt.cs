using System;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>A riveted plate with an engraved title along the bottom edge, shared by controls and gauges.</summary>
    public static class PlateArt
    {
        public static PixelCanvas Draw(int width, int height, string title, Action<PixelCanvas> details = null)
        {
            var c = new PixelCanvas(width, height);
            c.Fill(0, 0, width, height, PlaceholderPalette.Plate);
            c.Outline(0, 0, width, height, PlaceholderPalette.PlateDark);
            c.Fill(1, height - 2, width - 2, 1, PlaceholderPalette.PlateLight);
            foreach (var (x, y) in new[] { (3, 3), (width - 4, 3), (3, height - 4), (width - 4, height - 4) })
            {
                c.Set(x, y, PlaceholderPalette.Rivet);
                c.Set(x + 1, y - 1, PlaceholderPalette.PlateDark);
            }
            if (!string.IsNullOrEmpty(title))
                c.Text((width - PixelFont.Measure(title)) / 2, 4, title, PlaceholderPalette.Engraving);
            details?.Invoke(c);
            return c;
        }
    }
}
