using UnityEngine;

namespace FairDawn.Presentation.Audio
{
    /// <summary>
    /// The rooms of the ship share one scene and one pair of ears (the camera). A sound that several
    /// rooms play their own version of, such as the gun firing, plays only in the room the camera is in.
    /// </summary>
    public static class Hearing
    {
        private const float RoomReach = 250f / 16f; // 250 native pixels: rooms are 400 or more apart

        public static bool InRoom(Transform something)
        {
            var camera = Camera.main;
            return camera == null || Mathf.Abs(camera.transform.position.y - something.position.y) < RoomReach;
        }

        /// <summary>1 in this room, less when it runs on another deck.</summary>
        public static float Level(Transform something, float otherDeck = 0.35f) => InRoom(something) ? 1 : otherDeck;
    }
}
