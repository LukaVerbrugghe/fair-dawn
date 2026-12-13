using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Controls;
using FairDawn.Presentation.Placeholder;
using UnityEngine;
using UnityEngine.Rendering;

namespace FairDawn.Presentation.Chart
{
    /// <summary>
    /// A drawer on the chart's edge that holds the chart tools (GDD section 4: tools sit in drawers
    /// and appear on the work zone only when opened). Pull the tab to slide it out over the chart,
    /// push it to slide it back; closed, only the tab shows. The controls inside are children of
    /// its "Panel" object and ride along. Sits at the chart's inner right edge.
    /// </summary>
    public sealed class ToolDrawerView : ControlView
    {
        private const int TabWidth = 9;
        private const int TabHeight = 34;

        [SerializeField, Min(20)] private int _panelWidth = 84;
        [SerializeField, Min(20)] private int _panelHeight = 160;
        [Tooltip("The tab's height above the drawer's centre, native pixels.")]
        [SerializeField] private int _tabY = 0;
        [SerializeField] private bool _startOpen = true;
        [SerializeField, Min(0.05f)] private float _slideSeconds = 0.25f;

        private Transform _panel;
        private SpriteRenderer _tab;
        private Sprite _tabIdle, _tabHover;
        private bool _open;
        private float _t = 1;   // slide progress towards the current state
        private float _shown;   // 0 closed, 1 open
        private bool _hover;

        public bool IsOpen => _open;

        private void Awake()
        {
            _panel = transform.Find("Panel");
            if (_panel == null)
            {
                _panel = new GameObject("Panel").transform;
                _panel.SetParent(transform, false);
            }
            // Everything in the drawer draws as one group over the chart, the backing plate behind the tools.
            var group = _panel.GetComponent<SortingGroup>();
            if (group == null) group = _panel.gameObject.AddComponent<SortingGroup>();
            group.sortingOrder = 10;
            // The drawer's backing plate, just behind the tools on it and in front of the chart.
            var backing = new GameObject("Backing").AddComponent<SpriteRenderer>();
            backing.transform.SetParent(_panel, false);
            backing.transform.localPosition = new Vector3(0, 0, 0.05f);
            backing.sprite = DrawPlate(_panelWidth, _panelHeight, _panelWidth / 2, _panelHeight / 2);
            backing.sortingOrder = -10;

            _tabIdle = Own(DrawTab(false));
            _tabHover = Own(DrawTab(true));
            _tab = CreateChild("Tab", 11);
            _tab.sprite = _tabIdle;

            // The controls on the panel lie on the chart: they must win its clicks.
            foreach (var control in _panel.GetComponentsInChildren<ControlView>(true)) control.RaisePriority(13);

            _open = _startOpen;
            _shown = _open ? 1 : 0;
            Place();
        }

        protected override int Priority => 12; // over the chart it lies on

        protected override bool HitTest(Vector2 p)
        {
            Vector2 tab = TabCentre();
            return Mathf.Abs(p.x - tab.x) <= TabWidth / 2f + 1 && Mathf.Abs(p.y - tab.y) <= TabHeight / 2f;
        }

        protected override void OnHover(bool hover)
        {
            _hover = hover;
            _tab.sprite = hover ? _tabHover : _tabIdle;
        }

        protected override void OnPress(Vector2 p)
        {
            _open = !_open;
            _t = 0;
            if (_open) _panel.gameObject.SetActive(true);
            Play(ControlSounds.Rattle, 0.4f, 0.8f); // a drawer on runners
        }

        protected override void OnDrag(Vector2 p) { }
        protected override void OnRelease(Vector2 p) { }

        protected override void Draw()
        {
            if (_t >= 1) return;
            _t = Mathf.Min(1, _t + Time.deltaTime / _slideSeconds);
            float e = 1 - (1 - _t) * (1 - _t) * (1 - _t);
            _shown = _open ? e : 1 - e;
            Place();
            if (_t >= 1) Play(ControlSounds.Thud, 0.4f, 1.3f);
        }

        /// <summary>Open: the panel lies left of the edge. Closed: it is folded away and hidden.</summary>
        private void Place()
        {
            float x = -_panelWidth / 2f - 1 + (1 - _shown) * _panelWidth;
            _panel.localPosition = new Vector3(Mathf.Round(x) / PixelCanvas.PixelsPerUnit, 0, -0.1f);
            _panel.gameObject.SetActive(_shown > 0.001f);
            _tab.transform.localPosition = ToLocal(TabCentre()) + new Vector3(0, 0, -0.1f);
        }

        private Vector2 TabCentre()
        {
            float panelLeft = -_panelWidth - 1 + (1 - _shown) * _panelWidth;
            return new Vector2(Mathf.Round(panelLeft - TabWidth / 2f + 1), _tabY);
        }

        /// <summary>A brass pull with grip lines on a small plate tongue.</summary>
        private Sprite DrawTab(bool hover)
        {
            var c = new PixelCanvas(TabWidth, TabHeight);
            c.Fill(0, 0, TabWidth, TabHeight, PlaceholderPalette.PlateDark);
            c.Fill(1, 1, TabWidth - 1, TabHeight - 2, hover ? PlaceholderPalette.PlateLight : PlaceholderPalette.Plate);
            c.Fill(3, 6, 3, TabHeight - 12, hover ? PlaceholderPalette.BrassLight : PlaceholderPalette.Brass);
            for (int y = 8; y < TabHeight - 8; y += 3) c.Fill(3, y, 3, 1, PlaceholderPalette.BrassDark);
            return c.ToSprite(name + (hover ? "_tab_hover" : "_tab"), TabWidth / 2, TabHeight / 2);
        }
    }
}
