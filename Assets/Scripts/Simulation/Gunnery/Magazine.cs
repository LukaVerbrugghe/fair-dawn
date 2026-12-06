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
    /// The magazine (GDD section 4): stock counters per shell type, the hoist that lifts one load to
    /// the gun and then runs back down by itself, and the Ready button. Ready only says that the
    /// operator pressed it, not that the right load is up: the gun house's checklist is where a
    /// mistake can be caught.
    /// <para>
    /// Run by a player (<see cref="Manual"/>) the load is built by hand, in order: open the flash
    /// door, roll the selected shell into the cage with the tray, drop in one charge bag per press,
    /// shut the door, hoist. Each hand step takes a moment; a step out of order is refused with a
    /// reason. Run by a stand-in crew, <see cref="StartHoist"/> sends up the selected load at once
    /// and the whole cycle takes <see cref="AmmunitionSettings.LoadSeconds"/>.
    /// </para>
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
                LoadedCard = 0;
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

        /// <summary>Seconds the current lift takes in all (for the shaft's cage position).</summary>
        public double HoistTotal { get; private set; }

        /// <summary>The Ready button has been pressed since the last shot.</summary>
        public bool Ready { get; private set; }

        public int FiredThisMission { get; private set; }

        /// <summary>Number of the card half in the magazine's holder (0 = none); set by the ship.</summary>
        public int CardNumber { get; set; }

        /// <summary>Number of the card the load in the gun was sent up for (0 = none or unknown), for the gun house checklist.</summary>
        public int LoadedCard { get; private set; }

        private int _hoistCard;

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

        /// <summary>A player builds each load by hand (see the class summary).</summary>
        public bool Manual { get; set; }

        /// <summary>The anti-flash door between the magazine and the hoist trunk.</summary>
        public bool FlashDoorOpen { get; private set; }

        /// <summary>The shell in the cage (manual loading), or null.</summary>
        public ShellKind? CageShell { get; private set; }

        /// <summary>Charge bags in the cage (manual loading).</summary>
        public int CageBags { get; private set; }

        /// <summary>The hand step under way: "TRAY", "BAG" or "EMPTY"; null when the hands are free.</summary>
        public string Work { get; private set; }

        /// <summary>Seconds until the hand step finishes.</summary>
        public double WorkRemaining { get; private set; }

        /// <summary>Why the last refused action was refused (for the cage window).</summary>
        public string LastRefusal { get; private set; }

        public event Action<Load> HoistStarted;
        public event Action<Load> ShellUp;

        /// <summary>The hoist lever was pulled but nothing moved (busy, gun loaded, or no shells left).</summary>
        public event Action HoistRefused;

        /// <summary>A hand step was refused. Argument: the reason.</summary>
        public event Action<string> Refused;

        /// <summary>A hand step finished (tray rolled, bag dropped, cage emptied) or the door moved.</summary>
        public event Action<string> CageChanged;

        public void SelectShell(ShellKind shell) => SelectedShell = shell;

        public void SelectCharge(int charge) =>
            SelectedCharge = Math.Max(1, Math.Min(Gun.Ammunition.Charges, charge));

        /// <summary>Why the hoist would refuse right now, or null when it can start.</summary>
        public string HoistBlock =>
            Hoist != HoistState.Down ? "HOIST BUSY"
            : Gun.Loaded != null ? "GUN LOADED"
            : !Manual ? (_stock[SelectedShell] <= 0 ? "NO " + SelectedShell : null)
            : Work != null ? "HANDS BUSY"
            : FlashDoorOpen ? "DOOR OPEN"
            : CageShell == null ? "NO SHELL"
            : CageBags == 0 ? "NO BAGS"
            : null;

        /// <summary>Pull the hoist lever: the load starts up to the gun and runs by itself.</summary>
        public bool StartHoist()
        {
            string block = HoistBlock;
            if (block != null)
            {
                Refuse(block);
                HoistRefused?.Invoke();
                return false;
            }
            Load load;
            if (Manual)
            {
                load = new Load(CageShell.Value, CageBags);
                CageShell = null;
                CageBags = 0;
                HoistRemaining = Gun.Ammunition.HoistSeconds + (load.Shell == ShellKind.AP ? Gun.Ammunition.ApExtraSeconds : 0);
            }
            else
            {
                load = Selected;
                _stock[load.Shell]--;
                HoistRemaining = Gun.Ammunition.LoadSeconds(load);
            }
            OnHoist = load;
            _hoistCard = CardNumber;
            HoistTotal = HoistRemaining;
            LastRefusal = null;
            Hoist = HoistState.Rising;
            HoistStarted?.Invoke(load);
            return true;
        }

        /// <summary>Why a hand step at the cage would be refused right now, or null.</summary>
        private string CageBlock =>
            Hoist != HoistState.Down ? "HOIST BUSY"
            : !FlashDoorOpen ? "DOOR SHUT"
            : Work != null ? "HANDS BUSY"
            : null;

        /// <summary>Open or shut the flash door. It cannot move while the hoist runs or a hand is in the trunk.</summary>
        public bool SetFlashDoor(bool open)
        {
            if (open == FlashDoorOpen) return true;
            string block = Hoist != HoistState.Down ? "HOIST BUSY" : Work != null ? "HANDS BUSY" : null;
            if (block != null) return Refuse(block);
            FlashDoorOpen = open;
            LastRefusal = null;
            CageChanged?.Invoke(open ? "DOOR OPEN" : "DOOR SHUT");
            return true;
        }

        /// <summary>Pull the tray lever: the shell on the knob rolls out of its rack into the cage.</summary>
        public bool LoadTray()
        {
            string block = CageBlock
                ?? (CageShell != null ? "CAGE HAS SHELL" : _stock[SelectedShell] <= 0 ? "NO " + SelectedShell : null);
            if (block != null) return Refuse(block);
            _stock[SelectedShell]--;
            var a = Gun.Ammunition;
            return StartWork("TRAY", a.TraySeconds + (SelectedShell == ShellKind.AP ? a.ApTrayExtraSeconds : 0));
        }

        /// <summary>Press the bag button: one charge bag drops into the cage.</summary>
        public bool AddBag()
        {
            string block = CageBlock ?? (CageBags >= Gun.Ammunition.Charges ? "BAGS FULL" : null);
            if (block != null) return Refuse(block);
            return StartWork("BAG", Gun.Ammunition.BagSeconds);
        }

        /// <summary>Clear a wrong load: the shell goes back to its rack, the bags to the bag locker.</summary>
        public bool EmptyCage()
        {
            string block = CageBlock ?? (CageShell == null && CageBags == 0 ? "CAGE EMPTY" : null);
            if (block != null) return Refuse(block);
            return StartWork("EMPTY", Gun.Ammunition.EmptySeconds);
        }

        private bool StartWork(string work, double seconds)
        {
            _pendingShell = work == "TRAY" ? SelectedShell : (ShellKind?)null;
            Work = work;
            WorkRemaining = seconds;
            LastRefusal = null;
            return true;
        }

        private ShellKind? _pendingShell;

        private void FinishWork()
        {
            switch (Work)
            {
                case "TRAY": CageShell = _pendingShell; break;
                case "BAG": CageBags++; break;
                case "EMPTY":
                    if (CageShell != null) _stock[CageShell.Value]++;
                    CageShell = null;
                    CageBags = 0;
                    break;
            }
            string done = Work;
            Work = null;
            WorkRemaining = 0;
            _pendingShell = null;
            CageChanged?.Invoke(done);
        }

        private bool Refuse(string reason)
        {
            LastRefusal = reason;
            Refused?.Invoke(reason);
            return false;
        }

        public void PressReady() => Ready = true;

        /// <summary>The operator pulled the latched Ready button back up.</summary>
        public void CancelReady() => Ready = false;

        public void Tick(double dt = SimClock.StepSeconds)
        {
            if (Work != null)
            {
                WorkRemaining -= dt;
                if (WorkRemaining <= 0) FinishWork();
            }
            if (Hoist != HoistState.Rising) return;
            HoistRemaining -= dt;
            if (HoistRemaining > 0) return;

            var load = OnHoist.Value;
            HoistRemaining = 0;
            OnHoist = null;
            Hoist = HoistState.Down; // the cage drops back by itself; its trip down is not timed
            if (Gun.LoadShell(load)) LoadedCard = _hoistCard;
            ShellUp?.Invoke(load);
        }
    }
}
