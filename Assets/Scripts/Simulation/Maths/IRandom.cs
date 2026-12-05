namespace FairDawn.Simulation.Maths
{
    /// <summary>
    /// The only source of randomness the simulation may use. It is injected and seeded, so the
    /// same seed and the same commands always give the same game (needed for replays, tests and a
    /// host-authoritative multiplayer later). Never use UnityEngine.Random or System.Random here.
    /// </summary>
    public interface IRandom
    {
        /// <summary>Uniform in [0, 1).</summary>
        double NextDouble();

        /// <summary>Normally distributed, mean 0, standard deviation 1.</summary>
        double NextGaussian();
    }
}
