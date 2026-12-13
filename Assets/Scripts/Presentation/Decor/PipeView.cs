using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Decor
{
    /// <summary>
    /// A painted pipe run along the bulkhead: horizontal or vertical, with flanged joints, wall
    /// clamps and optionally a valve hand wheel. The position is the middle of the run.
    /// </summary>
    public sealed class PipeView : DecorView
    {
        [SerializeField, Min(8)] private int _length = 120;
        [SerializeField, Range(3, 12)] private int _thickness = 6;
        [SerializeField] private bool _vertical;
        [Tooltip("Distance between flanged joints, pixels.")]
        [SerializeField, Min(8)] private int _jointEvery = 48;
        [Tooltip("Where along the run a valve wheel sits, pixels from the start; negative = none.")]
        [SerializeField] private int _valveAt = -1;

        protected override int SortingOrder => -25;

        protected override PixelCanvas Paint()
        {
            int margin = 4; // room for flanges and the valve to stick out
            int across = _thickness + margin * 2 + (_valveAt >= 0 ? 6 : 0);
            var c = new PixelCanvas(_vertical ? across : _length, _vertical ? _length : across);
            int mid = across / 2;
            int lo = mid - _thickness / 2;
            for (int t = 0; t < _thickness; t++)
            {
                // Round shading across the pipe: dark edges, a highlight a third of the way in.
                Color32 colour = t == 0 || t == _thickness - 1 ? PlaceholderPalette.PipeDark
                    : t == _thickness - 1 - _thickness / 3 ? PlaceholderPalette.PipeLight : PlaceholderPalette.Pipe;
                Line(c, lo + t, 0, _length, colour);
            }
            for (int a = _jointEvery / 2; a < _length; a += _jointEvery)
            {
                Band(c, a, 2, lo - 2, _thickness + 4, PlaceholderPalette.PipeDark);
                Band(c, a, 1, lo - 1, _thickness + 2, PlaceholderPalette.Pipe);
                // A clamp holding it to the wall, a few pixels on from the joint.
                Band(c, a + 9, 2, lo - 1, _thickness + 2, PlaceholderPalette.PlateDark);
            }
            if (_valveAt >= 0) Valve(c, _valveAt, mid);
            return c;
        }

        private void Line(PixelCanvas c, int across, int from, int length, Color32 colour)
        {
            if (_vertical) c.Fill(across, from, 1, length, colour);
            else c.Fill(from, across, length, 1, colour);
        }

        /// <summary>A band across the pipe at <paramref name="along"/>.</summary>
        private void Band(PixelCanvas c, int along, int width, int from, int size, Color32 colour)
        {
            if (_vertical) c.Fill(from, along, size, width, colour);
            else c.Fill(along, from, width, size, colour);
        }

        private void Valve(PixelCanvas c, int along, int mid)
        {
            float cx = _vertical ? mid + 0.5f : along + 0.5f;
            float cy = _vertical ? along + 0.5f : mid + 0.5f;
            c.Ring(cx, cy, 4f, 6.5f, PlaceholderPalette.RedDark);
            c.Ring(cx, cy, 4.5f, 6f, PlaceholderPalette.Red);
            c.Line(cx - 4, cy, cx + 4, cy, PlaceholderPalette.Red);
            c.Line(cx, cy - 4, cx, cy + 4, PlaceholderPalette.Red);
            c.Disc(cx, cy, 1.5f, PlaceholderPalette.RedLight);
        }
    }
}
