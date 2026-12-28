using System;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.CommandPost;
using FairDawn.Presentation.Placeholder;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FairDawn.Presentation.Ships
{
    /// <summary>
    /// Moves the camera between the ship's rooms, which lie one below the other in ship order (GDD
    /// step 4: one player holds every panel and switches between them). W / S or the arrow keys,
    /// or the arrows on the frame, go up or down a deck with a short slide. In the command post the
    /// view rail's chart/computer offset is added. Sits on the camera.
    /// </summary>
    public sealed class RoomRail : MonoBehaviour
    {
        [Serializable]
        public struct Room
        {
            public string Name;
            [Tooltip("Camera height for this room, native pixels (0 = command post chart view).")]
            public int Y;
        }

        [SerializeField] private Room[] _rooms = Array.Empty<Room>();
        [Tooltip("The command post's chart/computer rail (room 0); its offset is added there.")]
        [SerializeField] private ViewRail _commandPostView;
        [SerializeField, Min(0.05f)] private float _slideSeconds = 0.3f;
        [SerializeField] private AudioSource _audio;

        private float _from;
        private float _t = 1;

        public int Current { get; private set; }
        public int Count => _rooms.Length;
        public string CurrentName => _rooms.Length > 0 ? _rooms[Current].Name : "";
        public bool Sliding => _t < 1;

        public event Action<int> RoomChanged;

        private void Start() => Place(Target(Current));

        /// <summary>Go up (-1) or down (+1) a room; nothing at the top or the bottom.</summary>
        public void Step(int direction) => GoTo(Current + Math.Sign(direction));

        public void GoTo(int room)
        {
            if (room < 0 || room >= _rooms.Length || room == Current) return;
            _from = CameraY;
            Current = room;
            _t = 0;
            if (_audio != null) _audio.PlayOneShot(ControlSounds.Clack, 0.35f);
            RoomChanged?.Invoke(room);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) Step(-1);
                if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) Step(1);
            }
            if (_commandPostView != null) _commandPostView.KeysEnabled = Current == 0 && !Sliding;

            float target = Target(Current);
            if (_t < 1)
            {
                _t = Mathf.Min(1, _t + Time.deltaTime / _slideSeconds);
                Place(Mathf.Lerp(_from, target, Ease(_t)));
                if (_t >= 1 && _audio != null) _audio.PlayOneShot(ControlSounds.Settle, 0.4f);
            }
            else Place(target);
        }

        private float Target(int room)
        {
            if (_rooms.Length == 0) return 0;
            float y = _rooms[room].Y;
            if (room == 0 && _commandPostView != null) y += _commandPostView.OffsetPixels;
            return y;
        }

        /// <summary>Quick start, heavy stop.</summary>
        private static float Ease(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        private float CameraY => transform.position.y * PixelCanvas.PixelsPerUnit;

        private void Place(float pixels)
        {
            var p = transform.position;
            p.y = Mathf.Round(pixels) / PixelCanvas.PixelsPerUnit;
            transform.position = p;
        }
    }
}
