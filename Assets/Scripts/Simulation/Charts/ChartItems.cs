using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Charts
{
    /// <summary>What a chart marker stands for (GDD: mark ships, observers and targets).</summary>
    public enum MarkerKind
    {
        Ship,
        Observer,
        Target,

        /// <summary>Our own ship: known exactly (version 1), fixed on the chart.</summary>
        OwnShip,
    }

    /// <summary>A marker the player put on the chart.</summary>
    public sealed class ChartMarker
    {
        internal ChartMarker(int id, MarkerKind kind, SeaPoint position, bool isFixed)
        {
            Id = id;
            Kind = kind;
            Position = position;
            IsFixed = isFixed;
        }

        /// <summary>A fixed marker (our own ship) cannot be moved or erased by the player.</summary>
        public bool IsFixed { get; }

        public int Id { get; }
        public MarkerKind Kind { get; }
        public SeaPoint Position { get; internal set; }
    }

    public enum LineKind
    {
        /// <summary>Measured from one point to another; its distance and bearing go to the scratch pad.</summary>
        Ruler,

        /// <summary>From a point at a set bearing, out to the edge of the chart.</summary>
        Bearing,

        /// <summary>
        /// The line of fire: laid by itself from our own ship to the newest target marker, it
        /// follows the marker and copies its bearing and range to the scratch pad (GDD section 4).
        /// </summary>
        Shot,
    }

    /// <summary>A pencil line on the chart.</summary>
    public sealed class ChartLine
    {
        internal ChartLine(int id, LineKind kind, SeaPoint from, SeaPoint to, double bearing)
        {
            Id = id;
            Kind = kind;
            From = from;
            To = to;
            Bearing = bearing;
        }

        public int Id { get; }
        public LineKind Kind { get; }
        public SeaPoint From { get; }
        public SeaPoint To { get; internal set; }

        /// <summary>Degrees clockwise from north, from <see cref="From"/> towards <see cref="To"/>.</summary>
        public double Bearing { get; internal set; }

        public double Length => From.DistanceTo(To);
    }

    /// <summary>
    /// One line on the scratch pad: a ruler's bearing and range, rounded the way the computer's
    /// digit rings take them (four rings for tenths of a degree, five rings of metres).
    /// </summary>
    public readonly struct ScratchEntry
    {
        public ScratchEntry(int number, int bearingTenths, int range)
        {
            Number = number;
            BearingTenths = bearingTenths;
            Range = range;
        }

        /// <summary>Running number of the entry, from 1.</summary>
        public int Number { get; }

        /// <summary>Tenths of a degree, 0 to 3599.</summary>
        public int BearingTenths { get; }

        /// <summary>Degrees, to one decimal.</summary>
        public double Bearing => BearingTenths / 10.0;

        /// <summary>As the pad and the rings show it: 047.3.</summary>
        public string BearingText => FormatBearing(BearingTenths);

        /// <summary>Metres, rounded to the scratch pad's step.</summary>
        public int Range { get; }

        public override string ToString() => $"{Number:00} BRG {BearingText} RNG {Range:00000}";

        public static string FormatBearing(int tenths) => $"{tenths / 10:000}.{tenths % 10}";
    }
}
