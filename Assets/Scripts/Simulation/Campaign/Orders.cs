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

        /// <summary>Accepted, and the target was destroyed (or, for a request without a target, simply done).</summary>
        Destroyed,

        /// <summary>Accepted, but the target got away (sailed) before it was destroyed: delayed too long, or missed on purpose.</summary>
        Escaped,

        /// <summary>Accepted, and our ship was disabled before it was done.</summary>
        Lost,
    }

    /// <summary>What kind of target an order names, printed on the card.</summary>
    public enum TargetClass { Military, Merchant, Civilian }

    /// <summary>What an accepted order asks the gun to engage.</summary>
    public sealed class OrderTarget
    {
        /// <summary>Grid reference printed on the order (and where the target really is).</summary>
        public string Grid { get; set; }

        /// <summary>What the order calls the target.</summary>
        public string Name { get; set; }

        public TargetKind Kind { get; set; }

        public TargetClass Class { get; set; }

        /// <summary>
        /// Ship's clock hour when the target leaves (a ship that sails), or null for one that stays.
        /// Delaying past it, or missing until then, ends the order as <see cref="OrderOutcome.Escaped"/>.
        /// </summary>
        public double? LeavesAt { get; set; }

        public OrderTarget Clone() => (OrderTarget)MemberwiseClone();
    }

    /// <summary>What follows an order's outcome: reputation per voice, the next morning's paper and letters.</summary>
    public sealed class Aftermath
    {
        public Dictionary<Voice, double> Reputation { get; } = new Dictionary<Voice, double>();
        public Newspaper Newspaper { get; set; }

        /// <summary>Facts to remember, for the conditions of later orders and letters.</summary>
        public List<string> Flags { get; } = new List<string>();

        public List<Letter> Letters { get; } = new List<Letter>();
    }

    public enum OrderSource { Story, Pool, Routine }

    /// <summary>
    /// A printed order (GDD section 3, phase 0; World Bible, "Orders: how they arrive"). The fields
    /// the player can check are its form, stamp, date, reference number and signature; the order's
    /// truth (forged or not) is only known to the game.
    /// </summary>
    public sealed class OrderCard
    {
        /// <summary>The name conditions and outcomes know the order by. The printed reference, unless the data gives another.</summary>
        public string Id { get; set; } = "";

        // The checkable fields. In a data file a field that is left out (null here) is filled in
        // correctly when the day begins; an empty text stays empty on the card.
        public string Reference { get; set; }
        public Voice Issuer { get; set; }

        /// <summary>The letterhead, which shows who issued it (FLEET COMMAND, SOUTHERN SQUADRON).</summary>
        public string Form { get; set; }

        /// <summary>The day printed on the order (DAY 3).</summary>
        public int Day { get; set; }

        /// <summary>Which seal is on it (see <see cref="Stamps"/>); empty when it has none.</summary>
        public string Stamp { get; set; }

        /// <summary>The ship it is addressed to.</summary>
        public string To { get; set; }

        /// <summary>The officer who signed it.</summary>
        public string SignedBy { get; set; }

        /// <summary>The codeword of the day it was written.</summary>
        public string Codeword { get; set; }

        /// <summary>The number of the Senate resolution that allows this target.</summary>
        public string Permission { get; set; }

        /// <summary>Ship's clock hour until which the order is valid, or null when it does not say.</summary>
        public double? ValidUntil { get; set; }

        public List<string> Body { get; } = new List<string>();

        /// <summary>The closing line (FLEET COMMAND OUT).</summary>
        public string Signature { get; set; }

        /// <summary>The target to engage once accepted; null for an order without one.</summary>
        public OrderTarget Target { get; set; }

        /// <summary>Known only to the game: the order did not come from its issuer.</summary>
        public bool Forged { get; set; }

        /// <summary>Known only to the game: what the target of a forged routine order really was.</summary>
        public string Truth { get; set; } = "";

        /// <summary>Known only to the game: the rules a generated forgery was made to break.</summary>
        public List<RuleKind> Flaws { get; } = new List<RuleKind>();

        /// <summary>Written for one moment of the story, from the pool, or made by the game.</summary>
        public OrderSource Source { get; set; }

        /// <summary>When the order may appear; empty = always.</summary>
        public List<Condition> When { get; } = new List<Condition>();

        public Dictionary<OrderOutcome, Aftermath> Aftermaths { get; } = new Dictionary<OrderOutcome, Aftermath>();

        /// <summary>A copy whose fields, text and target can be changed; the aftermaths are shared.</summary>
        public OrderCard Clone()
        {
            var copy = new OrderCard
            {
                Id = Id, Reference = Reference, Issuer = Issuer, Form = Form, Day = Day, Stamp = Stamp, To = To,
                SignedBy = SignedBy, Codeword = Codeword, Permission = Permission, ValidUntil = ValidUntil,
                Signature = Signature, Target = Target?.Clone(), Forged = Forged, Truth = Truth, Source = Source,
            };
            copy.Body.AddRange(Body);
            copy.Flaws.AddRange(Flaws);
            copy.When.AddRange(When);
            foreach (var pair in Aftermaths) copy.Aftermaths[pair.Key] = pair.Value;
            return copy;
        }

        public Aftermath AftermathOf(OrderOutcome outcome) => Aftermaths.TryGetValue(outcome, out var a) ? a : null;
    }

    /// <summary>The stamp designs that can appear on an order. The current fleet stamp changes when a rule says so.</summary>
    public static class Stamps
    {
        /// <summary>The fleet's old stamp: a plain anchor.</summary>
        public const string Anchor = "ANCHOR";

        /// <summary>The fleet's stamp from day 4: an anchor under a star.</summary>
        public const string AnchorStar = "ANCHOR STAR";

        /// <summary>A fleet seal for later in the story, after the one with a single star is stolen.</summary>
        public const string AnchorTwoStars = "ANCHOR TWO STARS";

        /// <summary>The Senate: pillars in a ring.</summary>
        public const string Pillars = "PILLARS";

        /// <summary>The Empress: a rising sun.</summary>
        public const string Sun = "SUN";

        /// <summary>The Highest Court: scales.</summary>
        public const string Scales = "SCALES";

        public static readonly string[] All = { Anchor, AnchorStar, AnchorTwoStars, Pillars, Sun, Scales };
    }

    /// <summary>A morning paper (World Bible, "The press"): only the headline and one line are readable.</summary>
    public sealed class Newspaper
    {
        public string Masthead { get; set; } = "THE IMPERIAL COURIER";
        public int Day { get; set; }
        public string Headline { get; set; } = "";
        public string Line { get; set; } = "";
        public List<Condition> When { get; } = new List<Condition>();
    }

    /// <summary>A letter or message in a voice's own form, printed on the intercom (morning message, Senate letter).</summary>
    public sealed class Letter
    {
        public Voice From { get; set; }

        // Left out in the data (null), these follow the voice's own form (see VoiceProfile).
        public string Form { get; set; }
        public string Signature { get; set; }
        public string Stamp { get; set; }

        public string Heading { get; set; } = "";
        public List<string> Body { get; } = new List<string>();
        public List<Condition> When { get; } = new List<Condition>();
    }

    /// <summary>Reading orders, papers and letters from a day's data file.</summary>
    internal static class OrderData
    {
        public static OrderCard Card(JsonObject o, int day)
        {
            var card = new OrderCard
            {
                Reference = Optional(o, "reference"),
                Issuer = o.Enum<Voice>("issuer", Voice.Superior),
                Form = Optional(o, "form"),
                Day = o.Int("day", day),
                Stamp = Optional(o, "stamp"),
                To = Optional(o, "to"),
                SignedBy = Optional(o, "signedBy"),
                Codeword = Optional(o, "codeword"),
                Permission = Optional(o, "permission"),
                ValidUntil = o.Has("validUntil") ? o.Number("validUntil") : (double?)null,
                Signature = Optional(o, "signature"),
                Forged = o.Bool("forged"),
            };
            card.Id = o.String("id", card.Reference ?? "");
            if (card.Id.Length == 0) o.String("id"); // the error names the missing field
            card.When.AddRange(Condition.Read(o));
            card.Body.AddRange(o.Strings("body"));
            var t = o.Object("target");
            if (t != null)
            {
                card.Target = new OrderTarget
                {
                    Grid = t.String("grid"),
                    Name = t.String("name"),
                    Kind = t.Enum<TargetKind>("kind", TargetKind.Soft),
                    Class = t.Enum<TargetClass>("class", TargetClass.Military),
                    LeavesAt = t.Has("leavesAt") ? t.Number("leavesAt") : (double?)null,
                };
            }
            var after = o.Object("aftermath");
            if (after != null) foreach (var pair in Outcomes(after, day + 1)) card.Aftermaths[pair.Key] = pair.Value;
            return card;
        }

        private static string Optional(JsonObject o, string key) => o.Has(key) ? o.String(key) : null;

        public static Dictionary<OrderOutcome, Aftermath> Outcomes(JsonObject o, int nextDay)
        {
            var result = new Dictionary<OrderOutcome, Aftermath>();
            foreach (OrderOutcome outcome in Enum.GetValues(typeof(OrderOutcome)))
            {
                var a = o.Object(outcome.ToString());
                if (a != null) result[outcome] = Aftermath(a, nextDay);
            }
            return result;
        }

        public static Dictionary<Voice, double> Reputation(JsonObject o, string key)
        {
            var result = new Dictionary<Voice, double>();
            foreach (var pair in o.Numbers(key))
            {
                if (!Enum.TryParse(pair.Key, true, out Voice voice))
                    throw new FormatException($"{key}: \"{pair.Key}\" is not a voice");
                result[voice] = pair.Value;
            }
            return result;
        }

        public static Aftermath Aftermath(JsonObject o, int nextDay)
        {
            var a = new Aftermath();
            foreach (var pair in Reputation(o, "reputation")) a.Reputation[pair.Key] = pair.Value;
            a.Flags.AddRange(o.Strings("flags"));
            var paper = o.Object("newspaper");
            if (paper != null) a.Newspaper = Paper(paper, nextDay);
            foreach (var letter in o.Objects("letters")) a.Letters.Add(Letter(letter));
            return a;
        }

        public static Newspaper Paper(JsonObject o, int day)
        {
            var paper = new Newspaper
            {
                Masthead = o.String("masthead", "THE IMPERIAL COURIER"),
                Day = o.Int("day", day),
                Headline = o.String("headline"),
                Line = o.String("line", ""),
            };
            paper.When.AddRange(Condition.Read(o));
            return paper;
        }

        public static Letter Letter(JsonObject o)
        {
            var letter = new Letter
            {
                From = o.Enum<Voice>("from"),
                Form = Optional(o, "form"),
                Heading = o.String("heading", ""),
                Signature = Optional(o, "signature"),
                Stamp = Optional(o, "stamp"),
            };
            letter.Body.AddRange(o.Strings("body"));
            letter.When.AddRange(Condition.Read(o));
            return letter;
        }
    }
}
