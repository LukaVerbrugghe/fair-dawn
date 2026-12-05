using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Indicator lamp that follows a lever: dark while the lever moves, lit once it has
    /// locked into a detent, with a short flash at the moment it locks.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LampView : MonoBehaviour
    {
        [SerializeField] private LeverView _lever;
        [SerializeField, Min(0)] private float _flashSeconds = 0.12f;

        private SpriteRenderer _renderer;
        private Sprite _off;
        private Sprite _on;
        private Sprite _flash;
        private float _flashUntil;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _off = Draw(PlaceholderPalette.LampOff, PlaceholderPalette.LampOff, "lamp_off");
            _on = Draw(PlaceholderPalette.LampOn, PlaceholderPalette.LampGlow, "lamp_on");
            _flash = Draw(PlaceholderPalette.LampGlow, PlaceholderPalette.LampGlow, "lamp_flash");
        }

        private void Start()
        {
            if (_lever != null && _lever.Lever != null)
                _lever.Lever.Locked += _ => _flashUntil = Time.time + _flashSeconds;
        }

        private void Update()
        {
            if (_lever == null || _lever.Lever == null) return;
            if (Time.time < _flashUntil) _renderer.sprite = _flash;
            else _renderer.sprite = _lever.Lever.IsLocked ? _on : _off;
        }

        private static Sprite Draw(Color32 glass, Color32 highlight, string name)
        {
            const int size = 15;
            var c = new PixelCanvas(size, size);
            c.Disc(7.5f, 7.5f, 7.5f, PlaceholderPalette.PlateDark);
            c.Disc(7.5f, 7.5f, 6f, PlaceholderPalette.Brass);
            c.Disc(7.5f, 7.5f, 5f, glass);
            c.Set(5, 9, highlight);
            c.Set(6, 10, highlight);
            // Cage bars over the glass.
            c.Fill(7, 2, 1, 11, PlaceholderPalette.BrassDark);
            c.Fill(2, 7, 11, 1, PlaceholderPalette.BrassDark);
            return c.ToSprite(name, 7, 7);
        }
    }
}
