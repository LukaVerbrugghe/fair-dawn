using System.Collections.Generic;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Cards
{
    /// <summary>
    /// A card holder on a panel with the current card in it: a heading and a few lines of printed
    /// values on yellowed paper. A new card slides into the holder. In step 1 it holds the
    /// test-fire card; the fire-order card halves arrive here from step 4.
    /// </summary>
    public sealed class CardView : MonoBehaviour
    {
        private const int CardWidth = 60;
        private const int CardHeight = 50; // heading and four lines
        private const int PlateWidth = CardWidth + 10;
        private const int PlateHeight = CardHeight + 18;

        [SerializeField] private string _title = "CARD";
        [SerializeField] private AudioSource _audio;
        [Tooltip("Seconds a new card takes to slide into the holder.")]
        [SerializeField, Min(0.01f)] private float _slideSeconds = 0.35f;

        private SpriteRenderer _card;
        private Sprite _plate;
        private Sprite _cardSprite;
        private float _slideStart = float.NegativeInfinity;

        private void Awake()
        {
            var plate = PlateArt.Draw(PlateWidth, PlateHeight, _title, c =>
            {
                // The slot the card stands in.
                c.Fill(3, 12, PlateWidth - 6, CardHeight + 3, PlaceholderPalette.Slot);
            });
            _plate = plate.ToSprite(name + "_plate", PlateWidth / 2, 12 + CardHeight / 2);
            CreateChild("Plate", 0).sprite = _plate;
            _card = CreateChild("Card", 1);

            // The holder's lip in front of the card's bottom edge, so a sliding card goes in behind it.
            var lip = new PixelCanvas(PlateWidth - 4, 3);
            lip.Fill(0, 0, PlateWidth - 4, 3, PlaceholderPalette.PlateDark);
            lip.Fill(0, 2, PlateWidth - 4, 1, PlaceholderPalette.PlateLight);
            var lipRenderer = CreateChild("Lip", 2);
            lipRenderer.sprite = lip.ToSprite(name + "_lip", (PlateWidth - 4) / 2, 0);
            lipRenderer.transform.localPosition = new Vector3(0, (-CardHeight / 2f - 2) / PixelCanvas.PixelsPerUnit, 0);
        }

        private void OnDestroy()
        {
            foreach (var sprite in new[] { _plate, _cardSprite })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        /// <summary>Put a new card in the holder: a heading, then lines of LABEL VALUE.</summary>
        public void Show(string heading, IReadOnlyList<(string label, string value)> lines)
        {
            var c = new PixelCanvas(CardWidth, CardHeight);
            c.Fill(0, 0, CardWidth, CardHeight, PlaceholderPalette.PaperDark);
            c.Fill(1, 1, CardWidth - 2, CardHeight - 2, PlaceholderPalette.Paper);
            c.Text((CardWidth - PixelFont.Measure(heading)) / 2, CardHeight - 8, heading, PlaceholderPalette.Ink);
            c.Fill(4, CardHeight - 10, CardWidth - 8, 1, PlaceholderPalette.PaperDark);
            int y = CardHeight - 18;
            foreach (var (label, value) in lines)
            {
                c.Text(5, y, label, PlaceholderPalette.Ink);
                c.Text(CardWidth - 5 - PixelFont.Measure(value), y, value, PlaceholderPalette.Ink);
                y -= 8;
            }

            if (_cardSprite != null) { Destroy(_cardSprite.texture); Destroy(_cardSprite); }
            _cardSprite = c.ToSprite(name + "_card", CardWidth / 2, CardHeight / 2);
            _card.sprite = _cardSprite;
            _slideStart = Time.time;
            if (_audio != null) _audio.PlayOneShot(ControlSounds.Clack, 0.6f);
        }

        private void LateUpdate()
        {
            float t = Mathf.Clamp01((Time.time - _slideStart) / _slideSeconds);
            float eased = 1 - (1 - t) * (1 - t) * (1 - t);
            float offset = Mathf.Round((1 - eased) * (CardHeight + 6));
            _card.transform.localPosition = new Vector3(0, offset / PixelCanvas.PixelsPerUnit, 0);
        }

        private SpriteRenderer CreateChild(string childName, int order)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }
    }
}
