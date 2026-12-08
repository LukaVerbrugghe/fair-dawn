using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// One intercom item torn off the printer and lying on the work zone (GDD section 4, like the
    /// documents in Papers, Please): the whole message, readable, on its own slip of paper with a
    /// band in the lamp's colour along the top. Drag it anywhere on the desk; drop it in the bin
    /// to throw it away. The slip last touched lies on top.
    /// </summary>
    public sealed class DocumentView : ControlView
    {
        private const int Margin = 4;
        private const int LineHeight = 7;
        private const int MinWidth = 60;

        private WorkZoneView _zone;
        private SpriteRenderer _paper, _shadow;
        private Vector2 _grab;
        private bool _held;
        private int _width, _height;

        public IntercomMessage Message { get; private set; }

        public int Width => _width;
        public int Height => _height;

        /// <summary>Called by the work zone right after it made the slip.</summary>
        public void Init(WorkZoneView zone, IntercomMessage message)
        {
            _zone = zone;
            Message = message;

            int textWidth = PixelFont.Measure(message.Heading);
            foreach (var line in message.Lines) textWidth = Mathf.Max(textWidth, PixelFont.Measure(line));
            _width = Mathf.Max(MinWidth, textWidth + Margin * 2);
            _height = 6 + LineHeight * (message.Lines.Count + 1) + 6;

            var c = new PixelCanvas(_width, _height);
            c.Fill(0, 0, _width, _height, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, _width - 2, _height - 2, PlaceholderPalette.Paper);
            c.Fill(1, _height - 3, _width - 2, 2, BandColour(message.Urgency));
            int y = _height - 6 - 6;
            c.Text(Margin, y, message.Heading, PlaceholderPalette.Ink);
            c.Fill(Margin, y - 2, PixelFont.Measure(message.Heading), 1, PlaceholderPalette.PaperDark);
            foreach (var line in message.Lines)
            {
                y -= LineHeight;
                c.Text(Margin, y, line, PlaceholderPalette.Ink);
            }
            // The torn bottom edge.
            for (int x = 1; x < _width - 1; x += 3) c.Set(x, 0, PlaceholderPalette.Clear);
            // A small message number in the corner, as the printer stamps it.
            string number = message.Number.ToString("000");
            c.Text(_width - Margin - PixelFont.Measure(number), 2, number, PlaceholderPalette.PaperDark);

            var shadow = new PixelCanvas(_width, _height);
            shadow.Fill(0, 0, _width, _height, new Color32(0, 0, 0, 90));

            _shadow = CreateChild("Shadow", 0);
            _shadow.sprite = Own(shadow.ToSprite(name + "_shadow", _width / 2, _height / 2));
            _paper = CreateChild("Paper", 1);
            _paper.sprite = Own(c.ToSprite(name + "_paper", _width / 2, _height / 2));
            Lift(false);
        }

        /// <summary>Draw order on the desk: the work zone gives each slip a band of two orders.</summary>
        public void SetOrder(int order)
        {
            _shadow.sortingOrder = order;
            _paper.sortingOrder = order + 1;
        }

        protected override int Priority => 15; // over the chart and the tube halves, under the frame

        protected override bool HitTest(Vector2 p) =>
            _width > 0 && Mathf.Abs(p.x) <= _width / 2f && Mathf.Abs(p.y) <= _height / 2f;

        /// <summary>The intercom handed us the mouse: we are being held at <paramref name="grab"/> (local pixels).</summary>
        public void BeginHeld(Vector2 grab)
        {
            _grab = grab;
            _held = true;
            HandOver(this);
            Lift(true);
            _zone.BringToFront(this);
        }

        protected override void OnPress(Vector2 p)
        {
            _grab = p;
            _held = true;
            Lift(true);
            _zone.BringToFront(this);
            Play(ControlSounds.Unpress, 0.35f, 1.4f); // paper lifted off the desk
        }

        protected override void OnDrag(Vector2 p)
        {
            if (!_held) return;
            // Move so the point we hold stays under the mouse, in whole pixels.
            Vector2 delta = p - _grab;
            delta = new Vector2(Mathf.Round(delta.x), Mathf.Round(delta.y));
            if (delta == Vector2.zero) return;
            transform.localPosition += ToLocal(delta);
            _zone.Hover(this);
        }

        protected override void OnRelease(Vector2 p)
        {
            if (!_held) return;
            _held = false;
            Lift(false);
            _zone.Dropped(this);
        }

        protected override void Draw() { }

        /// <summary>Held paper floats a little: its shadow drops further away.</summary>
        private void Lift(bool lifted)
        {
            _paper.transform.localPosition = ToLocal(lifted ? new Vector2(-1, 1) : Vector2.zero);
            _shadow.transform.localPosition = ToLocal(lifted ? new Vector2(2, -2) : new Vector2(1, -1));
        }

        private static Color32 BandColour(Urgency urgency) => urgency switch
        {
            Urgency.Decision => PlaceholderPalette.RedLight,
            Urgency.Information => PlaceholderPalette.HazardLight,
            _ => PlaceholderPalette.Green,
        };
    }
}
