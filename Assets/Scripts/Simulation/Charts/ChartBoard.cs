using System;
using System.Collections.Generic;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Charts
{
    /// <summary>
    /// One side's chart in the command post (GDD sections 4 and 7): the markers and pencil lines on
    /// it and the scratch pad beside it. A ruler line copies its bearing and range to the pad.
    /// Plain state with no clock: the chart only changes when the player does something.
    /// </summary>
    public sealed class ChartBoard
    {
        /// <summary>Lines kept on the scratch pad; older ones drop off the top.</summary>
        public const int ScratchLines = 6;

        /// <summary>The pad's range step in metres (the computer takes whole metres, the pencil rounds).</summary>
        public const int RangeStep = 10;

        private readonly List<ChartMarker> _markers = new List<ChartMarker>();
        private readonly List<ChartLine> _lines = new List<ChartLine>();
        private readonly List<ScratchEntry> _scratch = new List<ScratchEntry>();
        private int _nextId = 1;
        private int _nextScratch = 1;
        private int _shotTarget;

        public IReadOnlyList<ChartMarker> Markers => _markers;
        public IReadOnlyList<ChartLine> Lines => _lines;

        /// <summary>Scratch pad lines, oldest first.</summary>
        public IReadOnlyList<ScratchEntry> Scratch => _scratch;

        /// <summary>Goes up on every change, so a view knows when to redraw.</summary>
        public int Version { get; private set; }

        /// <summary>The line of fire from our ship to the newest target, or null.</summary>
        public ChartLine ShotLine => _lines.Find(l => l.Kind == LineKind.Shot);

        /// <summary>
        /// Puts a marker on the chart. Null when the point is off the chart. A target marker lays
        /// the line of fire to it from our own ship (<see cref="LayShot"/>).
        /// </summary>
        public ChartMarker PlaceMarker(MarkerKind kind, SeaPoint at, bool isFixed = false)
        {
            if (!ChartGrid.Contains(at)) return null;
            var marker = new ChartMarker(_nextId++, kind, at, isFixed);
            _markers.Add(marker);
            Version++;
            if (kind == MarkerKind.Target) LayShot(marker.Id);
            return marker;
        }

        /// <summary>
        /// Lays the line of fire from our own ship to this target marker, replacing the old one,
        /// and copies its bearing and range to the scratch pad (once: the same reading is not
        /// written twice in a row). Null without an own-ship marker or such a target.
        /// </summary>
        public ChartLine LayShot(int targetId)
        {
            var target = _markers.Find(m => m.Id == targetId && m.Kind == MarkerKind.Target);
            var own = _markers.Find(m => m.Kind == MarkerKind.OwnShip);
            if (target == null || own == null || own.Position.DistanceTo(target.Position) < 1) return null;
            _lines.RemoveAll(l => l.Kind == LineKind.Shot);
            var line = new ChartLine(_nextId++, LineKind.Shot, own.Position, target.Position, own.Position.BearingTo(target.Position));
            _lines.Add(line);
            _shotTarget = targetId;
            var measured = Measure(own.Position, target.Position);
            bool same = _scratch.Count > 0 && _scratch[_scratch.Count - 1].BearingTenths == measured.BearingTenths
                        && _scratch[_scratch.Count - 1].Range == measured.Range;
            if (!same) AddScratch(measured);
            Version++;
            return line;
        }

        /// <summary>Moves a marker; it stays on the chart. False when there is no such marker or it is fixed.</summary>
        public bool MoveMarker(int id, SeaPoint to)
        {
            var marker = _markers.Find(m => m.Id == id);
            if (marker == null || marker.IsFixed) return false;
            marker.Position = ClampToChart(to);
            // The line of fire follows its target; the pad gets the reading when the move ends (LayShot).
            var shot = ShotLine;
            if (shot != null && id == _shotTarget)
            {
                shot.To = marker.Position;
                shot.Bearing = shot.From.BearingTo(marker.Position);
            }
            Version++;
            return true;
        }

        /// <summary>
        /// Draws a ruler line and copies its bearing and range to the scratch pad. Null for a line of
        /// no length or one that leaves the chart.
        /// </summary>
        public ChartLine DrawRuler(SeaPoint from, SeaPoint to)
        {
            if (!ChartGrid.Contains(from) || !ChartGrid.Contains(to) || from.DistanceTo(to) < 1) return null;
            var line = new ChartLine(_nextId++, LineKind.Ruler, from, to, from.BearingTo(to));
            _lines.Add(line);
            AddScratch(Measure(from, to));
            Version++;
            return line;
        }

        /// <summary>Draws a line from <paramref name="from"/> at <paramref name="bearing"/> out to the chart edge.</summary>
        public ChartLine DrawBearingLine(SeaPoint from, double bearing)
        {
            if (!ChartGrid.Contains(from)) return null;
            bearing = Angles.Wrap360(bearing);
            var to = from.Offset(bearing, DistanceToEdge(from, bearing));
            var line = new ChartLine(_nextId++, LineKind.Bearing, from, to, bearing);
            _lines.Add(line);
            Version++;
            return line;
        }

        /// <summary>Removes the marker or line with this id. False when there is none or it is fixed.</summary>
        public bool Erase(int id)
        {
            bool removed = _markers.RemoveAll(m => m.Id == id && !m.IsFixed) + _lines.RemoveAll(l => l.Id == id) > 0;
            if (removed && id == _shotTarget) _lines.RemoveAll(l => l.Kind == LineKind.Shot); // no target, no line of fire
            if (removed && ShotLine == null) _shotTarget = 0;
            if (removed) Version++;
            return removed;
        }

        public void ClearScratch()
        {
            if (_scratch.Count == 0) return;
            _scratch.Clear();
            Version++;
        }

        /// <summary>The nearest marker within <paramref name="radius"/> metres, or null.</summary>
        public ChartMarker MarkerNear(SeaPoint p, double radius, bool includeFixed = true)
        {
            ChartMarker best = null;
            double bestDistance = radius;
            foreach (var marker in _markers)
            {
                if (marker.IsFixed && !includeFixed) continue;
                double d = marker.Position.DistanceTo(p);
                if (d <= bestDistance) { best = marker; bestDistance = d; }
            }
            return best;
        }

        /// <summary>
        /// The id of the erasable marker or line nearest to <paramref name="p"/> within
        /// <paramref name="radius"/> metres, markers first; 0 when there is nothing there.
        /// </summary>
        public int ItemNear(SeaPoint p, double radius)
        {
            var marker = MarkerNear(p, radius, includeFixed: false);
            if (marker != null) return marker.Id;
            int best = 0;
            double bestDistance = radius;
            foreach (var line in _lines)
            {
                double d = DistanceToSegment(p, line.From, line.To);
                if (d <= bestDistance) { best = line.Id; bestDistance = d; }
            }
            return best;
        }

        /// <summary>The scratch pad's rounding of a measurement from one point to another.</summary>
        public static (int BearingTenths, int Range) Measure(SeaPoint from, SeaPoint to)
        {
            int bearing = (int)Math.Round(from.BearingTo(to) * 10, MidpointRounding.AwayFromZero) % 3600;
            int range = (int)(Math.Round(from.DistanceTo(to) / RangeStep, MidpointRounding.AwayFromZero) * RangeStep);
            return (bearing, range);
        }

        /// <summary>Distance in metres from a point on the chart along a bearing to the chart's edge.</summary>
        public static double DistanceToEdge(SeaPoint from, double bearing)
        {
            double radians = Angles.ToRadians(bearing);
            double dx = Math.Sin(radians), dy = Math.Cos(radians);
            double distance = double.MaxValue;
            if (dx > 1e-12) distance = Math.Min(distance, (ChartGrid.Size - from.X) / dx);
            if (dx < -1e-12) distance = Math.Min(distance, -from.X / dx);
            if (dy > 1e-12) distance = Math.Min(distance, (ChartGrid.Size - from.Y) / dy);
            if (dy < -1e-12) distance = Math.Min(distance, -from.Y / dy);
            return Math.Max(0, distance);
        }

        public static SeaPoint ClampToChart(SeaPoint p) => new SeaPoint(
            Math.Max(0, Math.Min(ChartGrid.Size - 0.001, p.X)),
            Math.Max(0, Math.Min(ChartGrid.Size - 0.001, p.Y)));

        private void AddScratch((int BearingTenths, int Range) measured)
        {
            _scratch.Add(new ScratchEntry(_nextScratch++, measured.BearingTenths, measured.Range));
            if (_scratch.Count > ScratchLines) _scratch.RemoveAt(0);
        }

        private static double DistanceToSegment(SeaPoint p, SeaPoint a, SeaPoint b)
        {
            double vx = b.X - a.X, vy = b.Y - a.Y;
            double lengthSquared = vx * vx + vy * vy;
            double t = lengthSquared <= 0 ? 0 : ((p.X - a.X) * vx + (p.Y - a.Y) * vy) / lengthSquared;
            t = Math.Max(0, Math.Min(1, t));
            return p.DistanceTo(new SeaPoint(a.X + t * vx, a.Y + t * vy));
        }
    }
}
