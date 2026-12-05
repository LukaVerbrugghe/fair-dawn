using System;
using System.Collections.Generic;
using FairDawn.Presentation.Placeholder;
using FairDawn.Simulation.Controls;
using UnityEngine;

namespace FairDawn.Presentation.Gauges
{
    /// <summary>
    /// A round dial to read, with one or more hands that swing into place like real needles
    /// (<see cref="Needle"/>). Full-circle faces suit clocks and bearing repeaters (a coarse and
    /// a fine hand); arc faces suit pressure, alert and set/effective pointer gauges.
    /// Something else sets the targets (<see cref="SetTarget"/>); the dial only shows them.
    /// </summary>
    public sealed class DialView : MonoBehaviour
    {
        public enum FaceKind { FullCircle, Arc }
        public enum HandColour { Black, Brass, Red }

        [Serializable]
        public sealed class Hand
        {
            [Tooltip("Value for one full turn of this hand (full-circle faces only).")]
            public float UnitsPerTurn = 360;
            [Min(3)] public int Length = 17;
            [Range(1, 3)] public int Width = 1;
            public HandColour Colour = HandColour.Black;
            [Tooltip("Spring towards the value. Higher = quicker.")]
            public float Stiffness = 120;
            [Tooltip("Below 1 the hand overshoots and wobbles.")]
            public float DampingRatio = 0.45f;
            [Tooltip("Top speed in units per second.")]
            public float MaxSpeed = 400;
        }

        [SerializeField] private string _title = "";
        [SerializeField, Range(12, 40)] private int _radius = 22;
        [SerializeField] private FaceKind _face = FaceKind.FullCircle;
        [Tooltip("Full circle: face value for one turn (360 for degrees, 12 for a clock).")]
        [SerializeField] private float _faceUnitsPerTurn = 360;
        [Tooltip("Arc: sweep of the scale in degrees.")]
        [SerializeField] private float _arcDegrees = 270;
        [SerializeField] private float _min = 0;
        [SerializeField] private float _max = 100;
        [SerializeField] private float _majorEvery = 90;
        [SerializeField, Min(0)] private int _minorPerMajor = 2;
        [Tooltip("Labels for the major ticks, in order. Empty = no labels.")]
        [SerializeField] private string[] _labels = { };
        [Tooltip("Arc: values from here to max are painted red. Set above max for none.")]
        [SerializeField] private float _redFrom = float.MaxValue;
        [SerializeField] private Hand[] _hands = { new Hand() };

        private readonly List<Needle> _needles = new List<Needle>();
        private PixelCanvas _handCanvas;
        private Sprite _handSprite;
        private Sprite _plateSprite;
        private float[] _drawnAngles;

        private void Awake()
        {
            foreach (var hand in _hands)
            {
                var needle = new Needle(new NeedleSettings
                {
                    Stiffness = hand.Stiffness,
                    DampingRatio = hand.DampingRatio,
                    MaxSpeed = hand.MaxSpeed,
                    Period = _face == FaceKind.FullCircle ? hand.UnitsPerTurn : 0,
                }, _face == FaceKind.Arc ? _min : 0);
                _needles.Add(needle);
            }
            _drawnAngles = new float[_hands.Length];
            for (int i = 0; i < _drawnAngles.Length; i++) _drawnAngles[i] = float.NaN;

            int size = _radius * 2 + 1;
            int width = size + 10, height = size + 20;
            var plate = PlateArt.Draw(width, height, _title, DrawFace);
            _plateSprite = plate.ToSprite(name + "_plate", width / 2, height - 5 - _radius - 1);
            CreateChild("Plate", 0).sprite = _plateSprite;

            _handCanvas = new PixelCanvas(size, size);
            _handSprite = _handCanvas.ToDynamicSprite(name + "_hands", _radius, _radius);
            CreateChild("Hands", 2).sprite = _handSprite;
        }

        private void OnEnable()
        {
            foreach (var needle in _needles) SimulationRunner.Register(needle);
        }

        private void OnDisable()
        {
            foreach (var needle in _needles) SimulationRunner.Unregister(needle);
        }

        private void OnDestroy()
        {
            foreach (var sprite in new[] { _plateSprite, _handSprite })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        /// <summary>Set up the dial; used by the editor to build scenes (call before Play).</summary>
        public void Configure(string title, int radius, FaceKind face, float faceUnitsPerTurn, float arcDegrees,
            float min, float max, float majorEvery, int minorPerMajor, string[] labels, float redFrom, Hand[] hands)
        {
            _title = title;
            _radius = radius;
            _face = face;
            _faceUnitsPerTurn = faceUnitsPerTurn;
            _arcDegrees = arcDegrees;
            _min = min;
            _max = max;
            _majorEvery = majorEvery;
            _minorPerMajor = minorPerMajor;
            _labels = labels;
            _redFrom = redFrom;
            _hands = hands;
        }

        /// <summary>Where hand <paramref name="hand"/> should point, in face units.</summary>
        public void SetTarget(int hand, double value)
        {
            if (hand < 0 || hand >= _needles.Count) return;
            _needles[hand].Target = _face == FaceKind.Arc ? Math.Max(_min, Math.Min(_max, value)) : value;
        }

        /// <summary>Put a hand on a value at once (on load, without a swing).</summary>
        public void Snap(int hand, double value)
        {
            if (hand >= 0 && hand < _needles.Count) _needles[hand].Snap(value);
        }

        public double Shown(int hand) => _needles[hand].Value;

        private void LateUpdate()
        {
            bool changed = false;
            for (int i = 0; i < _hands.Length; i++)
            {
                float angle = HandAngle(i, _needles[i].Value);
                if (float.IsNaN(_drawnAngles[i]) || Mathf.Abs(Mathf.DeltaAngle(angle, _drawnAngles[i])) >= 0.5f)
                {
                    _drawnAngles[i] = angle;
                    changed = true;
                }
            }
            if (!changed) return;

            _handCanvas.Clear();
            for (int i = 0; i < _hands.Length; i++) DrawHand(_hands[i], _drawnAngles[i]);
            float c = _radius + 0.5f;
            _handCanvas.Disc(c, c, 2.5f, PlaceholderPalette.BrassDark);
            _handCanvas.Disc(c, c, 1.5f, PlaceholderPalette.Brass);
            _handCanvas.WriteTo(_handSprite.texture);
        }

        // --- Geometry: angles clockwise from straight up, in degrees ---

        private float FaceAngle(float value) => _face == FaceKind.FullCircle
            ? value / _faceUnitsPerTurn * 360f
            : -_arcDegrees / 2f + (value - _min) / (_max - _min) * _arcDegrees;

        private float HandAngle(int hand, double value) => _face == FaceKind.FullCircle
            ? (float)(value / _hands[hand].UnitsPerTurn * 360.0)
            : FaceAngle((float)value);

        // --- Placeholder art ---

        private void DrawFace(PixelCanvas plate)
        {
            float cx = plate.Width / 2 + 0.5f;
            float cy = plate.Height - 5 - _radius - 0.5f;
            plate.Disc(cx, cy, _radius + 2.5f, PlaceholderPalette.PlateDark);
            plate.Disc(cx, cy, _radius + 1.5f, PlaceholderPalette.Brass);
            plate.Disc(cx, cy, _radius, PlaceholderPalette.Engraving);

            if (_face == FaceKind.Arc && _redFrom < _max)
                for (float v = Mathf.Max(_redFrom, _min); v <= _max; v += (_max - _min) / 200f)
                    Mark(plate, cx, cy, FaceAngle(v), _radius - 4, _radius - 1, PlaceholderPalette.Red);

            float span = _face == FaceKind.FullCircle ? _faceUnitsPerTurn : _max - _min;
            float start = _face == FaceKind.FullCircle ? 0 : _min;
            int majors = Mathf.Max(1, Mathf.RoundToInt(span / _majorEvery));
            int last = _face == FaceKind.FullCircle ? majors - 1 : majors;
            float minorStep = _majorEvery / (_minorPerMajor + 1);
            for (int m = 0; m <= last; m++)
            {
                float value = start + m * _majorEvery;
                float angle = FaceAngle(value);
                Mark(plate, cx, cy, angle, _radius - 5, _radius - 1, PlaceholderPalette.Slot);
                if (m < _labels.Length && !string.IsNullOrEmpty(_labels[m]))
                {
                    float a = angle * Mathf.Deg2Rad;
                    float lr = _radius - 10;
                    int lx = Mathf.RoundToInt(cx + Mathf.Sin(a) * lr - PixelFont.Measure(_labels[m]) / 2f - 0.5f);
                    int ly = Mathf.RoundToInt(cy + Mathf.Cos(a) * lr - 3f);
                    plate.Text(lx, ly, _labels[m], PlaceholderPalette.PlateDark);
                }
                if (m == last && _face == FaceKind.Arc) break;
                for (int k = 1; k <= _minorPerMajor; k++)
                    Mark(plate, cx, cy, FaceAngle(value + k * minorStep), _radius - 3, _radius - 1, PlaceholderPalette.Plate);
            }
        }

        private static void Mark(PixelCanvas c, float cx, float cy, float angle, float from, float to, Color32 colour)
        {
            float a = angle * Mathf.Deg2Rad;
            float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
            c.Line(cx - 0.5f + sx * from, cy - 0.5f + sy * from, cx - 0.5f + sx * to, cy - 0.5f + sy * to, colour);
        }

        private void DrawHand(Hand hand, float angle)
        {
            Color32 colour = hand.Colour switch
            {
                HandColour.Brass => PlaceholderPalette.BrassDark,
                HandColour.Red => PlaceholderPalette.Red,
                _ => PlaceholderPalette.Slot,
            };
            float a = angle * Mathf.Deg2Rad;
            float sx = Mathf.Sin(a), sy = Mathf.Cos(a);
            // A short tail behind the pivot, like a real needle's counterweight.
            _handCanvas.Line(_radius - sx * 3, _radius - sy * 3, _radius + sx * hand.Length, _radius + sy * hand.Length, colour, hand.Width);
            if (hand.Colour == HandColour.Brass)
                _handCanvas.Line(_radius + sx * 2, _radius + sy * 2, _radius + sx * (hand.Length - 1), _radius + sy * (hand.Length - 1), PlaceholderPalette.Brass);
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
