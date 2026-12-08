using System;
using System.Collections.Generic;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Detection
{
    /// <summary>How well the enemy has us plotted (GDD section 6, rule 4: always shown, never hidden).</summary>
    public enum AlertLevel
    {
        /// <summary>No enemy observer has noticed a shot.</summary>
        Unseen,

        /// <summary>They have lines on us, but their estimate is worse than the plotted distance.</summary>
        Searching,

        /// <summary>Their estimate is within the plotted distance: they can shoot back with a chance to hit.</summary>
        Plotted,
    }

    /// <summary>The enemy's best guess of where we are, and how far off it may be (two standard deviations, worst direction).</summary>
    public readonly struct PlotEstimate
    {
        public PlotEstimate(SeaPoint point, double error)
        {
            Point = point;
            Error = error;
        }

        public SeaPoint Point { get; }
        public double Error { get; }
    }

    /// <summary>
    /// The enemy's plotting table: every observer's newest line on us, combined into one position
    /// estimate. Each line is sharp across (bearing) and rough along (flash-to-bang range), so one
    /// observer alone plots us poorly, and two lines that cross at a good angle plot us well.
    /// The lines are combined by weighting each by how sure it is (inverse covariance).
    /// </summary>
    public sealed class EnemyPlot
    {
        private readonly List<ShotObserver> _observers = new List<ShotObserver>();

        public EnemyPlot(DetectionSettings settings)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Settings.Validate();
        }

        public DetectionSettings Settings { get; }
        public IReadOnlyList<ShotObserver> Observers => _observers;

        /// <summary>
        /// Once the enemy has us plotted it keeps us plotted for as long as we fire from the same
        /// spot: a fixed position does not fade with time. Moving more than
        /// <see cref="DetectionSettings.SamePositionRadius"/> and firing again loses it. Null until plotted.
        /// </summary>
        public PlotEstimate? Fix { get; private set; }

        /// <summary>Where we fired from when they fixed us.</summary>
        public SeaPoint FixedShooter { get; private set; }

        /// <summary>A new line was taken on us (for the enemy's own chart, and later the bot).</summary>
        public event Action<ShotObserver, BearingLine> LineTaken;

        public void Add(ShotObserver observer) => _observers.Add(observer ?? throw new ArgumentNullException(nameof(observer)));

        /// <summary>We fired from <paramref name="shooter"/>: every observer in range takes a line.</summary>
        public void ShotFired(SeaPoint shooter, double now)
        {
            if (Fix != null && shooter.DistanceTo(FixedShooter) > Settings.SamePositionRadius) Fix = null; // we moved
            foreach (var observer in _observers)
            {
                var line = observer.Observe(shooter, now);
                if (line != null) LineTaken?.Invoke(observer, line.Value);
            }
            if (Fix != null) return;
            var estimate = Estimate(now);
            if (estimate != null && estimate.Value.Error <= Settings.PlottedMetres)
            {
                Fix = estimate;
                FixedShooter = shooter;
            }
        }

        /// <summary>The combined estimate at <paramref name="now"/>, or null when nobody has a line.</summary>
        public PlotEstimate? Estimate(double now)
        {
            // Information form: sum of inverse covariances, and of inverse covariance times point.
            double ixx = 0, ixy = 0, iyy = 0, bx = 0, by = 0;
            bool any = false;
            foreach (var observer in _observers)
            {
                if (observer.Last == null) continue;
                any = true;
                var line = observer.Last.Value;
                var (bearingError, rangeError) = observer.Recovered(now);
                double along = Math.Max(1, line.Range * rangeError / 2);
                double across = Math.Max(1, line.Range * Math.Tan(Angles.ToRadians(bearingError)) / 2);
                double a = Angles.ToRadians(line.Bearing);
                double ux = Math.Sin(a), uy = Math.Cos(a);   // along the line
                double vx = uy, vy = -ux;                    // across it
                double wa = 1 / (along * along), wc = 1 / (across * across);
                double jxx = wa * ux * ux + wc * vx * vx;
                double jxy = wa * ux * uy + wc * vx * vy;
                double jyy = wa * uy * uy + wc * vy * vy;
                var p = line.Point;
                ixx += jxx; ixy += jxy; iyy += jyy;
                bx += jxx * p.X + jxy * p.Y;
                by += jxy * p.X + jyy * p.Y;
            }
            if (!any) return null;

            double det = ixx * iyy - ixy * ixy;
            // Covariance = inverse of the information matrix.
            double cxx = iyy / det, cxy = -ixy / det, cyy = ixx / det;
            var point = new SeaPoint(cxx * bx + cxy * by, cxy * bx + cyy * by);
            double mean = (cxx + cyy) / 2, spread = Math.Sqrt((cxx - cyy) * (cxx - cyy) / 4 + cxy * cxy);
            double worst = Math.Sqrt(Math.Max(0, mean + spread));
            return new PlotEstimate(point, 2 * worst);
        }

        public AlertLevel Level(double now)
        {
            if (Fix != null) return AlertLevel.Plotted;
            var estimate = Estimate(now);
            if (estimate == null) return AlertLevel.Unseen;
            return estimate.Value.Error <= Settings.PlottedMetres ? AlertLevel.Plotted : AlertLevel.Searching;
        }

        /// <summary>
        /// The alert meter's needle, 0 to 1: 0 = unseen or lost (error at or above
        /// <see cref="DetectionSettings.LostMetres"/>), 1 = plotted. In between on a log scale, so
        /// every shot that halves their error moves the needle by the same amount.
        /// </summary>
        public double Meter(double now)
        {
            if (Fix != null) return 1;
            var estimate = Estimate(now);
            if (estimate == null) return 0;
            double lost = Settings.LostMetres, plotted = Settings.PlottedMetres;
            double t = Math.Log(lost / Math.Max(1, estimate.Value.Error)) / Math.Log(lost / plotted);
            return Math.Max(0, Math.Min(1, t));
        }
    }
}
