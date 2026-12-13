using System;
using System.Collections.Generic;
using FairDawn.Simulation;
using UnityEngine;

namespace FairDawn.Presentation
{
    /// <summary>
    /// Advances every registered simulation object at the fixed simulation rate (60 Hz),
    /// independent of the frame rate. Runs after the views have read input (execution order
    /// 100) and before they draw (LateUpdate). Created on demand; one per scene.
    /// World objects (the ship, the campaign) can run several steps per step while the time lever
    /// is down (<see cref="WorldSteps"/>); the controls in the player's hands never speed up.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SimulationRunner : MonoBehaviour
    {
        private const double MaxCatchUpSeconds = 0.25;

        private static SimulationRunner _instance;

        private readonly List<ITickable> _tickables = new List<ITickable>();
        private readonly List<ITickable> _world = new List<ITickable>();
        private readonly SimClock _clock = new SimClock();
        private double _accumulator;

        public static SimClock Clock => Instance._clock;

        /// <summary>World steps per simulation step: 1 normally, more while the time lever is down.</summary>
        public static int WorldSteps { get; set; } = 1;

        private static SimulationRunner Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GameObject("Simulation Runner").AddComponent<SimulationRunner>();
                return _instance;
            }
        }

        public static void Register(ITickable tickable)
        {
            if (!Instance._tickables.Contains(tickable)) Instance._tickables.Add(tickable);
        }

        /// <summary>Register a part of the world (ship, campaign): it runs faster while the time lever is down.</summary>
        public static void RegisterWorld(ITickable tickable)
        {
            if (!Instance._world.Contains(tickable)) Instance._world.Add(tickable);
        }

        public static void Unregister(ITickable tickable)
        {
            if (_instance == null) return;
            _instance._tickables.Remove(tickable);
            _instance._world.Remove(tickable);
        }

        private void Update()
        {
            _accumulator = Math.Min(_accumulator + Time.deltaTime, MaxCatchUpSeconds);
            while (_accumulator >= SimClock.StepSeconds)
            {
                // The world first, in registration order (ship before campaign), then the controls.
                int worldSteps = Math.Max(1, WorldSteps);
                for (int n = 0; n < worldSteps; n++)
                    for (int i = 0; i < _world.Count; i++) _world[i].Tick(SimClock.StepSeconds);
                for (int i = 0; i < _tickables.Count; i++) _tickables[i].Tick(SimClock.StepSeconds);
                _clock.Advance();
                _accumulator -= SimClock.StepSeconds;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) { _instance = null; WorldSteps = 1; }
        }
    }
}
