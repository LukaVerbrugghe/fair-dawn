using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairDawn.Presentation.Placeholder
{
    /// <summary>
    /// Synthesised placeholder sounds, aiming for heavy, rough steel in a metal hull: inharmonic
    /// metal partials, a low body thump, grit, overdrive and a short hull echo. Each clip is made
    /// once and shared; fixed seeds keep them identical between runs. Real recordings replace
    /// these through the SoundBank (see ControlSounds).
    /// </summary>
    public static class PlaceholderSounds
    {
        private const int Rate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        // Mode ratios of a struck steel bar: they do not form a chord, which is what sounds metallic.
        private static readonly float[] Steel = { 1f, 2.76f, 5.40f, 8.93f };

        /// <summary>A pawl dropping into a notch: hard, short, gritty.</summary>
        public static AudioClip Tick => Get("tick", 0.16f, 11, reverb: 0.18f, drive: 2.5f, render: (t, n, r) =>
            Metal(t, 1450f, 55f, 0.5f) + Thump(t, 150f, 60f) * 0.5f + Grit(n, t, 140f) * 0.6f);

        /// <summary>A heavy lever dropping home: steel on steel, then the hull answers.</summary>
        public static AudioClip Clunk => Get("clunk", 0.7f, 23, reverb: 0.3f, drive: 3f, render: (t, n, r) =>
            Thump(t, 58f, 14f, sweep: 30f) * 1.1f + Metal(t, 310f, 9f, 0.7f) + Grit(n, t, 45f) * 0.7f
            + Knocks(t, r, 0.03f, 0.12f, 900f) * 0.35f);

        /// <summary>Running into an end stop: a dull blow with a loose rattle.</summary>
        public static AudioClip Thud => Get("thud", 0.6f, 37, reverb: 0.3f, drive: 3.5f, render: (t, n, r) =>
            Thump(t, 44f, 16f, sweep: 20f) * 1.3f + Grit(n, t, 30f) * 0.5f + Metal(t, 180f, 14f, 0.35f)
            + Knocks(t, r, 0.02f, 0.2f, 700f) * 0.45f);

        /// <summary>A heavy toggle snapping over centre.</summary>
        public static AudioClip Clack => Get("clack", 0.3f, 41, reverb: 0.2f, drive: 3f, render: (t, n, r) =>
            Metal(t, 760f, 30f, 0.6f) + Thump(t, 120f, 35f) * 0.8f + Grit(n, t, 90f) * 0.8f);

        /// <summary>A push button bottoming out in its housing.</summary>
        public static AudioClip Press => Get("press", 0.25f, 53, reverb: 0.15f, drive: 2.5f, render: (t, n, r) =>
            Thump(t, 95f, 30f) + Metal(t, 520f, 40f, 0.45f) + Grit(n, t, 100f) * 0.5f);

        /// <summary>A push button springing back up.</summary>
        public static AudioClip Unpress => Get("unpress", 0.2f, 59, reverb: 0.15f, drive: 2f, render: (t, n, r) =>
            Metal(t, 980f, 60f, 0.35f) + Grit(n, t, 160f) * 0.4f);

        /// <summary>The printer mechanism: ratchet strokes over a grinding motor, then a bell.</summary>
        public static AudioClip Chunk => Get("chunk", 1.1f, 61, reverb: 0.25f, drive: 3f, render: (t, n, r) =>
        {
            float strokes = 0;
            for (int i = 0; i < 6; i++)
            {
                float u = t - i * 0.075f;
                if (u >= 0) strokes += Metal(u, 600f + 70f * (i % 2), 45f, 0.5f) + Grit(n, u, 70f) * 0.5f;
            }
            float motor = Saw(t, 72f) * 0.25f * Window(t, 0f, 0.5f) + n * 0.15f * Window(t, 0f, 0.5f);
            float bell = Metal(t - 0.55f, 1250f, 4f, 0.4f);
            return strokes + motor + bell;
        });

        /// <summary>The gun, heard from inside the hull: a deep blow, the hull ringing, a long rumble.</summary>
        public static AudioClip Boom => Get("boom", 2.6f, 71, reverb: 0.45f, drive: 4f, lowPass: 0.05f, render: (t, n, r) =>
            Thump(t, 38f, 2.4f, sweep: 30f) * 1.6f + n * 1.2f * Mathf.Exp(-t * 1.6f)
            + Metal(t, 95f, 3f, 0.35f) + Knocks(t, r, 0.05f, 0.9f, 400f) * 0.5f);

        /// <summary>A blocked lever knocking against its safety cover.</summary>
        public static AudioClip Rattle => Get("rattle", 0.45f, 83, reverb: 0.2f, drive: 3f, render: (t, n, r) =>
            Knocks(t, r, 0f, 0.25f, 650f) * 1.2f + Thump(t, 85f, 25f) * 0.5f);

        /// <summary>A far-off shell landing in the sea, felt through the hull more than heard.</summary>
        public static AudioClip Splash => Get("splash", 1.6f, 89, reverb: 0.35f, drive: 2f, lowPass: 0.03f, render: (t, n, r) =>
            Thump(t - 0.02f, 34f, 4f, sweep: 12f) * 0.9f + n * 0.9f * Mathf.Exp(-t * 3f) * Mathf.Min(1f, t * 30f));

        /// <summary>A canister sucked into a pneumatic tube: a hiss that rises and fades, under a lid thunk.</summary>
        public static AudioClip Tube => Get("tube", 0.9f, 97, reverb: 0.25f, drive: 2f, lowPass: 0.35f, render: (t, n, r) =>
            Thump(t, 70f, 30f) * 0.7f + Metal(t, 430f, 35f, 0.3f)
            + n * 0.8f * Mathf.Sin(Mathf.Clamp01(t / 0.8f) * Mathf.PI) * Mathf.Min(1f, t * 12f));

        /// <summary>A canister arriving: it drops into the receiver basket.</summary>
        public static AudioClip TubeArrive => Get("tube_arrive", 0.6f, 101, reverb: 0.25f, drive: 2.5f, lowPass: 0.3f, render: (t, n, r) =>
            n * 0.5f * Mathf.Exp(-t * 14f) + Thump(t - 0.06f, 60f, 18f) + Metal(t - 0.06f, 520f, 25f, 0.4f)
            + Knocks(t, r, 0.1f, 0.25f, 800f) * 0.3f);

        /// <summary>
        /// The training and elevating motor grinding away while the gun turns. Built only from
        /// whole cycles per second, so the one-second clip loops without a click.
        /// </summary>
        public static AudioClip Motor
        {
            get
            {
                if (Cache.TryGetValue("motor", out var cached) && cached != null) return cached;
                int count = Rate;
                var data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Rate;
                    float hum = Saw(t, 50f) * 0.35f + Sin(100f, t) * 0.3f + Sin(150f, t) * 0.12f;
                    float gears = Sin(330f, t) * 0.12f * (0.6f + 0.4f * Sin(7f, t)) + Sin(661f, t) * 0.05f;
                    float knock = Mathf.Pow(Mathf.Max(0f, Sin(9f, t)), 24f) * Sin(120f, t) * 0.5f;
                    data[i] = Tanh((hum + gears + knock) * 2.2f) / Tanh(2.2f) * 0.7f;
                }
                var clip = AudioClip.Create("placeholder_motor", count, 1, Rate, false);
                clip.SetData(data, 0);
                Cache["motor"] = clip;
                return clip;
            }
        }

        // --- Building blocks. t = seconds, n = noise sample, r = per-clip random source ---

        private static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

        private static float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));

        private static float Window(float t, float from, float to) => t >= from && t <= to ? 1f : 0f;

        /// <summary>Struck metal: inharmonic partials, the higher ones dying faster.</summary>
        private static float Metal(float t, float hz, float decay, float level)
        {
            if (t < 0) return 0;
            float sum = 0;
            for (int i = 0; i < Steel.Length; i++)
                sum += Sin(hz * Steel[i], t) * Mathf.Exp(-t * decay * (1 + i * 0.8f)) / (1 + i * 0.6f);
            return sum * level;
        }

        /// <summary>A low body blow, optionally dropping in pitch.</summary>
        private static float Thump(float t, float hz, float decay, float sweep = 0f)
        {
            if (t < 0) return 0;
            float f = hz + sweep * Mathf.Exp(-t * 25f);
            return Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * decay);
        }

        /// <summary>Short burst of noise: the grit of metal scraping on metal.</summary>
        private static float Grit(float noise, float t, float decay) => t < 0 ? 0 : noise * Mathf.Exp(-t * decay);

        /// <summary>Loose parts rattling: a run of small random knocks.</summary>
        private static float Knocks(float t, float[] knocks, float start, float length, float hz)
        {
            float sum = 0;
            for (int i = 0; i < knocks.Length; i++)
            {
                float at = start + knocks[i] * length;
                float u = t - at;
                if (u >= 0 && u < 0.05f) sum += Sin(hz * (0.8f + 0.4f * knocks[(i + 3) % knocks.Length]), u) * Mathf.Exp(-u * 120f);
            }
            return sum;
        }

        private static AudioClip Get(string name, float seconds, int seed, float reverb, float drive,
            Func<float, float, float[], float> render, float lowPass = 0.6f)
        {
            if (Cache.TryGetValue(name, out var cached) && cached != null) return cached;

            var random = new System.Random(seed);
            var knocks = new float[8];
            for (int i = 0; i < knocks.Length; i++) knocks[i] = (float)random.NextDouble();

            int count = Mathf.CeilToInt(seconds * Rate);
            var data = new float[count];
            float smoothed = 0;
            for (int i = 0; i < count; i++)
            {
                float noise = (float)(random.NextDouble() * 2 - 1);
                smoothed += (noise - smoothed) * lowPass;       // darker noise
                float n = smoothed / Mathf.Sqrt(lowPass);
                data[i] = render(i / (float)Rate, n, knocks);
            }

            HullEcho(data, reverb);
            for (int i = 0; i < count; i++) data[i] = Tanh(data[i] * drive) / Tanh(drive) * 0.9f; // overdrive
            FadeOut(data, 0.03f);

            var clip = AudioClip.Create("placeholder_" + name, count, 1, Rate, false);
            clip.SetData(data, 0);
            Cache[name] = clip;
            return clip;
        }

        /// <summary>A small, boxy metal room: a few short feedback delays (comb filters).</summary>
        private static void HullEcho(float[] data, float mix)
        {
            if (mix <= 0) return;
            int[] delays = { 1116, 1356, 1557, 1813 };
            var wet = new float[data.Length];
            foreach (int d in delays)
            {
                var line = new float[d];
                int at = 0;
                float lp = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    float y = line[at];
                    lp += (y - lp) * 0.45f; // damp the highs on every bounce
                    line[at] = data[i] + lp * 0.78f;
                    wet[i] += y / delays.Length;
                    at = (at + 1) % d;
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] += wet[i] * mix * 2f;
        }

        private static void FadeOut(float[] data, float seconds)
        {
            int n = Mathf.Min(data.Length, Mathf.CeilToInt(seconds * Rate));
            for (int i = 0; i < n; i++) data[data.Length - 1 - i] *= i / (float)n;
        }

        private static float Tanh(float x)
        {
            float e = Mathf.Exp(2 * Mathf.Clamp(x, -10f, 10f));
            return (e - 1) / (e + 1);
        }
    }
}
