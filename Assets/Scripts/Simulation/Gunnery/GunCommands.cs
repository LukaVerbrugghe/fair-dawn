namespace FairDawn.Simulation.Gunnery
{
    /// <summary>
    /// A player action on the gun, as a small value. Controls never change the simulation
    /// directly: they send commands, which are applied at the start of the next tick. A host can
    /// later receive the same commands over the network and run the same simulation.
    /// </summary>
    public interface IGunCommand
    {
        void Apply(Gun gun);
    }

    /// <summary>The coarse control (lever or training handle) of one axis moved.</summary>
    public readonly struct SetCoarse : IGunCommand
    {
        public SetCoarse(GunAxisId axis, double degrees)
        {
            Axis = axis;
            Degrees = degrees;
        }

        public GunAxisId Axis { get; }
        public double Degrees { get; }

        public void Apply(Gun gun) => gun.Axis(Axis).Coarse = Degrees;
    }

    /// <summary>The fine wheel of one axis turned.</summary>
    public readonly struct SetTrim : IGunCommand
    {
        public SetTrim(GunAxisId axis, double degrees)
        {
            Axis = axis;
            Degrees = degrees;
        }

        public GunAxisId Axis { get; }
        public double Degrees { get; }

        public void Apply(Gun gun) => gun.Axis(Axis).Trim = Degrees;
    }

    /// <summary>The fire lever reached the end of its pull.</summary>
    public readonly struct FireGun : IGunCommand
    {
        public void Apply(Gun gun) => gun.Fire();
    }
}
