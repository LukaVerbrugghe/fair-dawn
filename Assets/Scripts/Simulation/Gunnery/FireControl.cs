using System;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>Everything the fire-control computer is set to (GDD section 4, one control per input).</summary>
    public readonly struct FireInputs : IEquatable<FireInputs>
    {
        public FireInputs(double targetBearing, double targetRange, Wind wind, bool highArc,
            double rangeCorrection = 0, double lateralCorrection = 0)
        {
            TargetBearing = targetBearing;
            TargetRange = targetRange;
            Wind = wind;
            HighArc = highArc;
            RangeCorrection = rangeCorrection;
            LateralCorrection = lateralCorrection;
        }

        /// <summary>Degrees from the gun to the target, as read from the chart.</summary>
        public double TargetBearing { get; }

        /// <summary>Metres from the gun to the target, as read from the chart.</summary>
        public double TargetRange { get; }

        /// <summary>The wind as entered (from the weather card), not necessarily the true wind.</summary>
        public Wind Wind { get; }

        public bool HighArc { get; }

        /// <summary>Metres to add to the range (negative = drop).</summary>
        public double RangeCorrection { get; }

        /// <summary>Metres to move the fall of shot to the right of the line of fire (negative = left).</summary>
        public double LateralCorrection { get; }

        public bool Equals(FireInputs o) =>
            TargetBearing.Equals(o.TargetBearing) && TargetRange.Equals(o.TargetRange)
            && Wind.Speed.Equals(o.Wind.Speed) && Wind.From.Equals(o.Wind.From) && HighArc == o.HighArc
            && RangeCorrection.Equals(o.RangeCorrection) && LateralCorrection.Equals(o.LateralCorrection);

        public override bool Equals(object obj) => obj is FireInputs other && Equals(other);

        public override int GetHashCode() => TargetBearing.GetHashCode() ^ TargetRange.GetHashCode() * 31;

        /// <summary>The point the shot should fall on, relative to the gun.</summary>
        public SeaPoint AimPoint => new SeaPoint(0, 0)
            .Offset(TargetBearing, TargetRange + RangeCorrection)
            .Offset(TargetBearing + 90, LateralCorrection);
    }

    public enum SolutionProblem
    {
        None,

        /// <summary>The aim point is beyond the gun on this arc.</summary>
        OutOfRange,

        /// <summary>On the high arc, the aim point is closer than the gun's steepest shot reaches.</summary>
        TooClose,
    }

    /// <summary>What the computer prints: gun settings rounded the way the card gives them.</summary>
    public readonly struct FireSolution
    {
        public FireSolution(SolutionProblem problem, double bearing, double elevation, double flightTime)
        {
            Problem = problem;
            Bearing = bearing;
            Elevation = elevation;
            FlightTime = flightTime;
        }

        public SolutionProblem Problem { get; }
        public bool IsValid => Problem == SolutionProblem.None;

        /// <summary>Gun bearing, degrees, to 0.1.</summary>
        public double Bearing { get; }

        /// <summary>Gun elevation, degrees, to 0.1.</summary>
        public double Elevation { get; }

        /// <summary>Seconds, whole.</summary>
        public double FlightTime { get; }
    }

    /// <summary>
    /// The fire-control computer (GDD section 5). It flies trial shots through the entered wind and
    /// searches for the gun bearing and elevation that bring the splash onto the aim point. The
    /// player never calculates by hand.
    /// </summary>
    public static class FireControl
    {
        /// <summary>The gun's elevation limit, degrees (step 1: 0 to 80).</summary>
        public const double MaxElevation = 80;

        private const int Corrections = 8;

        public static FireSolution Solve(BallisticsSettings s, FireInputs input)
        {
            var aim = input.AimPoint;
            var origin = new SeaPoint(0, 0);
            double aimRange = origin.DistanceTo(aim);
            double bearing = origin.BearingTo(aim);
            double range = aimRange;
            double elevation = double.NaN;
            Flight flight = default;

            for (int i = 0; i < Corrections; i++)
            {
                var problem = ElevationFor(s, bearing, range, input.Wind, input.HighArc, out elevation);
                if (problem != SolutionProblem.None) return new FireSolution(problem, 0, 0, 0);

                // Where that shot lands, and how far off the aim point: correct bearing and range.
                flight = Trajectory.Fly(s, bearing, elevation, input.Wind);
                var miss = aim - flight.Offset;
                double b = Angles.ToRadians(bearing);
                double along = miss.X * Math.Sin(b) + miss.Y * Math.Cos(b);
                double across = miss.X * Math.Cos(b) - miss.Y * Math.Sin(b);
                if (Math.Abs(along) < 0.5 && Math.Abs(across) < 0.5) break;
                range += along;
                bearing = Angles.Wrap360(bearing + Angles.ToDegrees(Math.Atan2(across, Math.Max(1, aimRange))));
            }

            return new FireSolution(SolutionProblem.None,
                Angles.Wrap360(Math.Round(bearing, 1, MidpointRounding.AwayFromZero)),
                Math.Round(elevation, 1, MidpointRounding.AwayFromZero),
                Math.Round(flight.Time, MidpointRounding.AwayFromZero));
        }

        /// <summary>The furthest the gun reaches along this bearing through this wind, metres.</summary>
        public static double MaxRange(BallisticsSettings s, double bearing, Wind wind) =>
            Trajectory.Downrange(s, bearing, PeakElevation(s, bearing, wind), wind);

        /// <summary>The closest the high arc reaches (the gun at its steepest), metres.</summary>
        public static double MinHighArcRange(BallisticsSettings s, double bearing, Wind wind) =>
            Trajectory.Downrange(s, bearing, MaxElevation, wind);

        /// <summary>The elevation that carries <paramref name="range"/> metres along the bearing, on one arc.</summary>
        public static SolutionProblem ElevationFor(BallisticsSettings s, double bearing, double range, Wind wind, bool high,
            out double elevation)
        {
            elevation = double.NaN;
            double peak = PeakElevation(s, bearing, wind);
            double Reach(double e) => Trajectory.Downrange(s, bearing, e, wind);

            double lo = high ? peak : 0, hi = high ? MaxElevation : peak;
            double reachPeak = Reach(peak);
            if (range > reachPeak) return SolutionProblem.OutOfRange;
            if (high && range < Reach(MaxElevation)) return SolutionProblem.TooClose;
            if (!high && range < Reach(0)) range = Reach(0); // closer than a flat shot: fire flat

            // Bisection: on the low arc reach grows with elevation, on the high arc it shrinks.
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2;
                bool tooShort = Reach(mid) < range;
                if (tooShort ^ high) lo = mid; else hi = mid;
            }
            elevation = (lo + hi) / 2;
            return SolutionProblem.None;
        }

        /// <summary>The elevation of the longest shot along this bearing (45 degrees without drag or wind).</summary>
        public static double PeakElevation(BallisticsSettings s, double bearing, Wind wind)
        {
            // Golden-section search for the maximum reach.
            double a = 1, b = MaxElevation;
            const double ratio = 0.6180339887498949;
            double c = b - ratio * (b - a), d = a + ratio * (b - a);
            double fc = Trajectory.Downrange(s, bearing, c, wind), fd = Trajectory.Downrange(s, bearing, d, wind);
            for (int i = 0; i < 40; i++)
            {
                if (fc > fd) { b = d; d = c; fd = fc; c = b - ratio * (b - a); fc = Trajectory.Downrange(s, bearing, c, wind); }
                else { a = c; c = d; fc = fd; d = a + ratio * (b - a); fd = Trajectory.Downrange(s, bearing, d, wind); }
            }
            return (a + b) / 2;
        }
    }
}
