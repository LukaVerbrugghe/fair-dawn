using System;
using System.Collections.Generic;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Scenarios
{
    /// <summary>One magazine half handed to the drill: what to send up.</summary>
    public readonly struct MagazineOrder
    {
        public MagazineOrder(int number, Load load)
        {
            Number = number;
            Load = load;
        }

        public int Number { get; }
        public Load Load { get; }
    }

    public enum DrillResult
    {
        /// <summary>The gun fired the load the card asked for.</summary>
        Correct,

        /// <summary>The gun fired a different shell or charge.</summary>
        WrongLoad,

        /// <summary>Ready was pressed while nothing was in the gun: the gun house waited for nothing.</summary>
        Empty,
    }

    /// <summary>How one card went: the result and the seconds from the card arriving to the shot.</summary>
    public readonly struct DrillRecord
    {
        public DrillRecord(MagazineOrder order, DrillResult result, Load? fired, double seconds)
        {
            Order = order;
            Result = result;
            Fired = fired;
            Seconds = seconds;
        }

        public MagazineOrder Order { get; }
        public DrillResult Result { get; }
        public Load? Fired { get; }
        public double Seconds { get; }
    }

    /// <summary>
    /// Step 3 feel-test for the magazine on its own (until step 4 joins the rooms). Magazine halves
    /// arrive one at a time; the player opens the flash door, rolls the shell into the cage, drops
    /// in the charge bags, shuts the door, hoists and presses Ready. A stand-in gun house fires a moment after Ready, and the drill records whether
    /// the right load went up and how long it took.
    /// </summary>
    public sealed class MagazineDrill : ITickable, IMagazineStation
    {
        private readonly IRandom _random;
        private readonly Queue<Action> _commands = new Queue<Action>();
        private readonly List<DrillRecord> _records = new List<DrillRecord>();
        private double _fireIn = -1;
        private double _nextOrderIn = -1;
        private double _orderAge;
        private int _orderNumber;

        public MagazineDrill(GunAxisSettings bearing, GunAxisSettings elevation, BallisticsSettings ballistics,
            AmmunitionSettings ammunition, ulong seed)
        {
            _random = new SeededRandom(seed);
            Gun = new Gun(bearing, elevation, ballistics, new SeededRandom(seed ^ 0x9E3779B97F4A7C15UL))
            {
                Ammunition = ammunition ?? new AmmunitionSettings(),
            };
            Gun.Elevation.Coarse = 20; // the stand-in gun points somewhere harmless
            Magazine = new Magazine(Gun, BracketingRange.StartingStock) { Manual = true };
            Gun.Fired += OnFired;
        }

        public Gun Gun { get; }
        public Magazine Magazine { get; }

        /// <summary>The card in the slot, or null between cards.</summary>
        public MagazineOrder? Order { get; private set; }

        public IReadOnlyList<DrillRecord> Records => _records;

        /// <summary>Seconds from Ready to the stand-in gun house firing.</summary>
        public double FireDelay { get; set; } = 2;

        /// <summary>Seconds between a shot and the next card.</summary>
        public double NextOrderDelay { get; set; } = 3;

        /// <summary>Chance of each shell type on a card: the rest of HE, this much AP, this much ILL.</summary>
        public double ApChance { get; set; } = 0.3;
        public double IllChance { get; set; } = 0.1;

        /// <summary>Seconds the current card has been waiting.</summary>
        public double OrderAge => _orderAge;

        /// <summary>The gun house is about to fire (Ready was seen with a shell up).</summary>
        public bool FiringSoon => _fireIn >= 0;

        public event Action<MagazineOrder> OrderArrived;
        public event Action<DrillRecord> Recorded;

        // Commands from the controls, applied on the next tick.
        public void SelectShell(ShellKind shell) => _commands.Enqueue(() => Magazine.SelectShell(shell));
        public void SetFlashDoor(bool open) => _commands.Enqueue(() => Magazine.SetFlashDoor(open));
        public void PullTray() => _commands.Enqueue(() => Magazine.LoadTray());
        public void PressBag() => _commands.Enqueue(() => Magazine.AddBag());
        public void EmptyCage() => _commands.Enqueue(() => Magazine.EmptyCage());
        public void PullHoist() => _commands.Enqueue(() => Magazine.StartHoist());
        public void PressReady() => _commands.Enqueue(OnReady);
        public void CancelReady() => _commands.Enqueue(() =>
        {
            if (_fireIn >= 0) return; // the gun house already has its word
            Magazine.CancelReady();
        });

        /// <summary>Put a new card in the slot (also how the drill starts).</summary>
        public MagazineOrder NewOrder()
        {
            double roll = _random.NextDouble();
            var shell = roll < IllChance ? ShellKind.ILL : roll < IllChance + ApChance ? ShellKind.AP : ShellKind.HE;
            int charge = 1 + (int)(_random.NextDouble() * Gun.Ammunition.Charges);
            var order = new MagazineOrder(++_orderNumber, new Load(shell, Math.Min(charge, Gun.Ammunition.Charges)));
            Order = order;
            _orderAge = 0;
            _nextOrderIn = -1;
            OrderArrived?.Invoke(order);
            return order;
        }

        public void Tick(double dt = SimClock.StepSeconds)
        {
            while (_commands.Count > 0) _commands.Dequeue()();
            Magazine.Tick(dt);
            Gun.Tick(dt);
            if (Order != null) _orderAge += dt;

            if (_fireIn >= 0)
            {
                _fireIn -= dt;
                if (_fireIn < 0) Gun.Fire();
            }
            if (_nextOrderIn >= 0)
            {
                _nextOrderIn -= dt;
                if (_nextOrderIn < 0) NewOrder();
            }
        }

        private void OnReady()
        {
            Magazine.PressReady();
            if (Order == null || _fireIn >= 0) return;
            if (Gun.IsLoaded)
            {
                _fireIn = FireDelay;
                return;
            }
            // The gun house trusted the Ready lamp and found an empty breech: it calls back down.
            Magazine.CancelReady();
            Record(DrillResult.Empty, null);
        }

        private void OnFired(Shell shell)
        {
            if (Order == null) return;
            Record(shell.Load == Order.Value.Load ? DrillResult.Correct : DrillResult.WrongLoad, shell.Load);
        }

        private void Record(DrillResult result, Load? fired)
        {
            var record = new DrillRecord(Order.Value, result, fired, _orderAge);
            _records.Add(record);
            Recorded?.Invoke(record);
            if (result == DrillResult.Empty) return; // same card: send something up this time
            Order = null;
            _nextOrderIn = NextOrderDelay;
        }
    }
}
