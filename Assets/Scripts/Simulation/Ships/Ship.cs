using System;
using System.Collections.Generic;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Intercom;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;

namespace FairDawn.Simulation.Ships
{
    /// <summary>
    /// The shared ship state of GDD step 4: one gun, one magazine, one computer and printer, two
    /// pneumatic tubes, and the bracketing targets of step 2, all on one simulation. Every room reads
    /// and writes this object, so whatever runs (a gun turning, a hoist rising, a card in a tube)
    /// keeps running while the player is in another room. There are no stand-in crews any more: the
    /// player lays and fires the gun and loads the magazine by hand.
    /// <para>
    /// The flow: print a card at the command post; it tears into a gun half and a magazine half that
    /// lie at the printer until each is dropped in its tube; the halves arrive in the gun house and
    /// the magazine a few seconds later. The magazine loads to its half and presses Ready; the gun
    /// house lays to its half, checks the checklist and fires.
    /// </para>
    /// </summary>
    public sealed class Ship : ITickable, IMagazineStation
    {
        private readonly Queue<Action> _commands = new Queue<Action>();
        private readonly Dictionary<HalfKind, CardHalf?> _atPrinter = new Dictionary<HalfKind, CardHalf?>
        {
            [HalfKind.Gun] = null, [HalfKind.Magazine] = null,
        };

        public Ship(GunAxisSettings bearing, GunAxisSettings elevation, BallisticsSettings ballistics,
            AmmunitionSettings ammunition, ulong seed, SeaPoint ownPosition, double tubeSeconds = 3)
        {
            Range = new BracketingRange(bearing, elevation, ballistics, seed, ownPosition, ammunition)
            {
                StandInGunCrew = false,
                StandInLoader = false,
            };
            Range.Magazine.Manual = true;
            GunTube = new PneumaticTube(HalfKind.Gun, tubeSeconds);
            MagazineTube = new PneumaticTube(HalfKind.Magazine, tubeSeconds);
            GunTube.Arrived += half => Range.SetGunCard(half.Card);
            MagazineTube.Arrived += half => Magazine.CardNumber = half.Number;
        }

        /// <summary>The targets, the splashes and the intercom reports (step 2's scenario).</summary>
        public BracketingRange Range { get; }

        public Gun Gun => Range.Gun;
        public Magazine Magazine => Range.Magazine;
        public IntercomPrinter Intercom => Range.Intercom;
        public CardPrinter Printer => Range.Printer;

        public PneumaticTube GunTube { get; }
        public PneumaticTube MagazineTube { get; }

        public PneumaticTube Tube(HalfKind kind) => kind == HalfKind.Gun ? GunTube : MagazineTube;

        /// <summary>The half of the newest print still lying at the printer (null once it went in its tube).</summary>
        public CardHalf? AtPrinter(HalfKind kind) => _atPrinter[kind];

        /// <summary>The gun half in the gun house's holder: what the gun house lays to.</summary>
        public FireOrderCard GunHouseCard => GunTube.Delivered?.Card;

        /// <summary>The magazine half in the magazine's holder: what the magazine loads.</summary>
        public FireOrderCard MagazineCard => MagazineTube.Delivered?.Card;

        /// <summary>The gun house's LAID lamp lights within this many degrees of its card.</summary>
        public double LaidTolerance { get; set; } = 0.2;

        /// <summary>The gun has stopped on the gun house's card within <see cref="LaidTolerance"/>.</summary>
        public bool IsLaid
        {
            get
            {
                var card = GunHouseCard;
                return card != null
                    && !Gun.Bearing.IsMoving && !Gun.Elevation.IsMoving
                    && Math.Abs(Angles.Delta(Gun.Bearing.Value, card.Solution.Bearing)) <= LaidTolerance
                    && Math.Abs(Gun.Elevation.Value - card.Solution.Elevation) <= LaidTolerance;
            }
        }

        /// <summary>The gun house's Ready lamp: the magazine pressed Ready. It does not say the load is right.</summary>
        public bool ReadyLamp => Magazine.Ready;

        public event Action<FireOrderCard> CardPrinted;

        /// <summary>
        /// Pull the print lever: the correction wheels' turns are added to the standing correction.
        /// A printed card tears into two halves that replace whatever still lay at the printer.
        /// Null when the computer finds no solution (see <see cref="CardPrinter.LastProblem"/>).
        /// </summary>
        public FireOrderCard Print(FireInputs turns, Load load)
        {
            var card = Range.PrintCardAdding(turns, load);
            if (card == null) return null;
            _atPrinter[HalfKind.Gun] = new CardHalf(card, HalfKind.Gun);
            _atPrinter[HalfKind.Magazine] = new CardHalf(card, HalfKind.Magazine);
            CardPrinted?.Invoke(card);
            return card;
        }

        /// <summary>Drop the half lying at the printer into its tube. Nothing happens when there is none.</summary>
        public void SendHalf(HalfKind kind) => _commands.Enqueue(() =>
        {
            var half = _atPrinter[kind];
            if (half == null) return;
            _atPrinter[kind] = null;
            Tube(kind).Send(half.Value);
        });

        /// <summary>A gun house control moved (training handle, elevation lever, trim wheels) or the fire lever went home.</summary>
        public void Send(IGunCommand command) => _commands.Enqueue(() => command.Apply(Gun));

        // Magazine controls.
        public void SelectShell(ShellKind shell) => _commands.Enqueue(() => Magazine.SelectShell(shell));
        public void SetFlashDoor(bool open) => _commands.Enqueue(() => Magazine.SetFlashDoor(open));
        public void PullTray() => _commands.Enqueue(() => Magazine.LoadTray());
        public void PressBag() => _commands.Enqueue(() => Magazine.AddBag());
        public void EmptyCage() => _commands.Enqueue(() => Magazine.EmptyCage());
        public void PullHoist() => _commands.Enqueue(() => Magazine.StartHoist());
        public void PressReady() => _commands.Enqueue(() => Magazine.PressReady());
        public void CancelReady() => _commands.Enqueue(() => Magazine.CancelReady());

        public void NewTarget() => Range.NewTarget();

        /// <summary>Seconds of ship time since the watch began (the frame's clock).</summary>
        public double Seconds { get; private set; }

        /// <summary>The clock's time when the watch begins, in hours (5.5 = 05:30, just before dawn).</summary>
        public double StartHour { get; set; } = 5.5;

        /// <summary>The ship's clock in hours since midnight, 0 to 24.</summary>
        public double ClockHours => (StartHour + Seconds / 3600.0) % 24.0;

        /// <summary>Set the clock to <paramref name="hour"/> now (a new morning); time keeps running from there.</summary>
        public void SetClock(double hour) => StartHour = hour - Seconds / 3600.0;

        public void Tick(double dt = SimClock.StepSeconds)
        {
            Seconds += dt;
            while (_commands.Count > 0) _commands.Dequeue()();
            GunTube.Tick(dt);
            MagazineTube.Tick(dt);
            Range.Tick(dt);
        }
    }
}
