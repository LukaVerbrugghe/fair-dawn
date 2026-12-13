using System;
using System.Collections.Generic;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Shared plumbing for control views: mouse position in native pixels, one control held at a
    /// time, sprite children, placeholder sounds and the lamp hook. Subclasses read input in
    /// Update, the <see cref="SimulationRunner"/> ticks the simulation, and they draw in LateUpdate.
    /// </summary>
    public abstract class ControlView : MonoBehaviour
    {
        private static ControlView _held;
        private static readonly List<ControlView> Active = new List<ControlView>();

        [SerializeField] private AudioSource _audio;
        [Tooltip("Engraved title on the plate.")]
        [SerializeField] private string _title = "";
        [SerializeField, Range(0, 0.3f)] private float _pitchJitter = 0.06f;

        private readonly List<Sprite> _ownedSprites = new List<Sprite>();
        private Camera _camera;
        private ITickable _tickable;

        /// <summary>Raised for a short lamp flash (lock, trigger, click).</summary>
        public event Action Flashed;

        /// <summary>Whether an attached lamp should be lit.</summary>
        public virtual bool IndicatorOn => false;

        protected string Title => _title;

        /// <summary>When two controls overlap (a cover over a lever), the higher priority gets the click.</summary>
        protected virtual int Priority => 0;

        private int _raisedBy;

        /// <summary>
        /// Puts this control over others that share its spot, such as the keys in the tool drawer,
        /// which lie on top of the chart: without it the two would race for the same click.
        /// </summary>
        public void RaisePriority(int by) => _raisedBy = by;

        private int EffectivePriority => Priority + _raisedBy;

        protected bool IsHeldByMe => _held == this;

        protected void RegisterSimulation(ITickable tickable)
        {
            _tickable = tickable;
            if (isActiveAndEnabled) SimulationRunner.Register(tickable);
        }

        protected virtual void OnEnable()
        {
            Active.Add(this);
            if (_tickable != null) SimulationRunner.Register(_tickable);
        }

        protected virtual void OnDisable()
        {
            Active.Remove(this);
            if (_tickable != null) SimulationRunner.Unregister(_tickable);
            if (_held == this) _held = null;
        }

        protected virtual void OnDestroy()
        {
            foreach (var sprite in _ownedSprites)
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (_camera == null) _camera = Camera.main;
            if (mouse == null || _camera == null) return;

            Vector2 local = MouseLocalPixels(mouse);
            bool hover = HitTest(local);
            OnHover(hover && (_held == null || _held == this));

            if (mouse.leftButton.wasPressedThisFrame && hover && _held == null && !CoveredByHigherPriority(mouse))
            {
                _held = this;
                OnPress(local);
            }
            else if (_held == this && mouse.leftButton.isPressed)
            {
                OnDrag(local);
            }
            else if (_held == this)
            {
                _held = null;
                OnRelease(local);
            }
        }

        private void LateUpdate() => Draw();

        // --- For subclasses ---

        protected abstract bool HitTest(Vector2 localPixels);
        protected virtual void OnHover(bool hover) { }
        protected abstract void OnPress(Vector2 localPixels);
        protected abstract void OnDrag(Vector2 localPixels);
        protected abstract void OnRelease(Vector2 localPixels);
        protected abstract void Draw();

        protected void RaiseFlash() => Flashed?.Invoke();

        /// <summary>
        /// Hand the mouse to another control in the middle of a press, as when a slip is torn off
        /// the intercom and the hand keeps holding it. The other control gets the drag and the release.
        /// </summary>
        protected static void HandOver(ControlView to) => _held = to;

        /// <summary>For controls made at runtime (slips on the work zone): the source their sounds play on.</summary>
        public void UseAudio(AudioSource audio) => _audio = audio;

        protected void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (_audio == null || clip == null || volume <= 0) return;
            _audio.pitch = pitch * (1f + Random.Range(-_pitchJitter, _pitchJitter));
            _audio.PlayOneShot(clip, volume);
        }

        /// <summary>Clockwise angle in degrees of a local point around the origin (0 = up).</summary>
        protected static float ClockwiseAngle(Vector2 local) => Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;

        protected SpriteRenderer CreateChild(string childName, int order, Vector2 pixelOffset = default)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = ToLocal(pixelOffset);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>Keep track of a generated sprite so it is destroyed with the view.</summary>
        protected Sprite Own(Sprite sprite)
        {
            _ownedSprites.Add(sprite);
            return sprite;
        }

        /// <summary>Swap a frequently redrawn sprite (readouts) and free the old one.</summary>
        protected void Replace(SpriteRenderer renderer, Sprite sprite)
        {
            var old = renderer.sprite;
            renderer.sprite = sprite;
            if (old != null && _ownedSprites.Remove(old)) { Destroy(old.texture); Destroy(old); }
            _ownedSprites.Add(sprite);
        }

        protected static Vector3 ToLocal(Vector2 pixels) =>
            new Vector3(Mathf.Round(pixels.x) / PixelCanvas.PixelsPerUnit, Mathf.Round(pixels.y) / PixelCanvas.PixelsPerUnit, 0);

        /// <summary>A plate with border, rivets and an engraved title along the bottom edge.</summary>
        protected Sprite DrawPlate(int width, int height, int pivotX, int pivotY, Action<PixelCanvas> details = null)
        {
            var c = PlateArt.Draw(width, height, _title, details);
            return Own(c.ToSprite(name + "_plate", pivotX, pivotY));
        }

        protected Sprite DrawReadout(string text, int width)
        {
            const int h = 11;
            var c = new PixelCanvas(width, h);
            c.Fill(0, 0, width, h, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, width - 2, h - 2, PlaceholderPalette.WindowGlass);
            c.Text(width - 3 - PixelFont.Measure(text), 3, text, PlaceholderPalette.WindowDigits);
            return c.ToSprite(name + "_readout", width / 2, h / 2);
        }

        private bool CoveredByHigherPriority(Mouse mouse)
        {
            foreach (var other in Active)
                if (other != this && other.EffectivePriority > EffectivePriority && other._camera != null && other.HitTest(other.MouseLocalPixels(mouse)))
                    return true;
            return false;
        }

        private Vector2 MouseLocalPixels(Mouse mouse)
        {
            Vector3 world = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector3 local = transform.InverseTransformPoint(world);
            return new Vector2(local.x, local.y) * PixelCanvas.PixelsPerUnit;
        }

        protected static bool InRect(Vector2 p, float x, float y, float w, float h) =>
            p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;
    }
}
