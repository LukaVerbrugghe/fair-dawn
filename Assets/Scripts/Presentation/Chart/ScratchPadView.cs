using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Chart
{
    /// <summary>
    /// The scratch pad in the corner of the work zone (GDD section 4): every ruler line's bearing
    /// and range is copied onto it, newest at the bottom in dark ink. Click the pad to tear off
    /// the sheet and start a clean one.
    /// </summary>
    public sealed class ScratchPadView : ControlView
    {
        private const int Width = 78;
        private const int LineHeight = 8;
        private const int Top = 20;

        [SerializeField] private ChartView _chart;

        private PixelCanvas _canvas;
        private Sprite _sprite;
        private int _drawnVersion = -1;
        private bool _hover;
        private bool _drawnHover;

        private static int Height => Top + Simulation.Charts.ChartBoard.ScratchLines * LineHeight + 4;

        private void Awake()
        {
            _canvas = new PixelCanvas(Width, Height);
            _sprite = Own(_canvas.ToDynamicSprite("scratch", Width / 2, Height / 2));
            CreateChild("Paper", 1).sprite = _sprite;
        }

        protected override bool HitTest(Vector2 p) => Mathf.Abs(p.x) < Width / 2f && Mathf.Abs(p.y) < Height / 2f;

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p) { }

        protected override void OnDrag(Vector2 p) { }

        protected override void OnRelease(Vector2 p)
        {
            if (_chart == null || !HitTest(p) || _chart.Board.Scratch.Count == 0) return;
            _chart.Board.ClearScratch();
            Play(ControlSounds.Rattle, 0.35f, 1.9f); // paper torn off the pad
        }

        protected override void Draw()
        {
            if (_chart == null) return;
            int version = _chart.Board.Version;
            if (version == _drawnVersion && _hover == _drawnHover) return;
            _drawnVersion = version;
            _drawnHover = _hover;

            var c = _canvas;
            c.Clear();
            // Paper with a darker edge and a binding strip across the top.
            c.Fill(0, 0, Width, Height, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, Width - 2, Height - 2, PlaceholderPalette.Paper);
            c.Fill(0, Height - 5, Width, 5, _hover ? PlaceholderPalette.Rivet : PlaceholderPalette.Plate);
            for (int x = 4; x < Width - 2; x += 6) c.Set(x, Height - 3, PlaceholderPalette.PlateDark);

            c.Text(3, Height - 13, "NO", PlaceholderPalette.Ink);
            c.Text(17, Height - 13, "BRG", PlaceholderPalette.Ink);
            c.Text(40, Height - 13, "RNG M", PlaceholderPalette.Ink);
            c.Fill(2, Height - 15, Width - 4, 1, PlaceholderPalette.PaperDark);

            var scratch = _chart.Board.Scratch;
            for (int i = 0; i < scratch.Count; i++)
            {
                var entry = scratch[i];
                int y = Height - Top - 5 - i * LineHeight;
                var ink = i == scratch.Count - 1 ? PlaceholderPalette.Ink : PlaceholderPalette.PaperDark;
                c.Text(3, y, (entry.Number % 100).ToString("00"), ink);
                c.Text(17, y, entry.Bearing.ToString("000"), ink);
                c.Text(40, y, entry.Range.ToString("00000"), ink);
            }
            c.WriteTo(_sprite.texture);
        }
    }
}
