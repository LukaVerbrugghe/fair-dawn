using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>
    /// Draws placeholder pixel art in code until real Aseprite sprites exist.
    /// Everything is drawn at native resolution and turned into a point-filtered sprite.
    /// </summary>
    public sealed class PixelCanvas
    {
        public const int PixelsPerUnit = 16;

        private readonly Color32[] _pixels;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _pixels = new Color32[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        public void Set(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return;
            _pixels[y * Width + x] = c;
        }

        public Color32 Get(int x, int y) =>
            x < 0 || y < 0 || x >= Width || y >= Height ? default : _pixels[y * Width + x];

        public void Fill(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    Set(i, j, c);
        }

        public void Outline(int x, int y, int w, int h, Color32 c)
        {
            Fill(x, y, w, 1, c);
            Fill(x, y + h - 1, w, 1, c);
            Fill(x, y, 1, h, c);
            Fill(x + w - 1, y, 1, h, c);
        }

        /// <summary>Filled disc centred on (cx, cy), radius in pixels.</summary>
        public void Disc(float cx, float cy, float r, Color32 c)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r) Set(x, y, c);
                }
        }

        /// <summary>Copy another canvas of the same size over this one.</summary>
        public void CopyFrom(PixelCanvas other) => System.Array.Copy(other._pixels, _pixels, _pixels.Length);

        /// <summary>Clear every pixel to transparent.</summary>
        public void Clear() => System.Array.Clear(_pixels, 0, _pixels.Length);

        /// <summary>A line between two pixel centres (Bresenham), optionally thicker.</summary>
        public void Line(float x0, float y0, float x1, float y1, Color32 c, int thickness = 1)
        {
            int ax = Mathf.RoundToInt(x0), ay = Mathf.RoundToInt(y0);
            int bx = Mathf.RoundToInt(x1), by = Mathf.RoundToInt(y1);
            int dx = Mathf.Abs(bx - ax), dy = -Mathf.Abs(by - ay);
            int sx = ax < bx ? 1 : -1, sy = ay < by ? 1 : -1;
            int err = dx + dy;
            int half = (thickness - 1) / 2;
            while (true)
            {
                if (thickness <= 1) Set(ax, ay, c);
                else Fill(ax - half, ay - half, thickness, thickness, c);
                if (ax == bx && ay == by) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; ax += sx; }
                if (e2 <= dx) { err += dx; ay += sy; }
            }
        }

        /// <summary>A ring between two radii, centred on (cx, cy).</summary>
        public void Ring(float cx, float cy, float inner, float outer, Color32 c)
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = dx * dx + dy * dy;
                    if (d <= outer * outer && d > inner * inner) Set(x, y, c);
                }
        }

        /// <summary>Copy the pixels into an existing texture (for sprites redrawn every frame).</summary>
        public void WriteTo(Texture2D texture)
        {
            texture.SetPixels32(_pixels);
            texture.Apply(false, false);
        }

        /// <summary>A sprite whose texture can be rewritten with <see cref="WriteTo"/>.</summary>
        public Sprite ToDynamicSprite(string name, int pivotX, int pivotY)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            WriteTo(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, Width, Height),
                new Vector2((float)pivotX / Width, (float)pivotY / Height), PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        /// <summary>Text in the 3x5 placeholder font. (x, y) is the bottom-left of the first glyph.</summary>
        public void Text(int x, int y, string text, Color32 c)
        {
            foreach (char ch in text)
            {
                string[] glyph = PixelFont.Glyph(ch);
                if (glyph != null)
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < glyph[row].Length; col++)
                            if (glyph[row][col] == '#') Set(x + col, y + 4 - row, c);
                x += PixelFont.Advance(ch);
            }
        }

        /// <summary>Pivot is placed on a whole pixel, so the sprite stays crisp.</summary>
        public Sprite ToSprite(string name, int pivotX, int pivotY)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(_pixels);
            texture.Apply(false, true);
            var pivot = new Vector2((float)pivotX / Width, (float)pivotY / Height);
            var sprite = Sprite.Create(texture, new Rect(0, 0, Width, Height), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        public Sprite ToSprite(string name) => ToSprite(name, Width / 2, Height / 2);
    }

    /// <summary>Tiny 3x5 font for placeholder labels: digits, capitals and a little punctuation.</summary>
    public static class PixelFont
    {
        public static int Advance(char c)
        {
            if (c == ' ') return 3;
            var glyph = Glyph(c);
            return glyph == null ? 4 : glyph[0].Length + 1;
        }

        public static int Measure(string text)
        {
            int w = 0;
            foreach (char c in text) w += Advance(c);
            return w > 0 ? w - 1 : 0;
        }

        public static string[] Glyph(char c)
        {
            switch (char.ToUpperInvariant(c))
            {
                case '0': return new[] { "###", "#.#", "#.#", "#.#", "###" };
                case '1': return new[] { ".#.", "##.", ".#.", ".#.", "###" };
                case '2': return new[] { "###", "..#", "###", "#..", "###" };
                case '3': return new[] { "###", "..#", ".##", "..#", "###" };
                case '4': return new[] { "#.#", "#.#", "###", "..#", "..#" };
                case '5': return new[] { "###", "#..", "###", "..#", "###" };
                case '6': return new[] { "###", "#..", "###", "#.#", "###" };
                case '7': return new[] { "###", "..#", ".#.", ".#.", ".#." };
                case '8': return new[] { "###", "#.#", "###", "#.#", "###" };
                case '9': return new[] { "###", "#.#", "###", "..#", "###" };
                case 'A': return new[] { ".#.", "#.#", "###", "#.#", "#.#" };
                case 'B': return new[] { "##.", "#.#", "##.", "#.#", "##." };
                case 'C': return new[] { ".##", "#..", "#..", "#..", ".##" };
                case 'D': return new[] { "##.", "#.#", "#.#", "#.#", "##." };
                case 'E': return new[] { "###", "#..", "##.", "#..", "###" };
                case 'F': return new[] { "###", "#..", "##.", "#..", "#.." };
                case 'G': return new[] { ".##", "#..", "#.#", "#.#", ".##" };
                case 'H': return new[] { "#.#", "#.#", "###", "#.#", "#.#" };
                case 'I': return new[] { "###", ".#.", ".#.", ".#.", "###" };
                case 'J': return new[] { "..#", "..#", "..#", "#.#", ".#." };
                case 'K': return new[] { "#.#", "#.#", "##.", "#.#", "#.#" };
                case 'L': return new[] { "#..", "#..", "#..", "#..", "###" };
                case 'M': return new[] { "#.#", "###", "###", "#.#", "#.#" };
                case 'N': return new[] { "##.", "#.#", "#.#", "#.#", "#.#" };
                case 'O': return new[] { ".#.", "#.#", "#.#", "#.#", ".#." };
                case 'P': return new[] { "##.", "#.#", "##.", "#..", "#.." };
                case 'Q': return new[] { ".#.", "#.#", "#.#", "##.", ".##" };
                case 'R': return new[] { "##.", "#.#", "##.", "#.#", "#.#" };
                case 'S': return new[] { ".##", "#..", ".#.", "..#", "##." };
                case 'T': return new[] { "###", ".#.", ".#.", ".#.", ".#." };
                case 'U': return new[] { "#.#", "#.#", "#.#", "#.#", "###" };
                case 'V': return new[] { "#.#", "#.#", "#.#", "#.#", ".#." };
                case 'W': return new[] { "#.#", "#.#", "###", "###", "#.#" };
                case 'X': return new[] { "#.#", "#.#", ".#.", "#.#", "#.#" };
                case 'Y': return new[] { "#.#", "#.#", ".#.", ".#.", ".#." };
                case 'Z': return new[] { "###", "..#", ".#.", "#..", "###" };
                case '>': return new[] { "#..", ".#.", "..#", ".#.", "#.." };
                case '-': return new[] { "...", "...", "###", "...", "..." };
                case '+': return new[] { "...", ".#.", "###", ".#.", "..." };
                case '/': return new[] { "..#", "..#", ".#.", "#..", "#.." };
                case ':': return new[] { ".", "#", ".", "#", "." };
                case '.': return new[] { ".", ".", ".", ".", "#" };
                case ',': return new[] { ".", ".", ".", "#", "#" };
                case '?': return new[] { "###", "..#", ".##", "...", ".#." };
                case '!': return new[] { "#", "#", "#", ".", "#" };
                case ';': return new[] { ".", "#", ".", "#", "#" };
                case '(': return new[] { ".#", "#.", "#.", "#.", ".#" };
                case ')': return new[] { "#.", ".#", ".#", ".#", "#." };
                case '"': return new[] { "#.#", "#.#", "...", "...", "..." };
                case '%': return new[] { "#.#", "..#", ".#.", "#..", "#.#" };
                case '\'': return new[] { "#", "#", ".", ".", "." };
                default: return null;
            }
        }
    }
}
