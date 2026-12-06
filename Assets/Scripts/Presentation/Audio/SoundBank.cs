using UnityEngine;

namespace FairDawn.Presentation.Audio
{
    /// <summary>
    /// Real sound files for the controls. Drop a clip into a slot and it replaces the synthesised
    /// placeholder everywhere; leave a slot empty to keep the placeholder. The asset lives at
    /// Assets/Resources/SoundBank.asset so it is found without scene wiring.
    /// </summary>
    [CreateAssetMenu(menuName = "Fair Dawn/Sound Bank", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Tooltip("A notch passing under the pawl (levers, knob, rings, wheel ratchet).")]
        public AudioClip Tick;
        [Tooltip("A lever or knob dropping home into its notch.")]
        public AudioClip Clunk;
        [Tooltip("A control running into its end stop.")]
        public AudioClip Thud;
        [Tooltip("A toggle switch snapping over.")]
        public AudioClip Clack;
        [Tooltip("A push button bottoming out.")]
        public AudioClip Press;
        [Tooltip("A push button springing back.")]
        public AudioClip Unpress;
        [Tooltip("The card printer.")]
        public AudioClip Print;
        [Tooltip("The gun firing, heard from inside the ship.")]
        public AudioClip Fire;
        [Tooltip("A blocked lever knocking against its safety cover.")]
        public AudioClip Rattle;
        [Tooltip("A shell landing far away, heard through the hull.")]
        public AudioClip Splash;
        [Tooltip("The gun's training and elevating motor; must loop seamlessly.")]
        public AudioClip Motor;
        [Tooltip("A card canister sucked into a pneumatic tube.")]
        public AudioClip Tube;
        [Tooltip("A card canister dropping out of a pneumatic tube in the receiving room.")]
        public AudioClip TubeArrive;
    }
}
