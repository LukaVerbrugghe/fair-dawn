using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Campaign;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// The orders desk's stamp drawer (GDD section 4.4): an ACCEPT and a REFUSE stamp in their
    /// pockets, and a window with today's date to check orders against. The shutter is down while
    /// the desk is closed or no order waits for a stamp. Pick a stamp up, carry it over an order
    /// lying on the desk and let go: the stamp comes down, inks its mark on the order and the
    /// order is decided. Let go anywhere else and it goes back to its pocket.
    /// </summary>
    public sealed class StampDrawerView : ControlView
    {
        private const int PlateWidth = 120;
        private const int PlateHeight = 44;
        private const int StampWidth = 32;
        private const int StampHeight = 18;
        private const int HeldOrder = 400;        // above every paper on the desk, under the frame
        private const float PressSeconds = 0.12f;  // the stamp held down on the paper
        private const float ReturnSeconds = 0.18f; // back into its pocket

        private static readonly Vector2 DayWindow = new Vector2(-42, 5);
        private static readonly Vector2[] Pockets = { new Vector2(-6, 5), new Vector2(36, 5) }; // ACCEPT, REFUSE
        private static readonly Color32 Wood = new Color32(120, 82, 50, 255);
        private static readonly Color32 WoodLight = new Color32(150, 108, 68, 255);
        private static readonly Color32 WoodDark = new Color32(82, 54, 34, 255);

        [SerializeField] private ShipHost _ship;
        [SerializeField] private WorkZoneView _zone;

        private SpriteRenderer _plate, _day, _shutter;
        private readonly SpriteRenderer[] _stamps = new SpriteRenderer[2];
        private readonly SpriteRenderer[] _shadows = new SpriteRenderer[2];
        private readonly Sprite[] _idle = new Sprite[2];
        private readonly Sprite[] _lit = new Sprite[2];
        private int _hover = -1;
        private int _held = -1;
        private Vector2 _grab;               // where on the stamp the hand holds it
        private Vector2 _at;                 // held stamp's centre, local pixels
        private int _moving = -1;            // stamp pressing down or flying home
        private float _pressLeft, _returnT;
        private Vector2 _returnFrom;
        private bool _open;
        private int _drawnDay = -1;
        private Vector2 _mouse;              // last mouse position seen, local pixels

        private CampaignRun Campaign => _ship != null ? _ship.Campaign : null;

        /// <summary>The shutter is up: the desk is open and an order waits for a stamp.</summary>
        public bool IsOpen => _open;

        private void Awake()
        {
            _plate = CreateChild("Plate", 1);
            _plate.sprite = DrawPlate(PlateWidth, PlateHeight, PlateWidth / 2, PlateHeight / 2, DrawRecesses);
            _day = CreateChild("Day", 2, DayWindow);
            for (int i = 0; i < 2; i++)
            {
                _idle[i] = Own(DrawStamp(i == 0, false));
                _lit[i] = Own(DrawStamp(i == 0, true));
                _shadows[i] = CreateChild(i == 0 ? "Accept Shadow" : "Refuse Shadow", 2, Pockets[i]);
                _shadows[i].sprite = Own(DrawShadow());
                _shadows[i].enabled = false;
                _stamps[i] = CreateChild(i == 0 ? "Accept Stamp" : "Refuse Stamp", 3, Pockets[i]);
                _stamps[i].sprite = _idle[i];
            }
            _shutter = CreateChild("Shutter", 6, new Vector2(15, 5));
            _shutter.sprite = Own(DrawShutter());
            SetDay(0);
        }

        protected override int Priority => 14; // under the papers on the desk

        protected override bool HitTest(Vector2 p)
        {
            _mouse = p;
            if (!_open) return InRect(p, -PlateWidth / 2f, -PlateHeight / 2f, PlateWidth, PlateHeight);
            return StampAt(p) >= 0;
        }

        private int StampAt(Vector2 p)
        {
            for (int i = 0; i < 2; i++)
                if (i != _moving && Mathf.Abs(p.x - Pockets[i].x) <= StampWidth / 2f && Mathf.Abs(p.y - Pockets[i].y) <= StampHeight / 2f)
                    return i;
            return -1;
        }

        protected override void OnHover(bool hover) =>
            SetHover(hover && _open && _held < 0 ? StampAt(_mouse) : -1);

        protected override void OnPress(Vector2 p)
        {
            if (!_open)
            {
                Play(ControlSounds.Rattle, 0.3f, 1.4f); // the shutter is locked
                return;
            }
            _held = StampAt(p);
            if (_held < 0) return;
            _grab = p - Pockets[_held];
            _at = Pockets[_held];
            _stamps[_held].sortingOrder = HeldOrder + 1;
            _shadows[_held].sortingOrder = HeldOrder;
            _shadows[_held].enabled = true;
            Place(_held, _at, lifted: true);
            Play(ControlSounds.Clack, 0.45f, 0.8f); // a heavy wooden stamp lifted out
        }

        protected override void OnDrag(Vector2 p)
        {
            if (_held < 0) return;
            Vector2 at = p - _grab;
            _at = new Vector2(Mathf.Round(at.x), Mathf.Round(at.y));
            Place(_held, _at, lifted: true);
        }

        protected override void OnRelease(Vector2 p)
        {
            if (_held < 0) return;
            int stamp = _held;
            _held = -1;
            bool accept = stamp == 0;

            Vector3 world = transform.TransformPoint(ToLocal(_at));
            Vector2 onPaper = default;
            var paper = _zone != null ? _zone.PaperAt(world, out onPaper) : null;
            var campaign = Campaign;
            bool decides = paper != null && paper.Order != null && campaign != null && campaign.DeskOpen
                           && Contains(campaign, paper.Order);
            if (decides)
            {
                campaign.Stamp(paper.Order, accept);
                paper.AddStampMark(onPaper, accept);
                Play(ControlSounds.Thud, 0.9f, 0.75f); // the stamp comes down hard
            }
            else if (paper != null) Play(ControlSounds.Press, 0.4f, 0.7f); // a dry tap: nothing to decide here

            // Stamp held down a moment, then home to its pocket.
            _moving = stamp;
            _pressLeft = paper != null ? PressSeconds : 0;
            _returnT = 0;
            _returnFrom = _at;
            Place(stamp, _at, lifted: false);
        }

        private static bool Contains(CampaignRun campaign, OrderCard order)
        {
            foreach (var waiting in campaign.Waiting)
                if (waiting == order) return true;
            return false;
        }

        protected override void Draw()
        {
            var campaign = Campaign;
            int day = campaign != null ? campaign.Day : 0;
            if (day != _drawnDay) SetDay(day);

            if (_moving >= 0) Animate();

            // The shutter goes up when an order waits and the desk is open; down once it is all
            // decided, but never on a stamp that is still out.
            bool open = campaign != null && campaign.DeskOpen && campaign.Waiting.Count > 0;
            if (open != _open && (open || (_held < 0 && _moving < 0)))
            {
                _open = open;
                _shutter.enabled = !open;
                Play(ControlSounds.Rattle, 0.5f, open ? 0.9f : 0.7f);
                if (!open) Play(ControlSounds.Thud, 0.35f, 1.2f);
            }
        }

        private void Animate()
        {
            int i = _moving;
            if (_pressLeft > 0)
            {
                _pressLeft -= Time.deltaTime;
                return;
            }
            _returnT = Mathf.Min(1, _returnT + Time.deltaTime / ReturnSeconds);
            float e = 1 - (1 - _returnT) * (1 - _returnT);
            Vector2 at = Vector2.Lerp(_returnFrom, Pockets[i], e);
            Place(i, new Vector2(Mathf.Round(at.x), Mathf.Round(at.y)), lifted: _returnT < 1);
            if (_returnT < 1) return;
            _stamps[i].sortingOrder = 3;
            _shadows[i].sortingOrder = 2;
            _shadows[i].enabled = false;
            _moving = -1;
            Play(ControlSounds.Clunk, 0.4f, 1.1f); // back in its pocket
        }

        private void Place(int i, Vector2 at, bool lifted)
        {
            _stamps[i].transform.localPosition = ToLocal(at + (lifted ? new Vector2(-1, 2) : Vector2.zero));
            _shadows[i].transform.localPosition = ToLocal(at + (lifted ? new Vector2(3, -3) : new Vector2(1, -1)));
        }

        private void SetHover(int stamp)
        {
            if (stamp == _hover) return;
            _hover = stamp;
            for (int i = 0; i < 2; i++) _stamps[i].sprite = i == stamp ? _lit[i] : _idle[i];
        }

        private void SetDay(int day)
        {
            _drawnDay = day;
            const int w = 26, h = 19;
            var c = new PixelCanvas(w, h);
            c.Fill(0, 0, w, h, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, w - 2, h - 2, PlaceholderPalette.WindowGlass);
            c.Text(w / 2 - PixelFont.Measure("DAY") / 2, 11, "DAY", PlaceholderPalette.WindowDigits);
            string n = day > 0 ? day.ToString() : "-";
            c.Text(w / 2 - PixelFont.Measure(n) / 2, 3, n, PlaceholderPalette.WindowDigits);
            Replace(_day, c.ToSprite(name + "_day", w / 2, h / 2));
        }

        /// <summary>The pockets the stamps lie in, cut into the plate.</summary>
        private static void DrawRecesses(PixelCanvas c)
        {
            foreach (var pocket in Pockets)
            {
                int x = Mathf.RoundToInt(pocket.x + PlateWidth / 2f - StampWidth / 2f) - 2;
                int y = Mathf.RoundToInt(pocket.y + PlateHeight / 2f - StampHeight / 2f) - 2;
                c.Fill(x, y, StampWidth + 4, StampHeight + 4, PlaceholderPalette.PlateDark);
                c.Fill(x + 1, y + 1, StampWidth + 2, StampHeight + 2, PlaceholderPalette.Slot);
            }
        }

        /// <summary>A wooden stamp seen from above: block, knob, and its word on the side, edged in its ink.</summary>
        private Sprite DrawStamp(bool accept, bool lit)
        {
            var c = new PixelCanvas(StampWidth, StampHeight);
            var ink = accept ? DocumentArt.AcceptInk : DocumentArt.StampInk;
            c.Fill(0, 0, StampWidth, StampHeight, ink);
            c.Fill(1, 1, StampWidth - 2, StampHeight - 2, WoodDark);
            c.Fill(2, 2, StampWidth - 4, StampHeight - 4, lit ? WoodLight : Wood);
            string word = accept ? "ACCEPT" : "REFUSE";
            c.Fill(StampWidth / 2 - PixelFont.Measure(word) / 2 - 1, 2, PixelFont.Measure(word) + 2, 7, PlaceholderPalette.PaperLight);
            c.Text(StampWidth / 2 - PixelFont.Measure(word) / 2, 3, word, ink);
            c.Disc(StampWidth / 2f, 13f, 4.5f, WoodDark);
            c.Disc(StampWidth / 2f, 13.5f, 3.5f, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            c.Set(StampWidth / 2 - 1, 15, PlaceholderPalette.BrassLight);
            return c.ToSprite(name + (accept ? "_accept" : "_refuse") + (lit ? "_lit" : ""), StampWidth / 2, StampHeight / 2);
        }

        private Sprite DrawShadow()
        {
            var c = new PixelCanvas(StampWidth, StampHeight);
            c.Fill(0, 0, StampWidth, StampHeight, new Color32(0, 0, 0, 90));
            return c.ToSprite(name + "_shadow", StampWidth / 2, StampHeight / 2);
        }

        /// <summary>A slatted steel shutter over both pockets.</summary>
        private Sprite DrawShutter()
        {
            const int w = 82, h = 26;
            var c = new PixelCanvas(w, h);
            c.Fill(0, 0, w, h, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, w - 2, h - 2, PlaceholderPalette.Plate);
            for (int y = 4; y < h - 2; y += 4) c.Fill(1, y, w - 2, 1, PlaceholderPalette.PlateDark);
            c.Fill(w / 2 - 6, 1, 12, 3, PlaceholderPalette.BrassDark);
            return c.ToSprite(name + "_shutter", w / 2, h / 2);
        }
    }
}
