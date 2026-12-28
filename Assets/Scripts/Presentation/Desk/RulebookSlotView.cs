using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Campaign;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// The rulebook's slot by the desk (GDD section 4.4). Pull the book out to lay it open on the
    /// desk and check an order against today's rules. Drop it on the slot to put it back, or click the
    /// empty slot. The slot
    /// stays empty until the first rules arrive.
    /// </summary>
    public sealed class RulebookSlotView : ControlView
    {
        private const int Width = 56;
        private const int Height = 34;
        private static readonly Color32 Cover = new Color32(70, 40, 40, 255);
        private static readonly Color32 CoverLight = new Color32(96, 58, 54, 255);

        [SerializeField] private ShipHost _ship;
        [SerializeField] private WorkZoneView _zone;

        private SpriteRenderer _book;
        private Sprite _idle, _lit;
        private bool _hover;

        private Rulebook Book => _ship != null && _ship.Campaign != null ? _ship.Campaign.Rulebook : null;

        /// <summary>The book is in the slot: there are rules, and no copy lies on the desk.</summary>
        private bool InSlot
        {
            get
            {
                var book = Book;
                if (book == null || book.Rules.Count == 0 || _zone == null) return false;
                foreach (var paper in _zone.Slips)
                    if (paper.Document == book) return false;
                return true;
            }
        }

        private void Awake()
        {
            CreateChild("Plate", 1).sprite = DrawPlate(Width, Height, Width / 2, Height / 2, DrawSlot);
            _idle = Own(DrawBook(false));
            _lit = Own(DrawBook(true));
            _book = CreateChild("Book", 2, new Vector2(0, 4));
            _book.sprite = _idle;
            _book.enabled = false;
        }

        private void Start()
        {
            if (_zone != null) _zone.SetBookSlot(transform.position, Width, Height);
        }

        protected override int Priority => 14; // under the papers on the desk

        protected override bool HitTest(Vector2 p) => InRect(p, -Width / 2f, -Height / 2f, Width, Height);

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            if (!InSlot)
            {
                if (_zone != null) _zone.ReturnBook(); // back from wherever it lies
                return;
            }
            Vector3 world = transform.TransformPoint(ToLocal(p));
            _zone.Take(Book, "Rulebook", world);
        }

        protected override void OnDrag(Vector2 p) { }
        protected override void OnRelease(Vector2 p) { }

        protected override void Draw()
        {
            bool inSlot = InSlot;
            bool over = _zone != null && _zone.BookOverSlot;
            _book.enabled = inSlot || over;
            _book.color = over ? new Color(1, 1, 1, 0.5f) : Color.white; // where it will go
            _book.sprite = _hover && inSlot ? _lit : _idle;
        }

        private static void DrawSlot(PixelCanvas c)
        {
            c.Fill(4, 10, Width - 8, Height - 13, PlaceholderPalette.PlateDark);
            c.Fill(5, 11, Width - 10, Height - 15, PlaceholderPalette.Slot);
        }

        /// <summary>A bound book lying spine-left in its slot, RULES on the cover.</summary>
        private Sprite DrawBook(bool lit)
        {
            const int w = 44, h = 17;
            var c = new PixelCanvas(w, h);
            c.Fill(0, 0, w, h, PlaceholderPalette.PaperDark);
            c.Fill(0, 1, w - 1, h - 1, lit ? CoverLight : Cover);
            c.Fill(0, 1, 4, h - 1, PlaceholderPalette.BrassDark);
            c.Text(w / 2 + 2 - PixelFont.Measure("RULES") / 2, h / 2 - 2, "RULES", PlaceholderPalette.Brass);
            return c.ToSprite(name + (lit ? "_book_lit" : "_book"), w / 2, h / 2);
        }
    }
}
