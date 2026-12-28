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
    /// <summary>The Papers tab: every letter and newspaper of the campaign in one list, wherever it belongs.</summary>
    public sealed partial class CampaignWindow
    {
        /// <summary>One letter or newspaper, and where it lives in the files.</summary>
        private sealed class PaperRef
        {
            public Map Map;
            public int Day;                // the day of its order or morning; 0 for pool, voices and routine
            public int Printed;            // the morning the player reads it
            public string Title;           // the same words the checks use, so a mistake can open its paper
            public string Group;
            public bool News;
            public Func<OrderCard> Order;  // the order it is about, for the blanks
            public Action Remove;
        }

        private Map _paper;
        private bool _onlyDrafts;

        private IEnumerable<PaperRef> AllPapers()
        {
            foreach (var pair in _files.Days)
            {
                int day = pair.Key;
                var map = pair.Value;
                foreach (var letter in MapGui.Maps(map, "morning"))
                    yield return new PaperRef { Map = letter, Day = day, Printed = day, Group = "Day " + day, Title = "Letter from " + MapGui.Str(letter, "from"), Remove = () => MapGui.List(map, "morning").Remove(letter) };
                foreach (var news in MapGui.Maps(map, "newspapers"))
                    yield return new PaperRef { Map = news, Day = day, Printed = day, Group = "Day " + day, Title = "Newspaper", News = true, Remove = () => MapGui.List(map, "newspapers").Remove(news) };
            }
            foreach (var (day, order, number) in AllOrders())
            {
                var after = MapGui.Child(order, "aftermath");
                if (after == null) continue;
                string where = (day == 0 ? "Pool, " : "") + "Order " + IdOf(order);
                foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
                {
                    var a = MapGui.Child(after, outcome.ToString());
                    if (a == null) continue;
                    string group = $"After {IdOf(order)}: {outcome.ToString().ToLowerInvariant()}";
                    foreach (var p in Following(a, day, day == 0 ? 0 : day + 1, where, group, () => CardOf(day, order, number))) yield return p;
                }
            }
            foreach (var voice in MapGui.Maps(_files.Voices, "voices"))
                foreach (var level in MapGui.Maps(voice, "levels"))
                {
                    var letter = MapGui.Child(level, "letter");
                    if (letter != null)
                        yield return new PaperRef { Map = letter, Group = "Reputation", Title = $"{MapGui.Str(voice, "voice")}, {MapGui.Str(level, "name")}", Remove = () => level.Remove("letter") };
                }
            foreach (var result in Results())
                foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
                    foreach (var a in MapGui.Maps(result, outcome.ToString()))
                        foreach (var p in Following(a, 0, 0, "Routine result " + MapGui.Str(result, "name"), "Routine", ExampleOrder)) yield return p;
        }

        private static IEnumerable<PaperRef> Following(Map a, int day, int printed, string where, string group, Func<OrderCard> order)
        {
            var news = MapGui.Child(a, "newspaper");
            if (news != null) yield return new PaperRef { Map = news, Day = day, Printed = printed, Group = group, Title = where + ", newspaper", News = true, Order = order, Remove = () => a.Remove("newspaper") };
            foreach (var letter in MapGui.Maps(a, "letters"))
                yield return new PaperRef { Map = letter, Day = day, Printed = printed, Group = group, Title = where + ", letter from " + MapGui.Str(letter, "from"), Order = order, Remove = () => MapGui.List(a, "letters").Remove(letter) };
        }

        /// <summary>The paper as it prints, or null while the files cannot be read.</summary>
        private object DocumentOf(PaperRef paper, out int day)
        {
            day = 0;
            if (_data == null) return null;
            day = Mathf.Clamp(paper.Printed > 0 ? paper.Printed : _data.Routine != null ? _data.Routine.StartDay : _data.FirstDay, _data.FirstDay, _data.LastDay);
            var state = MorningOf(day);
            var order = paper.Order?.Invoke();
            if (paper.News)
                return new Newspaper
                {
                    Masthead = MapGui.Str(paper.Map, "masthead", new Newspaper().Masthead),
                    Day = day,
                    Headline = state.Fill(MapGui.Str(paper.Map, "headline"), order),
                    Line = state.Fill(MapGui.Str(paper.Map, "line"), order),
                };
            return state.Ready(LetterOf(paper.Map), order);
        }

        private static Letter LetterOf(Map map)
        {
            string Own(string key) => map.ContainsKey(key) ? MapGui.Str(map, key) : null;
            Enum.TryParse(MapGui.Str(map, "from"), true, out Voice from);
            var letter = new Letter { From = from, Form = Own("form"), Signature = Own("signature"), Stamp = Own("stamp"), Heading = MapGui.Str(map, "heading") };
            letter.Body.AddRange(MapGui.List(map, "body").OfType<string>().Where(s => !string.IsNullOrWhiteSpace(s)));
            return letter;
        }

        private void PaperList()
        {
            var papers = AllPapers().ToList();
            int drafts = papers.Count(p => !MapGui.Flag(p.Map, "approved"));
            _onlyDrafts = EditorGUILayout.ToggleLeft($"Only drafts ({drafts} of {papers.Count})", _onlyDrafts);
            string group = null;
            foreach (var paper in papers)
            {
                bool approved = MapGui.Flag(paper.Map, "approved");
                if (_onlyDrafts && approved && paper.Map != _paper) continue;
                if (paper.Group != group) EditorGUILayout.LabelField(group = paper.Group, EditorStyles.boldLabel);
                string name = paper.News ? "Newspaper: " + MapGui.Str(paper.Map, "headline") : MapGui.Str(paper.Map, "from") + ": " + MapGui.Str(paper.Map, "heading", "(no heading)");
                if (!Choice((approved ? "✓ " : "") + name, paper.Map == _paper, paper.Title)) continue;
                _paper = paper.Map;
                _editScroll = Vector2.zero;
                GUI.FocusControl(null);
            }
            GUILayout.Space(8);
            if (!_files.Days.TryGetValue(_day, out var day)) return;
            if (GUILayout.Button($"Add a letter on day {_day}")) _later = () => _paper = NewPaper(day, "morning");
            if (GUILayout.Button($"Add a newspaper on day {_day}")) _later = () => _paper = NewPaper(day, "newspapers");
        }

        private void PaperEditor()
        {
            var paper = AllPapers().FirstOrDefault(p => p.Map == _paper);
            if (paper == null)
            {
                EditorGUILayout.HelpBox("Choose a paper on the left. Letters that follow an order are added on the Orders tab.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField(paper.Group, EditorStyles.miniLabel);
            if (MapGui.RemoveHeader(paper.Title, "this paper"))
            {
                _later = () => { paper.Remove(); _paper = null; };
                return;
            }
            if (paper.News) NewspaperFields(paper.Map);
            else LetterFields(paper.Map);
        }

        private void PaperPreview(float width)
        {
            var paper = AllPapers().FirstOrDefault(p => p.Map == _paper);
            if (paper == null) return;
            var document = DocumentOf(paper, out int day);
            EditorGUILayout.LabelField(paper.Printed > 0 ? $"As the player reads it on day {day}" : $"As it would look on day {day}");
            Paper("paper", width, () => DocumentArt.Draw(document, null, day));
        }

        private void LetterFields(Map letter)
        {
            MapGui.Box(letter, "note", "What it should do", "For yourself and Claude. The player never sees it.");
            MapGui.Toggle(letter, "approved", "Text approved", "Tick it when the text is right.");
            var from = MapGui.Enum(letter, "from", "From", Voice.Superior);
            MapGui.Text(letter, "heading", "Heading");
            MapGui.Paragraphs(letter, "body", "Text", "", 8);
            var profile = _data?.Voices[from];
            MapGui.Auto(letter, "form", "Letterhead", profile?.Form);
            MapGui.Auto(letter, "signature", "Closing line", profile?.Signature);
            MapGui.Auto(letter, "stamp", "Seal", profile?.Seal, "", Stamps.All);
            Conditions(letter);
        }

        private void NewspaperFields(Map news)
        {
            MapGui.Box(news, "note", "What it should do", "For yourself and Claude. The player never sees it.");
            MapGui.Toggle(news, "approved", "Text approved", "Tick it when the text is right.");
            MapGui.Text(news, "headline", "Headline", "", true);
            MapGui.Text(news, "line", "Line below it");
            MapGui.Auto(news, "masthead", "Name of the paper", new Newspaper().Masthead);
            Conditions(news);
        }

        private static Map NewLetter() => new Map { ["from"] = "Superior", ["heading"] = "", ["body"] = new List<object> { "" } };

        private static Map NewPaper(Map day, string key)
        {
            var paper = key == "newspapers" ? new Map { ["headline"] = "" } : NewLetter();
            MapGui.List(day, key, true).Add(paper);
            return paper;
        }
    }
}
