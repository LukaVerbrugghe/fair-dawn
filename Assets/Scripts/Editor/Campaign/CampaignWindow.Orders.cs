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
    /// <summary>The Orders tab: story orders and the pool, their fields, and what follows each way they end.</summary>
    public sealed partial class CampaignWindow
    {
        private Map _order;
        private readonly HashSet<string> _openOutcomes = new HashSet<string>();
        private static readonly string[] ConditionNames = { "Day is between", "Reputation is between", "An order ended", "A fact was noted" };

        private void OrderList()
        {
            foreach (var day in _files.Days)
            {
                EditorGUILayout.LabelField("Day " + day.Key, EditorStyles.boldLabel);
                foreach (var order in MapGui.Maps(day.Value, "orders")) OrderChoice(order);
                var d = day.Value;
                int n = day.Key;
                if (GUILayout.Button("Add order", EditorStyles.miniButton, GUILayout.Width(80))) _later = () => { _day = n; _order = NewOrder(d, "DAY " + n + " ORDER"); };
            }
            GUILayout.Space(6);
            EditorGUILayout.LabelField(new GUIContent("Pool", "Orders that can come on any day that meets their conditions, once per campaign."), EditorStyles.boldLabel);
            foreach (var order in MapGui.Maps(_files.Pool, "orders")) OrderChoice(order);
            if (GUILayout.Button("Add order", EditorStyles.miniButton, GUILayout.Width(80))) _later = () => _order = NewOrder(_files.Pool, "POOL ORDER");
        }

        private void OrderChoice(Map order)
        {
            if (!Choice(IdOf(order) + (MapGui.Flag(order, "forged") ? "  (forged)" : ""), order == _order)) return;
            _order = order;
            _editScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private Map NewOrder(Map owner, string name)
        {
            string id = name;
            for (int i = 2; AllOrders().Any(o => IdOf(o.map) == id); i++) id = name + " " + i;
            var order = new Map
            {
                ["id"] = id,
                ["issuer"] = "Superior",
                ["body"] = new List<object> { "Commander,", "" },
                ["target"] = new Map { ["grid"] = "E5 50 50", ["name"] = "TARGET", ["kind"] = "Soft" },
                ["aftermath"] = new Map(),
            };
            MapGui.List(owner, "orders", true).Add(order);
            return order;
        }

        private void OrderEditor()
        {
            var found = AllOrders().FirstOrDefault(o => o.map == _order);
            if (_order == null || found.map == null)
            {
                EditorGUILayout.HelpBox("Choose an order on the left, or add one.", MessageType.Info);
                return;
            }
            var owner = found.day == 0 ? _files.Pool : _files.Days[found.day];
            if (MapGui.RemoveHeader((found.day == 0 ? "Pool: " : $"Day {found.day}: ") + IdOf(_order), "this order"))
            {
                var o = _order;
                _later = () => { MapGui.List(owner, "orders").Remove(o); _order = null; };
                return;
            }
            var card = CardOf(found.day, _order, found.number);

            Name(_order);
            MapGui.Box(_order, "note", "What happens and why", "For yourself and Claude. The player never sees it.", 3);
            MapGui.Toggle(_order, "approved", "Text approved", "Tick it when the text is right.");
            var issuer = MapGui.Enum(_order, "issuer", "Sender", Voice.Superior);
            MapGui.Toggle(_order, "forged", "Forged", "It did not come from this sender. Give it a flaw below, or leave it perfect.");
            MapGui.Paragraphs(_order, "body", "The order", "Blanks: {GRID} {TARGET} {UNTIL} {REF} {OFFICER} {SHIP} {CODEWORD} {DAY}.", 6);

            GUILayout.Space(6);
            EditorGUILayout.LabelField("What the player can check", EditorStyles.boldLabel);
            MapGui.Auto(_order, "stamp", "Seal", card?.Stamp, "", Stamps.All);
            if (found.day > 0) DateField(_order, found.day);
            MapGui.Auto(_order, "reference", "Reference number", card?.Reference);
            MapGui.Auto(_order, "to", "Addressed to", card?.To);
            MapGui.Auto(_order, "signedBy", "Signed by", card?.SignedBy);
            MapGui.Auto(_order, "codeword", "Codeword", card?.Codeword);
            MapGui.Auto(_order, "permission", "Permission", card?.Permission, "The number of a Senate resolution.");
            MapGui.Clock(_order, "validUntil", "Valid until");
            MapGui.Auto(_order, "form", "Letterhead", card?.Form);
            MapGui.Auto(_order, "signature", "Closing line", card?.Signature);

            GUILayout.Space(6);
            var target = MapGui.Child(_order, "target");
            bool has = EditorGUILayout.ToggleLeft("It names a target", target != null, EditorStyles.boldLabel);
            if (has && target == null) _order["target"] = new Map { ["grid"] = "E5 50 50", ["name"] = "TARGET", ["kind"] = "Soft" };
            if (!has && target != null) _order.Remove("target");
            if (has && target != null)
            {
                MapGui.Text(target, "grid", "Position", "Like F5 80 20. Our ship lies at E4 50 50 and the gun reaches about 15 km.", true);
                MapGui.Text(target, "name", "Called", "", true);
                MapGui.Enum(target, "class", "Printed as", TargetClass.Military);
                MapGui.Enum(target, "kind", "Armour", TargetKind.Soft, "Soft: HE destroys it. Armoured: a fort that needs AP and fires back.");
                MapGui.Clock(target, "leavesAt", "Leaves at", "The target sails at this time.");
            }

            GUILayout.Space(6);
            Conditions(_order);
            GUILayout.Space(6);
            EditorGUILayout.LabelField("What follows", EditorStyles.boldLabel);
            var after = MapGui.Child(_order, "aftermath");
            if (after == null) _order["aftermath"] = after = new Map();
            foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome))) OutcomeBox(after, outcome, IdOf(_order));
            if (issuer == Voice.Superior && MapGui.Flag(_order, "forged"))
                EditorGUILayout.HelpBox("When this order is refused, Fleet Command confirms the next morning that it was forged. A letter of your own under \"Refused\" replaces that line.", MessageType.None);
        }

        /// <summary>The name conditions know the order by. Everything that waits for it follows a new name.</summary>
        private void Name(Map order)
        {
            string was = IdOf(order);
            string now = EditorGUILayout.DelayedTextField(new GUIContent("Name", "Only used here, and by conditions."), was).Trim();
            if (now == was || now.Length == 0) return;
            order["id"] = now;
            foreach (var root in _files.Days.Values.Append(_files.Voices).Append(_files.Routine).Append(_files.Pool)) Rename(root, was, now);
        }

        private static void Rename(object node, string was, string now)
        {
            if (node is List<object> list) foreach (var item in list) Rename(item, was, now);
            if (!(node is Map map)) return;
            if (map.TryGetValue("order", out var o) && o is string s && s == was) map["order"] = now;
            foreach (var value in map.Values.ToList()) Rename(value, was, now);
        }

        private static void DateField(Map order, int day)
        {
            int was = (int)MapGui.Num(order, "day", day);
            int now = EditorGUILayout.IntField(new GUIContent("Date: day", "Another day than today is a flaw."), was);
            if (now == was) return;
            if (now == day) order.Remove("day");
            else order["day"] = (double)now;
        }

        // ---- What follows -----------------------------------------------------------------------

        private void OutcomeBox(Map after, OrderOutcome outcome, string path)
        {
            string key = outcome.ToString();
            var a = MapGui.Child(after, key);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool open = Fold(path + key, OutcomeName(outcome) + (a == null ? "   nothing" : "   " + Summary(a)));
                if (!open) return;
                if (a == null)
                {
                    if (GUILayout.Button("Let something follow", GUILayout.Width(150))) _later = () => after[key] = new Map { ["reputation"] = new Map() };
                    return;
                }
                Aftermath(a);
                if (GUILayout.Button("Nothing follows", EditorStyles.miniButton, GUILayout.Width(110))
                    && EditorUtility.DisplayDialog("Nothing follows", $"Remove everything that follows \"{OutcomeName(outcome)}\"?", "Remove", "Keep"))
                    _later = () => after.Remove(key);
            }
        }

        private bool Fold(string key, string title)
        {
            bool was = _openOutcomes.Contains(key);
            bool before = GUI.changed;
            bool now = EditorGUILayout.Foldout(was, title, true);
            GUI.changed = before;
            if (now != was) { if (now) _openOutcomes.Add(key); else _openOutcomes.Remove(key); }
            return now;
        }

        private static string Summary(Map a)
        {
            var parts = new List<string>();
            var rep = MapGui.Child(a, "reputation");
            if (rep != null) foreach (var pair in rep) if (pair.Value is double d && d != 0) parts.Add($"{pair.Key} {(d > 0 ? "+" : "")}{d}");
            if (MapGui.Child(a, "newspaper") != null) parts.Add("newspaper");
            int letters = MapGui.List(a, "letters").Count;
            if (letters > 0) parts.Add(letters == 1 ? "letter" : letters + " letters");
            return string.Join(", ", parts);
        }

        /// <summary>Reputation, facts, a newspaper and letters.</summary>
        private void Aftermath(Map a)
        {
            var rep = MapGui.Child(a, "reputation");
            if (rep == null) a["reputation"] = rep = new Map();
            foreach (Voice voice in Enum.GetValues(typeof(Voice)))
            {
                if (voice == Voice.Court) continue;
                int was = (int)MapGui.Num(rep, voice.ToString());
                int now = EditorGUILayout.IntSlider(voice.ToString(), was, -50, 50);
                if (now == was) continue;
                if (now == 0) rep.Remove(voice.ToString());
                else rep[voice.ToString()] = (double)now;
            }
            string flagsWas = string.Join(", ", MapGui.List(a, "flags").OfType<string>());
            string flags = EditorGUILayout.DelayedTextField(new GUIContent("Note the facts", "Names that later conditions can wait for, with commas between them."), flagsWas);
            if (flags != flagsWas)
            {
                var list = flags.Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).Select(f => (object)f).ToList();
                if (list.Count == 0) a.Remove("flags");
                else a["flags"] = list;
            }

            var paper = MapGui.Child(a, "newspaper");
            bool has = EditorGUILayout.ToggleLeft("Newspaper the next morning", paper != null);
            if (has && paper == null) a["newspaper"] = paper = new Map { ["headline"] = "" };
            if (!has && paper != null) { a.Remove("newspaper"); paper = null; }
            if (paper != null) NewspaperFields(paper);
            foreach (var letter in MapGui.Maps(a, "letters").ToList())
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (MapGui.RemoveHeader("Letter the next morning", "this letter")) { var l = letter; _later = () => MapGui.List(a, "letters").Remove(l); }
                    LetterFields(letter);
                    if (GUILayout.Button("Show on paper", EditorStyles.miniButton, GUILayout.Width(100))) { _paper = letter; _tab = 2; }
                }
            if (GUILayout.Button("Add a letter", EditorStyles.miniButton, GUILayout.Width(100)))
                _later = () => MapGui.List(a, "letters", true).Add(NewLetter());
        }

        // ---- Conditions -------------------------------------------------------------------------

        private void Conditions(Map owner)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent("Only appears when", "Without conditions it always appears. With several, all must hold."), EditorStyles.boldLabel);
                if (GUILayout.Button("Add condition", EditorStyles.miniButton, GUILayout.Width(100)))
                    _later = () => MapGui.List(owner, "when", true).Add(new Map { ["kind"] = "Day", ["from"] = (double)_day });
            }
            foreach (var c in MapGui.Maps(owner, "when").ToList())
                using (new EditorGUILayout.HorizontalScope())
                {
                    Enum.TryParse(MapGui.Str(c, "kind"), true, out ConditionKind kind);
                    var next = (ConditionKind)EditorGUILayout.Popup((int)kind, ConditionNames, GUILayout.Width(140));
                    if (next != kind)
                    {
                        c.Clear();
                        c["kind"] = next.ToString();
                        if (next == ConditionKind.Reputation) c["voice"] = "Empress";
                        if (next == ConditionKind.Outcome) { c["order"] = AllOrders().Select(o => IdOf(o.map)).FirstOrDefault() ?? ""; c["outcome"] = "Destroyed"; }
                        if (next == ConditionKind.Flag) c["flag"] = "";
                    }
                    else if (kind == ConditionKind.Day || kind == ConditionKind.Reputation)
                    {
                        if (kind == ConditionKind.Reputation) Pick(c, "voice", Enum.GetNames(typeof(Voice)), 80);
                        Bound(c, "from");
                        GUILayout.Label("and", GUILayout.Width(26));
                        Bound(c, "to");
                    }
                    else if (kind == ConditionKind.Outcome)
                    {
                        Pick(c, "order", AllOrders().Select(o => IdOf(o.map)).ToArray(), 130);
                        Pick(c, "outcome", Enum.GetNames(typeof(OrderOutcome)), 90);
                    }
                    else if (_data != null)
                    {
                        Pick(c, "flag", CampaignChecks.Flags(_data).OrderBy(f => f).ToArray(), 160);
                    }
                    bool not = MapGui.Flag(c, "not");
                    if (GUILayout.Toggle(not, new GUIContent("not", "The opposite"), GUILayout.Width(40)) != not) { if (not) c.Remove("not"); else c["not"] = true; }
                    if (GUILayout.Button("x", EditorStyles.miniButton, GUILayout.Width(22)))
                    {
                        var gone = c;
                        _later = () => { var list = MapGui.List(owner, "when"); list.Remove(gone); if (list.Count == 0) owner.Remove("when"); };
                    }
                    GUILayout.FlexibleSpace();
                }
        }

        /// <summary>One side of a range; empty is no limit.</summary>
        private static void Bound(Map c, string key)
        {
            string was = c.ContainsKey(key) ? MapGui.Num(c, key).ToString("0") : "";
            string now = EditorGUILayout.DelayedTextField(was, GUILayout.Width(44));
            if (now == was) return;
            if (int.TryParse(now, out int n)) c[key] = (double)n;
            else c.Remove(key);
        }

        private static void Pick(Map c, string key, string[] choices, float width)
        {
            int at = Array.IndexOf(choices, MapGui.Str(c, key));
            int next = EditorGUILayout.Popup(at, choices, GUILayout.Width(width));
            if (next != at && next >= 0) c[key] = choices[next];
        }

        private void OrderPreview(float width)
        {
            var found = AllOrders().FirstOrDefault(o => o.map == _order);
            if (_order == null || found.map == null) return;
            var card = CardOf(found.day, _order, found.number);
            if (card == null) return;
            int day = found.day > 0 ? found.day : CampaignChecks.PoolDay(_data, card);
            Verdict(found.day > 0 ? "Day " + day : $"On day {day}, the first it can come", card, MorningOf(day));
            Paper("order" + card.Id, width, () => DocumentArt.Order(card));
        }
    }
}
