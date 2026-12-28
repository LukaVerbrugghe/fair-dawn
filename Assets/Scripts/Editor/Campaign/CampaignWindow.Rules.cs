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
    /// <summary>The Rules tab: when each rule comes, changes and ends, and the book as the player reads it.</summary>
    public sealed partial class CampaignWindow
    {
        private static readonly string[] Fields = { "SEAL", "TARGET", "REFERENCE", "CODEWORD" };
        private Map _rule;
        private int _ruleDay;

        private static string KindName(RuleKind kind) => kind switch
        {
            RuleKind.Note => "Advice (nothing to check)",
            RuleKind.DateIsToday => "The date is today",
            RuleKind.StampIs => "It has this seal",
            RuleKind.SenderIs => "The letterhead is on a list",
            RuleKind.ReferenceMatches => "The reference fits the date",
            RuleKind.AddressedTo => "It is addressed to",
            RuleKind.SignedBy => "The officer is on a list",
            RuleKind.CodewordIsToday => "It has today's codeword",
            RuleKind.NotInZone => "The target is outside zones",
            RuleKind.PermissionNeeded => "A target needs permission",
            RuleKind.NotExpired => "It is still valid",
            _ => "It must not have",
        };

        private void RuleList()
        {
            foreach (var pair in _files.Days)
            {
                var day = pair.Value;
                int n = pair.Key;
                EditorGUILayout.LabelField("Day " + n, EditorStyles.boldLabel);
                foreach (var rule in MapGui.Maps(day, "rules"))
                {
                    string id = MapGui.Str(rule, "id");
                    bool changes = _files.Days.Where(d => d.Key < n).Any(d => MapGui.Maps(d.Value, "rules").Any(r => MapGui.Str(r, "id") == id));
                    if (Choice((changes ? "changes " : "") + id, rule == _rule))
                    {
                        _rule = rule;
                        _ruleDay = _day = n;
                        _editScroll = Vector2.zero;
                        GUI.FocusControl(null);
                    }
                }
                foreach (var id in MapGui.List(day, "withdraw").OfType<string>().ToList())
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label("  ends " + id);
                        if (GUILayout.Button(new GUIContent("x", "Let the rule go on"), EditorStyles.miniButton, GUILayout.Width(22)))
                            _later = () => { var list = MapGui.List(day, "withdraw"); list.Remove(id); if (list.Count == 0) day.Remove("withdraw"); };
                    }
                if (GUILayout.Button("Add rule", EditorStyles.miniButton, GUILayout.Width(80)))
                    _later = () => { _rule = NewRule(day); _ruleDay = _day = n; };
            }
        }

        private Map NewRule(Map day)
        {
            var ids = _files.Days.Values.SelectMany(d => MapGui.Maps(d, "rules")).Select(r => MapGui.Str(r, "id")).ToList();
            string id = "rule";
            for (int i = 2; ids.Contains(id); i++) id = "rule" + i;
            var rule = new Map { ["id"] = id, ["kind"] = "Note", ["text"] = new List<object> { "" } };
            MapGui.List(day, "rules", true).Add(rule);
            return rule;
        }

        private void RuleEditor()
        {
            if (_rule == null || !_files.Days.TryGetValue(_ruleDay, out var day) || !MapGui.List(day, "rules").Contains(_rule))
            {
                EditorGUILayout.HelpBox("Choose a rule on the left, or add one.", MessageType.Info);
                return;
            }
            string id = MapGui.Str(_rule, "id");
            if (MapGui.RemoveHeader($"Day {_ruleDay}: {id}", "this rule"))
            {
                var r = _rule;
                _later = () => { MapGui.List(day, "rules").Remove(r); _rule = null; };
                return;
            }
            RuleName(id);
            MapGui.Box(_rule, "note", "Why it comes", "For yourself and Claude. The player never sees it.");

            var senders = new[] { "every sender" }.Concat(Enum.GetNames(typeof(Voice))).ToArray();
            int at = Math.Max(0, Array.IndexOf(senders, MapGui.Str(_rule, "for")));
            int next = EditorGUILayout.Popup(new GUIContent("For papers from"), at, senders);
            if (next != at) { if (next == 0) _rule.Remove("for"); else _rule["for"] = senders[next]; }

            var was = MapGui.Str(_rule, "kind");
            var kind = MapGui.Enum(_rule, "kind", "What it checks", RuleKind.Note, "", KindName);
            if (was != MapGui.Str(_rule, "kind")) { _rule.Remove("value"); _rule.Remove("values"); StartValue(kind); }
            switch (kind)
            {
                case RuleKind.StampIs: Popup("Seal", Stamps.All); break;
                case RuleKind.MustNotHave: Popup("Must not have", Fields); break;
                case RuleKind.ReferenceMatches: MapGui.Text(_rule, "value", "Starts with", "Then the two digits of the date follow, and two more.", true); break;
                case RuleKind.AddressedTo: MapGui.Text(_rule, "value", "Addressed to", "", true); break;
                case RuleKind.SenderIs: MapGui.Lines(_rule, "values", "Letterheads", "The book prints this list by itself."); break;
                case RuleKind.SignedBy: MapGui.Lines(_rule, "values", "Officers", "The book prints this list by itself."); break;
                case RuleKind.NotInZone: MapGui.Lines(_rule, "values", "Forbidden squares", "Big squares like F5. The book prints this list by itself."); break;
                case RuleKind.PermissionNeeded:
                    Popup("Kind of target", Enum.GetNames(typeof(TargetClass)));
                    MapGui.Lines(_rule, "values", "Valid permissions", "The book prints this list by itself.");
                    break;
            }
            MapGui.Paragraphs(_rule, "text", "As the book says it", "", 4);

            GUILayout.Space(8);
            bool temporary = _rule.ContainsKey("revoked");
            using (new EditorGUILayout.HorizontalScope())
            {
                bool now = EditorGUILayout.ToggleLeft(new GUIContent("Temporary: ends by itself on day", "The book strikes it out that morning."), temporary);
                if (now && !temporary) _rule["revoked"] = (double)(_ruleDay + 2);
                if (!now && temporary) _rule.Remove("revoked");
                if (now && temporary) _rule["revoked"] = (double)EditorGUILayout.IntField((int)MapGui.Num(_rule, "revoked"), GUILayout.Width(50));
            }
            Later(id);
        }

        /// <summary>Change or end this rule on a later day.</summary>
        private void Later(string id)
        {
            var later = _files.Days.Keys.Where(d => d > _ruleDay).ToArray();
            if (later.Length == 0) return;
            GUILayout.Space(8);
            EditorGUILayout.LabelField("Later in the story", EditorStyles.boldLabel);
            _laterDay = EditorGUILayout.IntPopup("On day", later.Contains(_laterDay) ? _laterDay : later[0], later.Select(d => d.ToString()).ToArray(), later);
            var day = _files.Days[_laterDay];
            int n = _laterDay;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Change it", "Makes a new version for that day. The old one stays in the book, struck out.")))
                {
                    var copy = (Map)Simulation.Data.JsonWriter.Copy(_rule);
                    copy.Remove("revoked");
                    _later = () => { MapGui.List(day, "rules", true).Add(copy); _rule = copy; _ruleDay = _day = n; };
                }
                if (GUILayout.Button(new GUIContent("End it", "The rule no longer holds from that morning.")) && !MapGui.List(day, "withdraw").Contains(id))
                    _later = () => MapGui.List(day, "withdraw", true).Add(id);
            }
        }

        private int _laterDay;

        /// <summary>The name ties a rule to its later versions, so they all follow a new name.</summary>
        private void RuleName(string was)
        {
            string now = EditorGUILayout.DelayedTextField(new GUIContent("Name", "Only used here. Later versions and endings follow a new name."), was).Trim();
            if (now == was || now.Length == 0) return;
            foreach (var day in _files.Days.Values)
            {
                foreach (var rule in MapGui.Maps(day, "rules").Where(r => MapGui.Str(r, "id") == was)) rule["id"] = now;
                var ends = MapGui.List(day, "withdraw");
                for (int i = 0; i < ends.Count; i++) if (ends[i] as string == was) ends[i] = now;
            }
        }

        private void StartValue(RuleKind kind)
        {
            if (kind == RuleKind.StampIs) _rule["value"] = Stamps.AnchorStar;
            if (kind == RuleKind.MustNotHave) _rule["value"] = Fields[0];
            if (kind == RuleKind.PermissionNeeded) _rule["value"] = TargetClass.Merchant.ToString();
            if (kind == RuleKind.ReferenceMatches) _rule["value"] = MapGui.Str(_files.Routine, "referencePrefix", "FC-S");
            if (kind == RuleKind.AddressedTo) _rule["value"] = MapGui.Str(_files.Routine, "ship", "IBS 43-B");
        }

        private void Popup(string label, string[] choices)
        {
            int at = Array.IndexOf(choices, MapGui.Str(_rule, "value"));
            int next = EditorGUILayout.Popup(label, at, choices);
            if (next != at) _rule["value"] = choices[next];
        }

        private void RulePreview(float width)
        {
            int day = EditorGUILayout.IntSlider("The book on day", Mathf.Clamp(_day, _data.FirstDay, _data.LastDay), _data.FirstDay, _data.LastDay);
            _day = day;
            var book = MorningOf(day).Rulebook;
            for (int i = 0; i < DocumentArt.PageCount(book, day); i++)
            {
                int page = i;
                Paper($"book{day}.{page}", width, () => DocumentArt.Book(book, day, page));
            }
        }
    }
}
