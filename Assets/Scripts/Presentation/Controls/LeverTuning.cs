using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Feel parameters of a lever, editable in the Inspector. Changes apply live in Play mode.
    /// </summary>
    [CreateAssetMenu(menuName = "Fair Dawn/Lever Tuning", fileName = "LeverTuning")]
    public sealed class LeverTuning : ScriptableObject
    {
        [Header("Range")]
        [SerializeField] private float _min = 0;
        [SerializeField] private float _max = 45;
        [SerializeField, Min(0.01f)] private float _detentStep = 5;

        [Header("Feel")]
        [Tooltip("Spring towards the hand. Higher is snappier.")]
        [SerializeField, Min(1)] private float _stiffness = 300;
        [Tooltip("1 = no overshoot, lower = wobble.")]
        [SerializeField, Range(0.1f, 2f)] private float _dampingRatio = 0.85f;
        [Tooltip("Top speed in units per second. This is the weight of the lever.")]
        [SerializeField, Min(1)] private float _maxSpeed = 70;
        [Tooltip("How strongly the held lever falls into notches. 0 = smooth.")]
        [SerializeField, Min(0)] private float _detentPull = 120;

        [Header("Sound")]
        [SerializeField, Range(0, 1)] private float _tickVolume = 0.6f;
        [SerializeField, Range(0, 1)] private float _clunkVolume = 0.9f;
        [SerializeField, Range(0, 1)] private float _thudVolume = 0.8f;
        [Tooltip("Random pitch change per sound, so repeats do not sound identical.")]
        [SerializeField, Range(0, 0.3f)] private float _pitchJitter = 0.06f;

        public float TickVolume => _tickVolume;
        public float ClunkVolume => _clunkVolume;
        public float ThudVolume => _thudVolume;
        public float PitchJitter => _pitchJitter;

        public LeverSettings ToSettings() => new LeverSettings
        {
            Min = _min,
            Max = Mathf.Max(_max, _min + _detentStep),
            DetentStep = _detentStep,
            Stiffness = _stiffness,
            DampingRatio = _dampingRatio,
            MaxSpeed = _maxSpeed,
            DetentPull = _detentPull,
        };
    }
}
