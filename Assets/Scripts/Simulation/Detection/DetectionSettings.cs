using System;

namespace FairDawn.Simulation.Detection
{
    /// <summary>
    /// Tunable values of shot detection (GDD section 6). Errors are given as the spread an observer
    /// works with: two standard deviations, the "give or take" a plotter would write next to a line.
    /// </summary>
    public sealed class DetectionSettings
    {
        /// <summary>Bearing error of a first sighting, degrees.</summary>
        public double BaseBearingError { get; set; } = 8;

        /// <summary>Each further shot from the same spot multiplies the bearing error by this.</summary>
        public double ShrinkPerShot { get; set; } = 0.6;

        /// <summary>
        /// Degrees per minute the bearing error grows back while no shots are seen (only before
        /// they have us plotted; a plotted position stays plotted).
        /// </summary>
        public double RecoveryPerMinute { get; set; } = 0.3;

        /// <summary>The bearing error never gets better than this, degrees.</summary>
        public double MinBearingError { get; set; } = 0.3;

        /// <summary>
        /// Range from flash to bang (sound ranging), as an error fraction of the distance. Rough on
        /// purpose: one observer alone gives a poor fix; crossing two lines gives a good one.
        /// </summary>
        public double BaseRangeError { get; set; } = 0.3;

        /// <summary>The range error never gets better than this fraction.</summary>
        public double MinRangeError { get; set; } = 0.02;

        /// <summary>A shot further away than this is not noticed, metres.</summary>
        public double DetectionRange { get; set; } = 30000;

        /// <summary>A shooter that moved more than this since the last shot counts as a new position, metres.</summary>
        public double SamePositionRadius { get; set; } = 300;

        /// <summary>The enemy counts us as plotted when its estimate is this good, metres.</summary>
        public double PlottedMetres { get; set; } = 500;

        /// <summary>An estimate worse than this is no use to anyone: the alert meter reads empty, metres.</summary>
        public double LostMetres { get; set; } = 10000;

        public void Validate()
        {
            if (BaseBearingError <= 0 || MinBearingError <= 0 || MinBearingError > BaseBearingError)
                throw new ArgumentException("Bearing errors must be positive, the minimum below the base.");
            if (ShrinkPerShot <= 0 || ShrinkPerShot > 1) throw new ArgumentException("Shrink per shot must be in (0, 1].");
            if (BaseRangeError <= 0 || MinRangeError <= 0 || MinRangeError > BaseRangeError)
                throw new ArgumentException("Range errors must be positive, the minimum below the base.");
            if (RecoveryPerMinute < 0 || DetectionRange <= 0 || SamePositionRadius < 0)
                throw new ArgumentException("Recovery, detection range and position radius cannot be negative.");
            if (PlottedMetres <= 0 || LostMetres <= PlottedMetres) throw new ArgumentException("Plotted must be below lost.");
        }
    }
}
