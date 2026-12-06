using System.Globalization;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Ships;
using UnityEngine;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// One half of the newest fire-order card, lying at the printer, next to the mouth of the tube it
    /// goes into (GDD section 4). Drag the half into the tube mouth to send it; dropped anywhere else
    /// it slides back. The lamp over the mouth burns while a canister is under way.
    /// </summary>
    public sealed class TubeStationView : ControlView
    {
        private const int HalfWidth = 50;
        private const int HalfHeight = 28;
        private const int PlateWidth = 86;
        private const int PlateHeight = 40;
        private const int MouthWidth = 22;
        private const int MouthHeight = 22;

        [SerializeField] private ShipHost _ship;
        [SerializeField] private HalfKind _kind;
        [Tooltip("Seconds a dropped half takes to slide back to the printer.")]
        [SerializeField, Min(0.01f)] private float _returnSeconds = 0.2f;

        // Layout in local pixels: the half on the left, the tube mouth on the right.
        private static readonly Vector2 HalfRest = new Vector2(-15, 4);
        private static readonly Vector2 MouthCentre = new Vector2(28, 2);

        private SpriteRenderer _plate, _mouth, _half;
        private Sprite _mouthOff, _mouthOn;
        private FireOrderCard _shownCard;   // the card whose half is drawn on the tray
        private FireOrderCard _sentCard;    // dropped in the tube; hidden until the ship takes it
        private bool _dragging;
        private Vector2 _grab;
        private Vector2 _position = HalfRest;
        private Vector2 _returnFrom;
        private float _returnT = 1;
        private bool _hover;

        private Ship Ship => _ship != null ? _ship.Ship : null;
        /// <summary>The half on the tray, unless the player just dropped it in the tube.</summary>
        private CardHalf? Half
        {
            get
            {
                var half = Ship?.AtPrinter(_kind);
                return half != null && half.Value.Card != _sentCard ? half : null;
            }
        }

        private void Awake()
        {
            _plate = CreateChild("Plate", 0);
            _plate.sprite = DrawPlate(PlateWidth, PlateHeight, PlateWidth / 2, PlateHeight / 2, c =>
            {
                // The tray the half lands in: a recessed outline.
                int x = PlateWidth / 2 + (int)HalfRest.x - HalfWidth / 2 - 1;
                int y = PlateHeight / 2 + (int)HalfRest.y - HalfHeight / 2 - 1;
                c.Outline(x, y, HalfWidth + 2, HalfHeight + 2, PlaceholderPalette.PlateDark);
            });
            _mouthOff = Own(DrawMouth(false));
            _mouthOn = Own(DrawMouth(true));
            _mouth = CreateChild("Mouth", 1, MouthCentre);
            _mouth.sprite = _mouthOff;
            _half = CreateChild("Half", 20, HalfRest);
        }

        private void Start()
        {
            if (Ship == null) return;
            Ship.Tube(_kind).Sent += _ => Play(ControlSounds.Tube, 0.8f);
        }

        protected override int Priority => _dragging ? 10 : 0;

        protected override bool HitTest(Vector2 p) =>
            Half != null && InRect(p, _position.x - HalfWidth / 2f, _position.y - HalfHeight / 2f, HalfWidth, HalfHeight);

        protected override void OnHover(bool hover) => _hover = hover;

        protected override void OnPress(Vector2 p)
        {
            if (Half == null) return;
            _dragging = true;
            _grab = p - _position;
            _returnT = 1;
            Play(ControlSounds.Unpress, 0.4f, 1.3f); // paper lifted off the tray
        }

        protected override void OnDrag(Vector2 p)
        {
            if (_dragging) _position = p - _grab;
        }

        protected override void OnRelease(Vector2 p)
        {
            if (!_dragging) return;
            _dragging = false;
            if (OverMouth(p) && Ship != null)
            {
                Ship.SendHalf(_kind);
                _sentCard = Half?.Card;
                _position = HalfRest;
                return;
            }
            _returnFrom = _position;
            _returnT = 0;
        }

        private static bool OverMouth(Vector2 p) =>
            InRect(p, MouthCentre.x - MouthWidth / 2f - 4, MouthCentre.y - MouthHeight / 2f - 4, MouthWidth + 8, MouthHeight + 8);

        protected override void Draw()
        {
            if (Ship == null) return;
            var half = Half;
            if (half == null)
            {
                if (_shownCard != null) Replace(_half, null);
                _shownCard = null;
                _dragging = false;
            }
            else if (half.Value.Card != _shownCard)
            {
                // A new print lands on the tray (it replaces an older half lying there).
                _shownCard = half.Value.Card;
                Replace(_half, DrawHalf(half.Value));
                _position = HalfRest;
                _returnT = 1;
            }

            if (_returnT < 1)
            {
                _returnT = Mathf.Min(1, _returnT + Time.deltaTime / _returnSeconds);
                float e = 1 - (1 - _returnT) * (1 - _returnT);
                _position = Vector2.Lerp(_returnFrom, HalfRest, e);
            }
            _half.transform.localPosition = ToLocal(_position);
            // Lifted while held: one pixel up and over, so it reads as off the tray.
            if (_dragging) _half.transform.localPosition += ToLocal(new Vector2(1, 1));

            bool busy = Ship.Tube(_kind).InTransit;
            _mouth.sprite = busy || (_dragging && OverMouth(_position + _grab)) ? _mouthOn : _mouthOff;
        }

        private Sprite DrawHalf(CardHalf half)
        {
            var c = new PixelCanvas(HalfWidth, HalfHeight);
            c.Fill(0, 0, HalfWidth, HalfHeight, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, HalfWidth - 2, HalfHeight - 2, PlaceholderPalette.Paper);
            // The torn edge on the side that was joined to the other half.
            for (int y = 1; y < HalfHeight - 1; y += 2)
                c.Set(_kind == HalfKind.Gun ? HalfWidth - 1 : 0, y, PlaceholderPalette.Clear);

            var card = half.Card;
            string number = card.Number.ToString("000", CultureInfo.InvariantCulture);
            string heading = (_kind == HalfKind.Gun ? "GUN " : "MAG ") + number;
            (string, string)[] lines = _kind == HalfKind.Gun
                ? new[]
                {
                    ("BRG", card.Solution.Bearing.ToString("000.0", CultureInfo.InvariantCulture)),
                    ("ELEV", card.Solution.Elevation.ToString("00.0", CultureInfo.InvariantCulture)),
                }
                : new[]
                {
                    ("SHELL", card.Load.Shell.ToString()),
                    ("CHARGE", card.Load.Charge.ToString(CultureInfo.InvariantCulture)),
                };
            c.Text((HalfWidth - PixelFont.Measure(heading)) / 2, HalfHeight - 8, heading, PlaceholderPalette.Ink);
            c.Fill(4, HalfHeight - 10, HalfWidth - 8, 1, PlaceholderPalette.PaperDark);
            int ly = HalfHeight - 17;
            foreach (var (label, value) in lines)
            {
                c.Text(4, ly, label, PlaceholderPalette.Ink);
                c.Text(HalfWidth - 4 - PixelFont.Measure(value), ly, value, PlaceholderPalette.Ink);
                ly -= 8;
            }
            return c.ToSprite(name + "_half", HalfWidth / 2, HalfHeight / 2);
        }

        /// <summary>The brass tube mouth seen end-on, with its in-transit lamp above.</summary>
        private Sprite DrawMouth(bool lit)
        {
            var c = new PixelCanvas(MouthWidth, MouthHeight + 6);
            float cx = MouthWidth / 2f - 0.5f, cy = MouthHeight / 2f - 0.5f;
            c.Disc(cx, cy, 10.5f, PlaceholderPalette.BrassDark);
            c.Ring(cx, cy, 7.5f, 10.5f, PlaceholderPalette.Brass);
            c.Ring(cx, cy, 9.5f, 10.5f, PlaceholderPalette.BrassLight);
            c.Disc(cx, cy, 6.5f, PlaceholderPalette.Slot);
            // The in-transit lamp, top right of the mouth.
            float lx = MouthWidth - 3.5f, ly = MouthHeight + 2.5f;
            c.Disc(lx, ly, 3f, lit ? PlaceholderPalette.LampOn : PlaceholderPalette.LampOff);
            if (lit) c.Set((int)lx - 1, (int)ly + 1, PlaceholderPalette.LampGlow);
            return c.ToSprite(name + (lit ? "_mouth_on" : "_mouth_off"), MouthWidth / 2, MouthHeight / 2);
        }
    }
}
