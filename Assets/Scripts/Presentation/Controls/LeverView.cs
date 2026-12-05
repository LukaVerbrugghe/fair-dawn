using System;
using System.Globalization;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation;
using FairDawn.Simulation.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Shows a <see cref="Lever"/> and drives it with the mouse (vertical drag).
    /// All behaviour lives in the simulation class; this only reads input, ticks the
    /// lever at the fixed simulation rate, draws it and plays its sounds.
    /// </summary>
    public sealed class LeverView : MonoBehaviour
    {
        private const int TrackMarginPx = 10;
        private const int PlateWidthPx = 96;
        private const int SlotXPx = 38;
        private const int GrabHalfWidthPx = 16;
        private const int GrabHalfHeightPx = 9;

        [SerializeField] private LeverTuning _tuning;
        [SerializeField, Min(0)] private int _startDetent;
        [Tooltip("Pixels per lever unit along the track.")]
        [SerializeField, Min(1)] private int _pixelsPerUnit = 4;
        [SerializeField] private AudioSource _audio;

        private Lever _lever;
        private LeverSettings _builtFor;
        private double _accumulator;
        private Camera _camera;

        private SpriteRenderer _plate;
        private SpriteRenderer _handle;
        private SpriteRenderer _readout;
        private Sprite _handleIdle;
        private Sprite _handleHeld;
        private string _readoutText;
        private bool _hover;

        private AudioClip _tick;
        private AudioClip _clunk;
        private AudioClip _thud;

        public Lever Lever => _lever;

        private void Awake()
        {
            _camera = Camera.main;
            var settings = _tuning != null ? _tuning.ToSettings() : new LeverSettings();
            _lever = new Lever(settings, _startDetent);
            _lever.DetentPassed += _ => Play(_tick, _tuning ? _tuning.TickVolume : 0.6f);
            _lever.Locked += _ => Play(_clunk, _tuning ? _tuning.ClunkVolume : 0.9f);
            _lever.EndStopHit += speed => Play(_thud,
                (_tuning ? _tuning.ThudVolume : 0.8f) * Mathf.Clamp01((float)(speed / _lever.Settings.MaxSpeed) + 0.2f));

            _tick = PlaceholderSounds.Tick();
            _clunk = PlaceholderSounds.Clunk();
            _thud = PlaceholderSounds.Thud();

            _plate = CreateChild("Plate", 0);
            _handle = CreateChild("Handle", 2);
            _readout = CreateChild("Readout", 1);
            BuildHandleSprites();
            RebuildPlate(settings);
        }

        private void Update()
        {
            ApplyTuning();
            HandleInput();

            _accumulator = Math.Min(_accumulator + Time.deltaTime, 0.25);
            while (_accumulator >= SimClock.StepSeconds)
            {
                _lever.Tick();
                _accumulator -= SimClock.StepSeconds;
            }

            Draw();
        }

        private void ApplyTuning()
        {
            if (_tuning == null) return;
            var settings = _tuning.ToSettings();
            _lever.Settings = settings;
            if (settings.Min != _builtFor.Min || settings.Max != _builtFor.Max || settings.DetentStep != _builtFor.DetentStep)
                RebuildPlate(settings);
        }

        private void HandleInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || _camera == null) return;

            Vector2 local = MouseLocalPixels(mouse);
            float handleY = ValueToPixel(_lever.Position);
            _hover = Mathf.Abs(local.x) <= GrabHalfWidthPx && Mathf.Abs(local.y - handleY) <= GrabHalfHeightPx;

            if (mouse.leftButton.wasPressedThisFrame && _hover)
                _lever.Grab(PixelToValue(local.y));
            else if (_lever.IsHeld && mouse.leftButton.isPressed)
                _lever.MoveHand(PixelToValue(local.y));
            else if (_lever.IsHeld)
                _lever.Release();
        }

        private void Draw()
        {
            _handle.transform.localPosition = new Vector3(0, Mathf.Round(ValueToPixel(_lever.Position)) / PixelCanvas.PixelsPerUnit, 0);
            _handle.sprite = _lever.IsHeld || _hover ? _handleHeld : _handleIdle;

            string text = _lever.Position.ToString("0.0", CultureInfo.InvariantCulture);
            if (text != _readoutText)
            {
                _readoutText = text;
                ReplaceSprite(_readout, DrawReadout(text));
            }
        }

        private void Play(AudioClip clip, float volume)
        {
            if (_audio == null || clip == null) return;
            float jitter = _tuning ? _tuning.PitchJitter : 0.06f;
            _audio.pitch = 1f + Random.Range(-jitter, jitter);
            _audio.PlayOneShot(clip, volume);
        }

        // --- Geometry (native pixels, origin at this object's position) ---

        private int TrackLengthPx => Mathf.RoundToInt((float)(_builtFor.Max - _builtFor.Min) * _pixelsPerUnit);

        private float ValueToPixel(double value) => (float)(value - _builtFor.Min) * _pixelsPerUnit - TrackLengthPx / 2f;

        private double PixelToValue(float pixel) => (pixel + TrackLengthPx / 2f) / _pixelsPerUnit + _builtFor.Min;

        private Vector2 MouseLocalPixels(Mouse mouse)
        {
            Vector3 world = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector3 local = transform.InverseTransformPoint(world);
            return new Vector2(local.x, local.y) * PixelCanvas.PixelsPerUnit;
        }

        // --- Placeholder art ---

        private void RebuildPlate(LeverSettings settings)
        {
            _builtFor = settings;
            int track = TrackLengthPx;
            int height = track + TrackMarginPx * 2;
            int cx = SlotXPx;
            var c = new PixelCanvas(PlateWidthPx, height);

            c.Fill(0, 0, PlateWidthPx, height, PlaceholderPalette.Plate);
            c.Outline(0, 0, PlateWidthPx, height, PlaceholderPalette.PlateDark);
            c.Fill(1, height - 2, PlateWidthPx - 2, 1, PlaceholderPalette.PlateLight);
            foreach (var (x, y) in new[] { (3, 3), (PlateWidthPx - 4, 3), (3, height - 4), (PlateWidthPx - 4, height - 4) })
            {
                c.Set(x, y, PlaceholderPalette.Rivet);
                c.Set(x + 1, y - 1, PlaceholderPalette.PlateDark);
            }

            // Slot the handle runs in.
            c.Fill(cx - 2, TrackMarginPx - 3, 4, track + 6, PlaceholderPalette.Slot);
            c.Fill(cx + 2, TrackMarginPx - 3, 1, track + 6, PlaceholderPalette.PlateLight);

            // Detent marks and labels.
            for (int i = 0; i < settings.DetentCount; i++)
            {
                double value = settings.DetentValue(i);
                int y = TrackMarginPx + Mathf.RoundToInt((float)(value - settings.Min) * _pixelsPerUnit);
                c.Fill(cx - 12, y, 7, 1, PlaceholderPalette.Engraving);
                string label = value.ToString("0.##", CultureInfo.InvariantCulture);
                c.Text(cx - 15 - PixelFont.Measure(label), y - 2, label, PlaceholderPalette.Engraving);
            }

            ReplaceSprite(_plate, c.ToSprite("lever_plate", cx, TrackMarginPx + track / 2));
            _readout.transform.localPosition = new Vector3(14f / PixelCanvas.PixelsPerUnit, 0, 0);
        }

        private void BuildHandleSprites()
        {
            _handleIdle = DrawHandle(false);
            _handleHeld = DrawHandle(true);
        }

        private static Sprite DrawHandle(bool lit)
        {
            const int w = 26, h = 9;
            var c = new PixelCanvas(w, h);
            Color32 body = lit ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass;
            c.Fill(1, 0, w - 2, h, PlaceholderPalette.BrassDark);
            c.Fill(1, 1, w - 2, h - 2, body);
            c.Fill(2, h - 2, w - 4, 1, PlaceholderPalette.BrassLight);
            for (int x = 5; x < w - 5; x += 3)
                c.Fill(x, 2, 1, h - 4, PlaceholderPalette.BrassDark);
            c.Set(0, h / 2, PlaceholderPalette.BrassDark);
            c.Set(w - 1, h / 2, PlaceholderPalette.BrassDark);
            return c.ToSprite(lit ? "lever_handle_lit" : "lever_handle", w / 2, h / 2);
        }

        private static Sprite DrawReadout(string text)
        {
            const int w = 25, h = 11;
            var c = new PixelCanvas(w, h);
            c.Fill(0, 0, w, h, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, w - 2, h - 2, PlaceholderPalette.WindowGlass);
            c.Text(w - 3 - PixelFont.Measure(text), 3, text, PlaceholderPalette.WindowDigits);
            return c.ToSprite("lever_readout", 0, h / 2);
        }

        private SpriteRenderer CreateChild(string childName, int order)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void ReplaceSprite(SpriteRenderer renderer, Sprite sprite)
        {
            var old = renderer.sprite;
            renderer.sprite = sprite;
            if (old != null)
            {
                Destroy(old.texture);
                Destroy(old);
            }
        }

        private void OnDestroy()
        {
            foreach (var r in new[] { _plate, _readout })
                if (r != null && r.sprite != null) { Destroy(r.sprite.texture); Destroy(r.sprite); }
        }
    }
}
