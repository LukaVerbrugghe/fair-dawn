using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>Feel parameters of a hand wheel, editable live in Play mode.</summary>
    [CreateAssetMenu(menuName = "Fair Dawn/Wheel Tuning", fileName = "WheelTuning")]
    public sealed class WheelTuning : ScriptableObject
    {
        [Tooltip("Spring between hand and wheel. Lower = more lag, heavier.")]
        [SerializeField, Min(1)] private float _stiffness = 220;
        [SerializeField, Range(0.1f, 2f)] private float _dampingRatio = 0.8f;
        [Tooltip("Top speed in degrees per second.")]
        [SerializeField, Min(1)] private float _maxSpeed = 600;
        [Tooltip("Slow-down after letting go, degrees per second squared. Low = long coast.")]
        [SerializeField, Min(0)] private float _friction = 700;
        [Tooltip("A ratchet tick every this many degrees.")]
        [SerializeField, Min(1)] private float _tickEvery = 30;
        [Tooltip("How much the value changes per full turn.")]
        [SerializeField] private float _unitsPerTurn = 1;
        [SerializeField] private bool _limited = true;
        [SerializeField] private float _minValue = -5;
        [SerializeField] private float _maxValue = 5;

        [Header("Sound")]
        [SerializeField, Range(0, 1)] private float _tickVolume = 0.35f;
        [SerializeField, Range(0, 1)] private float _endStopVolume = 0.8f;

        public float TickVolume => _tickVolume;
        public float EndStopVolume => _endStopVolume;

        public WheelSettings ToSettings() => new WheelSettings
        {
            Stiffness = _stiffness,
            DampingRatio = _dampingRatio,
            MaxSpeed = _maxSpeed,
            Friction = _friction,
            TickEvery = _tickEvery,
            UnitsPerTurn = Mathf.Approximately(_unitsPerTurn, 0) ? 1 : _unitsPerTurn,
            Limited = _limited,
            MinValue = _minValue,
            MaxValue = Mathf.Max(_maxValue, _minValue + 0.01f),
        };

        public void Apply(WheelSettings s)
        {
            _stiffness = (float)s.Stiffness;
            _dampingRatio = (float)s.DampingRatio;
            _maxSpeed = (float)s.MaxSpeed;
            _friction = (float)s.Friction;
            _tickEvery = (float)s.TickEvery;
            _unitsPerTurn = (float)s.UnitsPerTurn;
            _limited = s.Limited;
            _minValue = (float)s.MinValue;
            _maxValue = (float)s.MaxValue;
        }
    }
}
