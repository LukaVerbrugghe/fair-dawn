using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>The caged indicator lamp in its three states, drawn once and shared.</summary>
    public static class LampSprites
    {
        private static Sprite _off, _on, _flash, _redOn;

        public static Sprite Off => _off ? _off : _off = Draw(PlaceholderPalette.LampOff, PlaceholderPalette.LampOff, "lamp_off");
        public static Sprite On => _on ? _on : _on = Draw(PlaceholderPalette.LampOn, PlaceholderPalette.LampGlow, "lamp_on");
        public static Sprite RedOn => _redOn ? _redOn : _redOn = Draw(PlaceholderPalette.RedLight, PlaceholderPalette.LampGlow, "lamp_red_on");
        public static Sprite Flash => _flash ? _flash : _flash = Draw(PlaceholderPalette.LampGlow, PlaceholderPalette.LampGlow, "lamp_flash");

        private static Sprite Draw(Color32 glass, Color32 highlight, string name)
        {
            const int size = 15;
            var c = new PixelCanvas(size, size);
            c.Disc(7.5f, 7.5f, 7.5f, PlaceholderPalette.PlateDark);
            c.Disc(7.5f, 7.5f, 6f, PlaceholderPalette.Brass);
            c.Disc(7.5f, 7.5f, 5f, glass);
            c.Set(5, 9, highlight);
            c.Set(6, 10, highlight);
            c.Fill(7, 2, 1, 11, PlaceholderPalette.BrassDark);
            c.Fill(2, 7, 11, 1, PlaceholderPalette.BrassDark);
            return c.ToSprite(name, 7, 7);
        }
    }
}
