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

        /// <summary>Draw whatever the item carries: its formal document, or the plain message.</summary>
        public static PixelCanvas Draw(object document, IntercomMessage message, int today)
        {
            switch (document)
            {
                case OrderCard order: return Order(order);
                case Letter letter: return LetterPaper(letter);
                case Newspaper paper: return Paper(paper);
                case Rulebook book: return Book(book, today);
            }
            return Slip(message);
        }

        /// <summary>A plain intercom slip: a band in the lamp colour, heading, lines, the item number.</summary>
        public static PixelCanvas Slip(IntercomMessage message)
        {
            int textWidth = PixelFont.Measure(message.Heading);
            foreach (var line in message.Lines) textWidth = Mathf.Max(textWidth, PixelFont.Measure(line));
            int width = Mathf.Max(60, textWidth + Margin * 2);
            int height = 6 + LineHeight * (message.Lines.Count + 1) + 6;
            var c = Blank(width, height, PlaceholderPalette.Paper);
            c.Fill(1, height - 3, width - 2, 2, BandColour(message.Urgency));
            int y = height - 12;
            Heading(c, Margin, y, message.Heading);
            foreach (var line in message.Lines) c.Text(Margin, y -= LineHeight, line, PlaceholderPalette.Ink);
            TornEdge(c);
            string number = message.Number.ToString("000");
            c.Text(width - Margin - PixelFont.Measure(number), 2, number, PlaceholderPalette.PaperDark);
            return c;
        }

        /// <summary>
        /// An order card: letterhead, the checkable fields (reference, day, to), the order, the
        /// signature, and the stamp in the bottom right corner.
        /// </summary>
        public static PixelCanvas Order(OrderCard order)
        {
            var fields = new List<(string label, string value)>
            {
                ("REF", order.Reference),
                ("DATE", "DAY " + order.Day),
                ("TO", order.To),
            };
            int width = Width(new[] { order.Form, order.Signature }.Concat(order.Body).Concat(fields.Select(f => f.label + "  " + f.value)), 112);
            int stampRoom = 22;
            int height = 10 + 8 + fields.Count * LineHeight + 4 + order.Body.Count * LineHeight + 4 + stampRoom;
            var c = Blank(width, height, PlaceholderPalette.Paper);

            // Letterhead: the issuer's form, on a ruled band.
            int y = height - 9;
            c.Text((width - PixelFont.Measure(order.Form)) / 2, y, order.Form, PlaceholderPalette.Ink);
            c.Fill(Margin, y - 3, width - Margin * 2, 1, PlaceholderPalette.Ink);
            c.Fill(Margin, y - 5, width - Margin * 2, 1, PlaceholderPalette.PaperDark);
            y -= 13;
            foreach (var (label, value) in fields)
            {
                c.Text(Margin, y, label, PlaceholderPalette.PaperDark);
                c.Text(Margin + 22, y, value, PlaceholderPalette.Ink);
                y -= LineHeight;
            }
            y -= 3;
            foreach (var line in order.Body)
            {
                c.Text(Margin, y, line, PlaceholderPalette.Ink);
                y -= LineHeight;
            }
            c.Text(Margin, 8, order.Signature, PlaceholderPalette.Ink);
            if (!string.IsNullOrEmpty(order.Stamp)) Seal(c, width - 14, 12, order.Stamp);
            return c;
        }

        /// <summary>A letter in a voice's own form: the Empress writes on darker paper, the Senate under a heavy rule.</summary>
        public static PixelCanvas LetterPaper(Letter letter)
        {
            int width = Width(new[] { letter.Form, letter.Heading, letter.Signature }.Concat(letter.Body), 112);
            bool seal = !string.IsNullOrEmpty(letter.Stamp) || letter.From == Voice.Senate;
            int height = 10 + 8 + (letter.Heading.Length > 0 ? LineHeight + 3 : 0) + letter.Body.Count * LineHeight + 6 + (seal ? 22 : 12);
            var paper = letter.From == Voice.Empress ? new Color32(214, 204, 186, 255) : PlaceholderPalette.Paper;
            var c = Blank(width, height, paper);
            int y = height - 9;
            c.Text((width - PixelFont.Measure(letter.Form)) / 2, y, letter.Form, PlaceholderPalette.Ink);
            if (letter.From == Voice.Senate) c.Fill(Margin, y - 3, width - Margin * 2, 2, PlaceholderPalette.Ink);
            else c.Fill(Margin, y - 3, width - Margin * 2, 1, PlaceholderPalette.PaperDark);
            y -= 13;
            if (letter.Heading.Length > 0)
            {
                Heading(c, Margin, y, letter.Heading);
                y -= LineHeight + 3;
            }
            foreach (var line in letter.Body)
            {
                c.Text(Margin, y, line, PlaceholderPalette.Ink);
                y -= LineHeight;
            }
            c.Text(Margin, 8, letter.Signature, PlaceholderPalette.Ink);
            if (!string.IsNullOrEmpty(letter.Stamp)) Seal(c, width - 14, 12, letter.Stamp);
            else if (letter.From == Voice.Senate) SenateSeal(c, width - 14, 12);
            return c;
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
            var rows = new System.Random(paper.Headline.GetHashCode());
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

        /// <summary>The rulebook: every rule with the day it was added; a revoked rule stays, struck out.</summary>
        public static PixelCanvas Book(Rulebook book, int today)
        {
            const int width = 128;
            var rules = book.Rules;
            int lines = rules.Sum(r => r.Text.Count + 1);
            int height = 26 + lines * LineHeight + rules.Count * 3 + 6;
            var c = Blank(width, height, new Color32(226, 216, 190, 255));
            c.Fill(0, 0, 3, height, new Color32(110, 40, 40, 255)); // the binding
            int y = height - 10;
            const string title = "RULEBOOK";
            c.Text((width - PixelFont.Measure(title)) / 2, y, title, PlaceholderPalette.Ink);
            c.Fill(Margin + 3, y - 3, width - Margin * 2 - 3, 1, PlaceholderPalette.Ink);
            c.Fill(Margin + 3, y - 5, width - Margin * 2 - 3, 1, PlaceholderPalette.Ink);
            y -= 14;
            foreach (var rule in rules)
            {
                bool revoked = rule.Revoked != null && rule.Revoked <= today;
                string added = "DAY " + rule.Added + (revoked ? "  REVOKED DAY " + rule.Revoked : "");
                c.Text(Margin + 3, y, added, revoked ? PlaceholderPalette.Red : PlaceholderPalette.PaperDark);
                y -= LineHeight;
                foreach (var text in rule.Text)
                {
                    c.Text(Margin + 5, y, text, PlaceholderPalette.Ink);
                    if (revoked) c.Fill(Margin + 5, y + 2, PixelFont.Measure(text), 1, PlaceholderPalette.Red);
                    y -= LineHeight;
                }
                // A stamp rule shows the stamp it asks for, so the player can compare.
                if (rule.Kind == RuleKind.StampIs) Seal(c, width - 14, y + LineHeight + 6, rule.Value);
                y -= 3;
            }
            return c;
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
        /// A fleet stamp in red ink, centred on (cx, cy): a ring with an anchor, and for the new
        /// design a star above it. Unknown designs draw as a plain ring with their name's initial.
        /// </summary>
        public static void Seal(PixelCanvas c, int cx, int cy, string design)
        {
            c.Ring(cx, cy, 7.5f, 9f, StampInk);
            bool star = design == Stamps.AnchorStar;
            bool anchor = design == Stamps.Anchor || star;
            if (anchor)
            {
                int top = star ? cy + 2 : cy + 4;
                c.Fill(cx, cy - 4, 1, top - (cy - 4) + 1, StampInk);       // shank
                c.Fill(cx - 2, top - 1, 5, 1, StampInk);                    // stock
                c.Set(cx, top + 1, StampInk);                               // ring
                c.Fill(cx - 3, cy - 4, 7, 1, StampInk);                     // crown
                c.Set(cx - 4, cy - 3, StampInk); c.Set(cx + 4, cy - 3, StampInk); // flukes
                c.Set(cx - 4, cy - 2, StampInk); c.Set(cx + 4, cy - 2, StampInk);
            }
            if (star)
            {
                c.Set(cx, cy + 6, StampInk);
                c.Fill(cx - 2, cy + 5, 5, 1, StampInk);
                c.Set(cx - 1, cy + 4, StampInk); c.Set(cx + 1, cy + 4, StampInk);
            }
            if (!anchor && design.Length > 0) c.Text(cx - 1, cy - 2, design.Substring(0, 1), StampInk);
        }

        private static void SenateSeal(PixelCanvas c, int cx, int cy)
        {
            var wax = new Color32(120, 30, 40, 255);
            c.Disc(cx, cy, 8, wax);
            c.Ring(cx, cy, 5, 6, new Color32(160, 60, 70, 255));
            c.Text(cx - 1, cy - 2, "S", new Color32(200, 120, 120, 255));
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

        /// <summary>Break text into lines no wider than <paramref name="width"/> pixels, at spaces.</summary>
        public static List<string> Wrap(string text, int width)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            string line = "";
            foreach (var word in text.Split(' '))
            {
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
