using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FairDawn.Simulation.Campaign;
using UnityEditor;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>Fields that edit a JSON object directly. A value equal to its default is left out of the file.</summary>
    internal static class MapGui
    {
        private static GUIStyle _area, _wrap;

        public static GUIStyle Area => _area ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
        /// <summary>How wide the text boxes are, so they can grow with their text.</summary>
        public static float BoxWidth { get; set; } = 400;

        private static GUILayoutOption Tall(string text, int lines) =>
            GUILayout.Height(Mathf.Max(lines * 15, Area.CalcHeight(new GUIContent(text), BoxWidth) + 4));

        public static GUIStyle Wrapped => _wrap ??= new GUIStyle(EditorStyles.label) { wordWrap = true };

        public static string Str(Map m, string key, string fallback = "") => m.TryGetValue(key, out var v) && v is string s ? s : fallback;
        public static double Num(Map m, string key, double fallback = 0) => m.TryGetValue(key, out var v) && v is double d ? d : fallback;
        public static bool Flag(Map m, string key) => m.TryGetValue(key, out var v) && v is bool b && b;
        public static Map Child(Map m, string key) => m.TryGetValue(key, out var v) ? v as Map : null;

        public static List<object> List(Map m, string key, bool create = false)
        {
            if (m.TryGetValue(key, out var v) && v is List<object> list) return list;
            list = new List<object>();
            if (create) m[key] = list;
            return list;
        }

        public static IEnumerable<Map> Maps(Map m, string key) => List(m, key).OfType<Map>();

        private static void Put(Map m, string key, object value, bool leaveOut)
        {
            if (leaveOut) m.Remove(key);
            else m[key] = value;
        }

        public static void Text(Map m, string key, string label, string tip = "", bool keepEmpty = false)
        {
            string was = Str(m, key);
            string now = EditorGUILayout.TextField(new GUIContent(label, tip), was);
            if (now != was) Put(m, key, now, now.Length == 0 && !keepEmpty);
        }

        /// <summary>A text of any length in one box.</summary>
        public static void Box(Map m, string key, string label, string tip = "", int lines = 2)
        {
            EditorGUILayout.LabelField(new GUIContent(label, tip));
            string was = Str(m, key);
            string now = EditorGUILayout.TextArea(was, Area, Tall(was, lines));
            if (now != was) Put(m, key, now, now.Length == 0);
        }

        /// <summary>A list of paragraphs in one box: every new line starts one.</summary>
        public static void Paragraphs(Map m, string key, string label, string tip = "", int lines = 5)
        {
            if (label.Length > 0) EditorGUILayout.LabelField(new GUIContent(label, tip + " Every new line is a new paragraph; the paper breaks the lines itself."));
            string was = string.Join("\n", List(m, key).OfType<string>());
            string now = EditorGUILayout.TextArea(was, Area, Tall(was, lines));
            if (now != was) m[key] = now.Split('\n').Select(s => (object)s).ToList();
        }

        /// <summary>A field the game can fill in by itself. The box on the right switches between that and your own text.</summary>
        public static void Auto(Map m, string key, string label, string automatic, string tip = "", string[] choices = null)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool own = m.ContainsKey(key);
                if (own)
                {
                    string was = Str(m, key);
                    if (choices != null)
                    {
                        var names = new[] { "(none)" }.Concat(choices).ToArray();
                        int at = Array.IndexOf(choices, was) + 1;
                        int next = EditorGUILayout.Popup(new GUIContent(label, tip), at, names);
                        if (next != at) m[key] = next == 0 ? "" : choices[next - 1];
                    }
                    else
                    {
                        string now = EditorGUILayout.TextField(new GUIContent(label, tip), was);
                        if (now != was) m[key] = now;
                    }
                }
                else
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.TextField(new GUIContent(label, tip), string.IsNullOrEmpty(automatic) ? "(not on this paper)" : automatic);
                bool ownNow = GUILayout.Toggle(own, new GUIContent("own", "Off: the game fills in what a real paper carries. On: exactly what you type, also when it is empty or wrong."), GUILayout.Width(46));
                if (ownNow == own) return;
                if (ownNow) m[key] = automatic ?? "";
                else m.Remove(key);
                GUI.FocusControl(null);
            }
        }

        public static void Number(Map m, string key, string label, double fallback, string tip = "")
        {
            double was = Num(m, key, fallback);
            double now = EditorGUILayout.DoubleField(new GUIContent(label, tip), was);
            if (now != was) m[key] = now;
        }

        public static void Percent(Map m, string key, string label, double fallback, string tip = "")
        {
            int was = (int)Math.Round(Num(m, key, fallback) * 100);
            int now = EditorGUILayout.IntSlider(new GUIContent(label + " (%)", tip), was, 0, 100);
            if (now != was) m[key] = now / 100.0;
        }

        public static void Toggle(Map m, string key, string label, string tip = "")
        {
            bool was = Flag(m, key);
            bool now = EditorGUILayout.Toggle(new GUIContent(label, tip), was);
            if (now != was) Put(m, key, now, !now);
        }

        public static T Enum<T>(Map m, string key, string label, T fallback, string tip = "", Func<T, string> name = null) where T : struct
        {
            T was = System.Enum.TryParse(Str(m, key), true, out T v) ? v : fallback;
            var values = (T[])System.Enum.GetValues(typeof(T));
            var names = values.Select(x => new GUIContent(name != null ? name(x) : x.ToString())).ToArray();
            int at = Array.IndexOf(values, was);
            int next = EditorGUILayout.Popup(new GUIContent(label, tip), at, names);
            if (next == at) return was;
            m[key] = values[next].ToString();
            return values[next];
        }

        /// <summary>An hour of the ship's clock, typed as 06:15. Empty = none.</summary>
        public static void Clock(Map m, string key, string label, string tip = "")
        {
            string was = m.ContainsKey(key) ? CampaignState.Clock(Num(m, key)) : "";
            string now = EditorGUILayout.DelayedTextField(new GUIContent(label, tip + " Typed as 06:15; empty for none."), was);
            if (now == was) return;
            if (now.Trim().Length == 0) { m.Remove(key); return; }
            var parts = now.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int min) && h < 24 && min < 60)
                m[key] = Math.Round((h + min / 60.0) * 10000) / 10000;
        }

        /// <summary>A list of short texts, one per line.</summary>
        public static void Lines(Map m, string key, string label, string tip = "", int lines = 3)
        {
            EditorGUILayout.LabelField(new GUIContent(label, tip + " One per line."));
            string was = string.Join("\n", List(m, key).OfType<string>());
            string now = EditorGUILayout.TextArea(was, Area, Tall(was, lines));
            if (now != was) m[key] = now.Split('\n').Select(s => (object)s).ToList();
        }

        /// <summary>A header with a button that removes the item. True when it was pressed and confirmed.</summary>
        public static bool RemoveHeader(string title, string what)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                if (!GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(60))) return false;
            }
            return EditorUtility.DisplayDialog("Remove " + what, $"Remove {what}? Undo brings it back until you close the window.", "Remove", "Keep");
        }
    }
}
