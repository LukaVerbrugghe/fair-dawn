using System;
using System.Collections.Generic;

namespace FairDawn.Simulation.Gunnery
{
    public enum HoistState
    {
        /// <summary>The hoist cage is down in the magazine, ready to take a load.</summary>
        Down,

        /// <summary>A shell and its charge are on the way up to the gun.</summary>
        Rising,
    }

    /// <summary>
    /// The magazine (GDD section 4): stock counters per shell type, the shell knob and charge lever,
    /// the hoist that lifts one load to the gun and then runs back down by itself, and the Ready
    /// button. Ready only says that the operator pressed it, not that the right load is up: the
    /// gun house's checklist is where a mistake can be caught.
    /// </summary>
    public sealed class Magazine : ITickable
    {
        private readonly Dictionary<ShellKind, int> _stock = new Dictionary<ShellKind, int>();

        public Magazine(Gun gun, IReadOnlyDictionary<ShellKind, int> stock)
        {
            Gun = gun ?? throw new ArgumentNullException(nameof(gun));
            Gun.AutoLoad = null; // from now on every shot comes up the hoist
            foreach (ShellKind kind in Enum.GetValues(typeof(ShellKind)))
                _stock[kind] = stock != null && stock.TryGetValue(kind, out int n) ? Math.Max(0, n) : 0;
            Gun.Fired += _ =>
            {
                FiredThisMission++;
                Ready = false;
            };
        }

        public Gun Gun { get; }

        public ShellKind SelectedShell { get; private set; } = ShellKind.HE;
        public int SelectedCharge { get; private set; } = 3;
        public Load Selected => new Load(SelectedShell, SelectedCharge);

        public HoistState Hoist { get; private set; }

        /// <summary>What is on the hoist while it rises.</summary>
        public Load? OnHoist { get; private set; }

        /// <summary>Seconds until the rising load reaches the gun.</summary>
        public double HoistRemaining { get; private set; }

        /// <summary>The Ready button has been pressed since the last shot.</summary>
        public bool Ready { get; private set; }

        public int FiredThisMission { get; private set; }

        public int Stock(ShellKind kind) => _stock[kind];

        public int TotalStock
        {
            get
            {
                int total = 0;
                foreach (int n in _stock.Values) total += n;
                return total;
            }
        }

        public event Action<Load> HoistStarted;
        public event Action<Load> ShellUp;

        /// <summary>The hoist lever was pulled but nothing moved (busy, gun loaded, or no shells left).</summary>
        public event Action HoistRefused;

        public void SelectShell(ShellKind shell) => SelectedShell = shell;

        public void SelectCharge(int charge) =>
            SelectedCharge = Math.Max(1, Math.Min(Gun.Ammunition.Charges, charge));

        /// <summary>Why the hoist would refuse right now, or null when it can start.</summary>
        public string HoistBlock =>
            Hoist != HoistState.Down ? "HOIST BUSY"
            : Gun.Loaded != null ? "GUN LOADED"
            : _stock[SelectedShell] <= 0 ? "NO " + SelectedShell
            : null;

        /// <summary>Pull the hoist lever: the selected load starts up to the gun and runs by itself.</summary>
        public bool StartHoist()
        {
            if (HoistBlock != null)
            {
                HoistRefused?.Invoke();
                return false;
            }
            var load = Selected;
            _stock[load.Shell]--;
            OnHoist = load;
            Hoist = HoistState.Rising;
            HoistRemaining = Gun.Ammunition.LoadSeconds(load);
            HoistStarted?.Invoke(load);
            return true;
        }

        public void PressReady() => Ready = true;

        /// <summary>The operator pulled the latched Ready button back up.</summary>
        public void CancelReady() => Ready = false;

        public void Tick(double dt = SimClock.StepSeconds)
        {
            if (Hoist != HoistState.Rising) return;
            HoistRemaining -= dt;
            if (HoistRemaining > 0) return;

            var load = OnHoist.Value;
            HoistRemaining = 0;
            OnHoist = null;
            Hoist = HoistState.Down; // the cage drops back by itself; its trip down is not timed
            Gun.LoadShell(load);
            ShellUp?.Invoke(load);
        }
    }
}
