using System.Collections.Generic;
using System.IO;
using System.Linq;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Data;
using UnityEditor;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>
    /// The campaign's data files as the editor holds them: the JSON itself, not the game's objects,
    /// so a field that is left out stays left out and nothing the tool does not know gets lost.
    /// </summary>
    internal sealed class CampaignFiles
    {
        public const string Folder = "Assets/Data/Campaign";
        private const string AssetPath = Folder + "/Campaign.asset";

        public readonly SortedDictionary<int, Map> Days = new SortedDictionary<int, Map>();
        public Map Voices = new Map();
        public Map Routine = new Map();
        public Map Pool = new Map();

        public static CampaignFiles Load()
        {
            var files = new CampaignFiles();
            foreach (var path in DayPaths())
            {
                var day = (Map)Json.Parse(File.ReadAllText(path));
                files.Days[(int)(double)day["day"]] = day;
            }
            files.Voices = ReadOr("voices");
            files.Routine = ReadOr("routine");
            files.Pool = ReadOr("pool");
            return files;
        }

        private static Map ReadOr(string name)
        {
            string path = $"{Folder}/{name}.json";
            return File.Exists(path) ? (Map)Json.Parse(File.ReadAllText(path)) : new Map();
        }

        private static IEnumerable<string> DayPaths() =>
            Directory.GetFiles(Folder, "day*.json").Select(p => p.Replace('\\', '/')).OrderBy(DayNumber);

        private static int DayNumber(string path) =>
            int.TryParse(Path.GetFileNameWithoutExtension(path).Substring(3), out int n) ? n : int.MaxValue;

        /// <summary>Everything as one text: for undo, and to keep unsaved work over a script reload.</summary>
        public string Snapshot()
        {
            var days = new List<object>();
            foreach (var d in Days.Values) days.Add(d);
            return JsonWriter.Write(new Map { ["days"] = days, ["voices"] = Voices, ["routine"] = Routine, ["pool"] = Pool });
        }

        public static CampaignFiles FromSnapshot(string text)
        {
            var all = (Map)Json.Parse(text);
            var files = new CampaignFiles { Voices = (Map)all["voices"], Routine = (Map)all["routine"], Pool = (Map)all["pool"] };
            foreach (Map d in (List<object>)all["days"]) files.Days[(int)(double)d["day"]] = d;
            return files;
        }

        /// <summary>The files as the game reads them. Throws a FormatException that names what is wrong.</summary>
        public CampaignData Read()
        {
            JsonObject Clean(Map map, string name) => new JsonObject(WithoutEmptyLines(map), name);
            return CampaignData.Read(Days.Select(d => DayScript.Read(Clean(d.Value, "day " + d.Key))).ToList(),
                Clean(Voices, "voices"), Clean(Routine, "routine"), Clean(Pool, "pool"));
        }

        /// <summary>Write every file that changed, and keep the campaign asset's list of days right.</summary>
        public void Save()
        {
            foreach (var day in Days) Write($"day{day.Key}", day.Value);
            Write("voices", Voices);
            Write("routine", Routine);
            Write("pool", Pool);
            AssetDatabase.Refresh();
            LoadOrCreateAsset();
        }

        private static void Write(string name, Map map)
        {
            string path = $"{Folder}/{name}.json";
            string text = JsonWriter.Write(WithoutEmptyLines(map));
            if (!File.Exists(path) || File.ReadAllText(path).Replace("\r\n", "\n") != text) File.WriteAllText(path, text);
        }

        public static CampaignAsset LoadOrCreateAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<CampaignAsset>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CampaignAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            TextAsset Text(string path) => AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            asset.Assign(DayPaths().Select(Text).ToArray(), Text(Folder + "/voices.json"), Text(Folder + "/routine.json"), Text(Folder + "/pool.json"));
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        /// <summary>A copy without the empty paragraphs that typing leaves behind.</summary>
        private static object WithoutEmptyLines(object value)
        {
            switch (value)
            {
                case Map map:
                    var m = new Map();
                    foreach (var pair in map) m[pair.Key] = WithoutEmptyLines(pair.Value);
                    return m;
                case List<object> list:
                    return list.Where(i => !(i is string s && string.IsNullOrWhiteSpace(s))).Select(WithoutEmptyLines).ToList();
                default: return value;
            }
        }
    }
}
