using System;
using System.Globalization;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Cards;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Presentation.GunHouse;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Scenarios;
using UnityEngine;

namespace FairDawn.Presentation.MagazineRoom
{
    /// <summary>
    /// Connects the magazine room to the step 3 drill (<see cref="MagazineDrill"/>). The knob, lever,
    /// hoist lever and Ready button only send commands; the card, hoist shaft, counters, lamp and
    /// result window only show state. Until step 4 joins the rooms, a stand-in gun house fires a
    /// moment after Ready and the result window says whether the right load went up.
    /// </summary>
    public sealed class MagazineController : MonoBehaviour
    {
        [SerializeField] private GunTuning _tuning;
        [Tooltip("Seed for the cards. 0 = a new seed every run.")]
        [SerializeField] private int _seed;

        [Header("Controls")]
        [SerializeField] private KnobView _shellKnob;
        [SerializeField] private LeverView _chargeLever;
        [SerializeField] private LeverView _hoistLever;
        [SerializeField] private ButtonView _readyButton;

        [Header("Show")]
        [SerializeField] private CardView _card;
        [SerializeField] private HoistShaftView _shaft;
        [SerializeField] private CounterView _heCounter;
        [SerializeField] private CounterView _apCounter;
        [SerializeField] private CounterView _illCounter;
        [SerializeField] private CounterView _totalCounter;
        [SerializeField] private CounterView _firedCounter;
        [SerializeField] private NumberWindowView _results;

        [Header("Sound")]
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioSource _hoistAudio;
        [SerializeField, Range(0, 1)] private float _hoistVolume = 0.3f;

        private MagazineDrill _drill;
        private int _sentShell = -1, _sentCharge = -1;
        private int _correct, _total;
        private bool _wasReady;

        public MagazineDrill Drill => _drill;

        private void Awake()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            var ballistics = _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
            var bearing = _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
            var elevation = _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
            var ammunition = _tuning != null ? _tuning.Ammunition() : new AmmunitionSettings();
            _drill = new MagazineDrill(bearing, elevation, ballistics, ammunition, seed);

            _drill.OrderArrived += ShowCard;
            _drill.Recorded += ShowResult;
            _drill.Magazine.HoistStarted += _ => Play(ControlSounds.Clunk, 0.7f, 0.8f);
            _drill.Magazine.HoistRefused += () => Play(ControlSounds.Rattle, 0.6f, 0.9f);
            _drill.Magazine.ShellUp += _ => Play(ControlSounds.Thud, 0.9f, 0.7f); // the breech closes overhead
            _drill.Gun.Fired += _ => Play(ControlSounds.Fire, 0.4f, 0.75f); // through two decks
        }

        private void Start()
        {
            if (_hoistLever != null) _hoistLever.Control.Triggered += _drill.PullHoist;
            if (_readyButton != null)
                _readyButton.Button.Clicked += on =>
                {
                    if (on) _drill.PressReady();
                    else _drill.CancelReady();
                };
            if (_results != null) _results.Show("-", "-", "-");
            _drill.NewOrder();
        }

        private void OnEnable() => SimulationRunner.Register(_drill);

        private void OnDisable() => SimulationRunner.Unregister(_drill);

        private void Update()
        {
            // Only a control resting in a notch counts; a knob between two shells selects nothing new.
            if (_shellKnob != null && _shellKnob.Control.IsLocked && _shellKnob.Control.LockedDetent != _sentShell)
            {
                _sentShell = _shellKnob.Control.LockedDetent;
                _drill.SelectShell((ShellKind)_sentShell);
            }
            if (_chargeLever != null && _chargeLever.Control.IsLocked && _chargeLever.Control.LockedDetent != _sentCharge)
            {
                _sentCharge = _chargeLever.Control.LockedDetent;
                _drill.SelectCharge(_sentCharge + 1);
            }
        }

        private void LateUpdate()
        {
            var magazine = _drill.Magazine;
            // The latched Ready button pops up once the shot has gone (or the drill moved on).
            if (_readyButton != null && _wasReady && !magazine.Ready && _readyButton.Button.IsOn) _readyButton.ResetLatch();
            _wasReady = magazine.Ready;
            if (_heCounter != null) _heCounter.Show(magazine.Stock(ShellKind.HE));
            if (_apCounter != null) _apCounter.Show(magazine.Stock(ShellKind.AP));
            if (_illCounter != null) _illCounter.Show(magazine.Stock(ShellKind.ILL));
            if (_totalCounter != null) _totalCounter.Show(magazine.TotalStock);
            if (_firedCounter != null) _firedCounter.Show(magazine.FiredThisMission);

            if (_shaft != null)
            {
                float progress = 0;
                if (magazine.OnHoist != null)
                {
                    double total = _drill.Gun.Ammunition.LoadSeconds(magazine.OnHoist.Value);
                    progress = total <= 0 ? 1 : (float)(1 - magazine.HoistRemaining / total);
                }
                _shaft.Show(magazine.OnHoist, progress, _drill.Gun.Loaded);
            }

            if (_hoistAudio != null)
            {
                bool rising = magazine.Hoist == HoistState.Rising;
                if (rising && !_hoistAudio.isPlaying) _hoistAudio.Play();
                if (!rising && _hoistAudio.isPlaying) _hoistAudio.Stop();
                _hoistAudio.volume = _hoistVolume;
            }
        }

        private void ShowCard(MagazineOrder order)
        {
            if (_card == null) return;
            _card.Show("MAG " + order.Number.ToString("000", CultureInfo.InvariantCulture), new[]
            {
                ("SHELL", order.Load.Shell.ToString()),
                ("CHARGE", order.Load.Charge.ToString(CultureInfo.InvariantCulture)),
            });
        }

        private void ShowResult(DrillRecord record)
        {
            _total++;
            if (record.Result == DrillResult.Correct) _correct++;
            string last = record.Result switch
            {
                DrillResult.Correct => "OK",
                DrillResult.WrongLoad => "WRONG",
                _ => "EMPTY",
            };
            if (_results != null)
                _results.Show(last, Math.Round(record.Seconds).ToString("0", CultureInfo.InvariantCulture) + " S", $"{_correct}/{_total}");
            if (record.Result != DrillResult.Correct) Play(ControlSounds.Rattle, 0.8f, 0.6f);
        }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }
    }
}
