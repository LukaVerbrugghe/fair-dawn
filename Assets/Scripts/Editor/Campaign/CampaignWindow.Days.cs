using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.Desk;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>The Campaign tab: the days in a row, what lies on the desk, and Play this day.</summary>
    public sealed partial class CampaignWindow
    {
        private int _exampleSeed = 1;
        private bool _showPlay = true;
        private readonly Dictionary<Voice, int> _playReputation = new Dictionary<Voice, int>();
        private readonly Dictionary<string, int> _playOutcomes = new Dictionary<string, int>(); // 0 = did not happen
        private string _playFlags = "";

        private void DayList()
        {
            EditorGUILayout.LabelField("Days", EditorStyles.boldLabel);
            int last = Math.Max(_files.Days.Keys.LastOrDefault(), (int)MapGui.Num(_files.Routine, "lastDay"));
            for (int day = _files.Days.Keys.First(); day <= last; day++)
            {
                bool written = _files.Days.TryGetValue(day, out var map);
                string text = "Day " + day;
                if (!written) text += "   routine only";
                else
                {
                    var parts = new List<string>();
                    Add(parts, MapGui.List(map, "orders").Count, "order");
                    Add(parts, MapGui.List(map, "rules").Count + MapGui.List(map, "withdraw").Count, "rule");
                    Add(parts, MapGui.List(map, "morning").Count, "letter");
                    text += "   " + string.Join(", ", parts);
                }
                if (Choice(text, day == _day)) { _day = day; GUI.FocusControl(null); }
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Add a day at the end"))
                _later = () => { int n = _files.Days.Keys.Last() + 1; NewDay(n); };

            static void Add(List<string> parts, int n, string what) { if (n > 0) parts.Add($"{n} {what}{(n == 1 ? "" : "s")}"); }
        }

        private void NewDay(int n)
        {
            _files.Days[n] = new Map { ["day"] = (double)n, ["desk"] = true };
            _day = n;
        }

        private void DayEditor()
        {
            EditorGUILayout.LabelField("Day " + _day, EditorStyles.largeLabel);
            if (!_files.Days.TryGetValue(_day, out var day))
            {
                EditorGUILayout.HelpBox("Nothing is written for this day: the game fills it with routine orders.", MessageType.Info);
                if (GUILayout.Button("Write this day")) { int n = _day; _later = () => NewDay(n); }
            }
            else
            {
                MapGui.Box(day, "note", "What happens this day", "For yourself and Claude. The player never sees it.", 3);
                MapGui.Toggle(day, "desk", "Desk is open", "Off: the stamps are locked and orders are simply carried out.");
                Optional(day, "places", "Orders this day", 2, "How many orders the day has together. Routine orders fill what the story leaves free.");
                if (day.ContainsKey("forgeryChance")) MapGui.Percent(day, "forgeryChance", "Forged", 0.25);
                Optional(day, "forgeryChance", day.ContainsKey("forgeryChance") ? "" : "Forged routine orders", 0.25, "The chance for each routine order on its own.");
                MapGui.Auto(day, "codeword", "Codeword", _data != null && _data.Routine != null ? "(picked from the list)" : "", "Printed this morning when a rule asks for one.");

                GUILayout.Space(8);
                Section(day, "orders", "Orders", o => IdOf(o), o => { _order = o; _tab = 1; }, () => NewOrder(day, "DAY " + _day + " ORDER"));
                Section(day, "morning", "Morning letters", l => MapGui.Str(l, "from") + ": " + MapGui.Str(l, "heading", "(no heading)"), l => { _paper = l; _tab = 2; }, () => NewPaper(day, "morning"));
                Section(day, "newspapers", "Newspapers", n => MapGui.Str(n, "headline"), n => { _paper = n; _tab = 2; }, () => NewPaper(day, "newspapers"));
                Section(day, "rules", "Rules", r => MapGui.Str(r, "id"), r => { _rule = r; _ruleDay = _day; _tab = 3; }, () => NewRule(day));
                if (MapGui.List(day, "withdraw").Count > 0)
                    EditorGUILayout.LabelField("Ends the rules", string.Join(", ", MapGui.List(day, "withdraw").OfType<string>()));
                Reports(day);
                GUILayout.Space(12);
                if (_day == _files.Days.Keys.Last() && _files.Days.Count > 1 && GUILayout.Button("Remove this day", GUILayout.Width(130))
                    && EditorUtility.DisplayDialog("Remove day " + _day, $"Remove day {_day} and everything written for it? Its file goes to the recycle bin.", "Remove", "Keep"))
                {
                    int n = _day;
                    _later = () =>
                    {
                        _files.Days.Remove(n);
                        AssetDatabase.MoveAssetToTrash($"{CampaignFiles.Folder}/day{n}.json");
                        _day = _files.Days.Keys.Last();
                    };
                }
            }
            PlayPanel();
        }

        /// <summary>A number that is usually left to the routine file.</summary>
        private static void Optional(Map m, string key, string label, double start, string tip)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool own = m.ContainsKey(key);
                if (own && label.Length > 0) MapGui.Number(m, key, label, start, tip);
                else if (label.Length > 0) EditorGUILayout.LabelField(new GUIContent(label, tip), new GUIContent("as usual"));
                else GUILayout.FlexibleSpace();
                bool now = GUILayout.Toggle(own, "own", GUILayout.Width(46));
                if (now == own) return;
                if (now) m[key] = start;
                else m.Remove(key);
            }
        }

        private void Section(Map day, string key, string title, Func<Map, string> name, Action<Map> open, Func<Map> add)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                if (GUILayout.Button("Add", EditorStyles.miniButton, GUILayout.Width(50))) _later = () => open(add());
            }
            foreach (var item in MapGui.Maps(day, key).ToList())
                if (Choice(name(item), false, "Open")) { open(item); GUI.FocusControl(null); }
        }

        private void Reports(Map day)
        {
            var orders = MapGui.Maps(day, "orders").Select(IdOf).ToArray();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent("Reports during an order", "Printed on the intercom a while after the order is accepted: what an observation post sees."), EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(orders.Length == 0))
                    if (GUILayout.Button("Add", EditorStyles.miniButton, GUILayout.Width(50)))
                        _later = () => MapGui.List(day, "reports", true).Add(new Map { ["order"] = orders[0], ["after"] = 30.0, ["heading"] = "OBS ALFA", ["lines"] = new List<object>() });
            }
            foreach (var report in MapGui.Maps(day, "reports").ToList())
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (MapGui.RemoveHeader(MapGui.Str(report, "heading"), "this report")) { var r = report; _later = () => MapGui.List(day, "reports").Remove(r); }
                    int at = Array.IndexOf(orders, MapGui.Str(report, "order"));
                    int next = EditorGUILayout.Popup("Belongs to", at, orders);
                    if (next != at) report["order"] = orders[next];
                    MapGui.Number(report, "after", "Seconds later", 30);
                    MapGui.Text(report, "heading", "Heading");
                    MapGui.Lines(report, "lines", "Lines", "Short: the strip has room for about 17 letters.");
                    Conditions(report);
                }
        }

        // ---- What the player finds in the morning -----------------------------------------------

        private void DayPreview(float width)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"An example of the morning of day {_day}", EditorStyles.boldLabel);
                if (GUILayout.Button("Another", EditorStyles.miniButton, GUILayout.Width(60))) { _exampleSeed++; ClearDrawn(); }
            }
            var state = new CampaignState(_data, (ulong)_exampleSeed, Own);
            state.SkipTo(new CampaignStart { Day = Mathf.Clamp(_day, _data.FirstDay, _data.LastDay) });
            var plan = state.NextDay();
            if (plan.Codeword.Length > 0) EditorGUILayout.LabelField("Codeword", plan.Codeword);
            foreach (var change in plan.RuleChanges) EditorGUILayout.LabelField("Rulebook, " + change, MapGui.Wrapped);
            int i = 0;
            foreach (var paper in plan.Papers) Paper($"day{_day}p{i++}", width, () => DocumentArt.Paper(paper));
            foreach (var letter in plan.Letters) Paper($"day{_day}l{i++}", width, () => DocumentArt.LetterPaper(letter));
            foreach (var order in plan.Orders)
            {
                string kind = order.Source == OrderSource.Routine ? "Routine order" : order.Source == OrderSource.Pool ? "Pool order" : "Story order";
                Verdict(kind, order, state);
                Paper($"day{_day}o{i++}", width, () => DocumentArt.Order(order));
            }
            if (plan.Orders.Count == 0) EditorGUILayout.LabelField("No orders this day.");
        }

        /// <summary>What only the writer may know: whether the order is real, and what gives it away.</summary>
        private static void Verdict(string kind, OrderCard order, CampaignState state)
        {
            var broken = state.Rulebook.Broken(order, state.Morning).Select(r => r.Id).ToList();
            string text = kind + (order.Forged ? ": FORGED" : ": real");
            if (order.Truth.Length > 0) text += ", really " + order.Truth.ToLowerInvariant();
            text += broken.Count > 0 ? ". Breaks: " + string.Join(", ", broken) : order.Forged ? ". Nothing gives it away" : "";
            EditorGUILayout.LabelField(text, order.Forged ? EditorStyles.boldLabel : EditorStyles.label);
        }

        // ---- Play this day ----------------------------------------------------------------------

        private void PlayPanel()
        {
            GUILayout.Space(12);
            bool dirty = GUI.changed;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _showPlay = EditorGUILayout.Foldout(_showPlay, "Play this day", true, EditorStyles.foldoutHeader);
                if (_showPlay)
                {
                    EditorGUILayout.LabelField("What everyone thinks of the player that morning:");
                    foreach (Voice voice in Enum.GetValues(typeof(Voice)))
                        if (voice != Voice.Court)
                            _playReputation[voice] = EditorGUILayout.IntSlider(voice.ToString(), _playReputation.TryGetValue(voice, out int v) ? v : 0, -100, 100);
                    EditorGUILayout.LabelField("How earlier orders ended:");
                    var names = new[] { "did not happen" }.Concat(((OrderOutcome[])Enum.GetValues(typeof(OrderOutcome))).Select(OutcomeName)).ToArray();
                    foreach (var (day, map, _) in AllOrders().Where(o => o.day > 0 && o.day < _day).ToList())
                        _playOutcomes[IdOf(map)] = EditorGUILayout.Popup($"Day {day}: {IdOf(map)}", _playOutcomes.TryGetValue(IdOf(map), out int o) ? o : 0, names);
                    _playFlags = EditorGUILayout.TextField(new GUIContent("Facts", "Noted earlier, with commas between them: FerrySunk, AuroraTest1"), _playFlags);
                    using (new EditorGUI.DisabledScope(_error != null || EditorApplication.isPlayingOrWillChangePlaymode))
                        if (GUILayout.Button($"Save and play day {_day}", GUILayout.Height(28))) EditorApplication.delayCall += PlayDay;
                }
            }
            GUI.changed = dirty; // these choices are not part of the campaign
        }

        private void PlayDay()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (hasUnsavedChanges) SaveChanges();
            const string scene = "Assets/Scenes/Ship.unity";
            if (EditorSceneManager.GetActiveScene().path != scene) EditorSceneManager.OpenScene(scene);
            SessionState.SetString(ShipHost.PlayFromKey, StartJson());
            EditorApplication.EnterPlaymode();
        }

        private string StartJson()
        {
            var reputation = new Map();
            foreach (var pair in _playReputation) if (pair.Value != 0) reputation[pair.Key.ToString()] = (double)pair.Value;
            var outcomes = new List<object>();
            foreach (var (day, map, _) in AllOrders().Where(o => o.day > 0 && o.day < _day))
                if (_playOutcomes.TryGetValue(IdOf(map), out int o) && o > 0)
                    outcomes.Add(new Map { ["order"] = IdOf(map), ["outcome"] = ((OrderOutcome)(o - 1)).ToString() });
            var flags = _playFlags.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).Select(f => (object)f).ToList();
            return JsonWriter.Write(new Map { ["day"] = (double)_day, ["reputation"] = reputation, ["outcomes"] = outcomes, ["flags"] = flags });
        }

        private static string OutcomeName(OrderOutcome outcome) => outcome switch
        {
            OrderOutcome.Refused => "Refused",
            OrderOutcome.Destroyed => "Carried out (target destroyed)",
            OrderOutcome.Escaped => "Target got away",
            _ => "Our ship was disabled",
        };
    }
}
