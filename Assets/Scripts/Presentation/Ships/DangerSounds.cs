using System.Collections.Generic;
using FairDawn.Presentation.Audio;
using FairDawn.Simulation.Detection;
using FairDawn.Simulation.Scenarios;
using UnityEngine;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// Danger, heard in every room: the alarm once when the enemy gets us plotted, and the whistle of
    /// each enemy shell just before it lands. The hit or splash itself is the command post's.
    /// </summary>
    public sealed class DangerSounds : MonoBehaviour
    {
        [SerializeField] private ShipHost _ship;
        [SerializeField, Range(0, 1)] private float _alarmVolume = 0.7f;
        [SerializeField, Range(0, 1)] private float _incomingVolume = 0.7f;

        private readonly HashSet<IncomingShell> _whistled = new HashSet<IncomingShell>();
        private AudioSource _audio;
        private bool _plotted;

        private void Awake()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
        }

        private void Update()
        {
            if (_ship == null || _ship.Ship == null) return;
            var range = _ship.Ship.Range;

            bool plotted = range.Alert == AlertLevel.Plotted;
            if (plotted && !_plotted && ControlSounds.Alarm != null) _audio.PlayOneShot(ControlSounds.Alarm, _alarmVolume);
            _plotted = plotted;

            var whistle = ControlSounds.Incoming;
            if (whistle == null) return;
            // Time the whistle to end on the impact, also while the ship's time runs fast.
            double lead = whistle.length * SimulationRunner.WorldSteps;
            foreach (var shell in range.Incoming)
                if (shell.Remaining <= lead && _whistled.Add(shell)) _audio.PlayOneShot(whistle, _incomingVolume);
            if (range.Incoming.Count == 0) _whistled.Clear();
        }
    }
}
