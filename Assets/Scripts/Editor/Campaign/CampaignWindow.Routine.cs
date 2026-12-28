using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.Desk;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Gunnery;
using UnityEditor;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>The Routine tab: the orders the game writes itself, how often one is forged, and what they lead to.</summary>
    public sealed partial class CampaignWindow
    {
        private Map _template, _result;      // at most one is set; neither shows the settings
        private int _rollSeed = 1;
        private int _rollDay = 8;
        private string _rolledFor;
        private readonly List<(OrderCard order, CampaignState state)> _rolled = new List<(OrderCard, CampaignState)>();

        private IEnumerable<Map> Results()
        {
            var real = MapGui.Child(_files.Routine, "real");
            if (real != null) yield return real;
            foreach (var forged in MapGui.Maps(_files.Routine, "forged")) yield return forged;
        }

        private void RoutineList()
        {
            if (Choice("Settings", _template == null && _result == null)) Select(null, null);
            GUILayout.Space(6);
            EditorGUILayout.LabelField(new GUIContent("Kinds of order", "Each has texts and targets the game picks from."), EditorStyles.boldLabel);
            foreach (var t in MapGui.Maps(_files.Routine, "templates")) if (Choice(MapGui.Str(t, "id"), t == _template)) Select(t, null);
            if (GUILayout.Button("Add kind", EditorStyles.miniButton, GUILayout.Width(80)))
                _later = () =>
                {
                    string id = "new";
                    for (int i = 2; MapGui.Maps(_files.Routine, "templates").Any(t => MapGui.Str(t, "id") == id); i++) id = "new" + i;
                    var template = new Map
                    {
                        ["id"] = id, ["kind"] = "Soft", ["class"] = "Military", ["weight"] = 1.0,
                        ["targets"] = new List<object> { "TARGET" },
                        ["texts"] = new List<object> { new Map { ["body"] = new List<object> { "Commander,", "Destroy the {TARGET} at grid {GRID}." } } },
                    };
                    MapGui.List(_files.Routine, "templates", true).Add(template);
                    Select(template, null);
                };
            GUILayout.Space(6);
            EditorGUILayout.LabelField("What they lead to", EditorStyles.boldLabel);
            var real = MapGui.Child(_files.Routine, "real");
            if (real == null) _files.Routine["real"] = real = new Map();
            if (Choice("A real order", real == _result)) Select(null, real);
            foreach (var f in MapGui.Maps(_files.Routine, "forged")) if (Choice("Forged: " + MapGui.Str(f, "name").ToLowerInvariant(), f == _result)) Select(null, f);
            if (GUILayout.Button(new GUIContent("Add truth", "What the target of a forged order can really be."), EditorStyles.miniButton, GUILayout.Width(80)))
                _later = () =>
                {
                    var truth = new Map { ["name"] = "NEW TRUTH", ["weight"] = 1.0 };
                    MapGui.List(_files.Routine, "forged", true).Add(truth);
                    Select(null, truth);
                };
        }

        private void Select(Map template, Map result)
        {
            _template = template;
            _result = result;
            _editScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private void RoutineEditor()
        {
            if (_template != null) TemplateEditor();
            else if (_result != null) ResultEditor();
            else RoutineSettings();
        }

        private void RoutineSettings()
        {
            var r = _files.Routine;
            EditorGUILayout.LabelField("Routine orders", EditorStyles.largeLabel);
            Whole(r, "startDay", "First day", 5);
            Whole(r, "lastDay", "Last day", 10, "The campaign's last day. Days without a file up to here have routine orders only.");
            MapGui.Percent(r, "forgeryChance", "Forged", 0.25, "The chance for each order on its own. There is no limit per day.");
            MapGui.Percent(r, "secondFlawChance", "Second flaw", 0.15, "How often a forged order has two flaws.");
            MapGui.Percent(r, "poolChance", "Pool order", 0.4, "The chance that a free place goes to an order from the pool.");
            Whole(r, "daysToSubtle", "Days to subtle", 6, "How long after a new rule its forgeries are as hard to see as they get.");

            GUILayout.Space(6);
            EditorGUILayout.LabelField("Orders a day", EditorStyles.boldLabel);
            var perDay = MapGui.Child(r, "ordersPerDay");
            if (perDay == null) r["ordersPerDay"] = perDay = new Map { ["1"] = 0.15, ["2"] = 0.7, ["3"] = 0.15 };
            for (int i = 1; i <= 4; i++) MapGui.Percent(perDay, i.ToString(), i == 1 ? "1 order" : i + " orders", 0, "Relative: the game compares these with each other.");

            GUILayout.Space(6);
            EditorGUILayout.LabelField("On the papers", EditorStyles.boldLabel);
            MapGui.Text(r, "ship", "Our ship");
            MapGui.Text(r, "referencePrefix", "Reference starts with");
            Whole(r, "minRange", "Nearest target (m)", 6000);
            Whole(r, "maxRange", "Farthest target (m)", 15000);
            MapGui.Lines(r, "officers", "Officers", "They sign while no rule lists the officers.");
            MapGui.Lines(r, "codewords", "Codewords", "Each campaign shuffles them.", 6);
        }

        private static void Whole(Map m, string key, string label, int fallback, string tip = "")
        {
            int was = (int)MapGui.Num(m, key, fallback);
            int now = EditorGUILayout.IntField(new GUIContent(label, tip), was);
            if (now != was) m[key] = (double)now;
        }

        private void TemplateEditor()
        {
            var t = _template;
            if (MapGui.RemoveHeader("Kind of order: " + MapGui.Str(t, "id"), "this kind of order"))
            {
                _later = () => { MapGui.List(_files.Routine, "templates").Remove(t); _template = null; };
                return;
            }
            string id = MapGui.Str(t, "id");
            string name = EditorGUILayout.DelayedTextField("Name", id).Trim();
            if (name != id && name.Length > 0) t["id"] = name;
            MapGui.Box(t, "note", "Note", "For yourself and Claude.");
            MapGui.Toggle(t, "approved", "Text approved");
            MapGui.Number(t, "weight", "How often", 1, "2 comes twice as often as 1.");
            MapGui.Enum(t, "class", "Printed as", TargetClass.Military);
            MapGui.Enum(t, "kind", "Armour", TargetKind.Soft);
            MapGui.Lines(t, "targets", "Targets", "The game picks one.");
            MapGui.Clock(t, "leavesFrom", "Leaves after");
            MapGui.Clock(t, "leavesTo", "Leaves before");
            Conditions(t);
            GUILayout.Space(6);
            EditorGUILayout.LabelField(new GUIContent("Texts", "The game picks one."), EditorStyles.boldLabel);
            foreach (var text in MapGui.Maps(t, "texts").ToList())
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (MapGui.RemoveHeader("Text", "this text")) { var x = text; _later = () => MapGui.List(t, "texts").Remove(x); }
                    MapGui.Paragraphs(text, "body", "", "", 4);
                }
            if (GUILayout.Button("Add a text", EditorStyles.miniButton, GUILayout.Width(100)))
                _later = () => MapGui.List(t, "texts", true).Add(new Map { ["body"] = new List<object> { "Commander,", "" } });
            EditorGUILayout.HelpBox("Blanks: {GRID} {TARGET} {UNTIL} {REF} {OFFICER} {SHIP} {CODEWORD} {DAY}", MessageType.None);
        }

        private void ResultEditor()
        {
            var r = _result;
            bool forged = MapGui.List(_files.Routine, "forged").Contains(r);
            if (!forged) EditorGUILayout.LabelField("A real order", EditorStyles.largeLabel);
            else
            {
                if (MapGui.RemoveHeader("Forged: the target was really", "this truth"))
                {
                    _later = () => { MapGui.List(_files.Routine, "forged").Remove(r); _result = null; };
                    return;
                }
                MapGui.Text(r, "name", "Name", "Only used here.", true);
                MapGui.Number(r, "weight", "How often", 1, "2 comes twice as often as 1.");
            }
            foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
            {
                string key = outcome.ToString();
                var list = MapGui.Maps(r, key).ToList();
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    string path = "routine" + MapGui.Str(r, "name") + key;
                    if (!Fold(path, $"{OutcomeName(outcome)}   {(list.Count == 0 ? "nothing" : list.Count == 1 ? Summary(list[0]) : $"one of {list.Count}")}")) continue;
                    foreach (var a in list)
                        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        {
                            if (MapGui.RemoveHeader(list.Count > 1 ? "Possibility" : "What follows", "this possibility"))
                            {
                                var gone = a;
                                _later = () => { var l = MapGui.List(r, key); l.Remove(gone); if (l.Count == 0) r.Remove(key); };
                            }
                            Aftermath(a);
                        }
                    if (GUILayout.Button("Add a possibility", EditorStyles.miniButton, GUILayout.Width(120)))
                        _later = () => MapGui.List(r, key, true).Add(new Map { ["reputation"] = new Map() });
                }
            }
        }

        // ---- Examples ---------------------------------------------------------------------------

        private OrderCard _example;
        private CampaignData _exampleOf;

        /// <summary>A routine order to fill the blanks of routine newspapers with.</summary>
        private OrderCard ExampleOrder()
        {
            if (_exampleOf == _data) return _example;
            _exampleOf = _data;
            _example = _data.Routine == null ? null : Roll(1, _data.Routine.StartDay, null, 1).Select(x => x.order).FirstOrDefault();
            return _example;
        }

        private List<(OrderCard order, CampaignState state)> Roll(int seed, int day, List<string> targets, int count)
        {
            var found = new List<(OrderCard, CampaignState)>();
            for (int i = 0; i < 120 && found.Count < count; i++)
            {
                var state = new CampaignState(_data, (ulong)(seed * 1000 + i), Own);
                state.SkipTo(new CampaignStart { Day = Mathf.Clamp(day, _data.FirstDay, _data.LastDay) });
                foreach (var order in state.NextDay().Orders)
                    if (order.Source == OrderSource.Routine && found.Count < count && (targets == null || targets.Contains(order.Target.Name))) found.Add((order, state));
            }
            return found;
        }

        private void RoutinePreview(float width)
        {
            if (_data.Routine == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                _rollDay = EditorGUILayout.IntSlider("Examples of day", Mathf.Clamp(_rollDay, _data.Routine.StartDay, _data.LastDay), _data.Routine.StartDay, _data.LastDay);
                if (GUILayout.Button("Roll", GUILayout.Width(50))) _rollSeed++;
            }
            string want = $"{_rollSeed}.{_rollDay}.{(_template != null ? MapGui.Str(_template, "id") : "")}";
            // A layout pass and its repaint must show the same things.
            if (Event.current.type == EventType.Layout && (_rolledFor != want || _rolledData != _data))
            {
                _rolled.Clear();
                _rolled.AddRange(Roll(_rollSeed, _rollDay, _template == null ? null : MapGui.List(_template, "targets").OfType<string>().ToList(), 5));
                _rolledFor = want;
                _rolledData = _data;
                ClearDrawn();
            }
            if (_rolled.Count == 0) EditorGUILayout.LabelField("No such order on this day.");
            for (int i = 0; i < _rolled.Count; i++)
            {
                var (order, state) = _rolled[i];
                Verdict("Routine order", order, state);
                Paper("roll" + i, width, () => DocumentArt.Order(order));
            }
        }

        private CampaignData _rolledData;
    }
}
