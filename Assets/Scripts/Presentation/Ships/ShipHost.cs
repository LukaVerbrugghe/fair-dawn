using System;
using FairDawn.Presentation.GunHouse;
using FairDawn.Simulation.Gunnery;
using FairDawn.Simulation.Maths;
using FairDawn.Simulation.Ships;
using UnityEngine;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// Owns the one <see cref="Ship"/> that every room of the ship scene shows and drives, and ticks
    /// it while the scene runs, whichever room the player is in. Runs before the rooms' controllers,
    /// so they find the ship in their own Awake.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ShipHost : MonoBehaviour
    {
        [SerializeField] private GunTuning _tuning;
        [Tooltip("Seed for targets, wind and dispersion. 0 = a new seed every run.")]
        [SerializeField] private int _seed;
        [Tooltip("Our ship's position on the chart, metres east and north of the south-west corner.")]
        [SerializeField] private Vector2 _ownPosition = new Vector2(45000, 45000);
        [Tooltip("Seconds a card half takes through a pneumatic tube.")]
        [SerializeField, Min(0)] private float _tubeSeconds = 3;

        public Ship Ship { get; private set; }

        public GunTuning Tuning => _tuning;

        private void Awake()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            var ballistics = _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
            var bearing = _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
            var elevation = _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
            var ammunition = _tuning != null ? _tuning.Ammunition() : new AmmunitionSettings();
            Ship = new Ship(bearing, elevation, ballistics, ammunition, seed,
                new SeaPoint(_ownPosition.x, _ownPosition.y), _tubeSeconds);
        }

        private void OnEnable() => SimulationRunner.Register(Ship);

        private void OnDisable() => SimulationRunner.Unregister(Ship);
    }
}
