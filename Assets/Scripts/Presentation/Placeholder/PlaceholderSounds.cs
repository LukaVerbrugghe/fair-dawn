using System.Collections.Generic;
using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>
    /// Synthesised placeholder sounds until real recordings exist. Each clip is made once and
    /// shared; a fixed seed keeps them identical between runs.
    /// </summary>
    public static class PlaceholderSounds
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        /// <summary>Short metallic tick: a notch passing under the pawl.</summary>
        public static AudioClip Tick => Get("tick", 0.045f, 11, (t, n) =>
        {
            float ring = Sin(2900, t) * 0.5f + Sin(4700, t) * 0.25f;
            return (n * 0.6f + ring) * Mathf.Exp(-t * 160f) * 0.55f;
        });

        /// <summary>Heavy clunk: a lever drops into its detent and locks.</summary>
        public static AudioClip Clunk => Get("clunk", 0.25f, 23, (t, n) =>
        {
            float body = Mathf.Sin(2 * Mathf.PI * (85f - 40f * t) * t) * Mathf.Exp(-t * 18f);
            float click = (n * 0.8f + Sin(1600, t) * 0.4f) * Mathf.Exp(-t * 80f);
            return body * 1.0f + click * 0.6f;
        });

        /// <summary>Dull thud: a control hits an end stop.</summary>
        public static AudioClip Thud => Get("thud", 0.18f, 37, (t, n) =>
            (Sin(62, t) * Mathf.Exp(-t * 28f) + n * 0.25f * Mathf.Exp(-t * 60f)) * 0.9f);

        /// <summary>Sharp snap of a toggle switch going over centre.</summary>
        public static AudioClip Clack => Get("clack", 0.08f, 41, (t, n) =>
            (n * 0.9f + Sin(2200, t) * 0.5f + Sin(420, t) * 0.6f) * Mathf.Exp(-t * 70f) * 0.8f);

        /// <summary>Push button bottoming out.</summary>
        public static AudioClip Press => Get("press", 0.06f, 53, (t, n) =>
            (n * 0.5f + Sin(1300, t) * 0.6f + Sin(260, t) * 0.5f) * Mathf.Exp(-t * 90f) * 0.8f);

        /// <summary>Push button springing back up.</summary>
        public static AudioClip Unpress => Get("unpress", 0.05f, 59, (t, n) =>
            (n * 0.4f + Sin(1900, t) * 0.4f) * Mathf.Exp(-t * 120f) * 0.5f);

        /// <summary>Printer mechanism: a card is printed.</summary>
        public static AudioClip Chunk => Get("chunk", 0.45f, 61, (t, n) =>
        {
            float hits = 0;
            for (int i = 0; i < 4; i++)
            {
                float u = t - i * 0.07f;
                if (u >= 0) hits += (n * 0.7f + Sin(900 + i * 150, u) * 0.4f) * Mathf.Exp(-u * 60f);
            }
            return hits * 0.6f + Sin(110, t) * Mathf.Exp(-t * 8f) * 0.3f;
        });

        /// <summary>Distant gun report.</summary>
        public static AudioClip Boom => Get("boom", 1.6f, 71, (t, n) =>
        {
            float crack = n * Mathf.Exp(-t * 25f);
            float body = Mathf.Sin(2 * Mathf.PI * (48f - 18f * t) * t) * Mathf.Exp(-t * 3.2f);
            float rumble = n * 0.35f * Mathf.Exp(-t * 2.5f) * (0.5f + 0.5f * Sin(7, t));
            return crack * 0.7f + body * 0.9f + rumble;
        }, lowPass: 0.08f);

        private static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

        private static AudioClip Get(string name, float seconds, int seed, System.Func<float, float, float> sample, float lowPass = 1f)
        {
            if (Cache.TryGetValue(name, out var cached) && cached != null) return cached;

            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            var random = new System.Random(seed);
            float smoothed = 0;
            for (int i = 0; i < count; i++)
            {
                // Simple one-pole low-pass on the noise, for dark sounds such as the gun.
                float noise = (float)(random.NextDouble() * 2 - 1);
                smoothed += (noise - smoothed) * lowPass;
                float n = lowPass < 1f ? smoothed / Mathf.Sqrt(lowPass) : noise;
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate, n), -1f, 1f);
            }

            var clip = AudioClip.Create("placeholder_" + name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }
    }
}
