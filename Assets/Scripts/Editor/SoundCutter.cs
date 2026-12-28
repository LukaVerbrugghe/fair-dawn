using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FairDawn.Presentation.Audio;
using UnityEditor;
using UnityEngine;

namespace FairDawn.Editor
{
    /// <summary>
    /// Makes the game's sounds out of the downloaded originals: cuts the wanted part, trims the
    /// silence, brings every sound to its own loudness and puts it in the sound bank. The originals
    /// stay untouched in Assets/Audio/Source under their Freesound names ("96151__author__title.wav");
    /// to change a sound, change its line in <see cref="Cuts"/> and run the menu again.
    /// Menu: Fair Dawn / Cut Sounds. A cut whose original is missing is skipped.
    /// </summary>
    public static class SoundCutter
    {
        private const string SourceFolder = "Assets/Audio/Source";
        private const string OutputFolder = "Assets/Audio/Sounds";
        private const int Rate = 44100;

        private sealed class Cut
        {
            /// <summary>Field of the sound bank, and the name of the file.</summary>
            public string Slot;
            /// <summary>Freesound id of the original.</summary>
            public int Source;
            /// <summary>Parts of the original in seconds, joined with a short crossfade.</summary>
            public (double From, double To)[] Parts = { (0, 999) };
            /// <summary>Loudness of the loudest 50 ms, dB below full scale.</summary>
            public double Loudness = -15;
            /// <summary>Use the same gain as this other cut (made earlier), so the parts of one machine match.</summary>
            public string GainOf;
            public double FadeIn = 0.002;
            public double FadeOut = 0.03;
            /// <summary>Above 1 is higher and shorter.</summary>
            public double Pitch = 1;
            /// <summary>Drop everything before the first real sound, so the control answers at once.</summary>
            public bool TrimStart = true;
            /// <summary>Fold the end over the beginning, so it repeats without a seam.</summary>
            public bool Loop;
        }

        private static readonly Cut[] Cuts =
        {
            new Cut { Slot = "Tick", Source = 96151, Loudness = -20 },
            new Cut { Slot = "Clunk", Source = 623712, Loudness = -14, FadeOut = 0.08 },
            new Cut { Slot = "Thud", Source = 244983, Loudness = -12, FadeOut = 0.2 },
            new Cut { Slot = "Clack", Source = 566176, Loudness = -16, FadeOut = 0.01 },
            new Cut { Slot = "Press", Source = 384698, Loudness = -16 },
            // The same relay as Press, a little higher and softer: the button coming back up.
            new Cut { Slot = "Unpress", Source = 384698, Loudness = -21, Pitch = 1.3 },
            new Cut { Slot = "Print", Source = 752067, Loudness = -15, FadeOut = 0.1 },
            new Cut { Slot = "Fire", Source = 448002, Loudness = -9, Parts = new[] { (0.0, 4.0) }, FadeOut = 1.5 },
            new Cut { Slot = "Rattle", Source = 321087, Loudness = -16 },
            new Cut { Slot = "Splash", Source = 519008, Loudness = -12, FadeOut = 0.4 },
            // The motor: clunk and spin-up, the steady hum, and the cut-out with its relay at the end.
            new Cut { Slot = "Motor", Source = 54522, Loudness = -19, Parts = new[] { (3.0, 14.0) }, Loop = true },
            new Cut { Slot = "MotorStart", Source = 54522, Loudness = -15, Parts = new[] { (0.35, 1.5) }, FadeOut = 0.5 },
            new Cut { Slot = "MotorStop", Source = 54522, Loudness = -18, Parts = new[] { (15.15, 15.9), (18.15, 18.95) }, FadeOut = 0.15 },
            new Cut { Slot = "Tube", Source = 131931, Loudness = -23, Parts = new[] { (0.0, 1.6) }, FadeOut = 0.5 },
            new Cut { Slot = "TubeArrive", Source = 131304, Loudness = -14, FadeOut = 0.2 },
            new Cut { Slot = "Settle", Source = 446110, Loudness = -19, FadeOut = 0.3 }, // quieter (Luka)
            new Cut { Slot = "Bag", Source = 434781, Loudness = -14, FadeOut = 0.15 },
            new Cut { Slot = "Stamp", Source = 362624, Loudness = -12, FadeOut = 0.1 },
            new Cut { Slot = "Paper", Source = 444431, Loudness = -24, Parts = new[] { (0.25, 0.75) }, FadeIn = 0.04, FadeOut = 0.12, TrimStart = false },
            new Cut { Slot = "Teleprinter", Source = 466474, Loudness = -20, Parts = new[] { (1.0, 6.0) }, Loop = true },
            // The hoist: doors and motor for about three seconds, the pull, and the stop at the top.
            new Cut { Slot = "Hoist", Source = 186731, Loudness = -18, Parts = new[] { (5.0, 24.0) }, Loop = true },
            new Cut { Slot = "HoistStart", Source = 186731, GainOf = "Hoist", Parts = new[] { (0.0, 3.7) }, FadeOut = 0.4, TrimStart = false },
            new Cut { Slot = "HoistStop", Source = 186731, GainOf = "Hoist", Parts = new[] { (25.5, 26.6), (30.1, 31.3) }, FadeOut = 0.5, TrimStart = false },
            new Cut { Slot = "Incoming", Source = 241840, Loudness = -14, TrimStart = false },
            // The dive horn three times over.
            new Cut { Slot = "Alarm", Source = 104882, Loudness = -11, Parts = new[] { (0.0, 1.88), (0.0, 1.88), (0.0, 1.88) }, FadeOut = 0.1 },
            new Cut { Slot = "HullHit", Source = 209772, Loudness = -9, Parts = new[] { (0.0, 1.4) }, FadeOut = 0.2 },
        };

        [MenuItem("Fair Dawn/Cut Sounds")]
        public static void CutAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Leave Play mode before cutting sounds.");
                return;
            }
            Directory.CreateDirectory(SourceFolder);
            Directory.CreateDirectory(OutputFolder);
            AssetDatabase.Refresh();

            var gains = new Dictionary<string, double>();
            var made = new List<string>();
            var missing = new List<string>();
            foreach (var cut in Cuts)
            {
                var original = Load(cut.Source);
                if (original == null) { missing.Add($"{cut.Slot} ({cut.Source})"); continue; }
                File.WriteAllBytes($"{OutputFolder}/{cut.Slot}.wav", ToWav(Make(cut, original, gains)));
                made.Add(cut.Slot);
            }

            AssetDatabase.Refresh();
            SceneBuilding.LoadOrCreateSoundBank();
            var bank = new SerializedObject(AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/Resources/SoundBank.asset"));
            foreach (string slot in made)
            {
                string path = $"{OutputFolder}/{slot}.wav";
                UsePcm(path);
                bank.FindProperty(slot).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            bank.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log($"Cut {made.Count} sounds." + (missing.Count > 0 ? $" No original for: {string.Join(", ", missing)}." : ""));
        }

        private static float[] Make(Cut cut, float[] original, Dictionary<string, double> gains)
        {
            float[] samples = null;
            foreach (var (from, to) in cut.Parts)
            {
                int a = Mathf.Clamp((int)(from * Rate), 0, original.Length);
                int b = Mathf.Clamp((int)(to * Rate), a, original.Length);
                var part = original.Skip(a).Take(b - a).ToArray();
                samples = samples == null ? part : Join(samples, part, (int)(0.05 * Rate));
            }

            if (cut.TrimStart && !cut.Loop) samples = TrimStart(samples);
            if (cut.Pitch != 1) samples = Resample(samples, cut.Pitch);
            if (cut.Loop) samples = MakeLoop(samples, (int)(0.5 * Rate));

            // To the wanted loudness, but never into clipping.
            double peak = samples.Max(s => Math.Abs((double)s));
            if (peak <= 0) return samples;
            double gain = cut.GainOf != null && gains.TryGetValue(cut.GainOf, out double other)
                ? other
                : Math.Pow(10, cut.Loudness / 20) / LoudestRms(samples);
            gain = Math.Min(gain, 0.98 / peak);
            gains[cut.Slot] = gain;

            int fadeIn = cut.Loop ? 0 : (int)(cut.FadeIn * Rate), fadeOut = cut.Loop ? 0 : (int)(cut.FadeOut * Rate);
            for (int i = 0; i < samples.Length; i++)
            {
                double level = gain;
                if (i < fadeIn) level *= (double)i / fadeIn;
                if (samples.Length - 1 - i < fadeOut) level *= (double)(samples.Length - 1 - i) / fadeOut;
                samples[i] = (float)(samples[i] * level);
            }
            return samples;
        }

        /// <summary>The original as mono samples at <see cref="Rate"/>, or null when it is not there.</summary>
        private static float[] Load(int id)
        {
            string path = Directory.GetFiles(SourceFolder, $"{id}_*").FirstOrDefault(f => !f.EndsWith(".meta"));
            if (path == null) return null;
            path = path.Replace('\\', '/');
            UsePcm(path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null || !clip.LoadAudioData()) throw new IOException($"Unity cannot read {path}.");
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) throw new IOException($"No samples in {path}.");
            var mono = new float[clip.samples];
            for (int i = 0; i < data.Length; i++) mono[i / clip.channels] += data[i] / clip.channels;
            return clip.frequency == Rate ? mono : Resample(mono, (double)clip.frequency / Rate);
        }

        /// <summary>Uncompressed and loaded up front: no delay on a click, no gap in a loop.</summary>
        private static void UsePcm(string path)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            if (settings.compressionFormat == AudioCompressionFormat.PCM && settings.loadType == AudioClipLoadType.DecompressOnLoad) return;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static float[] Join(float[] a, float[] b, int overlap)
        {
            overlap = Math.Min(overlap, Math.Min(a.Length, b.Length));
            var result = new float[a.Length + b.Length - overlap];
            Array.Copy(a, result, a.Length);
            Array.Copy(b, overlap, result, a.Length, b.Length - overlap);
            for (int i = 0; i < overlap; i++)
            {
                float t = (float)i / overlap;
                int at = a.Length - overlap + i;
                result[at] = a[at] * Mathf.Sqrt(1 - t) + b[i] * Mathf.Sqrt(t);
            }
            return result;
        }

        private static float[] MakeLoop(float[] s, int overlap)
        {
            overlap = Math.Min(overlap, s.Length / 2);
            int length = s.Length - overlap;
            var result = new float[length];
            Array.Copy(s, result, length);
            for (int i = 0; i < overlap; i++)
            {
                float t = (float)i / overlap;
                result[i] = s[i] * Mathf.Sqrt(t) + s[length + i] * Mathf.Sqrt(1 - t);
            }
            return result;
        }

        private static float[] TrimStart(float[] s)
        {
            float threshold = s.Max(x => Math.Abs(x)) * 0.2f;
            int first = Array.FindIndex(s, x => Math.Abs(x) >= threshold);
            return s.Skip(Math.Max(0, first - (int)(0.003 * Rate))).ToArray();
        }

        private static float[] Resample(float[] s, double step)
        {
            var result = new float[(int)(s.Length / step)];
            for (int i = 0; i < result.Length; i++)
            {
                double at = i * step;
                int k = (int)at;
                float next = k + 1 < s.Length ? s[k + 1] : 0;
                result[i] = s[k] + (next - s[k]) * (float)(at - k);
            }
            return result;
        }

        private static double LoudestRms(float[] s)
        {
            int window = Math.Min(s.Length, (int)(0.05 * Rate));
            double sum = 0, best = 0;
            for (int i = 0; i < s.Length; i++)
            {
                sum += s[i] * (double)s[i];
                if (i >= window) sum -= s[i - window] * (double)s[i - window];
                best = Math.Max(best, sum);
            }
            return Math.Sqrt(best / window);
        }

        private static byte[] ToWav(float[] samples)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + samples.Length * 2);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write((short)1); // mono
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(samples.Length * 2);
            foreach (float s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767), -32768, 32767));
            w.Flush();
            return stream.ToArray();
        }
    }
}
