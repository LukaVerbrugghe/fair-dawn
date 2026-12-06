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

        [Header("Ammunition (step 3)")]
        [Tooltip("Reach with 1, 2, 3 ... charge bags, as a fraction of the maximum range.")]
        [SerializeField] private float[] _chargeRange = { 0.4f, 0.7f, 1f };
        [Tooltip("Reach of each shell type at the same charge (heavier shells reach less).")]
        [SerializeField, Min(0.1f)] private float _heRange = 1f;
        [SerializeField, Min(0.1f)] private float _apRange = 0.9f;
        [SerializeField, Min(0.1f)] private float _illRange = 1.05f;
        [Tooltip("Seconds the hoist takes for any load, plus per bag, plus extra for AP.")]
        [SerializeField, Min(0)] private float _hoistSeconds = 8;
        [SerializeField, Min(0)] private float _secondsPerCharge = 2;
        [SerializeField, Min(0)] private float _apExtraSeconds = 4;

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

        public AmmunitionSettings Ammunition()
        {
            var ranges = new double[_chargeRange != null && _chargeRange.Length > 0 ? _chargeRange.Length : 1];
            for (int i = 0; i < ranges.Length; i++) ranges[i] = _chargeRange != null && _chargeRange.Length > 0 ? _chargeRange[i] : 1;
            return new AmmunitionSettings
            {
                ChargeRange = ranges, HeRange = _heRange, ApRange = _apRange, IllRange = _illRange,
                HoistSeconds = _hoistSeconds, SecondsPerCharge = _secondsPerCharge, ApExtraSeconds = _apExtraSeconds,
            };
        }
    }
}
