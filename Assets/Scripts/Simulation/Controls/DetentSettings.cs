using System;

namespace FairDawn.Simulation.Controls
{
    /// <summary>
    /// Tunable numbers for a <see cref="DetentControl"/>: anything that moves between notches,
    /// such as a lever, a selector knob, a digit ring or a toggle switch. Values are in the
    /// control's own unit (degrees for a gun lever, digits for a ring), times in seconds.
    /// </summary>
    public sealed class DetentSettings
    {
        /// <summary>Lowest value (end stop). For a cyclic control, the value where it wraps.</summary>
        public double Min { get; set; } = 0;

        /// <summary>Highest value (end stop). For a cyclic control, Max wraps back to Min.</summary>
        public double Max { get; set; } = 45;

        /// <summary>Distance between two detents. Detents sit at Min, Min + step, ...</summary>
        public double DetentStep { get; set; } = 5;

        /// <summary>True for a control that turns round without end stops (digit ring, compass dial).</summary>
        public bool Cyclic { get; set; }

        /// <summary>Spring that pulls the control towards the hand. Lower = more lag, feels heavier.</summary>
        public double Stiffness { get; set; } = 160;

        /// <summary>Spring that drops the released control into its detent. Higher = harder thunk.</summary>
        public double SnapStiffness { get; set; } = 700;

        /// <summary>Damping as a fraction of critical damping. 1 = no overshoot, below 1 = wobble.</summary>
        public double DampingRatio { get; set; } = 0.9;

        /// <summary>Highest speed in units per second. This is the "weight".</summary>
        public double MaxSpeed { get; set; } = 40;

        /// <summary>Spring towards the detent while the control is held and inside the capture zone.
        /// It holds the control in the notch until the hand pulls hard enough, then lets go at once:
        /// that sudden release and grab is the snap.</summary>
        public double DetentPull { get; set; } = 400;

        /// <summary>Half-width of a notch, as a fraction of <see cref="DetentStep"/> (0 to 0.5).</summary>
        public double DetentCapture { get; set; } = 0.2;

        /// <summary>Spring-return controls (print lever, fire lever): the detent the control returns to
        /// when released. -1 = stays where it is released.</summary>
        public int ReturnDetent { get; set; } = -1;

        /// <summary>The detent that triggers an action when the held control reaches it. -1 = none.</summary>
        public int TriggerDetent { get; set; } = -1;

        /// <summary>After release, the control locks once it is this close to its detent ...</summary>
        public double LockDistance { get; set; } = 0.05;

        /// <summary>... and moving slower than this.</summary>
        public double LockSpeed { get; set; } = 1.0;

        /// <summary>Number of detents. A cyclic control has no detent at Max, since Max equals Min.</summary>
        public int DetentCount
        {
            get
            {
                int count = (int)Math.Floor((Max - Min) / DetentStep + 1e-9);
                return Cyclic ? Math.Max(count, 1) : count + 1;
            }
        }

        public double DetentValue(int index) => Min + index * DetentStep;

        public void Validate()
        {
            if (!(Max > Min)) throw new ArgumentException("Max must be greater than Min.");
            if (!(DetentStep > 0)) throw new ArgumentException("DetentStep must be positive.");
            if (!(Stiffness > 0)) throw new ArgumentException("Stiffness must be positive.");
            if (!(SnapStiffness > 0)) throw new ArgumentException("SnapStiffness must be positive.");
            if (DampingRatio < 0) throw new ArgumentException("DampingRatio cannot be negative.");
            if (!(MaxSpeed > 0)) throw new ArgumentException("MaxSpeed must be positive.");
            if (DetentPull < 0) throw new ArgumentException("DetentPull cannot be negative.");
            if (DetentCapture < 0 || DetentCapture > 0.5) throw new ArgumentException("DetentCapture must be between 0 and 0.5.");
            if (ReturnDetent >= DetentCount) throw new ArgumentException("ReturnDetent is out of range.");
            if (TriggerDetent >= DetentCount) throw new ArgumentException("TriggerDetent is out of range.");
        }
    }
}
