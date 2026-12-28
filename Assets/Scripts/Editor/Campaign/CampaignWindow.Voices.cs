using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.Desk;
using FairDawn.Simulation.Campaign;
using UnityEditor;
using UnityEngine;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace FairDawn.Editor
{
    /// <summary>The Voices tab (how each voice writes and when its opinion tips over) and the Test tab.</summary>
    public sealed partial class CampaignWindow
    {
        private Map _voice;
        private int _quietExample;
        private int _campaigns = 500;
        private readonly TrialPlayer _player = new TrialPlayer();
        private TrialResult _trial;

        private void VoiceList()
        {
            if (Choice("Everyone", _voice == null)) SelectVoice(null);
            GUILayout.Space(6);
            foreach (var voice in MapGui.Maps(_files.Voices, "voices")) if (Choice(MapGui.Str(voice, "voice"), voice == _voice)) SelectVoice(voice);
        }

        private void SelectVoice(Map voice)
        {
            _voice = voice;
            _editScroll = _previewScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private void VoiceEditor()
        {
            if (_voice == null)
            {
                EditorGUILayout.LabelField("Everyone", EditorStyles.largeLabel);
                MapGui.Number(_files.Voices, "quietFrom", "Writes from", 5, "A voice writes a quiet message when its opinion moved at least this much in one day.");
                MapGui.Lines(_files.Voices, "forgeryConfirmed", "When a forged order was refused", "Fleet Command says one of these the next morning. {REF} is the order.", 10);
                return;
            }
            EditorGUILayout.LabelField(MapGui.Str(_voice, "voice"), EditorStyles.largeLabel);
            MapGui.Box(_voice, "note", "Who this is", "For yourself and Claude.");
            MapGui.Text(_voice, "form", "Letterhead", "", true);
            MapGui.Text(_voice, "signature", "Closing line", "", true);
            var seals = new[] { "(none)" }.Concat(Stamps.All).ToArray();
            int at = Math.Max(0, Array.IndexOf(seals, MapGui.Str(_voice, "seal")));
            int next = EditorGUILayout.Popup(new GUIContent("Seal", "A rule about this voice's seal goes before this."), at, seals);
            if (next != at) _voice["seal"] = next == 0 ? "" : seals[next];

            GUILayout.Space(8);
            EditorGUILayout.LabelField(new GUIContent("When its opinion tips over", "Below 0 on the way down, above 0 on the way up. One level a day at most, so a warning always comes first."), EditorStyles.boldLabel);
            foreach (var level in MapGui.Maps(_voice, "levels").ToList())
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (MapGui.RemoveHeader($"{MapGui.Str(level, "name")} at {MapGui.Num(level, "at"):0}", "this level")) { var l = level; _later = () => MapGui.List(_voice, "levels").Remove(l); }
                    MapGui.Text(level, "name", "Name", $"Conditions can wait for the fact {MapGui.Str(_voice, "voice")}.{MapGui.Str(level, "name")}.", true);
                    int was = (int)MapGui.Num(level, "at");
                    int now = EditorGUILayout.IntSlider("At reputation", was, -100, 100);
                    if (now != was) level["at"] = (double)now;
                    MapGui.Toggle(level, "ends", "Ends the campaign");
                    var letter = MapGui.Child(level, "letter");
                    bool has = EditorGUILayout.Toggle("Writes a letter", letter != null);
                    if (has && letter == null) { var made = NewLetter(); made["from"] = MapGui.Str(_voice, "voice"); level["letter"] = made; }
                    if (!has && letter != null) level.Remove("letter");
                    if (has && letter != null && Fold("level" + MapGui.Str(_voice, "voice") + MapGui.Str(level, "name"), "The letter")) LetterFields(letter);
                }
            if (GUILayout.Button("Add a level", EditorStyles.miniButton, GUILayout.Width(100)))
                _later = () => MapGui.List(_voice, "levels", true).Add(new Map { ["name"] = "New", ["at"] = -30.0 });

            GUILayout.Space(8);
            EditorGUILayout.LabelField("Quiet morning messages", EditorStyles.boldLabel);
            MapGui.Lines(_voice, "pleased", "After a day that pleased them", "Without any, this voice only writes when something specific happened.", 8);
            MapGui.Lines(_voice, "displeased", "After a day that displeased them", "", 8);
        }

        private void VoicePreview(float width)
        {
            int day = _data.Routine != null ? _data.Routine.StartDay : _data.FirstDay;
            var state = MorningOf(day);
            if (_voice == null)
            {
                Quiet("confirm", Voice.Superior, _data.Voices.ForgeryConfirmed, state, width, ExampleOrder());
                return;
            }
            Enum.TryParse(MapGui.Str(_voice, "voice"), out Voice voice);
            var profile = _data.Voices[voice];
            foreach (var level in profile.Levels.Where(l => l.Letter != null))
            {
                EditorGUILayout.LabelField($"{level.Name}, at {level.At:0}{(level.Ends ? ": the campaign ends" : "")}", EditorStyles.boldLabel);
                Paper($"level{voice}{level.Name}{level.At}", width, () => DocumentArt.LetterPaper(state.Ready(level.Letter, null)));
            }
            Quiet("quiet" + voice, voice, profile.Pleased.Concat(profile.Displeased).ToList(), state, width, null);
        }

        private void Quiet(string key, Voice voice, List<string> lines, CampaignState state, float width, OrderCard order)
        {
            if (lines.Count == 0) return;
            int i = _quietExample % lines.Count;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Short message {i + 1} of {lines.Count}", EditorStyles.boldLabel);
                if (GUILayout.Button("Next", EditorStyles.miniButton, GUILayout.Width(50))) _quietExample++;
            }
            Paper(key + i, width, () =>
            {
                var letter = new Letter { From = voice };
                letter.Body.Add(lines[i]);
                return DocumentArt.LetterPaper(state.Ready(letter, order));
            });
        }

        // ---- Test -------------------------------------------------------------------------------

        private void TestEditor()
        {
            EditorGUILayout.LabelField("Play many campaigns at once", EditorStyles.largeLabel);
            EditorGUILayout.LabelField("A pretend player goes through the whole campaign, again and again. It shows what players will meet, and whether every order the game writes is fair.", MapGui.Wrapped);
            _campaigns = EditorGUILayout.IntSlider("Campaigns", _campaigns, 50, 2000);
            _player.Careful = EditorGUILayout.IntSlider(new GUIContent("Sees a flaw (%)", "How often the player notices that an order breaks a rule."), (int)Math.Round(_player.Careful * 100), 0, 100) / 100.0;
            _player.Obedient = EditorGUILayout.IntSlider(new GUIContent("Obeys (%)", "How often the player accepts an order that looks right."), (int)Math.Round(_player.Obedient * 100), 0, 100) / 100.0;
            _player.Accurate = EditorGUILayout.IntSlider(new GUIContent("Hits (%)", "How often an accepted target is destroyed."), (int)Math.Round(_player.Accurate * 100), 0, 100) / 100.0;
            using (new EditorGUI.DisabledScope(_error != null || _data == null))
                if (GUILayout.Button("Run", GUILayout.Width(120), GUILayout.Height(26))) _later = () => _trial = CampaignTrials.Run(_data, Own, _campaigns, _player);
            if (_trial == null) return;

            var t = _trial;
            GUILayout.Space(8);
            if (t.Unfair > 0) EditorGUILayout.HelpBox($"{t.Unfair} routine orders contradict the rulebook. This is a mistake in the game: tell Claude.", MessageType.Error);
            else EditorGUILayout.HelpBox($"All {t.RoutineOrders} routine orders were fair: a real one never broke a rule, a forged one always did.", MessageType.Info);
            Row("Forged routine orders", t.Forged, t.RoutineOrders);
            Row("Ended before the last day", t.EndedEarly, t.Campaigns);
            EditorGUILayout.LabelField("Letters a day", t.LettersPerDay.ToString("0.0"));
            Table("Orders on a day", t.DaysByOrders.ToDictionary(p => p.Key + (p.Key == 1 ? " order" : " orders"), p => p.Value), t.DaysByOrders.Values.Sum());
            Table("Forged routine orders on a day", t.DaysByForgeries.ToDictionary(p => p.Key.ToString(), p => p.Value), t.DaysByForgeries.Values.Sum());
            Table("What gives a forged order away", t.Flaws.ToDictionary(p => Enum.TryParse(p.Key, out RuleKind k) ? FlawName(k) : p.Key, p => p.Value), t.Forged);
            Table("What the target really was", t.Truths, t.Forged);
            Table("Written orders, in how many campaigns", t.Written, t.Campaigns);
            Table("Reputation levels, in how many campaigns", t.Levels, t.Campaigns);
            GUILayout.Space(6);
            EditorGUILayout.LabelField("Average reputation at the end", EditorStyles.boldLabel);
            foreach (var pair in t.AverageReputation) EditorGUILayout.LabelField(pair.Key.ToString(), pair.Value.ToString("0"));
        }

        private static string FlawName(RuleKind kind) => kind switch
        {
            RuleKind.DateIsToday => "Wrong date",
            RuleKind.StampIs => "Wrong seal",
            RuleKind.SenderIs => "Wrong letterhead",
            RuleKind.ReferenceMatches => "Wrong reference number",
            RuleKind.AddressedTo => "Addressed to someone else",
            RuleKind.SignedBy => "Unknown officer",
            RuleKind.CodewordIsToday => "Wrong codeword",
            RuleKind.NotInZone => "Forbidden zone",
            RuleKind.PermissionNeeded => "Missing or false permission",
            RuleKind.NotExpired => "No longer valid",
            _ => "Something that does not belong",
        };

        private static void Table(string title, IDictionary<string, int> counts, int of)
        {
            GUILayout.Space(6);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            foreach (var pair in counts) Row(pair.Key, pair.Value, of);
        }

        private static void Row(string name, int count, int of)
        {
            float share = of > 0 ? (float)count / of : 0;
            var rect = EditorGUILayout.GetControlRect(false, 16);
            GUI.Label(new Rect(rect.x, rect.y, 220, 16), name);
            var bar = new Rect(rect.x + 225, rect.y + 3, Mathf.Max(60, Mathf.Min(260, rect.width - 350)), 10);
            EditorGUI.DrawRect(bar, new Color(0.5f, 0.5f, 0.5f, 0.25f));
            EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(share), bar.height), new Color(0.35f, 0.6f, 0.85f));
            GUI.Label(new Rect(bar.xMax + 8, rect.y, 110, 16), $"{share * 100:0}%  ({count})");
        }
    }
}
