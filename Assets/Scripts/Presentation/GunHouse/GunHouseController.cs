using System;
using System.Globalization;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Chart;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Simulation.Gunnery;
using UnityEngine;

namespace FairDawn.Presentation.GunHouse
{
    /// <summary>
    /// Connects the gun house room to the simulation. The controls only send commands (coarse
    /// setting, trim, fire) to the <see cref="TestFireRange"/>; the dials, number windows, lamps,
    /// counter, card and chart only show its state. Nothing here decides where a shell lands.
    /// </summary>
    public sealed class GunHouseController : MonoBehaviour
    {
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

        [Header("Card and chart")]
        [SerializeField] private CardView _card;
        [SerializeField] private TestChartView _chart;
        [SerializeField] private ButtonView _newTargetButton;

        [Header("Sound")]
        [SerializeField] private AudioSource _gunAudio;
        [SerializeField] private AudioSource _motorAudio;
        [SerializeField, Range(0, 1)] private float _motorVolume = 0.35f;

        private TestFireRange _range;
        private double _sentBearingCoarse = double.NaN, _sentBearingTrim = double.NaN;
        private double _sentElevationCoarse = double.NaN, _sentElevationTrim = double.NaN;
        private bool _wasLaid;

        public TestFireRange Range => _range;

        private void Awake()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            _range = new TestFireRange(Bearing(), Elevation(), Ballistics(), seed);
            _range.CardIssued += ShowCard;
            _range.Gun.Fired += OnFired;
            _range.Gun.FireRefused += OnFireRefused;
            _range.Splashed += OnSplashed;
            if (_chart != null) _chart.Bind(_range);
        }

        private void Start()
        {
            // The controls have built their simulation objects in their own Awake by now.
            if (_fireLever != null) _fireLever.Control.Triggered += () => _range.Send(new FireGun());
            if (_newTargetButton != null) _newTargetButton.Button.Clicked += _ => _range.NewTarget();

            // Start with the gun where the controls are, so it does not swing round on load.
            SendControls();
            _range.Tick(0);
            _range.Gun.Bearing.SnapToSet();
            _range.Gun.Elevation.SnapToSet();
            _range.NewTarget();
        }

        private void OnEnable() => SimulationRunner.Register(_range);

        private void OnDisable() => SimulationRunner.Unregister(_range);

        private void Update()
        {
            if (Application.isEditor && _tuning != null)
            {
                // Live tuning while playing in the editor.
                _range.Gun.Bearing.Settings = Bearing();
                _range.Gun.Elevation.Settings = Elevation();
                _range.Gun.Ballistics = Ballistics();
            }
            SendControls();
        }

        private void LateUpdate()
        {
            var gun = _range.Gun;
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

            bool laid = _range.IsLaid(_tuning != null ? _tuning.LaidTolerance : 0.2);
            if (_laidLamp != null)
            {
                if (laid && !_wasLaid) _laidLamp.Flash();
                _laidLamp.Lit = laid;
            }
            _wasLaid = laid;
            if (_loadedLamp != null) _loadedLamp.Lit = gun.CanFire;
            if (_firedCounter != null) _firedCounter.Show(gun.ShotsFired);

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
            _range.Send(make(value));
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
            var gun = _range.Gun;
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
