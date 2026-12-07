using FairDawn.Simulation.Maths;

namespace FairDawn.Simulation.Scenarios
{
    /// <summary>
    /// One of our own observation posts (GDD section 6): a fixed point whose position is given at
    /// the start of each day. It reports bearings to hidden targets as yellow intercom cards; the
    /// player crosses the lines of two posts on the chart to find the target. A post hit by our own
    /// shell goes silent.
    /// </summary>
    public sealed class ObservationPost
    {
        public ObservationPost(string name, SeaPoint position)
        {
            Name = name;
            Position = position;
        }

        /// <summary>The post's call name as printed on its cards: ALFA, BRAVO.</summary>
        public string Name { get; }

        public SeaPoint Position { get; }

        /// <summary>Hit by one of our own shells: it reports nothing more.</summary>
        public bool Destroyed { get; internal set; }
    }
}
