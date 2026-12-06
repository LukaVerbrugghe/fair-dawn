using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Charts
{
    /// <summary>
    /// The chart's coordinate grid (GDD section 7). The sea area is a square of 10 x 10 big squares
    /// of 10 km, with the origin at the south-west corner. Big squares are named by a column letter
    /// (A to J, west to east) and a row digit (0 to 9, south to north), like C4. Zooming in
    /// subdivides: 1 km squares, then 100 m squares.
    ///
    /// A grid reference is the big square, then the easting digits, then the northing digits,
    /// one digit per zoom level: "C4" (10 km), "C4 3 7" (1 km), "C4 38 72" (100 m). It names the
    /// south-west corner of the square the point lies in; the computer takes the square's centre.
    /// </summary>
    public static class ChartGrid
    {
        public const double BigSquare = 10000;
        public const int Squares = 10;
        public const double Size = BigSquare * Squares;
        private const string Columns = "ABCDEFGHIJ";

        /// <summary>Square size in metres for a precision: 0 = 10 km, 1 = 1 km, 2 = 100 m.</summary>
        public static double SquareSize(int precision) => BigSquare / Math.Pow(10, precision);

        public static bool Contains(SeaPoint p) => p.X >= 0 && p.Y >= 0 && p.X < Size && p.Y < Size;

        /// <summary>Grid reference of the square that holds <paramref name="p"/>. Empty outside the chart.</summary>
        public static string Reference(SeaPoint p, int precision)
        {
            if (!Contains(p)) return "";
            if (precision < 0 || precision > 3) throw new ArgumentOutOfRangeException(nameof(precision));

            int column = (int)(p.X / BigSquare);
            int row = (int)(p.Y / BigSquare);
            string reference = Columns[column].ToString() + row;
            if (precision == 0) return reference;

            // Metres inside the big square, cut to whole squares of the wanted size.
            double unit = SquareSize(precision);
            long east = (long)Math.Floor((p.X - column * BigSquare) / unit);
            long north = (long)Math.Floor((p.Y - row * BigSquare) / unit);
            string format = new string('0', precision);
            return reference + " " + east.ToString(format) + " " + north.ToString(format);
        }

        /// <summary>The centre of the square at this precision that holds <paramref name="p"/>.</summary>
        public static SeaPoint SquareCentre(SeaPoint p, int precision)
        {
            double unit = SquareSize(precision);
            return new SeaPoint((Math.Floor(p.X / unit) + 0.5) * unit, (Math.Floor(p.Y / unit) + 0.5) * unit);
        }

        /// <summary>
        /// The centre of the square a reference names, and its precision. False when the text is
        /// not a reference on this chart.
        /// </summary>
        public static bool TryParse(string text, out SeaPoint centre, out int precision)
        {
            centre = default;
            precision = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().ToUpperInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts[0].Length != 2) return false;
            int column = Columns.IndexOf(parts[0][0]);
            int row = parts[0][1] - '0';
            if (column < 0 || row < 0 || row > 9) return false;

            double x = column * BigSquare, y = row * BigSquare;
            if (parts.Length == 1)
            {
                centre = new SeaPoint(x + BigSquare / 2, y + BigSquare / 2);
                return true;
            }
            if (parts.Length != 3 || parts[1].Length != parts[2].Length || parts[1].Length > 3) return false;
            if (!int.TryParse(parts[1], out int east) || !int.TryParse(parts[2], out int north)) return false;
            if (east < 0 || north < 0) return false;

            precision = parts[1].Length;
            double unit = SquareSize(precision);
            centre = new SeaPoint(x + (east + 0.5) * unit, y + (north + 0.5) * unit);
            return true;
        }
    }
}
