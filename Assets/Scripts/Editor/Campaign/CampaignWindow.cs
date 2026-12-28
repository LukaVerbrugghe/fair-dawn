using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.Desk;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Maths;
using UnityEditor;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>
    /// The mission and reputation editor (GDD section 8, "Authoring tool"): days, orders, papers,
    /// rules, routine orders and voices, with every paper drawn as it looks in the game, warnings
    /// while writing, and a way to play any day at once. Menu: Fair Dawn/Campaign Editor.
    /// </summary>
    public sealed partial class CampaignWindow : EditorWindow
    {
        private const string DraftKey = "FairDawn.CampaignDraft";
        private static readonly SeaPoint Own = new SeaPoint(45000, 45000);
        private static readonly string[] Tabs = { "Campaign", "Orders", "Papers", "Rules", "Routine", "Voices", "Test" };

        private CampaignFiles _files;
        private CampaignData _data;            // the files as the game reads them, from the last time they were right
        private string _error;                 // why they cannot be read now
        private List<CampaignIssue> _issues = new List<CampaignIssue>();
        private readonly List<string> _undo = new List<string>();
        private readonly List<string> _redo = new List<string>();
        private string _current;               // snapshot of the files as they are
        private string _loadError;
        private bool _asking;
        private string _saved;                 // snapshot of the files on disk
        private double _lastChange;
        private bool _stale;
        private int _tab;
        private int _day;
        private Vector2 _listScroll, _editScroll, _previewScroll, _issueScroll;
        private bool _showNotes;
        private Action _later;                 // a change of structure, done after the GUI pass
        private readonly Dictionary<string, Texture2D> _drawn = new Dictionary<string, Texture2D>();

        [MenuItem("Fair Dawn/Campaign Editor")]
        public static void Open()
        {
            var window = GetWindow<CampaignWindow>("Campaign");
            window.minSize = new Vector2(980, 560);
        }

        private void OnEnable()
        {
            saveChangesMessage = "The campaign has changes that are not saved.";
            if (!Load()) return;
            string draft = SessionState.GetString(DraftKey, "");
            if (draft.Length > 0)
            {
                _files = CampaignFiles.FromSnapshot(draft);
                _current = _files.Snapshot();
            }
            if (!_files.Days.ContainsKey(_day)) _day = _files.Days.Keys.FirstOrDefault();
            Compile();
        }

        /// <summary>Read the files from disk, dropping what the window had.</summary>
        private bool Load()
        {
            try
            {
                _files = CampaignFiles.Load();
                _saved = _current = _files.Snapshot();
                _loadError = null;
                _undo.Clear();
                _redo.Clear();
                return true;
            }
            catch (Exception e)
            {
                _files = null;
                _loadError = e.Message;
                return false;
            }
        }

        /// <summary>The files can change outside this window too (git, or Claude): never save old text over new text.</summary>
        private void OnFocus()
        {
            if (_files == null || _asking) return;
            string disk;
            try { disk = CampaignFiles.Load().Snapshot(); }
            catch (Exception) { return; } // half written; the next look will tell
            if (disk == _saved) return;
            _asking = true;
            bool load = !hasUnsavedChanges || EditorUtility.DisplayDialog("The campaign changed outside this window",
                "The files on disk are newer. Load them and lose what you changed here, or keep yours and overwrite them when you save?", "Load the files", "Keep mine");
            _asking = false;
            if (!load) { _saved = disk; return; }
            if (!Load()) return;
            Reselect();
            Compile();
        }

        private void OnDisable()
        {
            if (_files == null) return;
            // Unsaved work survives a script reload or entering Play mode.
            SessionState.SetString(DraftKey, _current != _saved ? _current : "");
            ClearDrawn();
        }

        public override void SaveChanges()
        {
            _files.Save();
            _saved = _current = _files.Snapshot();
            hasUnsavedChanges = false;
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            _current = _saved;
            base.DiscardChanges();
        }

        private void OnGUI()
        {
            if (_files == null)
            {
                EditorGUILayout.HelpBox("A campaign file cannot be read: " + _loadError, MessageType.Error);
                if (GUILayout.Button("Try again", GUILayout.Width(100)) && Load()) Compile();
                return;
            }
            Toolbar();
            EditorGUI.BeginChangeCheck();
            float side = Mathf.Clamp(position.width * 0.2f, 190, 260);
            float preview = Mathf.Clamp(position.width * 0.36f, 330, 560);
            EditorGUIUtility.labelWidth = 130;
            MapGui.BoxWidth = position.width - side - preview - 60; // a little narrow, so a box is never too short
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                if (_tab != 6)
                    using (var s = new EditorGUILayout.ScrollViewScope(_listScroll, GUILayout.Width(side)))
                    {
                        _listScroll = s.scrollPosition;
                        DrawList();
                    }
                using (var s = new EditorGUILayout.ScrollViewScope(_editScroll))
                {
                    _editScroll = s.scrollPosition;
                    DrawEditor();
                    GUILayout.Space(20);
                }
                if (_tab != 6)
                    using (var s = new EditorGUILayout.ScrollViewScope(_previewScroll, GUILayout.Width(preview)))
                    {
                        _previewScroll = s.scrollPosition;
                        DrawPreview(preview - 24);
                    }
            }
            bool changed = EditorGUI.EndChangeCheck();
            IssueBar();
            if (_later != null)
            {
                var act = _later;
                _later = null;
                act();
                changed = true;
                GUI.FocusControl(null);
            }
            if (changed) Changed();
        }

        private void Toolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int tab = GUILayout.Toolbar(_tab, Tabs, EditorStyles.toolbarButton, GUILayout.Width(520));
                if (tab != _tab)
                {
                    _tab = tab;
                    _editScroll = _previewScroll = Vector2.zero;
                    GUI.FocusControl(null);
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_undo.Count == 0))
                    if (GUILayout.Button("Undo", EditorStyles.toolbarButton, GUILayout.Width(50))) StepHistory(_undo, _redo);
                using (new EditorGUI.DisabledScope(_redo.Count == 0))
                    if (GUILayout.Button("Redo", EditorStyles.toolbarButton, GUILayout.Width(50))) StepHistory(_redo, _undo);
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                    if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(50))) SaveChanges();
            }
        }

        private void DrawList()
        {
            switch (_tab)
            {
                case 0: DayList(); break;
                case 1: OrderList(); break;
                case 2: PaperList(); break;
                case 3: RuleList(); break;
                case 4: RoutineList(); break;
                case 5: VoiceList(); break;
            }
        }

        private void DrawEditor()
        {
            switch (_tab)
            {
                case 0: DayEditor(); break;
                case 1: OrderEditor(); break;
                case 2: PaperEditor(); break;
                case 3: RuleEditor(); break;
                case 4: RoutineEditor(); break;
                case 5: VoiceEditor(); break;
                case 6: TestEditor(); break;
            }
        }

        private void DrawPreview(float width)
        {
            if (_data == null) return;
            try
            {
                switch (_tab)
                {
                    case 0: DayPreview(width); break;
                    case 1: OrderPreview(width); break;
                    case 2: PaperPreview(width); break;
                    case 3: RulePreview(width); break;
                    case 4: RoutinePreview(width); break;
                    case 5: VoicePreview(width); break;
                }
            }
            catch (Exception e) when (!(e is ExitGUIException))
            {
                EditorGUILayout.HelpBox("No preview: " + e.Message, MessageType.Warning);
            }
        }

        // ---- Changes, undo, checking ------------------------------------------------------------

        private void Changed()
        {
            string now = _files.Snapshot();
            if (now == _current) return;
            // Typing within a second counts as one step.
            if (EditorApplication.timeSinceStartup - _lastChange > 1 || _undo.Count == 0)
            {
                _undo.Add(_current);
                if (_undo.Count > 100) _undo.RemoveAt(0);
            }
            _redo.Clear();
            _current = now;
            _lastChange = EditorApplication.timeSinceStartup;
            hasUnsavedChanges = _current != _saved;
            _stale = true;
        }

        private void StepHistory(List<string> from, List<string> to)
        {
            to.Add(_current);
            _current = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            _files = CampaignFiles.FromSnapshot(_current);
            hasUnsavedChanges = _current != _saved;
            Reselect();
            GUI.FocusControl(null);
            Compile();
        }

        private void Update()
        {
            if (_files == null || !_stale || EditorApplication.timeSinceStartup - _lastChange < 0.25) return;
            Compile();
            Repaint();
        }

        /// <summary>Read the files as the game would, and look for mistakes.</summary>
        private void Compile()
        {
            _stale = false;
            hasUnsavedChanges = _current != _saved;
            ClearDrawn();
            _mornings.Clear();
            try
            {
                var data = _files.Read();
                var issues = CampaignChecks.Check(data, Own);
                _data = data;
                _error = null;
                PaperChecks(issues);
                _issues = issues.OrderByDescending(i => i.Error).ThenBy(i => i.Day).ToList();
            }
            catch (Exception e)
            {
                _error = e.Message;
            }
        }

        /// <summary>What only the drawn paper shows: text that does not fit, and characters the font does not have.</summary>
        private void PaperChecks(List<CampaignIssue> issues)
        {
            foreach (var paper in AllPapers())
            {
                var document = DocumentOf(paper, out _);
                if (document == null) continue;
                CheckPaper(issues, paper.Day, paper.Title, document);
            }
            foreach (var (day, map, number) in AllOrders())
            {
                var card = CardOf(day, map, number);
                if (card != null) CheckPaper(issues, day, "Order " + card.Id, card);
            }
        }

        private static void CheckPaper(List<CampaignIssue> issues, int day, string where, object document)
        {
            var canvas = DocumentArt.Draw(document, null, day);
            if (canvas.Height > DocumentArt.MaxHeight)
                issues.Add(new CampaignIssue(day, where, $"the paper is too long: {canvas.Height} of {DocumentArt.MaxHeight} pixels", true));
            string text = document switch
            {
                OrderCard o => string.Concat(o.Body) + o.Form + o.Signature + o.SignedBy + o.Codeword,
                Letter l => string.Concat(l.Body) + l.Heading + l.Form + l.Signature,
                Newspaper n => n.Headline + n.Line + n.Masthead,
                _ => "",
            };
            var missing = text.Where(c => c != ' ' && PixelFont.Glyph(c) == null).Distinct().ToArray();
            if (missing.Length > 0)
                issues.Add(new CampaignIssue(day, where, "the game's font does not have: " + string.Join(" ", missing), true));
        }

        private void IssueBar()
        {
            if (_error != null)
            {
                EditorGUILayout.HelpBox("The game cannot read this yet: " + _error, MessageType.Error);
                return;
            }
            int errors = _issues.Count(i => i.Error), notes = _issues.Count - errors;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(errors == 0 ? "No mistakes found" : errors == 1 ? "1 mistake" : errors + " mistakes", errors == 0 ? EditorStyles.label : EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                _showNotes = GUILayout.Toggle(_showNotes, notes == 1 ? "1 remark" : notes + " remarks", EditorStyles.toolbarButton, GUILayout.Width(90));
            }
            var shown = _issues.Where(i => i.Error || _showNotes).ToList();
            if (shown.Count == 0) return;
            using (var s = new EditorGUILayout.ScrollViewScope(_issueScroll, GUILayout.Height(Mathf.Min(110, shown.Count * 20 + 6))))
            {
                _issueScroll = s.scrollPosition;
                foreach (var issue in shown)
                    if (GUILayout.Button(new GUIContent((issue.Error ? "●  " : "○  ") + issue, "Go there"), EditorStyles.label)) GoTo(issue);
            }
        }

        private void GoTo(CampaignIssue issue)
        {
            GUI.FocusControl(null);
            _editScroll = Vector2.zero;
            if (issue.Day > 0) _day = issue.Day;
            foreach (var paper in AllPapers())
                if (paper.Day == issue.Day && paper.Title == issue.Where) { _paper = paper.Map; _tab = 2; return; }
            foreach (var (day, map, _) in AllOrders())
                if (day == issue.Day && issue.Where.Contains("Order " + IdOf(map))) { _order = map; _tab = 1; return; }
            if (issue.Where.StartsWith("Rule"))
            {
                if (_files.Days.TryGetValue(issue.Day, out var d))
                    _rule = MapGui.Maps(d, "rules").FirstOrDefault(r => issue.Where == "Rule " + MapGui.Str(r, "id")) ?? _rule;
                _ruleDay = issue.Day;
                _tab = 3;
            }
            else if (issue.Where.StartsWith("Routine")) _tab = 4;
            else if (issue.Day == 0) _tab = 5;
            else _tab = 0;
        }

        // ---- Drawing papers ---------------------------------------------------------------------

        /// <summary>A paper as it looks on the desk, as large as fits in whole pixels.</summary>
        private void Paper(string key, float width, Func<PixelCanvas> draw)
        {
            if (!_drawn.TryGetValue(key, out var texture) || texture == null)
            {
                var canvas = draw();
                texture = new Texture2D(canvas.Width, canvas.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
                canvas.WriteTo(texture);
                _drawn[key] = texture;
            }
            int scale = Mathf.Clamp(Mathf.FloorToInt(width / texture.width), 1, 3);
            var rect = GUILayoutUtility.GetRect(texture.width * scale, texture.height * scale, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
            GUILayout.Space(8);
        }

        private void ClearDrawn()
        {
            foreach (var t in _drawn.Values) if (t != null) DestroyImmediate(t);
            _drawn.Clear();
        }

        // ---- The campaign as it stands on a morning ---------------------------------------------

        private readonly Dictionary<int, CampaignState> _mornings = new Dictionary<int, CampaignState>();

        private CampaignState MorningOf(int day)
        {
            day = Mathf.Clamp(day, _data.FirstDay, _data.LastDay);
            if (_mornings.TryGetValue(day, out var state)) return state;
            state = new CampaignState(_data, 1, Own);
            state.SkipTo(new CampaignStart { Day = day });
            state.NextDay();
            return _mornings[day] = state;
        }

        private static string IdOf(Map order) => MapGui.Str(order, "id", MapGui.Str(order, "reference"));

        /// <summary>Every written order: its day (0 for the pool), its data, and its number on the day.</summary>
        private IEnumerable<(int day, Map map, int number)> AllOrders()
        {
            foreach (var day in _files.Days)
            {
                int number = 0;
                foreach (var order in MapGui.Maps(day.Value, "orders")) yield return (day.Key, order, ++number);
            }
            foreach (var order in MapGui.Maps(_files.Pool, "orders")) yield return (0, order, 1);
        }

        /// <summary>The order as it will lie on the desk, or null while it cannot be read.</summary>
        private OrderCard CardOf(int day, Map map, int number)
        {
            if (_data == null) return null;
            string id = IdOf(map);
            var written = day == 0 ? _data.Pool.FirstOrDefault(o => o.Id == id) : _data.Days.FirstOrDefault(d => d.Day == day)?.Orders.FirstOrDefault(o => o.Id == id);
            return written == null ? null : MorningOf(day == 0 ? CampaignChecks.PoolDay(_data, written) : day).Prepare(written, number);
        }

        /// <summary>After undo the objects are new ones: select the same things by name.</summary>
        private void Reselect()
        {
            string order = _order != null ? IdOf(_order) : null, rule = _rule != null ? MapGui.Str(_rule, "id") : null;
            string voice = _voice != null ? MapGui.Str(_voice, "voice") : null, template = _template != null ? MapGui.Str(_template, "id") : null;
            _order = order == null ? null : AllOrders().Select(o => o.map).FirstOrDefault(m => IdOf(m) == order);
            _rule = rule == null || !_files.Days.TryGetValue(_ruleDay, out var d) ? null : MapGui.Maps(d, "rules").FirstOrDefault(m => MapGui.Str(m, "id") == rule);
            _voice = voice == null ? null : MapGui.Maps(_files.Voices, "voices").FirstOrDefault(m => MapGui.Str(m, "voice") == voice);
            _template = template == null ? null : MapGui.Maps(_files.Routine, "templates").FirstOrDefault(m => MapGui.Str(m, "id") == template);
            string result = _result != null ? MapGui.Str(_result, "name") : null;
            _result = result == null ? null : Results().FirstOrDefault(m => MapGui.Str(m, "name") == result);
            _paper = null;
            if (!_files.Days.ContainsKey(_day)) _day = _files.Days.Keys.First();
        }

        private static bool Choice(string text, bool selected, string tip = "")
        {
            var style = selected ? EditorStyles.boldLabel : EditorStyles.label;
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), style, GUILayout.MinWidth(20), GUILayout.ExpandWidth(true));
            if (selected) EditorGUI.DrawRect(rect, new Color(0.3f, 0.5f, 0.8f, 0.3f));
            // Choosing something is not a change of the campaign.
            bool before = GUI.changed;
            bool pressed = GUI.Button(rect, new GUIContent("  " + text, tip), style);
            GUI.changed = before;
            return pressed;
        }
    }
}
