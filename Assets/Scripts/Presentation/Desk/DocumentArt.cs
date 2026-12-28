using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Campaign;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// Placeholder art for the papers on the desk, built from reusable parts as the GDD asks
    /// (letterhead, fields, body, signature, seal): plain intercom slips, order cards, letters,
    /// the morning paper and the rulebook. Each returns a canvas the size of the paper.
    /// </summary>
    public static class DocumentArt
    {
        public const int LineHeight = 7;
        private const int Margin = 4;

        public static readonly Color32 StampInk = new Color32(150, 40, 40, 255);
        public static readonly Color32 AcceptInk = new Color32(40, 110, 60, 255);
        private static readonly Color32 SenateInk = new Color32(44, 66, 130, 255);
        private static readonly Color32 GoldInk = new Color32(158, 108, 20, 255);
        private static readonly Color32 CourtInk = new Color32(24, 22, 26, 255);
        private static readonly Color32 EmpressPaper = new Color32(214, 204, 186, 255);
        private static readonly Color32 AuroraPaper = new Color32(226, 230, 230, 255);

        /// <summary>The tallest a paper may be to be read whole on the desk.</summary>
        public const int MaxHeight = 250;

        private const int ParagraphGap = 3;

        /// <summary>Draw whatever the item carries: its formal document, or the plain message.</summary>
        public static PixelCanvas Draw(object document, IntercomMessage message, int today, int page = 0)
        {
            switch (document)
            {
                case OrderCard order: return Order(order);
                case Letter letter: return LetterPaper(letter);
                case Newspaper paper: return Paper(paper);
                case Rulebook book: return Book(book, today, page);
            }
            return Slip(message);
        }

        public const int TabHeight = 10;

        /// <summary>A filed paper's tab: the sender's colour and a short title. <paramref name="whole"/> makes it as wide as the title.</summary>
        public static PixelCanvas Tab(object document, IntercomMessage message, int width, bool whole)
        {
            string title = TabTitle(document, message);
            if (whole) width = Math.Max(width, PixelFont.Measure(title) + 10);
            else while (title.Length > 1 && PixelFont.Measure(title) > width - 8) title = title.Substring(0, title.Length - 1).TrimEnd();
            Voice? sender = document is OrderCard o ? o.Issuer : document is Letter l ? l.From : (Voice?)null;
            var c = new PixelCanvas(width, TabHeight);
            c.Fill(0, 1, width, TabHeight - 1, PlaceholderPalette.PaperDark);
            c.Fill(1, 0, width - 2, 1, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, width - 2, TabHeight - 1, whole ? PlaceholderPalette.PaperLight : sender != null ? PaperOf(sender.Value) : PlaceholderPalette.Paper);
            c.Fill(1, 1, 3, TabHeight - 1, document is OrderCard ? PlaceholderPalette.RedLight : document is Rulebook ? new Color32(110, 40, 40, 255)
                : document is Newspaper ? PlaceholderPalette.Ink : message != null ? BandColour(message.Urgency) : PlaceholderPalette.PaperDark);
            c.Text(6, 3, title, PlaceholderPalette.Ink);
            return c;
        }

        private static string TabTitle(object document, IntercomMessage message)
        {
            switch (document)
            {
                case OrderCard order: return string.IsNullOrEmpty(order.Reference) ? "ORDER, " + ShortName(order.Issuer) : "ORDER " + order.Reference;
                case Letter letter: return ShortName(letter.From) + (string.IsNullOrEmpty(letter.Heading) ? "" : ": " + letter.Heading);
                case Newspaper paper: return "NEWS: " + paper.Headline;
                case Rulebook _: return "RULEBOOK";
                default: return message == null ? "" : message.Lines.Count > 0 ? message.Heading + ": " + message.Lines[0] : message.Heading;
            }
        }

        private static string ShortName(Voice voice) => voice switch
        {
            Voice.Superior => "FLEET",
            Voice.Aurora => "AURORA",
            Voice.Senate => "SENATE",
            Voice.Empress => "EMPRESS",
            _ => "COURT",
        };

        /// <summary>A plain intercom slip: a band in the lamp colour, heading, lines, the item number.</summary>
        public static PixelCanvas Slip(IntercomMessage message)
        {
            var lines = message.Lines.SelectMany(l => Wrap(l, 132)).ToList();
            int textWidth = PixelFont.Measure(message.Heading);
            foreach (var line in lines) textWidth = Mathf.Max(textWidth, PixelFont.Measure(line));
            int width = Mathf.Max(60, textWidth + Margin * 2);
            int height = 6 + LineHeight * (lines.Count + 1) + 6;
            var c = Blank(width, height, PlaceholderPalette.Paper);
            c.Fill(1, height - 3, width - 2, 2, BandColour(message.Urgency));
            int y = height - 12;
            Heading(c, Margin, y, message.Heading);
            foreach (var line in lines) c.Text(Margin, y -= LineHeight, line, PlaceholderPalette.Ink);
            TornEdge(c);
            string number = message.Number.ToString("000");
            c.Text(width - Margin - PixelFont.Measure(number), 2, number, PlaceholderPalette.PaperDark);
            return c;
        }

        /// <summary>
        /// An order card: letterhead, the checkable fields in two columns, the order itself, who
        /// signed it, and the seal in the bottom right corner. A field the paper does not carry is
        /// not printed, except on a fleet order, where an empty codeword or signature shows.
        /// </summary>
        public static PixelCanvas Order(OrderCard order)
        {
            var left = new List<(string label, string value)>();
            var right = new List<(string label, string value)>();
            void Add(List<(string, string)> column, string label, string value)
            {
                if (!string.IsNullOrEmpty(value)) column.Add((label, value));
            }
            Add(left, "REF", order.Reference);
            if (order.Day > 0) Add(left, "DATE", "DAY " + order.Day);
            Add(left, "TO", order.To);
            Add(right, "CODE", order.Codeword);
            Add(right, "UNTIL", order.ValidUntil != null ? CampaignState.Clock(order.ValidUntil.Value) : null);
            Add(right, "LEAVE", order.Permission);
            string target = order.Target != null ? order.Target.Name + ", " + order.Target.Class.ToString().ToUpperInvariant() : null;

            int width = Width(new[] { order.Form, order.Signature }, 144);
            var body = Paragraphs(order.Body, width - Margin * 2 - 2);
            int rows = Math.Max(left.Count, right.Count) + (target != null ? 1 : 0);
            int height = 10 + 8 + rows * LineHeight + 4 + body.Sum(l => l == null ? ParagraphGap : LineHeight) + 4 + 26;
            var c = Blank(width, height, PaperOf(order.Issuer));
            if (order.Issuer == Voice.Court) Border(c);

            int y = Letterhead(c, order.Form, order.Issuer);
            for (int i = 0; i < Math.Max(left.Count, right.Count); i++)
            {
                if (i < left.Count) Field(c, Margin, 22, y, left[i]);
                if (i < right.Count) Field(c, width / 2 + 6, 24, y, right[i]);
                y -= LineHeight;
            }
            if (target != null)
            {
                Field(c, Margin, 22, y, ("TGT", target));
                y -= LineHeight;
            }
            y -= 3;
            Body(c, body, ref y);
            if (!string.IsNullOrEmpty(order.SignedBy)) Field(c, Margin, 28, 15, ("SIGNED", order.SignedBy));
            c.Text(Margin, 7, order.Signature ?? "", PlaceholderPalette.Ink);
            if (!string.IsNullOrEmpty(order.Stamp)) Seal(c, width - 14, 12, order.Stamp);
            else if (order.Issuer == Voice.Aurora) AuroraLogo(c, width - 14, 11);
            return c;
        }

        /// <summary>A letter in a voice's own form. The Empress writes long ones, so her paper grows wider with the text.</summary>
        public static PixelCanvas LetterPaper(Letter letter)
        {
            int length = letter.Body.Sum(p => p.Length);
            int width = Width(new[] { letter.Form, letter.Heading, letter.Signature }, length > 700 ? 210 : length > 350 ? 176 : 132);
            var body = Paragraphs(letter.Body, width - Margin * 2 - 2);
            bool seal = !string.IsNullOrEmpty(letter.Stamp) || letter.From == Voice.Aurora;
            string heading = letter.Heading ?? "";
            int height = 10 + 8 + (heading.Length > 0 ? LineHeight + 3 : 0) + body.Sum(l => l == null ? ParagraphGap : LineHeight) + 4 + (seal ? 24 : 14);
            var c = Blank(width, height, PaperOf(letter.From));
            if (letter.From == Voice.Court) Border(c);
            int y = Letterhead(c, letter.Form ?? "", letter.From);
            if (heading.Length > 0)
            {
                Heading(c, Margin, y, heading);
                y -= LineHeight + 3;
            }
            Body(c, body, ref y);
            c.Text(Margin, 7, letter.Signature ?? "", PlaceholderPalette.Ink);
            if (!string.IsNullOrEmpty(letter.Stamp)) Seal(c, width - 14, 12, letter.Stamp);
            else if (letter.From == Voice.Aurora) AuroraLogo(c, width - 14, 11);
            return c;
        }

        private static Color32 PaperOf(Voice voice) =>
            voice == Voice.Empress ? EmpressPaper : voice == Voice.Aurora ? AuroraPaper : PlaceholderPalette.Paper;

        /// <summary>The sender's name on a ruled band, each voice with its own rule. Returns where the text goes on.</summary>
        private static int Letterhead(PixelCanvas c, string form, Voice voice)
        {
            int y = c.Height - 9, width = c.Width;
            c.Text((width - PixelFont.Measure(form)) / 2, y, form, PlaceholderPalette.Ink);
            switch (voice)
            {
                case Voice.Senate: c.Fill(Margin, y - 4, width - Margin * 2, 2, SenateInk); break;
                case Voice.Empress: c.Fill(width / 2 - 20, y - 3, 40, 1, GoldInk); break;
                case Voice.Aurora: c.Fill(Margin, y - 3, width - Margin * 2, 1, PlaceholderPalette.PaperDark); break;
                default:
                    c.Fill(Margin, y - 3, width - Margin * 2, 1, PlaceholderPalette.Ink);
                    c.Fill(Margin, y - 5, width - Margin * 2, 1, PlaceholderPalette.PaperDark);
                    break;
            }
            return y - 13;
        }

        private static void Field(PixelCanvas c, int x, int indent, int y, (string label, string value) field)
        {
            c.Text(x, y, field.label, PlaceholderPalette.PaperDark);
            c.Text(x + indent, y, field.value, PlaceholderPalette.Ink);
        }

        private static void Border(PixelCanvas c)
        {
            c.Outline(1, 1, c.Width - 2, c.Height - 2, CourtInk);
            c.Outline(2, 2, c.Width - 4, c.Height - 4, CourtInk);
        }

        /// <summary>Paragraphs broken into lines; a null stands for the gap between two paragraphs.</summary>
        private static List<string> Paragraphs(IEnumerable<string> body, int width)
        {
            var result = new List<string>();
            foreach (var paragraph in body)
            {
                if (result.Count > 0) result.Add(null);
                result.AddRange(Wrap(paragraph, width));
            }
            return result;
        }

        private static void Body(PixelCanvas c, List<string> lines, ref int y)
        {
            foreach (var line in lines)
            {
                if (line == null) { y -= ParagraphGap; continue; }
                c.Text(Margin, y, line, PlaceholderPalette.Ink);
                y -= LineHeight;
            }
        }

        /// <summary>The morning paper: masthead, the headline in bold, one readable line, the rest unreadable.</summary>
        public static PixelCanvas Paper(Newspaper paper)
        {
            const int width = 132;
            var headline = Wrap(paper.Headline, width - Margin * 2 - 2);
            var line = Wrap(paper.Line, width - Margin * 2);
            int height = 12 + 9 + headline.Count * 8 + 4 + line.Count * LineHeight + 4 + 6 * 5 + 6;
            var c = Blank(width, height, new Color32(208, 202, 186, 255));
            int y = height - 10;
            c.Text((width - PixelFont.Measure(paper.Masthead)) / 2, y, paper.Masthead, PlaceholderPalette.Ink);
            c.Fill(Margin, y - 3, width - Margin * 2, 1, PlaceholderPalette.Ink);
            string day = "DAY " + paper.Day;
            c.Text(Margin, y - 9, day, PlaceholderPalette.Ink);
            c.Fill(Margin, y - 12, width - Margin * 2, 1, PlaceholderPalette.Ink);
            y -= 21;
            foreach (var h in headline)
            {
                // The headline: set apart by a rule under each line (the 3x5 font has no bold).
                c.Text(Margin, y, h, PlaceholderPalette.Ink);
                c.Fill(Margin, y - 2, PixelFont.Measure(h), 1, PlaceholderPalette.PaperDark);
                y -= 8;
            }
            y -= 2;
            foreach (var l in line)
            {
                c.Text(Margin, y, l, PlaceholderPalette.Ink);
                y -= LineHeight;
            }
            // The body: two columns of print too small to read.
            var rows = new System.Random(paper.Headline.Length * 31 + paper.Day);
            int colWidth = (width - Margin * 3) / 2;
            for (int col = 0; col < 2; col++)
                for (int r = 0; r < 6; r++)
                {
                    int x = Margin + col * (colWidth + Margin);
                    int ry = y - 2 - r * 5;
                    if (ry < 3) break;
                    int len = r == 5 ? colWidth / 2 : colWidth - rows.Next(0, 6);
                    for (int i = 0; i < len; i++) if (rows.Next(0, 5) > 0) c.Set(x + i, ry, PlaceholderPalette.PaperDark);
                }
            return c;
        }

        private const int BookWidth = 150;
        private const int BookHeight = 178;

        /// <summary>
        /// The rulebook's pages: first the rules for every paper, then a part per sender. A part that
        /// does not fit on one page runs on to the next. Rules that ended come last in their part.
        /// </summary>
        private static List<(string title, List<Rule> rules)> Pages(Rulebook book, int today)
        {
            var pages = new List<(string, List<Rule>)>();
            var senders = new List<Voice?> { null };
            foreach (Voice voice in Enum.GetValues(typeof(Voice))) senders.Add(voice);
            foreach (var sender in senders)
            {
                var rules = book.Rules.Where(r => r.For == sender).OrderBy(r => Ended(r, today) ? 1 : 0).ToList();
                if (rules.Count == 0) continue;
                string title = sender == null ? "EVERY PAPER" : TitleOf(sender.Value);
                var page = new List<Rule>();
                int room = BookHeight - 40;
                foreach (var rule in rules)
                {
                    int needs = RuleHeight(rule);
                    if (page.Count > 0 && needs > room)
                    {
                        pages.Add((title, page));
                        page = new List<Rule>();
                        room = BookHeight - 40;
                    }
                    page.Add(rule);
                    room -= needs;
                }
                pages.Add((title, page));
            }
            return pages;
        }

        public static int PageCount(Rulebook book, int today) => Math.Max(1, Pages(book, today).Count);

        private static string TitleOf(Voice voice) => voice switch
        {
            Voice.Superior => "FLEET COMMAND",
            Voice.Aurora => "AURORA INDUSTRIES",
            Voice.Senate => "THE SENATE",
            Voice.Empress => "THE EMPRESS",
            _ => "THE HIGHEST COURT",
        };

        private static bool Ended(Rule rule, int today) => rule.Revoked != null && rule.Revoked <= today;

        private static List<string> RuleLines(Rule rule)
        {
            int width = BookWidth - Margin * 2 - 8 - (rule.Kind == RuleKind.StampIs ? 24 : 0);
            var lines = rule.Text.SelectMany(t => Wrap(t, width)).ToList();
            // A list the player must compare with is printed from the rule itself, so it is always right.
            if (rule.Kind == RuleKind.SignedBy || rule.Kind == RuleKind.SenderIs) lines.AddRange(rule.Values.Select(v => "- " + v));
            else if (rule.Kind == RuleKind.NotInZone || rule.Kind == RuleKind.PermissionNeeded) lines.AddRange(Wrap(string.Join(", ", rule.Values), width));
            return lines;
        }

        private static int RuleHeight(Rule rule) =>
            Math.Max((RuleLines(rule).Count + 1) * LineHeight, rule.Kind == RuleKind.StampIs ? 24 : 0) + 4;

        /// <summary>One page of the rulebook: rules with the day they were added; one that ended stays, struck out.</summary>
        public static PixelCanvas Book(Rulebook book, int today, int page = 0)
        {
            var pages = Pages(book, today);
            var c = Blank(BookWidth, BookHeight, new Color32(226, 216, 190, 255));
            c.Fill(0, 0, 3, BookHeight, new Color32(110, 40, 40, 255)); // the binding
            int y = BookHeight - 10;
            page = Mathf.Clamp(page, 0, Math.Max(0, pages.Count - 1));
            string title = pages.Count == 0 ? "RULEBOOK" : pages[page].title;
            c.Text((BookWidth - PixelFont.Measure(title)) / 2, y, title, PlaceholderPalette.Ink);
            c.Fill(Margin + 3, y - 3, BookWidth - Margin * 2 - 3, 1, PlaceholderPalette.Ink);
            c.Fill(Margin + 3, y - 5, BookWidth - Margin * 2 - 3, 1, PlaceholderPalette.Ink);
            string number = $"{page + 1} / {Math.Max(1, pages.Count)}";
            c.Text((BookWidth - PixelFont.Measure(number)) / 2, 5, number, PlaceholderPalette.PaperDark);
            if (page > 0) Arrow(c, 9, 7, -1);
            if (page < pages.Count - 1) Arrow(c, BookWidth - 8, 7, 1);
            if (pages.Count == 0) return c;

            y -= 14;
            foreach (var rule in pages[page].rules)
            {
                int top = y;
                bool ended = Ended(rule, today);
                bool isNew = rule.Added == today;
                string day = "DAY " + rule.Added + (ended ? "  ENDED DAY " + rule.Revoked : isNew ? "  NEW" : "");
                c.Text(Margin + 3, y, day, ended || isNew ? PlaceholderPalette.Red : PlaceholderPalette.PaperDark);
                y -= LineHeight;
                foreach (var text in RuleLines(rule))
                {
                    c.Text(Margin + 5, y, text, PlaceholderPalette.Ink);
                    if (ended) c.Fill(Margin + 5, y + 2, PixelFont.Measure(text), 1, PlaceholderPalette.Red);
                    y -= LineHeight;
                }
                // A seal rule shows the seal it asks for, so the player can compare.
                if (rule.Kind == RuleKind.StampIs) Seal(c, BookWidth - 15, top - 7, rule.Value);
                y = top - RuleHeight(rule);
            }
            return c;
        }

        private static void Arrow(PixelCanvas c, int x, int y, int direction)
        {
            for (int i = 0; i < 4; i++) c.Fill(x - direction * i, y - i, 1, i * 2 + 1, PlaceholderPalette.Ink);
        }

        /// <summary>An ACCEPTED or REFUSED stamp mark as the desk stamp leaves it.</summary>
        public static PixelCanvas StampMark(bool accept)
        {
            string word = accept ? "ACCEPTED" : "REFUSED";
            int w = PixelFont.Measure(word) + 8, h = 11;
            var ink = accept ? AcceptInk : StampInk;
            var c = new PixelCanvas(w, h);
            c.Outline(0, 0, w, h, ink);
            c.Outline(1, 1, w - 2, h - 2, ink);
            c.Text(4, 3, word, ink);
            // Stamps never print perfectly: a few gaps in the ink.
            var r = new System.Random(word.Length);
            for (int i = 0; i < 6; i++) c.Set(r.Next(0, w), r.Next(0, h), PlaceholderPalette.Clear);
            return c;
        }

        /// <summary>
        /// A sender's seal, centred on (cx, cy): a ring with a shape that differs per sender as well
        /// as its colour. The fleet's anchor changes during the story. Unknown designs draw as a
        /// plain ring with their name's initial.
        /// </summary>
        public static void Seal(PixelCanvas c, int cx, int cy, string design)
        {
            if (string.IsNullOrEmpty(design)) return;
            var ink = design == Stamps.Pillars ? SenateInk : design == Stamps.Sun ? GoldInk : design == Stamps.Scales ? CourtInk : StampInk;
            c.Ring(cx, cy, 7.5f, 9f, ink);
            switch (design)
            {
                case Stamps.Anchor:
                case Stamps.AnchorStar:
                case Stamps.AnchorTwoStars:
                    int top = design == Stamps.Anchor ? cy + 4 : cy + 2;
                    c.Fill(cx, cy - 4, 1, top - (cy - 4) + 1, ink);       // shank
                    c.Fill(cx - 2, top - 1, 5, 1, ink);                    // stock
                    c.Set(cx, top + 1, ink);                               // ring
                    c.Fill(cx - 3, cy - 4, 7, 1, ink);                     // crown
                    c.Set(cx - 4, cy - 3, ink); c.Set(cx + 4, cy - 3, ink); // flukes
                    c.Set(cx - 4, cy - 2, ink); c.Set(cx + 4, cy - 2, ink);
                    if (design == Stamps.AnchorStar) Star(c, cx, cy + 5, ink);
                    if (design == Stamps.AnchorTwoStars) { Star(c, cx - 3, cy + 4, ink); Star(c, cx + 3, cy + 4, ink); }
                    break;
                case Stamps.Pillars:
                    c.Fill(cx - 5, cy - 4, 11, 1, ink);                    // steps
                    c.Fill(cx - 5, cy + 2, 11, 1, ink);                    // beam
                    for (int i = -4; i <= 4; i += 4) c.Fill(cx + i, cy - 3, 1, 5, ink);
                    c.Fill(cx - 3, cy + 3, 7, 1, ink);                     // roof
                    c.Fill(cx - 1, cy + 4, 3, 1, ink);
                    break;
                case Stamps.Sun:
                    c.Fill(cx - 6, cy - 3, 13, 1, ink);                    // horizon
                    for (int dy = 0; dy <= 3; dy++) c.Fill(cx - (dy < 2 ? 3 : 4 - dy + 1), cy - 2 + dy, (dy < 2 ? 3 : 4 - dy + 1) * 2 + 1, 1, ink);
                    c.Fill(cx, cy + 3, 1, 3, ink);                         // rays
                    c.Set(cx - 4, cy + 2, ink); c.Set(cx - 5, cy + 3, ink);
                    c.Set(cx + 4, cy + 2, ink); c.Set(cx + 5, cy + 3, ink);
                    c.Set(cx - 3, cy + 4, ink); c.Set(cx + 3, cy + 4, ink);
                    break;
                case Stamps.Scales:
                    c.Fill(cx, cy - 4, 1, 10, ink);                        // post
                    c.Fill(cx - 2, cy - 5, 5, 1, ink);                     // foot
                    c.Fill(cx - 5, cy + 4, 11, 1, ink);                    // beam
                    foreach (int side in new[] { -5, 5 })
                    {
                        c.Fill(cx + side, cy, 1, 4, ink);
                        c.Fill(cx + side - 1, cy - 1, 3, 1, ink);          // pan
                    }
                    break;
                default: c.Text(cx - 1, cy - 2, design.Substring(0, 1), ink); break;
            }
        }

        private static void Star(PixelCanvas c, int cx, int cy, Color32 ink)
        {
            c.Set(cx, cy + 1, ink);
            c.Fill(cx - 1, cy, 3, 1, ink);
            c.Set(cx - 1, cy - 1, ink); c.Set(cx + 1, cy - 1, ink);
        }

        /// <summary>Aurora's printed company mark: no seal, no ink, just a neat dawn in a square.</summary>
        private static void AuroraLogo(PixelCanvas c, int cx, int cy)
        {
            var blue = new Color32(70, 120, 130, 255);
            c.Outline(cx - 8, cy - 6, 17, 13, blue);
            for (int i = 0; i < 4; i++) c.Fill(cx - 6 + i, cy - 4 + i * 2, 13 - i * 2, 1, blue);
        }

        private static PixelCanvas Blank(int width, int height, Color32 paper)
        {
            var c = new PixelCanvas(width, height);
            c.Fill(0, 0, width, height, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, width - 2, height - 2, paper);
            return c;
        }

        private static void Heading(PixelCanvas c, int x, int y, string text)
        {
            c.Text(x, y, text, PlaceholderPalette.Ink);
            c.Fill(x, y - 2, PixelFont.Measure(text), 1, PlaceholderPalette.PaperDark);
        }

        private static void TornEdge(PixelCanvas c)
        {
            for (int x = 1; x < c.Width - 1; x += 3) c.Set(x, 0, PlaceholderPalette.Clear);
        }

        private static int Width(IEnumerable<string> lines, int min) =>
            Math.Max(min, lines.Where(l => l != null).Select(PixelFont.Measure).DefaultIfEmpty(0).Max() + Margin * 2 + 2);

        private static readonly System.Text.RegularExpressions.Regex GridReference =
            new System.Text.RegularExpressions.Regex(@"\b[A-J]\d \d+ \d+\b");

        /// <summary>Break text into lines no wider than <paramref name="width"/> pixels, at spaces.</summary>
        public static List<string> Wrap(string text, int width)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            string line = "";
            // A grid reference stays on one line: E5 20 70 split in two is easily misread.
            foreach (var part in GridReference.Replace(text, m => m.Value.Replace(' ', '~')).Split(' '))
            {
                string word = part.Replace('~', ' ');
                string next = line.Length == 0 ? word : line + " " + word;
                if (PixelFont.Measure(next) > width && line.Length > 0)
                {
                    result.Add(line);
                    line = word;
                }
                else line = next;
            }
            if (line.Length > 0) result.Add(line);
            return result;
        }

        private static Color32 BandColour(Urgency urgency) => urgency switch
        {
            Urgency.Decision => PlaceholderPalette.RedLight,
            Urgency.Information => PlaceholderPalette.HazardLight,
            _ => PlaceholderPalette.Green,
        };
    }
}
