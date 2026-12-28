using System;
using System.Collections.Generic;
using System.Globalization;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Chart;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Presentation.Intercom;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Charts;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Scenarios;
using UnityEngine;

namespace FairDawn.Presentation.CommandPost
{
    /// <summary>
    /// Connects the command post to the step 2 simulation (<see cref="BracketingRange"/>). The
    /// computer's controls are only read when the print lever is pulled; the card, lamps, counter,
    /// intercom and chart only show state. On its own (the command post scene) a stand-in gun crew
    /// and a FIRE button stand in for the other rooms; on the shared ship (<see cref="_ship"/> set)
    /// the printed card tears into halves for the tubes and the other rooms do the rest.
    /// </summary>
    public sealed class CommandPostController : MonoBehaviour
    {
        [Tooltip("The shared ship (ship scene). Empty: the room runs its own range with stand-in crews.")]
        [SerializeField] private ShipHost _ship;
        [SerializeField] private GunTuning _tuning;
        [Tooltip("Seed for targets, wind and dispersion. 0 = a new seed every run.")]
        [SerializeField] private int _seed;
        [Tooltip("Our ship's position on the chart, metres east and north of the south-west corner.")]
        [SerializeField] private Vector2 _ownPosition = new Vector2(45000, 45000);
        [Tooltip("Observation posts placed at the start of the day; their bearings find hidden targets.")]
        [SerializeField, Range(0, 4)] private int _observationPosts = 2;
        [Tooltip("Chance that a target is hidden: no grid in the order, only the posts' bearings.")]
        [SerializeField, Range(0, 1)] private float _hiddenChance;

        [Header("Chart desk")]
        [SerializeField] private ChartView _chart;
        [SerializeField] private IntercomView _intercom;

        [Header("Computer inputs")]
        [SerializeField] private DigitRingsView _bearingRings;
        [SerializeField] private DigitRingsView _rangeRings;
        [SerializeField] private KnobView _windDirection;
        [SerializeField] private WheelView _windSpeed;
        [SerializeField] private WheelView _rangeCorrection;
        [SerializeField] private WheelView _lateralCorrection;
        [SerializeField] private KnobView _shellKnob;
        [SerializeField] private LeverView _chargeLever;

        [Header("Computer outputs")]
        [SerializeField] private LeverView _printLever;
        [SerializeField] private CardView _card;
        [Tooltip("Red: the charge set on the lever cannot reach the entered range.")]
        [SerializeField] private LampView _chargeLamp;
        [Tooltip("Window showing how far each charge reaches with the shell, bearing and wind entered.")]
        [SerializeField] private NumberWindowView _reachWindow;

        [Header("Stand-in gun (until step 4)")]
        [SerializeField] private ButtonView _fireButton;
        [SerializeField] private LampView _laidLamp;
        [SerializeField] private LampView _readyLamp;
        [SerializeField] private CounterView _firedCounter;

        [Header("Sound")]
        [SerializeField] private AudioSource _audio;

        private BracketingRange _range;
        private bool _wasLaid;
        private bool _hasReach;
        private (double bearing, Wind wind, Load load) _reachFor;
        private double _reach;
        private (double bearing, Wind wind, ShellKind shell)? _reachTableFor;
        private readonly List<SeaPoint> _splashes = new List<SeaPoint>();
        private readonly List<SeaPoint> _shells = new List<SeaPoint>();

        public BracketingRange Range => _range;

        private void Awake()
        {
            if (_ship != null)
            {
                _range = _ship.Ship.Range;
                if (_tuning == null) _tuning = _ship.Tuning;
            }
            else CreateOwnRange();
            _range.Gun.Fired += _ =>
            {
                if (Hearing.InRoom(transform)) Play(ControlSounds.Fire, 0.55f, 0.85f); // the gun is a deck away
            };
            _range.Splashed += s =>
            {
                if (Hearing.InRoom(transform)) Play(ControlSounds.Splash, s.Hit ? 0.8f : 0.5f, 1f);
            };
            // The fort's shells: a hit shakes the whole hull, a near miss is a close, loud splash.
            _range.IncomingLanded += (_, hit) => Play(hit ? ControlSounds.HullHit : ControlSounds.Splash, 1f, hit ? 1f : 1.2f);
            if (_intercom != null) _intercom.Bind(_range.Intercom);
        }

        private void CreateOwnRange()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            var ballistics = _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
            var bearing = _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
            var elevation = _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
            var ammunition = _tuning != null ? _tuning.Ammunition() : new AmmunitionSettings();
            _range = new BracketingRange(bearing, elevation, ballistics, seed, new SeaPoint(_ownPosition.x, _ownPosition.y), ammunition);
        }

        private void Start()
        {
            if (_printLever != null) _printLever.Control.Triggered += Print;
            if (_fireButton != null) _fireButton.Button.Clicked += _ => _range.Fire();

            // Our own position is known exactly (version 1): it is on the chart from the start.
            if (_chart != null) _chart.Board.PlaceMarker(MarkerKind.OwnShip, _range.OwnPosition, isFixed: true);
            if (_chart != null) _chart.NameFor = MarkerName;

            // The gun starts pointing where it is (on the ship the gun house sees to that); the
            // first target comes in over the intercom.
            if (_ship == null)
            {
                _range.Gun.Bearing.SnapToSet();
                _range.Gun.Elevation.SnapToSet();
            }
            _range.HiddenChance = _hiddenChance;
            if (_ship != null && _ship.Campaign != null) return; // the campaign sends its own days and orders
            _range.StartDay(_observationPosts);
            _range.NewTarget();
        }

        // On the ship the ship host ticks the range with everything else.
        private void OnEnable()
        {
            if (_ship == null) SimulationRunner.Register(_range);
        }

        private void OnDisable()
        {
            if (_ship == null) SimulationRunner.Unregister(_range);
        }

        private void LateUpdate()
        {
            bool laid = _range.IsLaid;
            if (_laidLamp != null)
            {
                if (laid && !_wasLaid) _laidLamp.Flash();
                _laidLamp.Lit = laid;
            }
            _wasLaid = laid;
            if (_readyLamp != null) _readyLamp.Lit = _range.Magazine.Ready;
            if (_chargeLamp != null) _chargeLamp.Lit = ChargeTooLow();
            UpdateReachTable();
            if (_firedCounter != null) _firedCounter.Show(_range.Gun.ShotsFired);

            if (_chart != null)
            {
                _splashes.Clear();
                foreach (var splash in _range.Splashes) _splashes.Add(splash.Point);
                _shells.Clear();
                foreach (var shell in _range.Gun.InFlight) _shells.Add(shell.Position);
                _chart.ShowShots(_splashes, _shells);
            }
        }

        /// <summary>
        /// The name a chart marker earns by sitting in the 100 m square of a reference the player
        /// was given: an observation post for OBS markers, an order's target for TGT markers.
        /// </summary>
        private string MarkerName(ChartMarker marker)
        {
            string square = ChartGrid.Reference(marker.Position, 2);
            if (marker.Kind == MarkerKind.Observer)
            {
                foreach (var post in _range.Posts)
                    if (ChartGrid.Reference(post.Position, 2) == square) return post.Name;
            }
            else if (marker.Kind == MarkerKind.Target && _ship != null && _ship.Campaign != null)
            {
                var campaign = _ship.Campaign;
                if (Matches(campaign.Active, square)) return campaign.Active.Reference;
                foreach (var order in campaign.Waiting)
                    if (Matches(order, square)) return order.Reference;
            }
            return null;
        }

        private static bool Matches(OrderCard order, string square) =>
            order?.Target?.Grid != null && Normalise(order.Target.Grid) == Normalise(square);

        private static string Normalise(string reference) => reference.Replace(" ", "").ToUpperInvariant();

        /// <summary>The print lever reached the end of its pull: read every input and print.</summary>
        private void Print()
        {
            if (!TryReadInputs(out var inputs, out var load))
            {
                // A ring left between two digits: the printer jams on the half-turned drum.
                Play(ControlSounds.Rattle, 0.7f, 0.9f);
                return;
            }
            if (inputs.TargetRange <= 0)
            {
                // Nothing dialled on the target rings: the printer refuses rather than print a
                // card for a target under our own bow.
                Play(ControlSounds.Rattle, 0.7f, 0.8f);
                _card?.Show("NO TARGET", new[]
                {
                    ("TGT RNG", "0"),
                    ("", "DIAL BRG"),
                    ("", "AND RNG"),
                    ("", "NO CARD"),
                });
                return;
            }

            var card = _ship != null ? _ship.Ship.Print(inputs, load) : _range.PrintCardAdding(inputs, load);
            if (card == null)
            {
                Play(ControlSounds.Rattle, 0.7f, 0.7f);
                ShowRefusal(_range.Printer.WithStandingCorrection(inputs), load);
                return;
            }
            ShowCard(card);

            // The computer has taken the turns into its standing correction: the wheels' counters
            // knock back to zero, ready for the next splash report.
            ZeroWheel(_rangeCorrection);
            ZeroWheel(_lateralCorrection);
        }

        /// <summary>
        /// Live check for the red lamp: can the load on the knob and lever reach the range on the
        /// rings (plus the ADD/DROP correction) against the entered wind? Recomputed only when one
        /// of those changes, since it flies a few dozen trial shots.
        /// </summary>
        /// <summary>
        /// The REACH window: the furthest each charge throws the selected shell along the entered
        /// bearing through the entered wind, so the charge can be chosen before the LOW lamp says so.
        /// </summary>
        private void UpdateReachTable()
        {
            if (_reachWindow == null || !TryReadInputs(out var turns, out var load)) return;
            var key = (turns.TargetBearing, turns.Wind, load.Shell);
            if (_reachTableFor.HasValue && _reachTableFor.Value.Equals(key)) return;
            _reachTableFor = key;
            var ammunition = _range.Gun.Ammunition;
            var lines = new string[ammunition.Charges];
            for (int charge = 1; charge <= ammunition.Charges; charge++)
            {
                var ballistics = ammunition.For(_range.Gun.Ballistics, new Load(load.Shell, charge));
                double reach = FireControl.MaxRange(ballistics, turns.TargetBearing, turns.Wind);
                lines[charge - 1] = Metres(Math.Floor(reach / 100) * 100);
            }
            _reachWindow.Show(lines);
        }

        private bool ChargeTooLow()
        {
            if (!TryReadInputs(out var turns, out var load)) return false;
            var inputs = _range.Printer.WithStandingCorrection(turns);
            var key = (inputs.TargetBearing, inputs.Wind, load);
            if (!_hasReach || !_reachFor.Equals(key))
            {
                _reach = FireControl.MaxRange(_range.Gun.Ammunition.For(_range.Gun.Ballistics, load), inputs.TargetBearing, inputs.Wind);
                _reachFor = key;
                _hasReach = true;
            }
            return inputs.TargetRange + inputs.RangeCorrection > _reach;
        }

        private bool TryReadInputs(out FireInputs inputs, out Load load)
        {
            inputs = default;
            load = default;
            double bearing = _bearingRings != null ? _bearingRings.Number : 0;
            int range = _rangeRings != null ? _rangeRings.Value : 0;
            if (bearing < 0 || bearing >= 360 || range < 0) return false;
            if (_windDirection != null && !_windDirection.Control.IsLocked) return false;

            int point = _windDirection != null ? _windDirection.Control.LockedDetent : 0;
            double windSpeed = _windSpeed != null ? Math.Max(0, Math.Round(_windSpeed.Wheel.Value)) : 0;
            if (_shellKnob != null && !_shellKnob.Control.IsLocked) return false;
            if (_chargeLever != null && !_chargeLever.Control.IsLocked) return false;
            var shell = _shellKnob != null ? (ShellKind)_shellKnob.Control.LockedDetent : ShellKind.HE;
            int charge = _chargeLever != null ? _chargeLever.Control.LockedDetent + 1 : 3;
            load = new Load(shell, charge);
            double add = _rangeCorrection != null ? Math.Round(_rangeCorrection.Wheel.Value) : 0;
            double right = _lateralCorrection != null ? Math.Round(_lateralCorrection.Wheel.Value) : 0;
            inputs = new FireInputs(bearing, range, new Wind(windSpeed, BracketingRange.CompassBearing(point)), false, add, right);
            return true;
        }

        private void ShowCard(FireOrderCard card)
        {
            if (_card == null) return;
            var s = card.Solution;
            string number = card.Number.ToString("000", CultureInfo.InvariantCulture);
            _card.Show(card.IsCopy ? $"COPY {number}" : $"ORDER {number}", new[]
            {
                ("BRG", s.Bearing.ToString("000.0", CultureInfo.InvariantCulture)),
                ("ELEV", s.Elevation.ToString("00.0", CultureInfo.InvariantCulture)),
                ("TIME", s.FlightTime.ToString("0", CultureInfo.InvariantCulture) + " S"),
                ("LOAD", card.Load.ToString()),
                ("CORR", CorrectionText(card.Inputs)),
            });
        }

        /// <summary>
        /// No solution: the printer still pushes out a slip saying why, with the range it read and
        /// the limit it ran into, so the player can see which input is wrong.
        /// </summary>
        private void ShowRefusal(FireInputs inputs, Load load)
        {
            if (_card == null) return;
            var problem = _range.Printer.LastProblem;
            var ballistics = _range.Gun.Ammunition.For(_range.Gun.Ballistics, load);
            double aim = inputs.TargetRange + inputs.RangeCorrection;
            string limit = problem == SolutionProblem.TooClose
                ? "MIN " + Metres(FireControl.MinHighArcRange(ballistics, inputs.TargetBearing, inputs.Wind))
                : "MAX " + Metres(FireControl.MaxRange(ballistics, inputs.TargetBearing, inputs.Wind));
            _card.Show(problem == SolutionProblem.TooClose ? "TOO CLOSE" : "OUT OF RANGE", new[]
            {
                ("RNG", Metres(aim)),
                ("GUN", limit),
                ("LOAD", load.ToString()),
                ("", "NO CARD"),
            });
        }

        private void ZeroWheel(WheelView wheel)
        {
            if (wheel == null || wheel.Wheel.IsHeld || Math.Abs(wheel.Wheel.Value) < 0.5) return;
            wheel.Wheel.ResetTo(0);
            Play(ControlSounds.Clack, 0.5f, 1.4f);
        }

        /// <summary>The standing correction as printed on the card: "D200 R20", or "-" for none.</summary>
        private static string CorrectionText(FireInputs inputs)
        {
            string range = inputs.RangeCorrection > 0 ? "A" + Metres(inputs.RangeCorrection)
                : inputs.RangeCorrection < 0 ? "D" + Metres(-inputs.RangeCorrection) : "";
            string lateral = inputs.LateralCorrection > 0 ? "R" + Metres(inputs.LateralCorrection)
                : inputs.LateralCorrection < 0 ? "L" + Metres(-inputs.LateralCorrection) : "";
            string text = (range + " " + lateral).Trim();
            return text.Length == 0 ? "-" : text;
        }

        private static string Metres(double metres) => Math.Round(metres).ToString("0", CultureInfo.InvariantCulture);

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }
    }
}
