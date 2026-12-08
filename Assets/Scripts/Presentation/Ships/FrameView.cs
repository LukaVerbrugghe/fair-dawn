using System;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Intercom;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// The persistent frame (GDD section 3), the same in every room: the room arrows and the room's
    /// name, the ship's clock, and a repeat of the intercom lamp, so a new message is noticed from
    /// any room, and along the bottom the alert meter (how well the enemy has us plotted: empty =
    /// unseen, yellow = searching, blinking red = plotted, it can fire back) and the hull. Sits on the camera.
    /// </summary>
    public sealed class FrameView : ControlView
    {
        // A wide, low strip along the top right: it fills the free corner over the command post's
        // tubes (Luka) and stays clear of the printer and print lever when the computer is in view.
        private const int Width = 120;
        private const int Height = 34;
        private const int ArrowWidth = 13;
        private const int ArrowHeight = 9;
        private const int ClockRadius = 12;

        [SerializeField] private RoomRail _rail;
        [SerializeField] private ShipHost _ship;
        [SerializeField] private IntercomView _intercom;

        // Local pixel layout, origin in the middle of the plate.
        private static readonly Vector2 UpArrow = new Vector2(38, 7);
        private static readonly Vector2 DownArrow = new Vector2(38, -5);
        private static readonly Vector2 ClockCentre = new Vector2(-44, 0);
        private static readonly Vector2 LampCentre = new Vector2(51, 0);

        private PixelCanvas _canvas;
        private Sprite _sprite;
        private int _hover; // -1 up, +1 down, 0 none
        private int _pressed;
        private float _pressedUntil;
        private string _drawnKey;
        private float _blink;

        private void Awake()
        {
            _canvas = new PixelCanvas(Width, Height);
            _sprite = Own(_canvas.ToDynamicSprite("frame", Width / 2, Height / 2));
            CreateChild("Frame", 500).sprite = _sprite;
        }

        protected override int Priority => 20; // over whatever room control lies under the frame

        protected override bool HitTest(Vector2 p) => ArrowAt(p) != 0;

        private static int ArrowAt(Vector2 p)
        {
            if (InRect(p, UpArrow.x - ArrowWidth / 2f, UpArrow.y - ArrowHeight / 2f, ArrowWidth, ArrowHeight)) return -1;
            if (InRect(p, DownArrow.x - ArrowWidth / 2f, DownArrow.y - ArrowHeight / 2f, ArrowWidth, ArrowHeight)) return 1;
            return 0;
        }

        private bool _hovering;

        protected override void OnHover(bool hover) => _hovering = hover;

        protected override void OnPress(Vector2 p)
        {
            int arrow = ArrowAt(p);
            if (arrow == 0 || _rail == null) return;
            _pressed = arrow;
            _pressedUntil = Time.time + 0.15f;
            Play(Audio.ControlSounds.Press, 0.5f, 1.2f);
            _rail.Step(arrow);
        }

        protected override void OnDrag(Vector2 p) { }
        protected override void OnRelease(Vector2 p) { }

        /// <summary>ControlView only reports hover as a flag; this finds which arrow, for the highlight.</summary>
        private int ArrowUnderMouse()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var camera = Camera.main;
            if (!_hovering || mouse == null || camera == null) return 0;
            Vector3 world = camera.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector3 local = transform.InverseTransformPoint(world) * PixelCanvas.PixelsPerUnit;
            return ArrowAt(new Vector2(local.x, local.y));
        }

        protected override void Draw()
        {
            _hover = ArrowUnderMouse();
            _blink += Time.deltaTime;
            if (Time.time > _pressedUntil) _pressed = 0;
            int room = _rail != null ? _rail.Current : 0;
            int rooms = _rail != null ? _rail.Count : 1;
            double hours = _ship != null ? _ship.Ship.ClockHours : 0;
            int minute = (int)Math.Floor(hours * 60);
            Urgency? unread = _intercom != null ? _intercom.Unread : null;
            bool lampOn = unread != null && (unread != Urgency.Decision || Mathf.Repeat(_blink, 0.8f) < 0.5f);

            var range = _ship != null ? _ship.Ship.Range : null;
            var alert = range?.Alert ?? Simulation.Detection.AlertLevel.Unseen;
            int meter = (int)Math.Round((range?.AlertMeter ?? 0) * 18);
            int hull = (int)Math.Round((range?.Hull ?? 100) / 100 * 18);
            bool alertOn = alert != Simulation.Detection.AlertLevel.Plotted || Mathf.Repeat(_blink, 0.6f) < 0.4f;
            string key = $"{room}/{rooms}/{minute}/{unread}/{lampOn}/{_hover}/{_pressed}/{alert}/{meter}/{hull}/{alertOn}";
            if (key == _drawnKey) return;
            _drawnKey = key;

            _canvas.CopyFrom(PlateArt.Draw(Width, Height, ""));
            DrawArrow(UpArrow, true, room > 0, _hover == -1, _pressed == -1);
            DrawArrow(DownArrow, false, room < rooms - 1, _hover == 1, _pressed == 1);

            // The room's name on a window next to the clock, like a deck sign.
            string name = _rail != null ? _rail.CurrentName : "";
            int nx = 32, nw = 58;
            _canvas.Fill(nx, 19, nw, 11, PlaceholderPalette.PlateDark);
            _canvas.Fill(nx + 1, 20, nw - 2, 9, PlaceholderPalette.WindowGlass);
            _canvas.Text(nx + (nw - PixelFont.Measure(name)) / 2, 22, name, PlaceholderPalette.WindowDigits);

            // Alert meter (A) and hull (H) along the bottom.
            var alertColour = alert == Simulation.Detection.AlertLevel.Plotted ? PlaceholderPalette.RedLight : PlaceholderPalette.Hazard;
            DrawBar(32, "A", meter, alertOn ? alertColour : PlaceholderPalette.RedDark);
            var hullColour = hull > 9 ? PlaceholderPalette.Green : hull > 5 ? PlaceholderPalette.Hazard : PlaceholderPalette.RedLight;
            DrawBar(64, "H", hull, hullColour);

            DrawClock(hours);

            // The intercom repeat lamp: same colour as the printer's lamp, red blinks.
            float lx = Width / 2f + LampCentre.x - 0.5f, ly = Height / 2f + LampCentre.y - 0.5f;
            _canvas.Disc(lx, ly, 5.2f, PlaceholderPalette.PlateDark);
            _canvas.Disc(lx, ly, 4.2f, lampOn ? LampColour(unread.Value) : PlaceholderPalette.LampOff);
            if (lampOn) _canvas.Set((int)lx - 1, (int)ly + 1, PlaceholderPalette.LampGlow);

            _canvas.WriteTo(_sprite.texture);
        }

        /// <summary>A labelled bar 18 pixels long inside, filled to <paramref name="filled"/>.</summary>
        private void DrawBar(int x, string label, int filled, Color32 colour)
        {
            const int y = 7;
            _canvas.Text(x + 1, y + 1, label, PlaceholderPalette.Engraving);
            int bx = x + 6;
            _canvas.Fill(bx, y, 20, 8, PlaceholderPalette.PlateDark);
            _canvas.Fill(bx + 1, y + 1, 18, 6, PlaceholderPalette.WindowGlass);
            if (filled > 0) _canvas.Fill(bx + 1, y + 1, Mathf.Clamp(filled, 0, 18), 6, colour);
            for (int t = 6; t < 18; t += 6) _canvas.Set(bx + 1 + t, y + 1, PlaceholderPalette.PlateDark);
        }

        private void DrawArrow(Vector2 centre, bool up, bool enabled, bool hover, bool pressed)
        {
            int x = Width / 2 + (int)centre.x - ArrowWidth / 2;
            int y = Height / 2 + (int)centre.y - ArrowHeight / 2;
            _canvas.Fill(x, y, ArrowWidth, ArrowHeight, PlaceholderPalette.PlateDark);
            var cap = pressed ? PlaceholderPalette.Plate : hover && enabled ? PlaceholderPalette.Rivet : PlaceholderPalette.PlateLight;
            _canvas.Fill(x + 1, y + 1, ArrowWidth - 2, ArrowHeight - 2, cap);
            var ink = enabled ? PlaceholderPalette.Engraving : PlaceholderPalette.Plate;
            // A solid triangle, 7 wide and 4 high; rows count upwards (canvas y is up).
            int cx = x + ArrowWidth / 2, cy = y + ArrowHeight / 2 + (pressed ? 0 : 1);
            for (int row = 0; row < 4; row++)
            {
                int half = up ? 3 - row : row;
                _canvas.Fill(cx - half, cy - 2 + row, half * 2 + 1, 1, ink);
            }
        }

        private void DrawClock(double hours)
        {
            float cx = Width / 2f + ClockCentre.x - 0.5f, cy = Height / 2f + ClockCentre.y - 0.5f;
            _canvas.Disc(cx, cy, ClockRadius + 1, PlaceholderPalette.BrassDark);
            _canvas.Ring(cx, cy, ClockRadius - 1, ClockRadius + 1, PlaceholderPalette.Brass);
            _canvas.Disc(cx, cy, ClockRadius - 1, PlaceholderPalette.Paper);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30 * Mathf.Deg2Rad;
                float r = i % 3 == 0 ? ClockRadius - 4 : ClockRadius - 2.5f;
                _canvas.Line(cx + Mathf.Sin(a) * r, cy + Mathf.Cos(a) * r,
                    cx + Mathf.Sin(a) * (ClockRadius - 2), cy + Mathf.Cos(a) * (ClockRadius - 2), PlaceholderPalette.PaperDark);
            }
            // The minute hand jumps once a minute; the hour hand creeps.
            float minutes = (float)Math.Floor(hours * 60 % 60);
            float hourAngle = (float)(hours % 12 / 12 * 360) * Mathf.Deg2Rad;
            float minuteAngle = minutes / 60 * 360 * Mathf.Deg2Rad;
            _canvas.Line(cx, cy, cx + Mathf.Sin(minuteAngle) * (ClockRadius - 3), cy + Mathf.Cos(minuteAngle) * (ClockRadius - 3), PlaceholderPalette.Ink);
            _canvas.Line(cx, cy, cx + Mathf.Sin(hourAngle) * (ClockRadius - 5), cy + Mathf.Cos(hourAngle) * (ClockRadius - 5), PlaceholderPalette.Red);
            _canvas.Set((int)Math.Round(cx), (int)Math.Round(cy), PlaceholderPalette.BrassDark);
        }

        private static Color32 LampColour(Urgency urgency) => urgency switch
        {
            Urgency.Decision => PlaceholderPalette.RedLight,
            Urgency.Information => PlaceholderPalette.HazardLight,
            _ => PlaceholderPalette.Green,
        };
    }
}
