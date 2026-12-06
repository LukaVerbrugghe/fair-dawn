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
        [SerializeField] private SwitchView _flashDoor;
        [SerializeField] private KnobView _shellKnob;
        [SerializeField] private LeverView _trayLever;
        [SerializeField] private ButtonView _bagButton;
        [SerializeField] private ButtonView _emptyButton;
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
        [Tooltip("What is in the cage, and why the last step was refused.")]
        [SerializeField] private NumberWindowView _cageWindow;

        [Header("Sound")]
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioSource _hoistAudio;
        [SerializeField, Range(0, 1)] private float _hoistVolume = 0.3f;

        private MagazineDrill _drill;
        private int _sentShell = -1, _sentDoor = -1;
        private int _correct, _total;
        private bool _wasReady;
        private float _doorSentAt;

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
            _drill.Magazine.Refused += _ => Play(ControlSounds.Rattle, 0.6f, 0.9f);
            _drill.Magazine.CageChanged += step => Play(step == "BAG" ? ControlSounds.Thud : ControlSounds.Clack,
                step == "BAG" ? 0.5f : 0.7f, step == "TRAY" ? 0.7f : 1f);
            _drill.Magazine.ShellUp += _ => Play(ControlSounds.Thud, 0.9f, 0.7f); // the breech closes overhead
            _drill.Gun.Fired += _ => Play(ControlSounds.Fire, 0.4f, 0.75f); // through two decks
        }

        private void Start()
        {
            if (_hoistLever != null) _hoistLever.Control.Triggered += _drill.PullHoist;
            if (_trayLever != null) _trayLever.Control.Triggered += _drill.PullTray;
            if (_bagButton != null) _bagButton.Button.Clicked += _ => _drill.PressBag();
            if (_emptyButton != null) _emptyButton.Button.Clicked += _ => _drill.EmptyCage();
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
            // The door switch: up (detent 1) is SHUT. A door the simulation refused to move is pushed back.
            if (_flashDoor != null && _flashDoor.Control.IsLocked && _flashDoor.Control.LockedDetent != _sentDoor)
            {
                _sentDoor = _flashDoor.Control.LockedDetent;
                _drill.SetFlashDoor(_sentDoor == 0);
                _doorSentAt = Time.time;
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
                    progress = magazine.HoistTotal <= 0 ? 1 : (float)(1 - magazine.HoistRemaining / magazine.HoistTotal);
                _shaft.Show(magazine.OnHoist, progress, _drill.Gun.Loaded, magazine.CageShell, magazine.CageBags, magazine.FlashDoorOpen);
            }

            if (_cageWindow != null)
            {
                string status = magazine.Work ?? magazine.LastRefusal
                    ?? (magazine.Hoist == HoistState.Rising ? "HOISTING" : magazine.FlashDoorOpen ? "DOOR OPEN" : "DOOR SHUT");
                _cageWindow.Show(magazine.CageShell?.ToString() ?? "-", magazine.CageBags.ToString(), status);
            }

            // A door switch the simulation refused to move (hoist running) goes back where the door
            // really is, once the command has had a tick to arrive.
            if (_flashDoor != null && _flashDoor.Control.IsLocked && !_flashDoor.Control.IsHeld
                && _flashDoor.Control.LockedDetent == _sentDoor && Time.time - _doorSentAt > 0.15f)
            {
                int real = magazine.FlashDoorOpen ? 0 : 1;
                if (_flashDoor.Control.LockedDetent != real)
                {
                    _flashDoor.Control.GoToDetent(real);
                    _sentDoor = real;
                }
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
