using System;
using System.Linq;
using FairDawn.Simulation.Campaign;
using UnityEngine;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// The files of one campaign together, so a scene (and a build) needs one reference. The
    /// campaign editor keeps the list of days up to date; the texts live in the JSON files.
    /// </summary>
    public sealed class CampaignAsset : ScriptableObject
    {
        [SerializeField] private TextAsset[] _days = Array.Empty<TextAsset>();
        [SerializeField] private TextAsset _voices;
        [SerializeField] private TextAsset _routine;
        [SerializeField] private TextAsset _pool;

        public bool HasDays => _days.Any(d => d != null);

        public CampaignData Read() => CampaignData.Parse(
            _days.Where(d => d != null).Select(d => (d.name, d.text)),
            _voices != null ? _voices.text : null,
            _routine != null ? _routine.text : null,
            _pool != null ? _pool.text : null);

        public void Assign(TextAsset[] days, TextAsset voices, TextAsset routine, TextAsset pool)
        {
            _days = days;
            _voices = voices;
            _routine = routine;
            _pool = pool;
        }
    }
}
