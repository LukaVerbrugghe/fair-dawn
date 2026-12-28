using System;
using FairDawn.Simulation.Campaign;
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
        [Tooltip("The campaign to play. Empty = freeplay: random targets, no orders desk.")]
        [SerializeField] private CampaignAsset _campaign;

        /// <summary>Where the campaign editor leaves the day to begin on (editor only, used once).</summary>
        public const string PlayFromKey = "FairDawn.PlayFrom";

        public Ship Ship { get; private set; }

        public GunTuning Tuning => _tuning;

        /// <summary>The campaign being played, or null in freeplay.</summary>
        public CampaignRun Campaign { get; private set; }

        private void Awake()
        {
            ulong seed = _seed != 0 ? (ulong)_seed : (ulong)DateTime.Now.Ticks;
            var ballistics = _tuning != null ? _tuning.Ballistics() : new BallisticsSettings();
            var bearing = _tuning != null ? _tuning.Bearing() : GunAxisSettings.DefaultBearing();
            var elevation = _tuning != null ? _tuning.Elevation() : GunAxisSettings.DefaultElevation();
            var ammunition = _tuning != null ? _tuning.Ammunition() : new AmmunitionSettings();
            Ship = new Ship(bearing, elevation, ballistics, ammunition, seed,
                new SeaPoint(_ownPosition.x, _ownPosition.y), _tubeSeconds);

            if (_campaign == null || !_campaign.HasDays) return;
            var start = PlayFrom();
            if (start != null && start.Seed != 0) seed = start.Seed;
            Campaign = new CampaignRun(Ship, _campaign.Read(), seed, start);
        }

        private static CampaignStart PlayFrom()
        {
#if UNITY_EDITOR
            string json = UnityEditor.SessionState.GetString(PlayFromKey, "");
            UnityEditor.SessionState.EraseString(PlayFromKey);
            if (json.Length > 0) return CampaignStart.Parse(json);
#endif
            return null;
        }

        private void Start() => Campaign?.Start();

        // The campaign ticks after the ship, so it sees what the ship's tick did.
        private void OnEnable()
        {
            SimulationRunner.RegisterWorld(Ship);
            if (Campaign != null) SimulationRunner.RegisterWorld(Campaign);
        }

        private void OnDisable()
        {
            SimulationRunner.Unregister(Ship);
            if (Campaign != null) SimulationRunner.Unregister(Campaign);
        }
    }
}
