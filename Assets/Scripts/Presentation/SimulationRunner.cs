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
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SimulationRunner : MonoBehaviour
    {
        private const double MaxCatchUpSeconds = 0.25;

        private static SimulationRunner _instance;

        private readonly List<ITickable> _tickables = new List<ITickable>();
        private readonly SimClock _clock = new SimClock();
        private double _accumulator;

        public static SimClock Clock => Instance._clock;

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

        public static void Unregister(ITickable tickable)
        {
            if (_instance != null) _instance._tickables.Remove(tickable);
        }

        private void Update()
        {
            _accumulator = Math.Min(_accumulator + Time.deltaTime, MaxCatchUpSeconds);
            while (_accumulator >= SimClock.StepSeconds)
            {
                for (int i = 0; i < _tickables.Count; i++) _tickables[i].Tick(SimClock.StepSeconds);
                _clock.Advance();
                _accumulator -= SimClock.StepSeconds;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
