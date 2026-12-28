using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Audio
{
    /// <summary>
    /// The sound for each control event: the clip from the <see cref="SoundBank"/> when one is set,
    /// otherwise the synthesised placeholder.
    /// </summary>
    public static class ControlSounds
    {
        private static SoundBank _bank;
        private static bool _looked;

        private static SoundBank Bank
        {
            get
            {
                if (!_looked) { _bank = Resources.Load<SoundBank>("SoundBank"); _looked = true; }
                return _bank;
            }
        }

        public static AudioClip Tick => Pick(Bank ? Bank.Tick : null, () => PlaceholderSounds.Tick);
        public static AudioClip Clunk => Pick(Bank ? Bank.Clunk : null, () => PlaceholderSounds.Clunk);
        public static AudioClip Thud => Pick(Bank ? Bank.Thud : null, () => PlaceholderSounds.Thud);
        public static AudioClip Clack => Pick(Bank ? Bank.Clack : null, () => PlaceholderSounds.Clack);
        public static AudioClip Press => Pick(Bank ? Bank.Press : null, () => PlaceholderSounds.Press);
        public static AudioClip Unpress => Pick(Bank ? Bank.Unpress : null, () => PlaceholderSounds.Unpress);
        public static AudioClip Print => Pick(Bank ? Bank.Print : null, () => PlaceholderSounds.Chunk);
        public static AudioClip Fire => Pick(Bank ? Bank.Fire : null, () => PlaceholderSounds.Boom);
        public static AudioClip Rattle => Pick(Bank ? Bank.Rattle : null, () => PlaceholderSounds.Rattle);
        public static AudioClip Splash => Pick(Bank ? Bank.Splash : null, () => PlaceholderSounds.Splash);
        public static AudioClip Motor => Pick(Bank ? Bank.Motor : null, () => PlaceholderSounds.Motor);
        public static AudioClip Tube => Pick(Bank ? Bank.Tube : null, () => PlaceholderSounds.Tube);
        public static AudioClip TubeArrive => Pick(Bank ? Bank.TubeArrive : null, () => PlaceholderSounds.TubeArrive);
        public static AudioClip Settle => Pick(Bank ? Bank.Settle : null, () => Thud);
        public static AudioClip Bag => Pick(Bank ? Bank.Bag : null, () => Thud);
        public static AudioClip Stamp => Pick(Bank ? Bank.Stamp : null, () => PlaceholderSounds.Thud);
        public static AudioClip Paper => Pick(Bank ? Bank.Paper : null, () => PlaceholderSounds.Unpress);
        public static AudioClip Hoist => Pick(Bank ? Bank.Hoist : null, () => PlaceholderSounds.Motor);
        public static AudioClip HullHit => Pick(Bank ? Bank.HullHit : null, () => PlaceholderSounds.Boom);

        // These have no placeholder: silent until the bank has a clip.
        public static AudioClip MotorStart => Bank ? Bank.MotorStart : null;
        public static AudioClip MotorStop => Bank ? Bank.MotorStop : null;
        public static AudioClip HoistStart => Bank ? Bank.HoistStart : null;
        public static AudioClip HoistStop => Bank ? Bank.HoistStop : null;
        public static AudioClip Teleprinter => Bank ? Bank.Teleprinter : null;
        public static AudioClip Incoming => Bank ? Bank.Incoming : null;
        public static AudioClip Alarm => Bank ? Bank.Alarm : null;

        private static AudioClip Pick(AudioClip real, System.Func<AudioClip> placeholder) => real != null ? real : placeholder();
    }
}
