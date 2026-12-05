namespace FairDawn.Simulation
{
    /// <summary>
    /// Fixed-timestep clock of the simulation. No Unity references: this folder is
    /// compiled both by Unity (asmdef FairDawn.Simulation) and by Tools/SimTests.
    /// </summary>
    public sealed class SimClock
    {
        public const double StepSeconds = 1.0 / 60.0;

        public long Ticks { get; private set; }
        public double Seconds => Ticks * StepSeconds;

        public void Advance(int ticks = 1)
        {
            Ticks += ticks;
        }
    }
}
