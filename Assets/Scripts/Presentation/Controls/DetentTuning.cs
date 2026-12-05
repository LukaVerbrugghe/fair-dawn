using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Feel parameters of a detent control (lever, knob, digit ring, switch), editable in the
    /// Inspector. Changes apply live in Play mode.
    /// </summary>
    [CreateAssetMenu(menuName = "Fair Dawn/Detent Control Tuning", fileName = "DetentTuning")]
    public sealed class DetentTuning : ScriptableObject
    {
        [Header("Range")]
        [SerializeField] private float _min = 0;
        [SerializeField] private float _max = 45;
        [SerializeField, Min(0.01f)] private float _detentStep = 5;
        [Tooltip("Turns round without end stops (digit ring, compass dial).")]
        [SerializeField] private bool _cyclic;

        [Header("Feel")]
        [Tooltip("Spring towards the hand. Lower = more lag, heavier.")]
        [SerializeField, Min(1)] private float _stiffness = 160;
        [Tooltip("Spring that drops the released control into its notch. Higher = harder thunk.")]
        [SerializeField, Min(1)] private float _snapStiffness = 700;
        [Tooltip("1 = no overshoot, lower = wobble.")]
        [SerializeField, Range(0.1f, 2f)] private float _dampingRatio = 0.9f;
        [Tooltip("Top speed in units per second. This is the weight.")]
        [SerializeField, Min(0.1f)] private float _maxSpeed = 40;
        [Tooltip("How hard a notch holds the control. 0 = smooth.")]
        [SerializeField, Min(0)] private float _detentPull = 400;
        [Tooltip("Half-width of a notch as a fraction of the step. Narrow + strong = sharp snap.")]
        [SerializeField, Range(0, 0.5f)] private float _detentCapture = 0.2f;

        [Header("Spring return (print and fire levers)")]
        [Tooltip("Detent the control returns to when let go. -1 = stays where released.")]
        [SerializeField] private int _returnDetent = -1;
        [Tooltip("Detent that triggers the action. -1 = none.")]
        [SerializeField] private int _triggerDetent = -1;

        [Header("Sound")]
        [SerializeField, Range(0, 1)] private float _tickVolume = 0.6f;
        [SerializeField, Range(0, 1)] private float _lockVolume = 0.9f;
        [SerializeField, Range(0, 1)] private float _endStopVolume = 0.8f;
        [SerializeField, Range(0, 1)] private float _triggerVolume = 1f;

        public float TickVolume => _tickVolume;
        public float LockVolume => _lockVolume;
        public float EndStopVolume => _endStopVolume;
        public float TriggerVolume => _triggerVolume;

        public DetentSettings ToSettings()
        {
            var settings = new DetentSettings
            {
                Min = _min,
                Max = Mathf.Max(_max, _min + _detentStep),
                DetentStep = _detentStep,
                Cyclic = _cyclic,
                Stiffness = _stiffness,
                SnapStiffness = _snapStiffness,
                DampingRatio = _dampingRatio,
                MaxSpeed = _maxSpeed,
                DetentPull = _detentPull,
                DetentCapture = _detentCapture,
            };
            int count = settings.DetentCount;
            settings.ReturnDetent = _returnDetent < count ? _returnDetent : -1;
            settings.TriggerDetent = _triggerDetent < count ? _triggerDetent : -1;
            return settings;
        }

        /// <summary>Overwrite every feel value; used by the editor to create the default assets.</summary>
        public void Apply(DetentSettings s)
        {
            _min = (float)s.Min;
            _max = (float)s.Max;
            _detentStep = (float)s.DetentStep;
            _cyclic = s.Cyclic;
            _stiffness = (float)s.Stiffness;
            _snapStiffness = (float)s.SnapStiffness;
            _dampingRatio = (float)s.DampingRatio;
            _maxSpeed = (float)s.MaxSpeed;
            _detentPull = (float)s.DetentPull;
            _detentCapture = (float)s.DetentCapture;
            _returnDetent = s.ReturnDetent;
            _triggerDetent = s.TriggerDetent;
        }
    }
}
