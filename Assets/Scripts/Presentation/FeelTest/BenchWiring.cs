using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Gauges;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.FeelTest
{
    /// <summary>
    /// Feel-test only: connects the controls on the bench to the gauges, so every gauge has
    /// something to show. The real game connects them through the ship state instead.
    /// </summary>
    public sealed class BenchWiring : MonoBehaviour
    {
        [SerializeField] private DigitRingsView _bearingRings;
        [SerializeField] private DialView _bearingRepeater;
        [SerializeField] private LeverView _elevationLever;
        [SerializeField] private DialView _elevationDial;
        [SerializeField] private WheelView _correctionWheel;
        [SerializeField] private DialView _alertGauge;
        [SerializeField] private DialView _clock;
        [Tooltip("Game minutes per real second on the clock.")]
        [SerializeField, Min(0)] private float _clockSpeed = 1f;
        [SerializeField] private LeverView _printLever;
        [SerializeField] private CounterView _cardsCounter;
        [SerializeField] private LeverView _fireLever;
        [SerializeField] private CounterView _firedCounter;
        [Tooltip("How fast the gun follows the elevation lever, degrees per second.")]
        [SerializeField, Min(0.1f)] private float _gunSpeed = 3f;

        private Needle _gun;
        private int _lastBearing;

        private NeedleSettings GunSettings() => new NeedleSettings { Stiffness = 400, DampingRatio = 1, MaxSpeed = _gunSpeed };

        // The gun itself: heavy, no overshoot, turns at a fixed top speed.
        private void Awake() => _gun = new Needle(GunSettings());

        private void OnEnable() => SimulationRunner.Register(_gun);

        private void OnDisable() => SimulationRunner.Unregister(_gun);

        private void Update()
        {
            if (_bearingRings != null && _bearingRepeater != null)
            {
                int value = _bearingRings.Value;
                if (value >= 0) _lastBearing = value % 360;
                _bearingRepeater.SetTarget(0, _lastBearing);
                _bearingRepeater.SetTarget(1, _lastBearing);
            }

            if (_elevationLever != null && _elevationDial != null)
            {
                _gun.Settings = GunSettings();
                _gun.Target = _elevationLever.Control.Position;
                _elevationDial.SetTarget(0, _elevationLever.Control.Position); // set pointer
                _elevationDial.SetTarget(1, _gun.Value);                       // where the gun really is
            }

            if (_correctionWheel != null && _alertGauge != null)
                _alertGauge.SetTarget(0, System.Math.Abs(_correctionWheel.Wheel.Value) * 2);

            if (_clock != null)
            {
                // Start at 06:00; the minute hand jumps once per game minute, like a slave clock.
                double minutes = 6 * 60 + SimulationRunner.Clock.Seconds * _clockSpeed;
                _clock.SetTarget(0, minutes / 60.0);
                _clock.SetTarget(1, System.Math.Floor(minutes) % 60);
            }

            if (_printLever != null && _cardsCounter != null) _cardsCounter.Show(_printLever.TriggerCount);
            if (_fireLever != null && _firedCounter != null) _firedCounter.Show(_fireLever.TriggerCount);
        }
    }
}
