using System.Collections.Generic;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// A paper lying on the work zone (GDD section 4, like the documents in Papers, Please): an
    /// intercom item torn off the printer, an order card, a letter, the morning paper or the
    /// rulebook, readable in full. Drag it anywhere on the desk; drop it in the bin to throw it
    /// away. The paper last touched lies on top. A stamp pressed on an order leaves its mark here.
    /// </summary>
    public sealed class DocumentView : ControlView
    {
        private readonly List<(Vector2 at, bool accept)> _marks = new List<(Vector2, bool)>();
        private WorkZoneView _zone;
        private SpriteRenderer _paper, _shadow;
        private Vector2 _grab;
        private bool _held;
        private int _width, _height;
        private int _drawnRules = -1, _drawnDay;
        private int _page;
        private bool _moved;

        /// <summary>The intercom item this paper came from; null for the rulebook.</summary>
        public IntercomMessage Message { get; private set; }

        /// <summary>The formal document on it (order, letter, paper, rulebook), or null for a plain slip.</summary>
        public object Document { get; private set; }

        public OrderCard Order => Document as OrderCard;

        public int Width => _width;
        public int Height => _height;

        /// <summary>Where the paper lay when it was last picked up, in the work zone.</summary>
        public Vector3 PickedUpAt { get; private set; }

        private const float SlideSeconds = 0.18f;
        private Vector3 _slideFrom, _slideTo;
        private float _slide = 1;

        /// <summary>Move by itself to a spot on the desk.</summary>
        public void SlideTo(Vector3 local)
        {
            _slideFrom = transform.localPosition;
            _slideTo = local;
            _slide = 0;
        }

        /// <summary>Called by the work zone right after it made the paper.</summary>
        public void Init(WorkZoneView zone, IntercomMessage message, object document)
        {
            _zone = zone;
            Message = message;
            Document = document ?? message?.Document;
            _shadow = CreateChild("Shadow", 0);
            _paper = CreateChild("Paper", 1);
            Redraw();
            Lift(false);
        }

        private void Redraw()
        {
            var c = DocumentArt.Draw(Document, Message, _zone != null ? _zone.Today : 0, _page);
            _width = c.Width;
            _height = c.Height;
            foreach (var (at, accept) in _marks)
            {
                var mark = DocumentArt.StampMark(accept);
                int x0 = Mathf.RoundToInt(at.x + _width / 2f - mark.Width / 2f);
                int y0 = Mathf.RoundToInt(at.y + _height / 2f - mark.Height / 2f);
                Overlay(c, mark, x0, y0);
            }
            var shadow = new PixelCanvas(_width, _height);
            shadow.Fill(0, 0, _width, _height, new Color32(0, 0, 0, 90));
            Replace(_shadow, shadow.ToSprite(name + "_shadow", _width / 2, _height / 2));
            Replace(_paper, c.ToSprite(name + "_paper", _width / 2, _height / 2));
            if (Document is Rulebook book)
            {
                _drawnRules = book.Version;
                _drawnDay = _zone != null ? _zone.Today : 0;
            }
        }

        /// <summary>Ink the stamp's mark onto the paper at a local point (only inside the paper).</summary>
        public void AddStampMark(Vector2 local, bool accept)
        {
            float x = Mathf.Clamp(local.x, -_width / 2f + 22, _width / 2f - 22);
            float y = Mathf.Clamp(local.y, -_height / 2f + 7, _height / 2f - 7);
            _marks.Add((new Vector2(x, y), accept));
            Redraw();
        }

        private static void Overlay(PixelCanvas target, PixelCanvas source, int x0, int y0)
        {
            for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
            {
                var p = source.Get(x, y);
                if (p.a == 0) continue;
                int tx = x0 + x, ty = y0 + y;
                if (tx < 1 || ty < 1 || tx >= target.Width - 1 || ty >= target.Height - 1) continue;
                target.Set(tx, ty, p);
            }
        }

        /// <summary>Draw order on the desk: the work zone gives each paper a band of two orders.</summary>
        public void SetOrder(int order)
        {
            _shadow.sortingOrder = order;
            _paper.sortingOrder = order + 1;
        }

        protected override int Priority => 15; // over the chart, the drawer and the tube halves, under the frame

        protected override bool HitTest(Vector2 p) =>
            _width > 0 && Mathf.Abs(p.x) <= _width / 2f && Mathf.Abs(p.y) <= _height / 2f;

        /// <summary>The paper is already in the hand (torn off the printer, pulled from its slot), held at <paramref name="grab"/>.</summary>
        public void BeginHeld(Vector2 grab)
        {
            _grab = grab;
            _held = true;
            _moved = true;
            PickedUpAt = transform.localPosition;
            HandOver(this);
            Lift(true);
            _zone.BringToFront(this);
        }

        protected override void OnPress(Vector2 p)
        {
            _grab = p;
            _held = true;
            _moved = false;
            PickedUpAt = _slide < 1 ? _slideTo : transform.localPosition;
            _slide = 1;
            Lift(true);
            _zone.BringToFront(this);
            Play(ControlSounds.Paper, 0.6f); // paper lifted off the desk
        }

        protected override void OnDrag(Vector2 p)
        {
            if (!_held) return;
            // Move so the point we hold stays under the mouse, in whole pixels.
            Vector2 delta = p - _grab;
            delta = new Vector2(Mathf.Round(delta.x), Mathf.Round(delta.y));
            if (delta == Vector2.zero) return;
            _moved = true;
            transform.localPosition += ToLocal(delta);
            _zone.Hover(this);
        }

        protected override void OnRelease(Vector2 p)
        {
            if (!_held) return;
            _held = false;
            Lift(false);
            if (!_moved && Document is Rulebook book)
            {
                TurnPage(book, p.x < 0 ? -1 : 1);
                return;
            }
            _zone.Dropped(this);
        }

        /// <summary>A click on the open rulebook, without dragging it: the left half turns back, the right half turns on.</summary>
        private void TurnPage(Rulebook book, int by)
        {
            int page = Mathf.Clamp(_page + by, 0, DocumentArt.PageCount(book, _zone.Today) - 1);
            if (page == _page) return;
            _page = page;
            Redraw();
            Play(ControlSounds.Paper, 0.6f, 1.2f);
        }

        protected override void Draw()
        {
            if (_slide < 1)
            {
                _slide = Mathf.Min(1, _slide + Time.deltaTime / SlideSeconds);
                transform.localPosition = Vector3.Lerp(_slideFrom, _slideTo, Mathf.SmoothStep(0, 1, _slide));
            }
            // The rulebook on the desk takes in new rules as they arrive.
            if (Document is Rulebook book && (book.Version != _drawnRules || _zone.Today != _drawnDay)) Redraw();
        }

        /// <summary>Held paper floats a little: its shadow drops further away.</summary>
        private void Lift(bool lifted)
        {
            _paper.transform.localPosition = ToLocal(lifted ? new Vector2(-1, 1) : Vector2.zero);
            _shadow.transform.localPosition = ToLocal(lifted ? new Vector2(2, -2) : new Vector2(1, -1));
        }
    }
}
