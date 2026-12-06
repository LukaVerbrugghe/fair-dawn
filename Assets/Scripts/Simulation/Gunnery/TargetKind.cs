namespace FairDawn.Simulation.Gunnery
{
    /// <summary>How a target takes a hit. More kinds (and hull points) come with the ships of step 5.</summary>
    public enum TargetKind
    {
        /// <summary>Unarmoured: high explosive destroys it.</summary>
        Soft,

        /// <summary>Armoured: only armour-piercing gets through.</summary>
        Armoured,
    }

    public static class ShellEffect
    {
        /// <summary>Does a hit with this shell destroy this kind of target?</summary>
        public static bool Destroys(ShellKind shell, TargetKind target) => shell switch
        {
            ShellKind.HE => target == TargetKind.Soft,
            ShellKind.AP => target == TargetKind.Armoured,
            _ => false, // illumination lights, it does not damage
        };
    }
}
