using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Maths;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FairDawn.Presentation.Chart
{
    /// <summary>
    /// The gridded chart on the command post's work zone (GDD sections 4 and 7). Scroll to zoom
    /// through three levels (10 km, 1 km and 100 m squares); right-drag (or left-drag on bare sea)
    /// moves the paper; right-click erases the marker or line under the mouse. The tool knob picks
    /// what a left click does:
    /// MRK puts a marker of the kind on the marker knob (drag an existing one to move it),
    /// RUL measures from press to release and copies bearing and range to the scratch pad,
    /// BRG draws a line at the bearing set on the BRG LINE rings from the point clicked.
    /// Ends of rulers and lines snap to markers. The state lives in a <see cref="ChartBoard"/>.
    /// </summary>
    public sealed class ChartView : ControlView
    {
        public enum Tool { Mark, Ruler, Line }

        private static readonly float[] MetresPerPixel = { 500f, 50f, 5f };
        private static readonly string[] LevelNames = { "10 KM", "1 KM", "100 M" };
        private const float ClickPixels = 2f;
        private const float PickPixels = 5f;

        [SerializeField, Min(40)] private int _width = 280;
        [SerializeField, Min(40)] private int _height = 210;
        [Tooltip("Shows the grid reference under the mouse, of the marker, and the zoom level.")]
        [SerializeField] private NumberWindowView _readout;
        [Tooltip("MRK, RUL, BRG.")]
        [SerializeField] private ControlView _toolKnob; // a KnobView or LatchButtonsView (ISelector)
        [Tooltip("SHP, OBS, TGT.")]
        [SerializeField] private ControlView _markerKnob;
        [Tooltip("The bearing for the LINE tool.")]
        [SerializeField] private DigitRingsView _bearingRings;
        [Tooltip("Rings for a 100 m grid reference (column letter, row, two easting and two northing digits) with a PLOT key: drops a marker of the kind on the marker keys exactly there.")]
        [SerializeField] private DigitRingsView _plotRings;
        [Tooltip("Seconds for a zoom step.")]
        [SerializeField, Min(0.01f)] private float _zoomSeconds = 0.18f;

        private readonly ChartBoard _board = new ChartBoard();
        private PixelCanvas _canvas;
        private Sprite _sprite;
        private SeaPoint _centre = new SeaPoint(ChartGrid.Size / 2, ChartGrid.Size / 2);
        private float _mpp = MetresPerPixel[0];
        private int _level;
        private Vector2 _mouse;
        private bool _hover;
        private int _drawnVersion = -1;
        private bool _dirty = true;

        private Tool _tool = Tool.Mark;
        private MarkerKind _markerKind = MarkerKind.Ship;

        // Left button.
        private Vector2 _pressedAt;
        private SeaPoint _centreAtPress;
        private float _dragged;
        private bool _panning;
        private ChartMarker _moving;
        private SeaPoint _grabOffset;
        private bool _measuring;
        private SeaPoint _rulerFrom, _rulerTo;
        private int _rulerSteps;

        // Right button.
        private bool _rightHeld;
        private Vector2 _rightAt;
        private SeaPoint _centreAtRight;
        private float _rightDragged;

        private ChartMarker _lastMarker;
        private SeaPoint? _flyTo; // PLOT: the view glides here

        // Shots from the gun: where they came down, and shells still in the air.
        private readonly System.Collections.Generic.List<SeaPoint> _splashes = new System.Collections.Generic.List<SeaPoint>();
        private readonly System.Collections.Generic.List<SeaPoint> _shells = new System.Collections.Generic.List<SeaPoint>();

        public ChartBoard Board => _board;

        /// <summary>
        /// Names a marker from what the player was told: an observation post (ALFA) or an order's
        /// target, when the marker sits in the 100 m square its reference names. Null = unnamed.
        /// </summary>
        public System.Func<ChartMarker, string> NameFor { get; set; }
        public Tool CurrentTool => _tool;

        /// <summary>Zoom level: 0 = 10 km squares, 1 = 1 km, 2 = 100 m.</summary>
        public int Level => _level;

        private void Awake()
        {
            int plateWidth = _width + 8, plateHeight = _height + 22;
            Replace(CreateChild("Plate", 0), DrawPlate(plateWidth, plateHeight, plateWidth / 2, 14 + _height / 2));
            _canvas = new PixelCanvas(_width, _height);
            _sprite = Own(_canvas.ToDynamicSprite("chart", _width / 2, _height / 2));
            CreateChild("Chart", 1).sprite = _sprite;
            if (_plotRings != null) _plotRings.KeyPressed += Plot;
        }

        /// <summary>
        /// The PLOT key: read the grid reference off the rings, drop a marker of the chosen kind in
        /// the middle of that 100 m square, and glide the chart there at the 1 km zoom. A target
        /// marker lays the line of fire, and its reading goes to the scratch pad.
        /// </summary>
        private void Plot()
        {
            var reference = PlotReference();
            if (reference == null || !ChartGrid.TryParse(reference, out var point, out _))
            {
                Play(ControlSounds.Rattle, 0.5f, 1.2f); // a ring is between positions
                return;
            }
            var marker = _board.PlaceMarker(_markerKind, point);
            if (marker == null) return;
            _lastMarker = marker;
            _level = Mathf.Max(_level, 1);
            _flyTo = point;
            Play(ControlSounds.Clunk, 0.6f, 1.15f);
            _dirty = true;
        }

        /// <summary>"F5 80 20" from the rings, or null while any ring is between positions.</summary>
        private string PlotReference()
        {
            if (_plotRings.Rings < 6) return null;
            var d = new int[6];
            for (int i = 0; i < 6; i++)
            {
                d[i] = _plotRings.Digit(i);
                if (d[i] < 0) return null;
            }
            return $"{"ABCDEFGHIJ"[d[0]]}{d[1]} {d[2]}{d[3]} {d[4]}{d[5]}";
        }

        protected override bool HitTest(Vector2 p)
        {
            _mouse = p;
            return Mathf.Abs(p.x) < _width / 2f && Mathf.Abs(p.y) < _height / 2f;
        }

        protected override void OnHover(bool hover)
        {
            if (hover != _hover) _dirty = true;
            _hover = hover;
        }

        // --- Left button: the tool ---

        protected override void OnPress(Vector2 p)
        {
            _pressedAt = p;
            _centreAtPress = _centre;
            _dragged = 0;
            _panning = false;
            var point = ToSea(p);

            if (_tool == Tool.Mark)
            {
                _moving = _board.MarkerNear(point, PickPixels * _mpp, includeFixed: false);
                if (_moving != null)
                {
                    _grabOffset = _moving.Position - point;
                    Play(ControlSounds.Tick, 0.6f, 0.7f);
                }
            }
            else if (_tool == Tool.Ruler && ChartGrid.Contains(point))
            {
                _measuring = true;
                _rulerFrom = _rulerTo = Snap(point);
                _rulerSteps = 0;
                Play(ControlSounds.Tick, 0.6f, 0.75f);
            }
            _dirty = true;
        }

        protected override void OnDrag(Vector2 p)
        {
            _dragged = Mathf.Max(_dragged, Vector2.Distance(p, _pressedAt));
            if (_moving != null)
            {
                _board.MoveMarker(_moving.Id, PlaceSnap(ToSea(p) + _grabOffset));
                _lastMarker = _moving;
                return;
            }
            if (_measuring)
            {
                _rulerTo = ChartBoard.ClampToChart(Snap(ToSea(p)));
                // A tick for every grid square of the current zoom the ruler grows past.
                int steps = (int)(_rulerFrom.DistanceTo(_rulerTo) / ChartGrid.SquareSize(_level));
                if (steps != _rulerSteps)
                {
                    _rulerSteps = steps;
                    Play(ControlSounds.Tick, 0.25f, 1.5f);
                }
                _dirty = true;
                return;
            }
            if (_dragged < ClickPixels) return;
            _panning = true;
            Pan(p - _pressedAt, _centreAtPress);
        }

        protected override void OnRelease(Vector2 p)
        {
            var point = ToSea(p);
            if (_moving != null)
            {
                if (_dragged >= ClickPixels) Play(ControlSounds.Clunk, 0.5f, 1.3f);
                if (_moving.Kind == MarkerKind.Target && _dragged >= ClickPixels) _board.LayShot(_moving.Id); // the new reading to the pad
                _lastMarker = _moving;
                _moving = null;
            }
            else if (_measuring)
            {
                _measuring = false;
                if (Vector2.Distance(ToCanvas(_rulerFrom), ToCanvas(_rulerTo)) >= 3
                    && _board.DrawRuler(_rulerFrom, _rulerTo) != null)
                    Play(ControlSounds.Clack, 0.6f, 1.1f);
            }
            else if (!_panning && _dragged < ClickPixels && ChartGrid.Contains(point))
            {
                if (_tool == Tool.Mark)
                {
                    _lastMarker = _board.PlaceMarker(_markerKind, PlaceSnap(point));
                    Play(ControlSounds.Clunk, 0.55f, 1.25f);
                }
                else if (_tool == Tool.Line)
                {
                    double bearing = _bearingRings != null ? _bearingRings.Number : 0;
                    if (bearing < 0 || bearing >= 360)
                        Play(ControlSounds.Rattle, 0.5f, 1.2f); // rings between digits or past 359.9
                    else if (_board.DrawBearingLine(Snap(point), bearing) != null)
                        Play(ControlSounds.Clack, 0.6f, 0.95f);
                }
            }
            _panning = false;
            _dirty = true;
        }

        /// <summary>
        /// Shows the gun's splashes (oldest first) and shells in flight over the sea. Impacts appear
        /// on the chart by themselves when they can be seen (GDD section 4).
        /// </summary>
        public void ShowShots(System.Collections.Generic.IReadOnlyList<SeaPoint> splashes,
            System.Collections.Generic.IReadOnlyList<SeaPoint> shells)
        {
            if (!SameAs(_splashes, splashes) || !SameAs(_shells, shells)) _dirty = true;
            Copy(splashes, _splashes);
            Copy(shells, _shells);
        }

        private static bool SameAs(System.Collections.Generic.List<SeaPoint> mine, System.Collections.Generic.IReadOnlyList<SeaPoint> theirs)
        {
            if (mine.Count != theirs.Count) return false;
            for (int i = 0; i < mine.Count; i++) if (!mine[i].Equals(theirs[i])) return false;
            return true;
        }

        private static void Copy(System.Collections.Generic.IReadOnlyList<SeaPoint> from, System.Collections.Generic.List<SeaPoint> to)
        {
            to.Clear();
            for (int i = 0; i < from.Count; i++) to.Add(from[i]);
        }

        // --- Right button: move the paper, erase ---

        private void HandleRightButton()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame && _hover)
            {
                _rightHeld = true;
                _rightAt = _mouse;
                _centreAtRight = _centre;
                _rightDragged = 0;
            }
            else if (_rightHeld && mouse.rightButton.isPressed)
            {
                _rightDragged = Mathf.Max(_rightDragged, Vector2.Distance(_mouse, _rightAt));
                if (_rightDragged >= ClickPixels) Pan(_mouse - _rightAt, _centreAtRight);
            }
            else if (_rightHeld)
            {
                _rightHeld = false;
                if (_rightDragged >= ClickPixels) return;
                int id = _board.ItemNear(ToSea(_rightAt), PickPixels * _mpp);
                if (id != 0 && _board.Erase(id))
                {
                    if (_lastMarker != null && _lastMarker.Id == id) _lastMarker = null;
                    Play(ControlSounds.Thud, 0.45f, 1.5f);
                }
            }
        }

        private void Pan(Vector2 moved, SeaPoint from)
        {
            // Drag the paper: the point under the mouse stays under the mouse.
            _flyTo = null;
            _centre = Clamp(new SeaPoint(from.X - moved.x * _mpp, from.Y - moved.y * _mpp));
            _dirty = true;
        }

        // --- Per frame ---

        protected override void Draw()
        {
            ReadKnobs();
            HandleRightButton();
            HandleZoom();
            if (_hover || _board.Version != _drawnVersion) _dirty = true;
            if (!_dirty) return;
            _dirty = false;
            _drawnVersion = _board.Version;
            DrawChart();
            UpdateReadout();
        }

        private void ReadKnobs()
        {
            // While a knob turns between positions the last chosen one stays in use.
            int toolSelection = (_toolKnob as ISelector)?.Selection ?? -1;
            if (toolSelection >= 0)
            {
                var tool = (Tool)Mathf.Clamp(toolSelection, 0, 2);
                if (tool != _tool) { _tool = tool; _dirty = true; }
            }
            int markerSelection = (_markerKnob as ISelector)?.Selection ?? -1;
            if (markerSelection >= 0) _markerKind = (MarkerKind)Mathf.Clamp(markerSelection, 0, 2);
        }

        private void HandleZoom()
        {
            var mouse = Mouse.current;
            if (_hover && mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                int step = scroll > 0 ? 1 : scroll < 0 ? -1 : 0;
                int level = Mathf.Clamp(_level + step, 0, MetresPerPixel.Length - 1);
                if (level != _level)
                {
                    _level = level;
                    _flyTo = null; // the player takes over
                    Play(ControlSounds.Tick, 0.4f, 0.9f + level * 0.15f);
                }
            }

            // Ease towards the level's scale on a log curve, keeping the point under the mouse in place.
            float target = MetresPerPixel[_level];
            if (_flyTo is SeaPoint fly)
            {
                // PLOT: zoom and glide together until the marked point sits in the middle.
                float k = Mathf.Clamp01(Time.deltaTime / _zoomSeconds * 2.5f);
                _mpp = Mathf.Abs(Mathf.Log(target) - Mathf.Log(_mpp)) < 0.01f ? target : Mathf.Exp(Mathf.Lerp(Mathf.Log(_mpp), Mathf.Log(target), k));
                var c0 = new SeaPoint(_centre.X + (fly.X - _centre.X) * k, _centre.Y + (fly.Y - _centre.Y) * k);
                _centre = Clamp(c0);
                if (Mathf.Approximately(_mpp, target) && _centre.DistanceTo(Clamp(fly)) < _mpp) { _centre = Clamp(fly); _flyTo = null; }
                _dirty = true;
                return;
            }
            if (Mathf.Approximately(_mpp, target)) return;
            var anchor = _hover ? _mouse : Vector2.zero;
            var fixedPoint = ToSea(anchor);
            float rate = Time.deltaTime / _zoomSeconds;
            float logNow = Mathf.Log(_mpp), logTarget = Mathf.Log(target);
            _mpp = Mathf.Abs(logTarget - logNow) < 0.01f ? target : Mathf.Exp(Mathf.Lerp(logNow, logTarget, Mathf.Clamp01(rate * 2.5f)));
            _centre = Clamp(new SeaPoint(fixedPoint.X - anchor.x * _mpp, fixedPoint.Y - anchor.y * _mpp));
            _dirty = true;
        }

        /// <summary>
        /// Where a marker lands: at the finest zoom it drops into the middle of the 100 m square under
        /// the mouse, which is exactly the point that square's grid reference names.
        /// </summary>
        private SeaPoint PlaceSnap(SeaPoint p) =>
            _level == MetresPerPixel.Length - 1 ? ChartGrid.SquareCentre(p, _level) : p;

        /// <summary>The point, pulled onto a marker when one is within reach.</summary>
        private SeaPoint Snap(SeaPoint p)
        {
            var marker = _board.MarkerNear(p, PickPixels * _mpp);
            return marker != null ? marker.Position : p;
        }

        private SeaPoint ToSea(Vector2 local) => new SeaPoint(_centre.X + local.x * _mpp, _centre.Y + local.y * _mpp);

        private Vector2 ToCanvas(SeaPoint p) => new Vector2(
            _width / 2f + (float)(p.X - _centre.X) / _mpp,
            _height / 2f + (float)(p.Y - _centre.Y) / _mpp);

        private Vector2 MouseCanvas => _mouse + new Vector2(_width / 2f, _height / 2f);

        private static SeaPoint Clamp(SeaPoint p) => new SeaPoint(
            System.Math.Max(0, System.Math.Min(ChartGrid.Size, p.X)),
            System.Math.Max(0, System.Math.Min(ChartGrid.Size, p.Y)));

        // --- Drawing ---

        private void DrawChart()
        {
            var c = _canvas;
            c.Fill(0, 0, _width, _height, PlaceholderPalette.PlateDark);

            // The sea area of the chart; outside it the bare table shows.
            var sw = ToCanvas(new SeaPoint(0, 0));
            var ne = ToCanvas(new SeaPoint(ChartGrid.Size, ChartGrid.Size));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(sw.x)), y0 = Mathf.Max(0, Mathf.FloorToInt(sw.y));
            int x1 = Mathf.Min(_width, Mathf.CeilToInt(ne.x)), y1 = Mathf.Min(_height, Mathf.CeilToInt(ne.y));
            if (x1 > x0 && y1 > y0) c.Fill(x0, y0, x1 - x0, y1 - y0, PlaceholderPalette.Sea);

            // Finer lines first, so the coarser ones draw over them.
            DrawGridLines(c, 100, PlaceholderPalette.SeaLine, minPixels: 6);
            DrawGridLines(c, 1000, PlaceholderPalette.SeaLine, minPixels: 6);
            DrawGridLines(c, 1000, PlaceholderPalette.Rivet, minPixels: 30);
            DrawGridLines(c, ChartGrid.BigSquare, PlaceholderPalette.SeaMark, minPixels: 0);
            DrawSquareNames(c);
            DrawEdgeDigits(c);

            foreach (var line in _board.Lines) DrawLine(c, line.Kind, line.From, line.To, line.Bearing, false);
            if (_measuring && _rulerFrom.DistanceTo(_rulerTo) > 0)
                DrawLine(c, LineKind.Ruler, _rulerFrom, _rulerTo, _rulerFrom.BearingTo(_rulerTo), true);
            else if (_tool == Tool.Line && _hover && !_rightHeld && _bearingRings != null && _bearingRings.Number is double b && b >= 0 && b < 360)
            {
                // Ghost of the line a click would draw.
                var from = Snap(ToSea(_mouse));
                if (ChartGrid.Contains(from))
                    DrawSegment(c, ToCanvas(from), ToCanvas(from.Offset(b, ChartBoard.DistanceToEdge(from, b))), PlaceholderPalette.RedDark, 2);
            }

            for (int i = 0; i < _splashes.Count; i++) DrawSplash(c, ToCanvas(_splashes[i]), i == _splashes.Count - 1);
            foreach (var shell in _shells)
            {
                var p = ToCanvas(shell);
                c.Fill(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), 2, 2, PlaceholderPalette.LampOn);
            }

            var hovered = _hover ? _board.MarkerNear(ToSea(_mouse), PickPixels * _mpp) : null;
            foreach (var marker in _board.Markers)
                DrawMarker(c, marker.Kind, ToCanvas(marker.Position), marker == hovered || marker == _moving);
            DrawMarkerNames(c);

            DrawViewSquare(c);
            if (_hover && !_panning && !_rightHeld) DrawCursor(c);
            c.WriteTo(_sprite.texture);
        }

        private void DrawCursor(PixelCanvas c)
        {
            var m = MouseCanvas;
            int mx = Mathf.FloorToInt(m.x), my = Mathf.FloorToInt(m.y);
            var colour = PlaceholderPalette.Engraving;
            c.Set(mx - 3, my, colour); c.Set(mx - 2, my, colour);
            c.Set(mx + 2, my, colour); c.Set(mx + 3, my, colour);
            c.Set(mx, my - 3, colour); c.Set(mx, my - 2, colour);
            c.Set(mx, my + 2, colour); c.Set(mx, my + 3, colour);

            // The grid reference under the mouse, right next to it: no need to look away to the window.
            var at = ToSea(_mouse);
            if (!ChartGrid.Contains(at)) return;
            string text = ChartGrid.Reference(at, _level);
            int w = PixelFont.Measure(text);
            int lx = mx + 5, ly = my + 4;
            if (lx + w + 2 > _width) lx = mx - 5 - w;
            if (ly + 7 > _height) ly = my - 10;
            Label(c, new Vector2(lx, ly), text, PlaceholderPalette.LampGlow);
        }

        /// <summary>A white plume: a plus of foam, the newest with a ring of spray round it.</summary>
        private static void DrawSplash(PixelCanvas c, Vector2 at, bool newest)
        {
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
            var foam = newest ? PlaceholderPalette.LampGlow : PlaceholderPalette.SeaMark;
            if (newest) c.Ring(x + 0.5f, y + 0.5f, 3.5f, 4.5f, PlaceholderPalette.SeaMark);
            c.Fill(x - 1, y, 3, 1, foam);
            c.Fill(x, y - 1, 1, 3, foam);
        }

        /// <summary>When zoomed in, the big square the middle of the view lies in, in the top-left corner.</summary>
        private void DrawViewSquare(PixelCanvas c)
        {
            if (_level == 0) return;
            var centre = ToSea(Vector2.zero);
            if (!ChartGrid.Contains(centre)) return;
            string text = "SQ " + ChartGrid.Reference(centre, 0);
            int w = PixelFont.Measure(text);
            c.Fill(1, _height - 11, w + 6, 10, PlaceholderPalette.PlateDark);
            c.Outline(1, _height - 11, w + 6, 10, PlaceholderPalette.Rivet);
            c.Text(4, _height - 8, text, PlaceholderPalette.Engraving);
        }

        /// <summary>
        /// A small tag beside every placed marker: its name when it matches a reported reference,
        /// otherwise a number per kind in the order they were put down (T1, T2, S1, O1).
        /// </summary>
        private void DrawMarkerNames(PixelCanvas c)
        {
            int targets = 0, ships = 0, observers = 0;
            foreach (var marker in _board.Markers)
            {
                if (marker.Kind == MarkerKind.OwnShip) continue;
                string number = marker.Kind == MarkerKind.Target ? "T" + ++targets
                    : marker.Kind == MarkerKind.Ship ? "S" + ++ships : "O" + ++observers;
                string text = NameFor?.Invoke(marker) ?? number;
                var at = ToCanvas(marker.Position);
                if (at.x < -4 || at.y < -4 || at.x > _width + 4 || at.y > _height + 4) continue;
                var colour = marker.Kind == MarkerKind.Target ? PlaceholderPalette.RedLight
                    : marker.Kind == MarkerKind.Observer ? PlaceholderPalette.SeaMark : PlaceholderPalette.BrassLight;
                Label(c, at + new Vector2(6, -3), text, colour);
            }
        }

        private void DrawMarker(PixelCanvas c, MarkerKind kind, Vector2 at, bool lit)
        {
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
            switch (kind)
            {
                case MarkerKind.OwnShip:
                    // Our ship: a green hull inside a pale ring, so it is never mistaken for another ship.
                    c.Ring(x + 0.5f, y + 0.5f, 5f, 6f, PlaceholderPalette.Green);
                    c.Fill(x - 2, y - 3, 5, 6, PlaceholderPalette.PlateDark);
                    c.Fill(x - 1, y + 3, 3, 1, PlaceholderPalette.PlateDark);
                    c.Fill(x - 1, y - 2, 3, 5, PlaceholderPalette.Green);
                    c.Set(x, y + 3, PlaceholderPalette.Green);
                    break;
                case MarkerKind.Ship:
                    // A brass hull, bow up, with a dark outline.
                    c.Fill(x - 2, y - 3, 5, 6, PlaceholderPalette.PlateDark);
                    c.Fill(x - 1, y + 3, 3, 1, PlaceholderPalette.PlateDark);
                    c.Fill(x - 1, y - 2, 3, 5, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
                    c.Set(x, y + 3, lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
                    c.Set(x, y, PlaceholderPalette.BrassDark);
                    break;
                case MarkerKind.Observer:
                    // A pale triangle on a dark rim.
                    for (int row = 0; row < 6; row++)
                        c.Fill(x - 3 + row / 2, y - 3 + row, 7 - (row / 2) * 2, 1, PlaceholderPalette.PlateDark);
                    for (int row = 0; row < 4; row++)
                        c.Fill(x - 2 + row / 2, y - 2 + row, 5 - (row / 2) * 2, 1,
                            lit ? PlaceholderPalette.LampGlow : PlaceholderPalette.SeaMark);
                    break;
                default:
                    // A red ring with a centre dot.
                    c.Ring(x + 0.5f, y + 0.5f, 2.2f, 4.4f, PlaceholderPalette.RedDark);
                    c.Ring(x + 0.5f, y + 0.5f, 2.2f, 3.6f, lit ? PlaceholderPalette.LampOn : PlaceholderPalette.RedLight);
                    c.Set(x, y, lit ? PlaceholderPalette.LampOn : PlaceholderPalette.RedLight);
                    break;
            }
        }

        private void DrawLine(PixelCanvas c, LineKind kind, SeaPoint from, SeaPoint to, double bearing, bool live)
        {
            Vector2 a = ToCanvas(from), b = ToCanvas(to);
            if (kind == LineKind.Bearing)
            {
                DrawSegment(c, a, b, PlaceholderPalette.RedLight, 3);
                Label(c, a + (b - a).normalized * 14, ScratchEntry.FormatBearing((int)System.Math.Round(bearing * 10) % 3600), PlaceholderPalette.RedLight);
                return;
            }

            var colour = kind == LineKind.Shot ? PlaceholderPalette.Hazard : live ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass;
            DrawSegment(c, a, b, colour, 0);
            // Small cross ticks at both ends, like a pencilled measurement.
            Vector2 across = Vector2.Perpendicular((b - a).normalized) * 2;
            c.Line(a.x - across.x, a.y - across.y, a.x + across.x, a.y + across.y, colour);
            c.Line(b.x - across.x, b.y - across.y, b.x + across.x, b.y + across.y, colour);
            var measured = ChartBoard.Measure(from, to);
            string text = $"{ScratchEntry.FormatBearing(measured.BearingTenths)} {measured.Range}";
            Label(c, live ? b + new Vector2(6, 4) : (a + b) / 2 + new Vector2(3, 3), text, colour);
        }

        private void Label(PixelCanvas c, Vector2 at, string text, Color32 colour)
        {
            int w = PixelFont.Measure(text);
            int x = Mathf.Clamp(Mathf.FloorToInt(at.x), 1, _width - w - 2);
            int y = Mathf.Clamp(Mathf.FloorToInt(at.y), 2, _height - 8);
            c.Fill(x - 1, y - 1, w + 2, 7, PlaceholderPalette.PlateDark);
            c.Text(x, y, text, colour);
        }

        /// <summary>A line in canvas pixels, clipped to the canvas; dash = 0 for a solid line.</summary>
        private void DrawSegment(PixelCanvas c, Vector2 a, Vector2 b, Color32 colour, int dash)
        {
            if (!Clip(ref a, ref b, -1, -1, _width + 1, _height + 1)) return;
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)));
            for (int i = 0; i <= steps; i++)
            {
                if (dash > 0 && (i / dash) % 2 == 1) continue;
                var p = steps == 0 ? a : Vector2.Lerp(a, b, (float)i / steps);
                c.Set(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), colour);
            }
        }

        /// <summary>Liang-Barsky: cut a segment to a rectangle. False when nothing is inside.</summary>
        private static bool Clip(ref Vector2 a, ref Vector2 b, float xMin, float yMin, float xMax, float yMax)
        {
            float t0 = 0, t1 = 1;
            float dx = b.x - a.x, dy = b.y - a.y;
            float[] p = { -dx, dx, -dy, dy };
            float[] q = { a.x - xMin, xMax - a.x, a.y - yMin, yMax - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (Mathf.Approximately(p[i], 0)) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) t0 = Mathf.Max(t0, t);
                else t1 = Mathf.Min(t1, t);
                if (t0 > t1) return false;
            }
            var start = a;
            a = start + new Vector2(dx, dy) * t0;
            b = start + new Vector2(dx, dy) * t1;
            return true;
        }

        private void DrawGridLines(PixelCanvas c, double spacing, Color32 colour, float minPixels)
        {
            float pixels = (float)(spacing / _mpp);
            if (pixels < minPixels) return;
            var sw = ToSea(new Vector2(-_width / 2f, -_height / 2f));
            var ne = ToSea(new Vector2(_width / 2f, _height / 2f));
            double startX = System.Math.Max(0, System.Math.Ceiling(sw.X / spacing) * spacing);
            double startY = System.Math.Max(0, System.Math.Ceiling(sw.Y / spacing) * spacing);
            var bottom = ToCanvas(new SeaPoint(0, 0)).y;
            var top = ToCanvas(new SeaPoint(0, ChartGrid.Size)).y;
            var left = ToCanvas(new SeaPoint(0, 0)).x;
            var right = ToCanvas(new SeaPoint(ChartGrid.Size, 0)).x;
            int yFrom = Mathf.Max(0, Mathf.FloorToInt(bottom)), yTo = Mathf.Min(_height, Mathf.CeilToInt(top));
            int xFrom = Mathf.Max(0, Mathf.FloorToInt(left)), xTo = Mathf.Min(_width, Mathf.CeilToInt(right));

            for (double x = startX; x <= System.Math.Min(ne.X, ChartGrid.Size); x += spacing)
                c.Fill(Mathf.FloorToInt(ToCanvas(new SeaPoint(x, 0)).x), yFrom, 1, yTo - yFrom, colour);
            for (double y = startY; y <= System.Math.Min(ne.Y, ChartGrid.Size); y += spacing)
                c.Fill(xFrom, Mathf.FloorToInt(ToCanvas(new SeaPoint(0, y)).y), xTo - xFrom, 1, colour);
        }

        /// <summary>Big square names (C4) in the south-west corner of each square, when there is room.</summary>
        private void DrawSquareNames(PixelCanvas c)
        {
            for (int col = 0; col < ChartGrid.Squares; col++)
                for (int row = 0; row < ChartGrid.Squares; row++)
                {
                    var corner = new SeaPoint(col * ChartGrid.BigSquare, row * ChartGrid.BigSquare);
                    string name = ChartGrid.Reference(new SeaPoint(corner.X + 1, corner.Y + 1), 0);
                    var p = ToCanvas(corner);
                    int x = Mathf.FloorToInt(p.x) + 2, y = Mathf.FloorToInt(p.y) + 2;
                    // When zoomed in past the corner, keep the name in the bottom-left of the view.
                    var far = ToCanvas(new SeaPoint(corner.X + ChartGrid.BigSquare, corner.Y + ChartGrid.BigSquare));
                    if (far.x < 12 || far.y < 9 || p.x > _width || p.y > _height) continue;
                    x = Mathf.Clamp(x, 2, Mathf.FloorToInt(far.x) - 10);
                    y = Mathf.Clamp(y, 2, Mathf.FloorToInt(far.y) - 7);
                    c.Fill(x - 1, y - 1, PixelFont.Measure(name) + 2, 7, PlaceholderPalette.Sea);
                    c.Text(x, y, name, PlaceholderPalette.Engraving);
                }
        }

        /// <summary>Easting digits along the top edge and northing digits along the right edge.</summary>
        private void DrawEdgeDigits(PixelCanvas c)
        {
            if (_level == 0) return;
            double spacing = ChartGrid.SquareSize(_level);
            float pixels = (float)(spacing / _mpp);
            if (pixels < 8) return;
            var sw = ToSea(new Vector2(-_width / 2f, -_height / 2f));
            var ne = ToSea(new Vector2(_width / 2f, _height / 2f));
            for (double x = System.Math.Floor(sw.X / spacing) * spacing; x < ne.X; x += spacing)
            {
                if (x < 0 || x >= ChartGrid.Size) continue;
                int px = Mathf.FloorToInt(ToCanvas(new SeaPoint(x + spacing / 2, 0)).x) - 1;
                if (px < 36 || px > _width - 4) continue; // left of 36 is the SQ banner
                c.Text(px, _height - 7, Digit(x, spacing), PlaceholderPalette.Engraving);
            }
            for (double y = System.Math.Floor(sw.Y / spacing) * spacing; y < ne.Y; y += spacing)
            {
                if (y < 0 || y >= ChartGrid.Size) continue;
                int py = Mathf.FloorToInt(ToCanvas(new SeaPoint(0, y + spacing / 2)).y) - 2;
                if (py < 1 || py > _height - 8) continue;
                c.Text(_width - 5, py, Digit(y, spacing), PlaceholderPalette.Engraving);
            }
        }

        /// <summary>The digit a square adds to the reference at this spacing (its place inside the next bigger square).</summary>
        private static string Digit(double metres, double spacing) =>
            ((long)System.Math.Floor(metres / spacing) % 10).ToString();

        private void UpdateReadout()
        {
            if (_readout == null) return;
            string cursor = _hover ? ChartGrid.Reference(ToSea(_mouse), _level) : "";
            var hovered = _hover ? _board.MarkerNear(ToSea(_mouse), PickPixels * _mpp) : null;
            var marker = hovered ?? _lastMarker;
            string mark = marker != null ? ChartGrid.Reference(marker.Position, _level) : "";
            _readout.Show(cursor, mark, LevelNames[_level]);
        }
    }
}
