using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>
    /// Synthesised placeholder sounds until real recordings exist. A fixed seed keeps
    /// them identical between runs.
    /// </summary>
    public static class PlaceholderSounds
    {
        private const int SampleRate = 44100;

        /// <summary>Short metallic tick: a notch passing under the pawl.</summary>
        public static AudioClip Tick() => Make("lever_tick", 0.045f, 11, (t, noise) =>
        {
            float env = Mathf.Exp(-t * 160f);
            float ring = Mathf.Sin(2 * Mathf.PI * 2900f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 4700f * t) * 0.25f;
            return (noise * 0.6f + ring) * env * 0.55f;
        });

        /// <summary>Heavy clunk: the lever drops into its detent and locks.</summary>
        public static AudioClip Clunk() => Make("lever_clunk", 0.22f, 23, (t, noise) =>
        {
            float body = Mathf.Sin(2 * Mathf.PI * (95f - 40f * t) * t) * Mathf.Exp(-t * 22f);
            float click = (noise * 0.7f + Mathf.Sin(2 * Mathf.PI * 1800f * t) * 0.4f) * Mathf.Exp(-t * 90f);
            return (body * 0.9f + click * 0.6f) * 0.8f;
        });

        /// <summary>Dull thud: the lever hits an end stop.</summary>
        public static AudioClip Thud() => Make("lever_thud", 0.18f, 37, (t, noise) =>
        {
            float body = Mathf.Sin(2 * Mathf.PI * 62f * t) * Mathf.Exp(-t * 28f);
            return (body + noise * 0.25f * Mathf.Exp(-t * 60f)) * 0.9f;
        });

        private static AudioClip Make(string name, float seconds, int seed, System.Func<float, float, float> sample)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float noise = (float)(random.NextDouble() * 2 - 1);
                data[i] = Mathf.Clamp(sample(i / (float)SampleRate, noise), -1f, 1f);
            }

            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
