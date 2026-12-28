using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FairDawn.Presentation.CommandPost
{
    /// <summary>
    /// The command post is taller than the screen: the chart desk above, the fire-control computer
    /// below, and a strip between them (scratch pad, intercom) that both views share. A toggle switch
    /// in that strip (or Tab) slides the view between them, like folding the computer up over the
    /// chart (the GDD's open question on giving the chart room). Sits on the camera.
    /// </summary>
    public sealed class ViewRail : MonoBehaviour
    {
        [Tooltip("Up = chart view, down = computer view.")]
        [SerializeField] private SwitchView _switch;
        [Tooltip("Camera height of the computer view, native pixels below the chart view.")]
        [SerializeField] private int _computerDrop = 160;
        [SerializeField, Min(0.05f)] private float _slideSeconds = 0.45f;
        [SerializeField] private AudioSource _audio;
        [Tooltip("Off on the ship, where the room rail moves the camera and adds this rail's offset.")]
        [SerializeField] private bool _moveCamera = true;

        private float _from, _to, _t = 1;
        private float _offset;

        /// <summary>The view's current offset below the chart view, native pixels (0 or negative).</summary>
        public float OffsetPixels => _offset;

        /// <summary>Tab toggles the view only while this is true (on the ship: while in the command post).</summary>
        public bool KeysEnabled { get; set; } = true;
        private bool _down;
        private float _baseY;

        private void Start()
        {
            _baseY = transform.position.y * PixelCanvas.PixelsPerUnit;
            _down = WantsDown();
            _from = _to = _down ? -_computerDrop : 0;
            Place(_to);
        }

        private bool WantsDown() => _switch != null && _switch.Control.IsLocked ? _switch.Control.LockedDetent == 0 : _down;

        private void Update()
        {
            var keyboard = Keyboard.current;
            bool tab = KeysEnabled && keyboard != null && keyboard.tabKey.wasPressedThisFrame;
            if (tab && _switch != null) _switch.Control.GoToDetent(_down ? 1 : 0);

            bool down = _switch != null ? WantsDown() : _down != tab;
            if (down != _down)
            {
                _down = down;
                _from = Current;
                _to = down ? -_computerDrop : 0;
                _t = 0;
                if (_audio != null) _audio.PlayOneShot(ControlSounds.Rattle, 0.3f);
            }
            if (_t >= 1) return;

            _t = Mathf.Min(1, _t + Time.deltaTime / _slideSeconds);
            Place(Mathf.Lerp(_from, _to, Ease(_t)));
            if (_t >= 1 && _audio != null) _audio.PlayOneShot(ControlSounds.Settle, 0.6f);
        }

        private float Current => _offset;

        /// <summary>Slow start, heavy stop: smootherstep.</summary>
        private static float Ease(float t) => t * t * t * (t * (6 * t - 15) + 10);

        private void Place(float offsetPixels)
        {
            _offset = Mathf.Round(offsetPixels);
            if (!_moveCamera) return;
            var p = transform.position;
            p.y = (_baseY + Mathf.Round(offsetPixels)) / PixelCanvas.PixelsPerUnit;
            transform.position = p;
        }
    }
}
