using System;
using System.Collections.Generic;
using System.Linq;
using FairDawn.Simulation.Data;

namespace FairDawn.Simulation.Campaign
{
    /// <summary>
    /// A point where a voice's opinion of the player tips over (World Bible, "Reputation: rewards
    /// and consequences"). Below zero it is reached on the way down, above zero on the way up. The
    /// Empress's phases are four of these.
    /// </summary>
    public sealed class ReputationLevel
    {
        /// <summary>How far opinion must climb back before a level is left again.</summary>
        public const double Slack = 10;

        public string Name { get; set; } = "";
        public double At { get; set; }

        /// <summary>The letter that announces it, once per campaign; null for none.</summary>
        public Letter Letter { get; set; }

        /// <summary>The campaign is over when this level is reached.</summary>
        public bool Ends { get; set; }

        public bool ReachedAt(double value) => At < 0 ? value <= At : value >= At;
        public bool LeftAt(double value) => At < 0 ? value > At + Slack : value < At - Slack;
    }

    /// <summary>How one voice writes, when its opinion tips over, and its lines for an ordinary morning.</summary>
    public sealed class VoiceProfile
    {
        public Voice Voice { get; set; }
        public string Form { get; set; } = "";
        public string Seal { get; set; } = "";
        public string Signature { get; set; } = "";
        public List<ReputationLevel> Levels { get; } = new List<ReputationLevel>();

        /// <summary>Quiet morning messages after a day that pleased or displeased this voice. Empty: this voice only writes when something specific happened.</summary>
        public List<string> Pleased { get; } = new List<string>();
        public List<string> Displeased { get; } = new List<string>();

        public string FlagOf(ReputationLevel level) => Voice + "." + level.Name;
    }

    /// <summary>The voices file: a profile per voice, and the lines that confirm a refused forgery.</summary>
    public sealed class VoiceBook
    {
        private readonly Dictionary<Voice, VoiceProfile> _profiles = new Dictionary<Voice, VoiceProfile>();

        public IEnumerable<VoiceProfile> Profiles => _profiles.Values;

        /// <summary>A voice writes a quiet message when its opinion moved at least this much in a day.</summary>
        public double QuietFrom { get; set; } = 5;

        /// <summary>Fleet Command's line the morning after a forged order was refused. {REF} is the order.</summary>
        public List<string> ForgeryConfirmed { get; } = new List<string>();

        public VoiceProfile this[Voice voice] => _profiles.TryGetValue(voice, out var p) ? p : new VoiceProfile { Voice = voice, Form = DefaultForm(voice) };

        private static string DefaultForm(Voice voice) => voice == Voice.Superior ? "FLEET COMMAND, SOUTHERN SQUADRON" : voice.ToString().ToUpperInvariant();

        public static VoiceBook Read(JsonObject o)
        {
            var book = new VoiceBook { QuietFrom = o.Number("quietFrom", 5) };
            book.ForgeryConfirmed.AddRange(o.Strings("forgeryConfirmed"));
            foreach (var v in o.Objects("voices"))
            {
                var profile = new VoiceProfile
                {
                    Voice = v.Enum<Voice>("voice"),
                    Form = v.String("form"),
                    Seal = v.String("seal", ""),
                    Signature = v.String("signature", ""),
                };
                profile.Pleased.AddRange(v.Strings("pleased"));
                profile.Displeased.AddRange(v.Strings("displeased"));
                foreach (var l in v.Objects("levels"))
                    profile.Levels.Add(new ReputationLevel
                    {
                        Name = l.String("name"),
                        At = l.Number("at"),
                        Letter = l.Has("letter") ? OrderData.Letter(l.Object("letter")) : null,
                        Ends = l.Bool("ends"),
                    });
                profile.Levels.Sort((a, b) => Math.Abs(a.At).CompareTo(Math.Abs(b.At))); // mildest first
                book._profiles[profile.Voice] = profile;
            }
            return book;
        }
    }
}
