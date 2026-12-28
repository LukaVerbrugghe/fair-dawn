using System.Collections.Generic;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Desk;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Intercom
{
    /// <summary>
    /// The intercom printer (GDD section 4): every incoming item is printed on a paper strip that
    /// feeds up out of the machine, newest at the bottom. The lamp shows the newest unread item's
    /// urgency: red for a decision, yellow for information, green for a result. Click the paper to
    /// acknowledge it and put the lamp out. With a work zone, drag an item off the paper to tear it
    /// off and lay it on the desk. Post (orders, letters, the newspaper) comes out face down: only
    /// scribbles show until it is torn off. Short reports can be read on the strip.
    /// </summary>
    public sealed class IntercomView : ControlView
    {
        private const int Width = 84;
        private const int PaperWidth = 74;
        private const int PaperBottom = 22;
        private const int LineHeight = 7;

        [Tooltip("Height of the machine, native pixels; the paper grows with it.")]
        [SerializeField, Min(80)] private int _height = 104;
        [Tooltip("Seconds to print one line.")]
        [SerializeField, Min(0.01f)] private float _lineSeconds = 0.15f;
        [Tooltip("The desk that torn-off items go to. Without one, items stay on the paper.")]
        [SerializeField] private WorkZoneView _workZone;

        private readonly List<IntercomMessage> _messages = new List<IntercomMessage>(); // still on the paper
        private readonly List<(string text, bool heading, IntercomMessage message)> _lines = new List<(string, bool, IntercomMessage)>();
        private readonly List<(int bottom, IntercomMessage message)> _drawnLines = new List<(int, IntercomMessage)>();
        private PixelCanvas _canvas;
        private PixelCanvas _plate;
        private Sprite _sprite;
        private float _feed; // lines still to feed out of the printer (animation)
        private int _pendingTicks;
        private float _tickTimer;
        private RunningSound _chatter;
        [Tooltip("How loud the printer chatters while it prints.")]
        [SerializeField, Range(0, 1)] private float _chatterVolume = 0.5f;
        private Urgency? _unread;
        private bool _hover;
        private bool _dirty = true;
        private float _blink;

        private int Height => _height;
        private int PaperHeight => _height - 32;

        public IntercomPrinter Printer { get; private set; }

        /// <summary>The urgency the lamp shows: the most urgent unread item, or null when all are read.</summary>
        public Urgency? Unread => _unread;

        private void Awake()
        {
            _canvas = new PixelCanvas(Width, Height);
            _plate = PlateArt.Draw(Width, Height, "INTERCOM");
            _sprite = Own(_canvas.ToDynamicSprite("intercom", Width / 2, Height / 2));
            CreateChild("Printer", 1).sprite = _sprite;
        }

        public void Bind(IntercomPrinter printer)
        {
            Printer = printer;
            printer.MessagePrinted += OnPrinted;
            foreach (var message in printer.Printed) OnPrinted(message);
            if (_workZone != null) _workZone.Cleared += TearOffAll;
        }

        /// <summary>A day ended: the old strip is torn off, and the morning starts on clean paper.</summary>
        private void TearOffAll()
        {
            _messages.Clear();
            _lines.Clear();
            _feed = 0;
            _pendingTicks = 0;
            _unread = null;
            _dirty = true;
        }

        protected override void OnDestroy()
        {
            if (_workZone != null) _workZone.Cleared -= TearOffAll;
            base.OnDestroy();
        }

        private void OnPrinted(IntercomMessage message)
        {
            _messages.Add(message);
            int before = _lines.Count;
            AddLines(message);
            int added = _lines.Count - before + 1;
            _feed += added;
            _pendingTicks += added;
            // A decision outranks information, which outranks a result, until acknowledged.
            if (_unread == null || message.Urgency < _unread.Value) _unread = message.Urgency;
            _dirty = true;
        }

        protected override bool HitTest(Vector2 p) => Mathf.Abs(p.x) < Width / 2f && Mathf.Abs(p.y) < Height / 2f;

        private IntercomMessage _hoverMessage;

        protected override void OnHover(bool hover)
        {
            if (hover != _hover) _dirty = true;
            _hover = hover;
            if (_workZone == null) return;
            // Light up the item under the mouse, to show what a drag would tear off.
            IntercomMessage under = null;
            var camera = Camera.main;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (hover && camera != null && mouse != null)
            {
                Vector3 local = transform.InverseTransformPoint(camera.ScreenToWorldPoint(mouse.position.ReadValue())) * PixelCanvas.PixelsPerUnit;
                under = MessageAt(new Vector2(local.x, local.y));
            }
            if (under != _hoverMessage) _dirty = true;
            _hoverMessage = under;
        }

        private void AddLines(IntercomMessage message)
        {
            if (_lines.Count > 0) _lines.Add(("", false, null)); // drawn as a perforation
            if (Hidden(message))
            {
                // Only a hint of a text, always as long, so more post fits on the strip.
                var hints = DocumentArt.Wrap(string.Join(" ", message.Lines), PaperWidth - 12);
                for (int i = 0; i < 3; i++) _lines.Add((i < hints.Count ? hints[i] : message.Heading, false, message));
                return;
            }
            var heading = DocumentArt.Wrap(message.Heading, PaperWidth - 6);
            for (int i = 0; i < heading.Count; i++) _lines.Add((heading[i], i == heading.Count - 1, message));
            // The strip only announces a long letter; it is read on the desk.
            const int most = 3;
            foreach (var line in message.Lines)
            {
                var parts = DocumentArt.Wrap(line, PaperWidth - 6);
                for (int i = 0; i < parts.Count && i < most; i++)
                    _lines.Add((i == most - 1 && parts.Count > most ? "..." : parts[i], false, message));
            }
        }

        private bool Hidden(IntercomMessage message) => _workZone != null && message.Document != null;

        /// <summary>The item printed on the paper at a local point, or null.</summary>
        private IntercomMessage MessageAt(Vector2 p)
        {
            int y = Mathf.RoundToInt(p.y + Height / 2f);
            int px = (Width - PaperWidth) / 2;
            if (p.x + Width / 2f < px || p.x + Width / 2f > px + PaperWidth) return null;
            foreach (var (bottom, message) in _drawnLines)
                if (message != null && y >= bottom - 2 && y < bottom - 2 + LineHeight) return message;
            return null;
        }

        protected override void OnPress(Vector2 p)
        {
            if (_workZone == null) return;
            var message = MessageAt(p);
            if (message == null) return;

            // Tear the item off: it leaves the paper and the hand keeps holding it on the desk.
            _messages.Remove(message);
            _lines.Clear();
            foreach (var m in _messages) AddLines(m);
            _feed = 0;
            if (_messages.Count == 0 || message.Urgency == _unread) _unread = null;
            _dirty = true;
            var camera = Camera.main;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (camera == null || mouse == null) return;
            _workZone.Take(message, camera.ScreenToWorldPoint(mouse.position.ReadValue()));
        }

        protected override void OnDrag(Vector2 p) { }

        protected override void OnRelease(Vector2 p)
        {
            if (!HitTest(p) || _unread == null) return;
            _unread = null;
            _dirty = true;
            Play(ControlSounds.Tick, 0.5f, 0.8f);
        }

        protected override void Draw()
        {
            // Feed the paper up line by line, with a printer chatter for each.
            if (_feed > 0)
            {
                _feed = Mathf.Max(0, _feed - Time.deltaTime / _lineSeconds);
                _dirty = true;
            }
            _tickTimer -= Time.deltaTime;
            if (_pendingTicks > 0 && _tickTimer <= 0)
            {
                _pendingTicks--;
                _tickTimer = _lineSeconds;
                if (ControlSounds.Teleprinter == null) Play(ControlSounds.Rattle, 0.18f, 2.2f);
            }
            if (ControlSounds.Teleprinter != null)
            {
                _chatter ??= new RunningSound(gameObject, holdSeconds: 0.1f);
                _chatter.Update(_pendingTicks > 0, null, ControlSounds.Teleprinter, null, _chatterVolume * Hearing.Level(transform));
            }
            if (_unread != null)
            {
                _blink += Time.deltaTime;
                _dirty = true;
            }
            if (!_dirty) return;
            _dirty = false;
            Redraw();
        }

        private void Redraw()
        {
            var c = _canvas;
            c.CopyFrom(_plate);

            // The paper slot and the strip coming out of it.
            int px = (Width - PaperWidth) / 2;
            c.Fill(px - 1, PaperBottom - 3, PaperWidth + 2, 3, PlaceholderPalette.Slot);
            c.Fill(px, PaperBottom, PaperWidth, PaperHeight, PlaceholderPalette.Paper);
            c.Fill(px, PaperBottom, PaperWidth, 1, PlaceholderPalette.PaperDark);
            if (_hover && _unread != null) c.Outline(px, PaperBottom, PaperWidth, PaperHeight, PlaceholderPalette.PaperDark);

            // Lines run upwards from the slot; the newest one is just above it while the paper feeds.
            float offset = _feed * LineHeight;
            _drawnLines.Clear();
            int visible = PaperHeight / LineHeight + 1;
            for (int i = 0; i < visible && i < _lines.Count; i++)
            {
                var (text, heading, message) = _lines[_lines.Count - 1 - i];
                int y = PaperBottom + 3 + i * LineHeight - Mathf.RoundToInt(offset);
                if (y < PaperBottom + 1 || y > PaperBottom + PaperHeight - 6) continue;
                _drawnLines.Add((y, message));
                if (_hover && message != null && message == _hoverMessage)
                    c.Fill(px + 1, y - 2, PaperWidth - 2, LineHeight, PlaceholderPalette.PaperLight);
                if (message == null)
                {
                    // Little holes from edge to edge, and a nick at both sides: here one item ends.
                    for (int x = 1; x < PaperWidth - 1; x += 3) c.Fill(px + x, y + 2, 2, 1, PlaceholderPalette.Slot);
                    c.Fill(px, y + 1, 1, 3, PlaceholderPalette.Slot);
                    c.Fill(px + PaperWidth - 1, y + 1, 1, 3, PlaceholderPalette.Slot);
                    continue;
                }
                if (Hidden(message))
                {
                    c.Fill(px + 2, y - 1, 3, LineHeight - 1, LampColour(message.Urgency));
                    Scribble(c, px + 8, y, text, px + PaperWidth - 4);
                    continue;
                }
                c.Text(px + 3, y, text, PlaceholderPalette.Ink);
                if (heading) c.Fill(px + 3, y - 1, Mathf.Min(PaperWidth - 6, PixelFont.Measure(text)), 1, PlaceholderPalette.PaperDark);
            }

            FileOldItems();

            // Urgency lamp, top right of the machine.
            int lx = Width - 9, ly = Height - 9;
            bool on = _unread != null && (_unread == Urgency.Decision ? Mathf.Repeat(_blink, 0.8f) < 0.5f : true);
            c.Disc(lx + 0.5f, ly + 0.5f, 5f, PlaceholderPalette.PlateDark);
            c.Disc(lx + 0.5f, ly + 0.5f, 3.8f, on ? LampColour(_unread.Value) : PlaceholderPalette.LampOff);
            if (on) c.Set(lx - 1, ly + 1, PlaceholderPalette.LampGlow);
            c.WriteTo(_sprite.texture);
        }

        /// <summary>A line of writing too small to read: every word a wavy stroke.</summary>
        private static void Scribble(PixelCanvas c, int x, int y, string text, int end)
        {
            foreach (var word in text.Split(' '))
            {
                int width = PixelFont.Measure(word);
                for (int i = 0; i < width && x + i < end; i++) c.Set(x + i, y + 1 + (word[i / 4 % word.Length] + i) % 3, PlaceholderPalette.PaperDark);
                x += width + 4;
            }
        }

        /// <summary>
        /// Post and other items for later in the day that newer items push off the end of the paper
        /// go into the file by themselves. Anything else that runs off is old news.
        /// </summary>
        private void FileOldItems()
        {
            if (_workZone == null || _feed > 0) return;
            IntercomMessage lost = null;
            foreach (var message in _messages)
                if (message.Keep && !_drawnLines.Exists(line => line.message == message))
                {
                    lost = message;
                    break;
                }
            if (lost == null) return;
            _messages.Remove(lost);
            _lines.Clear();
            foreach (var m in _messages) AddLines(m);
            _dirty = true; // the next one, if any, follows in the next frame
            _workZone.Deliver(lost, transform.TransformPoint(new Vector3(Width, 0, 0) / PixelCanvas.PixelsPerUnit));
        }

        private static Color32 LampColour(Urgency urgency) => urgency switch
        {
            Urgency.Decision => PlaceholderPalette.RedLight,
            Urgency.Information => PlaceholderPalette.HazardLight,
            _ => PlaceholderPalette.Green,
        };
    }
}
