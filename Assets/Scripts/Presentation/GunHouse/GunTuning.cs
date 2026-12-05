using FairDawn.Simulation.Gunnery;
using UnityEngine;

namespace FairDawn.Presentation.GunHouse
{
    /// <summary>
    /// Tunable gun and ballistics values (GDD section 5), live-editable in Play mode. The
    /// simulation gets plain settings objects built from these fields.
    /// </summary>
    [CreateAssetMenu(menuName = "Fair Dawn/Gun Tuning", fileName = "GunTuning")]
    public sealed class GunTuning : ScriptableObject
    {
        [Header("Bearing (training)")]
        [Tooltip("Top turning speed, degrees per second.")]
        [SerializeField, Min(0.1f)] private float _bearingSpeed = 6;
        [Tooltip("Speeding up and slowing down, degrees per second squared. Lower = more inertia.")]
        [SerializeField, Min(0.1f)] private float _bearingAcceleration = 4;
        [Tooltip("How far the fine wheel can trim, plus or minus degrees.")]
        [SerializeField, Min(0)] private float _bearingTrim = 5;

        [Header("Elevation")]
        [SerializeField, Min(0.1f)] private float _elevationSpeed = 4;
        [SerializeField, Min(0.1f)] private float _elevationAcceleration = 4;
        [SerializeField, Min(0)] private float _elevationTrim = 3;
        [SerializeField] private float _elevationMin = 0;
        [SerializeField] private float _elevationMax = 80;

        [Header("Ballistics")]
        [Tooltip("Range at 45 degrees, metres.")]
        [SerializeField, Min(100)] private float _maxRange = 20000;
        [Tooltip("Flight time at maximum range, seconds. Sets the gravity.")]
        [SerializeField, Min(0.5f)] private float _flightTimeAtMaxRange = 20;
        [Tooltip("Air drag, per (m/s) squared. 0 = vacuum (GDD: start at 0).")]
        [SerializeField, Min(0)] private float _drag = 0;
        [Tooltip("Wind push on a shell, m/s^2 per m/s of wind. 0.4: a 10 m/s crosswind moves a 15 km shot about 300 m.")]
        [SerializeField, Min(0)] private float _windDrift = 0.4f;
        [Tooltip("Spread along the line of fire, fraction of the range (standard deviation).")]
        [SerializeField, Min(0)] private float _rangeSpread = 0.004f;
        [Tooltip("Spread across the line of fire, degrees (standard deviation).")]
        [SerializeField, Min(0)] private float _bearingSpread = 0.1f;
        [Tooltip("Spread multiplier when firing while the gun still moves.")]
        [SerializeField, Min(1)] private float _movingSpreadFactor = 3;
        [SerializeField, Min(0)] private float _reloadSeconds = 4;
        [Tooltip("A splash this close to the target counts as a hit, metres.")]
        [SerializeField, Min(1)] private float _hitRadius = 60;

        [Header("Gun house")]
        [Tooltip("LAID lights when both axes are this close to the card, degrees.")]
        [SerializeField, Min(0.01f)] private float _laidTolerance = 0.2f;

        public float LaidTolerance => _laidTolerance;

        public GunAxisSettings Bearing() => new GunAxisSettings
        {
            MaxSpeed = _bearingSpeed, Acceleration = _bearingAcceleration, Cyclic = true, TrimRange = _bearingTrim,
        };

        public GunAxisSettings Elevation() => new GunAxisSettings
        {
            MaxSpeed = _elevationSpeed, Acceleration = _elevationAcceleration,
            Min = _elevationMin, Max = Mathf.Max(_elevationMin + 1, _elevationMax), TrimRange = _elevationTrim,
        };

        public BallisticsSettings Ballistics() => new BallisticsSettings
        {
            MaxRange = _maxRange, FlightTimeAtMaxRange = _flightTimeAtMaxRange, Drag = _drag, WindDrift = _windDrift,
            RangeSpread = _rangeSpread, BearingSpread = _bearingSpread, MovingSpreadFactor = _movingSpreadFactor,
            ReloadSeconds = _reloadSeconds, HitRadius = _hitRadius,
        };
    }
}
