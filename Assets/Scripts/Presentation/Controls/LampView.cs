using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Indicator lamp that follows a control: lit while the control says so
    /// (<see cref="ControlView.IndicatorOn"/>), with a short flash on lock, trigger or click.
    /// Without a control it shows <see cref="Lit"/>, set by whatever drives it (LAID, LOADED).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LampView : MonoBehaviour
    {
        [SerializeField] private ControlView _control;
        [SerializeField, Min(0)] private float _flashSeconds = 0.12f;
        [Tooltip("A red warning lamp (the charge lamp) instead of the usual amber one.")]
        [SerializeField] private bool _red;

        private SpriteRenderer _renderer;
        private float _flashUntil;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        private void OnEnable()
        {
            if (_control != null) _control.Flashed += Flash;
        }

        private void OnDisable()
        {
            if (_control != null) _control.Flashed -= Flash;
        }

        /// <summary>Used when no control is linked.</summary>
        public bool Lit { get; set; }

        public void Flash() => _flashUntil = Time.time + _flashSeconds;

        private void LateUpdate()
        {
            if (Time.time < _flashUntil) _renderer.sprite = LampSprites.Flash;
            else _renderer.sprite = (_control != null ? _control.IndicatorOn : Lit) ? (_red ? LampSprites.RedOn : LampSprites.On) : LampSprites.Off;
        }
    }
}
