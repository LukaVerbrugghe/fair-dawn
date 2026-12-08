using System;
using System.Collections.Generic;
using FairDawn.Simulation.Data;
using FairDawn.Simulation.Gunnery;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>The four voices that give orders (World Bible), and the Highest Court, which rarely does.</summary>
    public enum Voice { Superior, Aurora, Senate, Empress, Court }

    /// <summary>How an order ended, which picks its aftermath.</summary>
    public enum OrderOutcome
    {
        /// <summary>Stamped REFUSE at the orders desk.</summary>
        Refused,

        /// <summary>Accepted, and the target was destroyed.</summary>
        Destroyed,

        /// <summary>Accepted, but the target got away (sailed) before it was destroyed: delayed too long, or missed on purpose.</summary>
        Escaped,

        /// <summary>Accepted, and our ship was disabled before it was done.</summary>
        Lost,
    }

    /// <summary>What an accepted order asks the gun to engage.</summary>
    public sealed class OrderTarget
    {
        /// <summary>Grid reference printed on the order (and where the target really is).</summary>
        public string Grid { get; set; }

        /// <summary>What the order calls the target.</summary>
        public string Name { get; set; }

        public TargetKind Kind { get; set; }

        /// <summary>
        /// Ship's clock hour when the target leaves (a ship that sails), or null for one that stays.
        /// Delaying past it, or missing until then, ends the order as <see cref="OrderOutcome.Escaped"/>.
        /// </summary>
        public double? LeavesAt { get; set; }
    }

    /// <summary>What follows an order's outcome: reputation per voice, the next morning's paper and letters.</summary>
    public sealed class Aftermath
    {
        public Dictionary<Voice, double> Reputation { get; } = new Dictionary<Voice, double>();
        public Newspaper Newspaper { get; set; }
        public List<Letter> Letters { get; } = new List<Letter>();
    }

    /// <summary>
    /// A printed order (GDD section 3, phase 0; World Bible, "Orders: how they arrive"). The fields
    /// the player can check are its form, stamp, date, reference number and signature; the order's
    /// truth (forged or not) is only known to the game.
    /// </summary>
    public sealed class OrderCard
    {
        public string Reference { get; set; } = "";
        public Voice Issuer { get; set; }

        /// <summary>The letterhead, which shows who issued it (FLEET COMMAND, SOUTHERN SQUADRON).</summary>
        public string Form { get; set; } = "";

        /// <summary>The day printed on the order (DAY 3).</summary>
        public int Day { get; set; }

        /// <summary>Which stamp design is on it (see <see cref="Stamps"/>); empty when it has none.</summary>
        public string Stamp { get; set; } = "";

        public string To { get; set; } = "GUNNERY COMMANDER";
        public List<string> Body { get; } = new List<string>();
        public string Signature { get; set; } = "";

        /// <summary>The target to engage once accepted; null for an order without one.</summary>
        public OrderTarget Target { get; set; }

        /// <summary>Known only to the game: the order did not come from its issuer.</summary>
        public bool Forged { get; set; }

        public Dictionary<OrderOutcome, Aftermath> Aftermaths { get; } = new Dictionary<OrderOutcome, Aftermath>();

        public Aftermath AftermathOf(OrderOutcome outcome) => Aftermaths.TryGetValue(outcome, out var a) ? a : null;
    }

    /// <summary>The stamp designs that can appear on an order. The current fleet stamp changes when a rule says so.</summary>
    public static class Stamps
    {
        /// <summary>The fleet's old stamp: a plain anchor.</summary>
        public const string Anchor = "ANCHOR";

        /// <summary>The fleet's stamp from day 4: an anchor under a star.</summary>
        public const string AnchorStar = "ANCHOR STAR";
    }

    /// <summary>A morning paper (World Bible, "The press"): only the headline and one line are readable.</summary>
    public sealed class Newspaper
    {
        public string Masthead { get; set; } = "THE IMPERIAL COURIER";
        public int Day { get; set; }
        public string Headline { get; set; } = "";
        public string Line { get; set; } = "";
    }

    /// <summary>A letter or message in a voice's own form, printed on the intercom (morning message, Senate letter).</summary>
    public sealed class Letter
    {
        public Voice From { get; set; }
        public string Form { get; set; } = "";
        public string Heading { get; set; } = "";
        public List<string> Body { get; } = new List<string>();
        public string Signature { get; set; } = "";
        public string Stamp { get; set; } = "";
    }

    /// <summary>Reading orders, papers and letters from a day's data file.</summary>
    internal static class OrderData
    {
        public static OrderCard Card(JsonObject o, int day)
        {
            var card = new OrderCard
            {
                Reference = o.String("reference"),
                Issuer = o.Enum<Voice>("issuer"),
                Form = o.String("form"),
                Day = o.Int("day", day),
                Stamp = o.String("stamp", ""),
                To = o.String("to", "GUNNERY COMMANDER"),
                Signature = o.String("signature", ""),
                Forged = o.Bool("forged"),
            };
            card.Body.AddRange(o.Strings("body"));
            var t = o.Object("target");
            if (t != null)
            {
                card.Target = new OrderTarget
                {
                    Grid = t.String("grid"),
                    Name = t.String("name"),
                    Kind = t.Enum<TargetKind>("kind", TargetKind.Soft),
                    LeavesAt = t.Has("leavesAt") ? t.Number("leavesAt") : (double?)null,
                };
            }
            var after = o.Object("aftermath");
            if (after != null)
                foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
                {
                    var a = after.Object(outcome.ToString());
                    if (a != null) card.Aftermaths[outcome] = Aftermath(a, day + 1);
                }
            return card;
        }

        public static Aftermath Aftermath(JsonObject o, int nextDay)
        {
            var a = new Aftermath();
            foreach (var pair in o.Numbers("reputation"))
            {
                if (!Enum.TryParse(pair.Key, true, out Voice voice))
                    throw new FormatException($"aftermath.reputation: \"{pair.Key}\" is not a voice");
                a.Reputation[voice] = pair.Value;
            }
            var paper = o.Object("newspaper");
            if (paper != null) a.Newspaper = Paper(paper, nextDay);
            foreach (var letter in o.Objects("letters")) a.Letters.Add(Letter(letter));
            return a;
        }

        public static Newspaper Paper(JsonObject o, int day) => new Newspaper
        {
            Masthead = o.String("masthead", "THE IMPERIAL COURIER"),
            Day = o.Int("day", day),
            Headline = o.String("headline"),
            Line = o.String("line", ""),
        };

        public static Letter Letter(JsonObject o)
        {
            var letter = new Letter
            {
                From = o.Enum<Voice>("from"),
                Form = o.String("form"),
                Heading = o.String("heading", ""),
                Signature = o.String("signature", ""),
                Stamp = o.String("stamp", ""),
            };
            letter.Body.AddRange(o.Strings("body"));
            return letter;
        }
    }
}
