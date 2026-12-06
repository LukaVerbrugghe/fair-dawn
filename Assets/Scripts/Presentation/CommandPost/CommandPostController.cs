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
    /// intercom and chart only show state. The stand-in gun crew and the FIRE button are temporary
    /// until the rooms share one ship in step 4.
    /// </summary>
    public sealed class CommandPostController : MonoBehaviour
    {
        [SerializeField] private GunTuning _tuning;
        [Tooltip("Seed for targets, wind and dispersion. 0 = a new seed every run.")]
        [SerializeField] private int _seed;
        [Tooltip("Our ship's position on the chart, metres east and north of the south-west corner.")]
        [SerializeField] private Vector2 _ownPosition = new Vector2(45000, 45000);

        [Header("Chart desk")]
        [SerializeField] private ChartView _chart;
        [SerializeField] private IntercomView _intercom;

        [Header("Computer inputs")]
        [SerializeField] private DigitRingsView _bearingRings;
        [SerializeField] private DigitRingsView _rangeRings;
        [SerializeField] private KnobView _windDirection;
        [SerializeField] private WheelView _windSpeed;
        [SerializeField] private SwitchView _trajectory;
        [SerializeField] private WheelView _rangeCorrection;
        [SerializeField] private WheelView _lateralCorrection;

        [Header("Computer outputs")]
        [SerializeField] private LeverView _printLever;
        [SerializeField] private CardView _card;
        [SerializeField] private LampView _noSolutionLamp;

        [Header("Stand-in gun (until step 4)")]
        [SerializeField] private ButtonView _fireButton;
        [SerializeField] private LampView _laidLamp;
        [SerializeField] private CounterView _firedCounter;

        [Header("Sound")]
        [SerializeField] private AudioSource _audio;

        private BracketingRange _range;
        private bool _wasLaid;
        private readonly List<SeaPoint> _splashes = new List<SeaPoint>();
        private readonly List<SeaPoint> _shells = new List<SeaPoint>();

        public BracketingRange Range => _range;

        private void Awake()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            var ballistics = _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
            var bearing = _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
            var elevation = _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
            _range = new BracketingRange(bearing, elevation, ballistics, seed, new SeaPoint(_ownPosition.x, _ownPosition.y));
            _range.Gun.Fired += _ => Play(ControlSounds.Fire, 0.55f, 0.85f); // the gun is a deck away
            _range.Splashed += s => Play(ControlSounds.Splash, s.Hit ? 0.8f : 0.5f, 1f);
            if (_intercom != null) _intercom.Bind(_range.Intercom);
        }

        private void Start()
        {
            if (_printLever != null) _printLever.Control.Triggered += Print;
            if (_fireButton != null) _fireButton.Button.Clicked += _ => _range.Fire();

            // Our own position is known exactly (version 1): it is on the chart from the start.
            if (_chart != null) _chart.Board.PlaceMarker(MarkerKind.OwnShip, _range.OwnPosition, isFixed: true);

            // The gun starts pointing where it is; the first target comes in over the intercom.
            _range.Gun.Bearing.SnapToSet();
            _range.Gun.Elevation.SnapToSet();
            _range.NewTarget();
        }

        private void OnEnable() => SimulationRunner.Register(_range);

        private void OnDisable() => SimulationRunner.Unregister(_range);

        private void LateUpdate()
        {
            bool laid = _range.IsLaid;
            if (_laidLamp != null)
            {
                if (laid && !_wasLaid) _laidLamp.Flash();
                _laidLamp.Lit = laid;
            }
            _wasLaid = laid;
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

        /// <summary>The print lever reached the end of its pull: read every input and print.</summary>
        private void Print()
        {
            if (!TryReadInputs(out var inputs))
            {
                // A ring left between two digits: the printer jams on the half-turned drum.
                Play(ControlSounds.Rattle, 0.7f, 0.9f);
                return;
            }

            var card = _range.PrintCard(inputs);
            if (_noSolutionLamp != null) _noSolutionLamp.Lit = card == null;
            if (card == null)
            {
                Play(ControlSounds.Rattle, 0.7f, 0.7f);
                ShowRefusal(inputs, _range.Printer.LastProblem);
                return;
            }
            ShowCard(card);
        }

        private bool TryReadInputs(out FireInputs inputs)
        {
            inputs = default;
            double bearing = _bearingRings != null ? _bearingRings.Number : 0;
            int range = _rangeRings != null ? _rangeRings.Value : 0;
            if (bearing < 0 || bearing >= 360 || range < 0) return false;
            if (_windDirection != null && !_windDirection.Control.IsLocked) return false;

            int point = _windDirection != null ? _windDirection.Control.LockedDetent : 0;
            double windSpeed = _windSpeed != null ? Math.Max(0, Math.Round(_windSpeed.Wheel.Value)) : 0;
            bool high = _trajectory != null && _trajectory.Control.IsLocked && _trajectory.Control.LockedDetent == 1;
            double add = _rangeCorrection != null ? Math.Round(_rangeCorrection.Wheel.Value) : 0;
            double right = _lateralCorrection != null ? Math.Round(_lateralCorrection.Wheel.Value) : 0;
            inputs = new FireInputs(bearing, range, new Wind(windSpeed, BracketingRange.CompassBearing(point)), high, add, right);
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
            });
        }

        /// <summary>
        /// No solution: the printer still pushes out a slip saying why, with the range it read and
        /// the limit it ran into, so the player can see which input is wrong.
        /// </summary>
        private void ShowRefusal(FireInputs inputs, SolutionProblem problem)
        {
            if (_card == null) return;
            var ballistics = _range.Gun.Ballistics;
            double aim = inputs.TargetRange + inputs.RangeCorrection;
            string limit = problem == SolutionProblem.TooClose
                ? "MIN " + Metres(FireControl.MinHighArcRange(ballistics, inputs.TargetBearing, inputs.Wind))
                : "MAX " + Metres(FireControl.MaxRange(ballistics, inputs.TargetBearing, inputs.Wind));
            _card.Show(problem == SolutionProblem.TooClose ? "TOO CLOSE" : "OUT OF RANGE", new[]
            {
                ("RNG", Metres(aim)),
                ("GUN", limit),
                ("", "NO CARD"),
            });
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
