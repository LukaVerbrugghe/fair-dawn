using System;

namespace FairDawn.Simulation.Gunnery
{
    /// <summary>The three shell types of version 1 (GDD section 4); the name is the stencil code.</summary>
    public enum ShellKind
    {
        /// <summary>High explosive: the default shell, for everything that is not armoured.</summary>
        HE,

        /// <summary>Armour-piercing: heavier, shorter reach, slower to load; the only shell that hurts armour.</summary>
        AP,

        /// <summary>Illuminating: lights up an area at night (step 5); does no damage.</summary>
        ILL,
    }

    /// <summary>What goes into the gun for one shot: a shell and a number of charge bags.</summary>
    public readonly struct Load : IEquatable<Load>
    {
        public Load(ShellKind shell, int charge)
        {
            Shell = shell;
            Charge = charge;
        }

        public ShellKind Shell { get; }

        /// <summary>Charge bags, 1 to <see cref="AmmunitionSettings.Charges"/>.</summary>
        public int Charge { get; }

        public static Load Default => new Load(ShellKind.HE, 3);

        public bool Equals(Load other) => Shell == other.Shell && Charge == other.Charge;
        public override bool Equals(object obj) => obj is Load other && Equals(other);
        public override int GetHashCode() => (int)Shell * 31 + Charge;
        public static bool operator ==(Load a, Load b) => a.Equals(b);
        public static bool operator !=(Load a, Load b) => !a.Equals(b);

        /// <summary>As stencilled on cards and reports: "AP CH2".</summary>
        public override string ToString() => $"{Shell} CH{Charge}";
    }

    /// <summary>
    /// Tunable ammunition values. The muzzle velocity follows from the load, expressed as a range
    /// factor: the fraction of <see cref="BallisticsSettings.MaxRange"/> the load reaches. Gravity
    /// stays the same, so a weaker load also flies a shorter time to its own maximum range.
    /// </summary>
    public sealed class AmmunitionSettings
    {
        /// <summary>Reach per number of bags (index 0 = one bag), as a fraction of the full range.</summary>
        public double[] ChargeRange { get; set; } = { 0.4, 0.7, 1.0 };

        /// <summary>Reach of each shell type at the same charge, as a factor (heavier shells reach less).</summary>
        public double HeRange { get; set; } = 1.0;
        public double ApRange { get; set; } = 0.9;
        public double IllRange { get; set; } = 1.05;

        /// <summary>Seconds the hoist takes to lift any shell.</summary>
        public double HoistSeconds { get; set; } = 8;

        /// <summary>Extra seconds per charge bag.</summary>
        public double SecondsPerCharge { get; set; } = 2;

        /// <summary>Extra seconds for the heavier AP shell.</summary>
        public double ApExtraSeconds { get; set; } = 4;

        /// <summary>Hand steps when a player loads the cage: the tray roll, one bag, emptying a wrong load.</summary>
        public double TraySeconds { get; set; } = 1.5;
        public double ApTrayExtraSeconds { get; set; } = 1;
        public double BagSeconds { get; set; } = 0.6;
        public double EmptySeconds { get; set; } = 3;

        public int Charges => ChargeRange.Length;

        public bool IsValid(Load load) => load.Charge >= 1 && load.Charge <= Charges;

        /// <summary>The fraction of the full maximum range this load reaches.</summary>
        public double RangeFactor(Load load)
        {
            if (!IsValid(load)) throw new ArgumentOutOfRangeException(nameof(load), load.ToString());
            return ChargeRange[load.Charge - 1] * ShellRange(load.Shell);
        }

        public double ShellRange(ShellKind shell) => shell switch
        {
            ShellKind.AP => ApRange,
            ShellKind.ILL => IllRange,
            _ => HeRange,
        };

        /// <summary>Seconds from starting the hoist until the load is in the gun.</summary>
        public double LoadSeconds(Load load) =>
            HoistSeconds + SecondsPerCharge * load.Charge + (load.Shell == ShellKind.AP ? ApExtraSeconds : 0);

        /// <summary>The ballistics of a gun firing this load.</summary>
        public BallisticsSettings For(BallisticsSettings ballistics, Load load) => ballistics.Scaled(RangeFactor(load));

        public void Validate()
        {
            if (ChargeRange == null || ChargeRange.Length == 0) throw new ArgumentException("At least one charge is needed.");
            foreach (double f in ChargeRange)
                if (f <= 0) throw new ArgumentException("Charge ranges must be positive.");
            if (HeRange <= 0 || ApRange <= 0 || IllRange <= 0) throw new ArgumentException("Shell ranges must be positive.");
            if (HoistSeconds < 0 || SecondsPerCharge < 0 || ApExtraSeconds < 0) throw new ArgumentException("Load times cannot be negative.");
            if (TraySeconds < 0 || ApTrayExtraSeconds < 0 || BagSeconds < 0 || EmptySeconds < 0) throw new ArgumentException("Hand step times cannot be negative.");
        }
    }
}
