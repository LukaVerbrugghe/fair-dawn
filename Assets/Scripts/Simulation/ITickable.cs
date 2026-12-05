namespace FairDawn.Simulation
{
    /// <summary>Anything the simulation advances once per fixed step.</summary>
    public interface ITickable
    {
        void Tick(double dt = SimClock.StepSeconds);
    }
}
