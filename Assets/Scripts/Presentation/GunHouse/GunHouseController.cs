using System;
using System.Globalization;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Chart;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Ships;
using UnityEngine;

namespace FairDawn.Presentation.GunHouse
{
    /// <summary>
    /// Connects the gun house room to the simulation. The controls only send commands (coarse
    /// setting, trim, fire) to the <see cref="TestFireRange"/>; the dials, number windows, lamps,
    /// counter, card and chart only show its state. Nothing here decides where a shell lands.
    /// On the shared ship (<see cref="_ship"/> set) it lays to the gun half that came by tube, the
    /// READY lamp shows the magazine's button and the BREECH window repeats what is loaded (the
    /// pre-fire checklist); the test chart and NEW TGT button belong to the step 1 scene only.
    /// </summary>
    public sealed class GunHouseController : MonoBehaviour
    {
        [Tooltip("The shared ship (ship scene). Empty: the room runs the step 1 test fire.")]
        [SerializeField] private ShipHost _ship;
        [SerializeField] private GunTuning _tuning;
        [Tooltip("Seed for targets and dispersion. 0 = a new seed every run.")]
        [SerializeField] private int _seed;

        [Header("Bearing")]
        [SerializeField] private TrainingHandleView _bearingHandle;
        [SerializeField] private WheelView _bearingWheel;
        [SerializeField] private DialView _bearingDial;
        [SerializeField] private NumberWindowView _bearingWindow;

        [Header("Elevation")]
        [SerializeField] private LeverView _elevationLever;
        [SerializeField] private WheelView _elevationWheel;
        [SerializeField] private DialView _elevationDial;
        [SerializeField] private NumberWindowView _elevationWindow;

        [Header("Firing")]
        [SerializeField] private LeverView _fireLever;
        [SerializeField] private LampView _laidLamp;
        [SerializeField] private LampView _loadedLamp;
        [SerializeField] private CounterView _firedCounter;
        [Tooltip("Lit while the magazine's Ready button is down (ship only). It does not say the load is right.")]
        [SerializeField] private LampView _readyLamp;
        [Tooltip("Checklist window: the card the load was sent up for, its shell and charge (ship only).")]
        [SerializeField] private NumberWindowView _breechWindow;
        [Tooltip("Shells in the air and seconds to the next splash.")]
        [SerializeField] private NumberWindowView _shotWindow;

        [Header("Card and chart")]
        [SerializeField] private CardView _card;
        [SerializeField] private TestChartView _chart;
        [SerializeField] private ButtonView _newTargetButton;

        [Header("Sound")]
        [SerializeField] private AudioSource _gunAudio;
        [SerializeField] private AudioSource _motorAudio;
        [SerializeField, Range(0, 1)] private float _motorVolume = 0.35f;

        private TestFireRange _range;
        private Gun _gun;
        private double _sentBearingCoarse = double.NaN, _sentBearingTrim = double.NaN;
        private double _sentElevationCoarse = double.NaN, _sentElevationTrim = double.NaN;
        private bool _wasLaid;

        public TestFireRange Range => _range;

        private void Awake()
        {
            if (_ship != null)
            {
                if (_tuning == null) _tuning = _ship.Tuning;
                var ship = _ship.Ship;
                _gun = ship.Gun;
                ship.GunTube.Arrived += half =>
                {
                    if (_gunAudio != null) _gunAudio.PlayOneShot(ControlSounds.TubeArrive, 0.7f);
                    ShowGunHalf(half.Card);
                };
                ship.Range.Splashed += OnSplashed;
            }
            else
            {
                ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
                _range = new TestFireRange(Bearing(), Elevation(), Ballistics(), seed);
                _range.CardIssued += ShowCard;
                _range.Splashed += OnSplashed;
                if (_chart != null) _chart.Bind(_range);
                _gun = _range.Gun;
            }
            _gun.Fired += OnFired;
            _gun.FireRefused += OnFireRefused;
        }

        private void Send(IGunCommand command)
        {
            if (_ship != null) _ship.Ship.Send(command);
            else _range.Send(command);
        }

        private void Start()
        {
            // The controls have built their simulation objects in their own Awake by now.
            if (_fireLever != null) _fireLever.Control.Triggered += () => Send(new FireGun());
            if (_newTargetButton != null && _range != null) _newTargetButton.Button.Clicked += _ => _range.NewTarget();

            // Start with the gun where the controls are, so it does not swing round on load.
            SendControls();
            if (_ship != null) _ship.Ship.Tick(0);
            else _range.Tick(0);
            _gun.Bearing.SnapToSet();
            _gun.Elevation.SnapToSet();
            if (_range != null) _range.NewTarget();
            if (_breechWindow != null) _breechWindow.Show("-", "-", "-");
        }

        // On the ship the ship host ticks the gun with everything else.
        private void OnEnable()
        {
            if (_range != null) SimulationRunner.Register(_range);
        }

        private void OnDisable()
        {
            if (_range != null) SimulationRunner.Unregister(_range);
        }

        private void Update()
        {
            if (Application.isEditor && _tuning != null)
            {
                // Live tuning while playing in the editor.
                _gun.Bearing.Settings = Bearing();
                _gun.Elevation.Settings = Elevation();
                _gun.Ballistics = Ballistics();
            }
            SendControls();
        }

        private void LateUpdate()
        {
            var gun = _gun;
            if (_bearingDial != null)
            {
                _bearingDial.SetTarget(0, gun.Bearing.SetValue);
                _bearingDial.SetTarget(1, gun.Bearing.Value);
            }
            if (_elevationDial != null)
            {
                _elevationDial.SetTarget(0, gun.Elevation.SetValue);
                _elevationDial.SetTarget(1, gun.Elevation.Value);
            }
            // SET is what the controls ask for, GUN is where the gun is: lay with SET, then wait for GUN.
            if (_bearingWindow != null) _bearingWindow.Show(
                Format(gun.Bearing.SetValue, "000.0"), Format(gun.Bearing.Value, "000.0"));
            if (_elevationWindow != null) _elevationWindow.Show(
                Format(gun.Elevation.SetValue, "00.0"), Format(gun.Elevation.Value, "00.0"));

            double tolerance = _tuning != null ? _tuning.LaidTolerance : 0.2;
            bool laid = _ship != null ? IsLaidOnShip(tolerance) : _range.IsLaid(tolerance);
            if (_laidLamp != null)
            {
                if (laid && !_wasLaid) _laidLamp.Flash();
                _laidLamp.Lit = laid;
            }
            _wasLaid = laid;
            if (_loadedLamp != null) _loadedLamp.Lit = gun.CanFire;
            if (_firedCounter != null) _firedCounter.Show(gun.ShotsFired);
            if (_ship != null) ShowChecklist();

            UpdateMotor();
        }

        /// <summary>Rounded the way the window shows it, with 360.0 shown as 000.0.</summary>
        private static string Format(double value, string format)
        {
            double rounded = Math.Round(value, 1);
            if (format == "000.0" && rounded >= 360) rounded -= 360;
            return rounded.ToString(format, CultureInfo.InvariantCulture);
        }

        private void SendControls()
        {
            if (_bearingHandle != null) Send(ref _sentBearingCoarse, _bearingHandle.Degrees, v => new SetCoarse(GunAxisId.Bearing, v));
            if (_bearingWheel != null) Send(ref _sentBearingTrim, _bearingWheel.Wheel.Value, v => new SetTrim(GunAxisId.Bearing, v));
            if (_elevationLever != null) Send(ref _sentElevationCoarse, _elevationLever.Control.Position, v => new SetCoarse(GunAxisId.Elevation, v));
            if (_elevationWheel != null) Send(ref _sentElevationTrim, _elevationWheel.Wheel.Value, v => new SetTrim(GunAxisId.Elevation, v));
        }

        /// <summary>Send a command only when the control has really moved, as a network would.</summary>
        private void Send(ref double sent, double value, Func<double, IGunCommand> make)
        {
            if (!double.IsNaN(sent) && Math.Abs(value - sent) < 1e-4) return;
            sent = value;
            Send(make(value));
        }

        private bool IsLaidOnShip(double tolerance)
        {
            _ship.Ship.LaidTolerance = tolerance;
            return _ship.Ship.IsLaid;
        }

        /// <summary>
        /// The pre-fire checklist (GDD section 4): READY repeats the magazine's button, the BREECH
        /// window repeats what is in the gun and which card it was sent up for. Comparing them with
        /// the gun half (number included) is how a wrong or stale load is caught before firing.
        /// </summary>
        private void ShowChecklist()
        {
            var ship = _ship.Ship;
            if (_readyLamp != null)
            {
                if (ship.ReadyLamp && !_readyLamp.Lit) _readyLamp.Flash();
                _readyLamp.Lit = ship.ReadyLamp;
            }
            if (_shotWindow != null)
            {
                double next = double.MaxValue;
                foreach (var shell in _gun.InFlight)
                    if (!shell.HasLanded) next = Math.Min(next, shell.FlightTime - shell.Elapsed);
                _shotWindow.Show(
                    _gun.InFlight.Count.ToString(CultureInfo.InvariantCulture),
                    next == double.MaxValue ? "-" : Math.Ceiling(next).ToString("0", CultureInfo.InvariantCulture) + " S",
                    "");
            }
            if (_breechWindow == null) return;
            var load = _gun.Loaded;
            int card = ship.Magazine.LoadedCard;
            _breechWindow.Show(
                load == null ? "-" : card > 0 ? card.ToString("000", CultureInfo.InvariantCulture) : "?",
                load?.Shell.ToString() ?? "EMPTY",
                load?.Charge.ToString(CultureInfo.InvariantCulture) ?? "-");
        }

        private void ShowGunHalf(FireOrderCard card)
        {
            if (_card == null) return;
            _card.Show("GUN " + card.Number.ToString("000", CultureInfo.InvariantCulture), new[]
            {
                ("BRG", card.Solution.Bearing.ToString("000.0", CultureInfo.InvariantCulture)),
                ("ELEV", card.Solution.Elevation.ToString("00.0", CultureInfo.InvariantCulture)),
            });
        }

        private void ShowCard(TestFireCard card)
        {
            if (_card == null) return;
            _card.Show("TEST FIRE " + card.Number.ToString("000", CultureInfo.InvariantCulture), new[]
            {
                ("BRG", card.Bearing.ToString("000.0", CultureInfo.InvariantCulture)),
                ("ELEV", card.Elevation.ToString("00.0", CultureInfo.InvariantCulture)),
                ("RANGE", Math.Round(card.Range / 100) / 10 + " KM"),
            });
        }

        private void OnFired(Shell shell)
        {
            if (_gunAudio != null) _gunAudio.PlayOneShot(ControlSounds.Fire, 1f);
        }

        private void OnFireRefused()
        {
            // Lever pulled before the reload finished: a dull clack and nothing else.
            if (_gunAudio != null) _gunAudio.PlayOneShot(ControlSounds.Clack, 0.7f);
        }

        private void OnSplashed(Splash splash)
        {
            if (_gunAudio != null) _gunAudio.PlayOneShot(ControlSounds.Splash, splash.Hit ? 1f : 0.7f);
        }

        /// <summary>The motor grinds louder and higher the faster the gun turns.</summary>
        private void UpdateMotor()
        {
            if (_motorAudio == null) return;
            var gun = _gun;
            float load = Mathf.Max(
                Mathf.Abs((float)(gun.Bearing.Velocity / gun.Bearing.Settings.MaxSpeed)),
                Mathf.Abs((float)(gun.Elevation.Velocity / gun.Elevation.Settings.MaxSpeed)));
            if (_motorAudio.clip == null)
            {
                _motorAudio.clip = ControlSounds.Motor;
                _motorAudio.loop = true;
                _motorAudio.volume = 0;
            }
            if (load > 0.01f && !_motorAudio.isPlaying) _motorAudio.Play();
            _motorAudio.volume = Mathf.MoveTowards(_motorAudio.volume, load * _motorVolume, Time.deltaTime * 2f);
            _motorAudio.pitch = 0.75f + 0.35f * load;
            if (_motorAudio.volume <= 0.001f && load <= 0.01f && _motorAudio.isPlaying) _motorAudio.Stop();
        }

        private GunAxisSettings Bearing() => _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
        private GunAxisSettings Elevation() => _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
        private BallisticsSettings Ballistics() => _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
    }
}
