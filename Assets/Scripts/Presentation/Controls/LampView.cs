using FairDawn.Presentation.Placeholder;
using UnityEngine;

namespace FairDawn.Presentation.Controls
{
    /// <summary>
    /// Indicator lamp that follows a control: lit while the control says so
    /// (<see cref="ControlView.IndicatorOn"/>), with a short flash on lock, trigger or click.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LampView : MonoBehaviour
    {
        [SerializeField] private ControlView _control;
        [SerializeField, Min(0)] private float _flashSeconds = 0.12f;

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

        private void Flash() => _flashUntil = Time.time + _flashSeconds;

        private void LateUpdate()
        {
            if (Time.time < _flashUntil) _renderer.sprite = LampSprites.Flash;
            else _renderer.sprite = _control != null && _control.IndicatorOn ? LampSprites.On : LampSprites.Off;
        }
    }
}
