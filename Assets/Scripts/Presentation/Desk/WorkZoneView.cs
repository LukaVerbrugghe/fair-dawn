using System.Collections.Generic;
using FairDawn.Presentation.Audio;
using FairDawn.Presentation.Placeholder;
using FairDawn.Presentation.Ships;
using FairDawn.Simulation.Intercom;
using UnityEngine;

namespace FairDawn.Presentation.Desk
{
    /// <summary>
    /// The command post's desk (GDD section 4): intercom items torn off the printer lie here as
    /// slips, readable in full, on top of the chart. Slips stay inside the desk's bounds; the bin
    /// in its corner takes the ones dropped on it. Along the top edge, over the chart, runs the file: a click on
    /// a paper files it there as a small tab, a click on the tab opens it where it lay. At the end
    /// of a day the desk is cleared. Which slips lie where is the player's own
    /// desk, so it lives here in presentation, not in the simulation.
    /// </summary>
    public sealed class WorkZoneView : MonoBehaviour
    {
        private const int FirstOrder = 100;  // above every control on the panels
        private const int BinWidth = 30;
        private const int BinHeight = 26;
        private const int FileBottom = 124;  // a paper let go above this line is filed
        private const int FileLeft = -145;   // between the intercom and the frame
        private const int FileWidth = 261;
        private const int TabMost = 76;

        [Tooltip("Where slips may lie, in native pixels around this object.")]
        [SerializeField] private RectInt _bounds = new RectInt(-238, -133, 476, 266);
        [Tooltip("The bin's centre, in native pixels around this object.")]
        [SerializeField] private Vector2Int _binCentre = new Vector2Int(-226, -118);
        [SerializeField] private AudioSource _audio;
        [Tooltip("The shared ship, for the campaign's date on the papers. Empty: no dates.")]
        [SerializeField] private ShipHost _ship;

        private readonly List<DocumentView> _slips = new List<DocumentView>();
        private SpriteRenderer _bin;
        private Sprite _binIdle, _binOpen, _binKeep;

        private readonly List<DocumentView> _filed = new List<DocumentView>(); // left to right; also in _slips
        private Rect _bookSlot;
        private Simulation.Campaign.CampaignRun _campaign;

        public IReadOnlyList<DocumentView> Slips => _slips;

        /// <summary>A day ended: every paper is taken away.</summary>
        public event System.Action Cleared;

        /// <summary>The rulebook is held over its slot.</summary>
        public bool BookOverSlot { get; private set; }

        /// <summary>The rulebook's slot tells the desk where it is.</summary>
        public void SetBookSlot(Vector3 world, int width, int height)
        {
            Vector2 p = Pixels(transform.InverseTransformPoint(world));
            _bookSlot = new Rect(p.x - width / 2f, p.y - height / 2f, width, height);
        }

        private void Update()
        {
            if (_campaign != null || _ship == null || _ship.Campaign == null) return;
            _campaign = _ship.Campaign;
            _campaign.DayEnded += Clear;
        }

        /// <summary>Today's day number in the campaign (0 without one): the rulebook shows it.</summary>
        public int Today => _ship != null && _ship.Campaign != null ? _ship.Campaign.Day : 0;

        public AudioSource Audio => _audio;

        private void Awake()
        {
            _binIdle = DrawBin(false);
            _binOpen = DrawBin(true);
            _binKeep = DrawBin(false, keep: true);
            var go = new GameObject("Bin");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = ToLocal(_binCentre);
            _bin = go.AddComponent<SpriteRenderer>();
            _bin.sprite = _binIdle;
            _bin.sortingOrder = 3;
        }

        private void OnDestroy()
        {
            if (_campaign != null) _campaign.DayEnded -= Clear;
            foreach (var sprite in new[] { _binIdle, _binOpen, _binKeep })
                if (sprite != null) { Destroy(sprite.texture); Destroy(sprite); }
        }

        /// <summary>
        /// Tear <paramref name="message"/> off the printer as a slip held at the mouse.
        /// <paramref name="world"/> is where the mouse is; the slip is grabbed near its top edge.
        /// </summary>
        public DocumentView Take(IntercomMessage message, Vector3 world)
        {
            var slip = Hold($"Slip {message.Number:000}", message, null, world);
            Play(ControlSounds.Paper, 0.9f, 1.15f); // the tear
            return slip;
        }

        /// <summary>Lay a document that is not an intercom item (the rulebook from its slot) in the hand at <paramref name="world"/>.</summary>
        public DocumentView Take(object document, string documentName, Vector3 world)
        {
            var paper = Hold(documentName, null, document, world);
            Play(ControlSounds.Paper, 0.7f, 0.85f); // pulled out of its slot
            return paper;
        }

        private DocumentView Create(string objectName, IntercomMessage message, object document)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            var paper = go.AddComponent<DocumentView>();
            paper.UseAudio(_audio);
            paper.Init(this, message, document);
            _slips.Add(paper);
            return paper;
        }

        private DocumentView Hold(string objectName, IntercomMessage message, object document, Vector3 world)
        {
            var paper = Create(objectName, message, document);
            // Put the paper so the mouse holds it just under its top edge, in the middle.
            Vector3 local = transform.InverseTransformPoint(world) * PixelCanvas.PixelsPerUnit;
            var grab = new Vector2(0, paper.Height / 2f - 4);
            paper.transform.localPosition = ToLocal(new Vector2(Mathf.Round(local.x - grab.x), Mathf.Round(local.y - grab.y)));
            paper.BeginHeld(grab);
            return paper;
        }

        /// <summary>The topmost paper under a world point, and the point in its own pixels.</summary>
        public DocumentView PaperAt(Vector3 world, out Vector2 localPixels)
        {
            for (int i = _slips.Count - 1; i >= 0; i--)
            {
                var paper = _slips[i];
                if (paper.Filed) continue;
                Vector3 local = paper.transform.InverseTransformPoint(world) * PixelCanvas.PixelsPerUnit;
                if (Mathf.Abs(local.x) <= paper.Width / 2f && Mathf.Abs(local.y) <= paper.Height / 2f)
                {
                    localPixels = local;
                    return paper;
                }
            }
            localPixels = default;
            return null;
        }

        public void BringToFront(DocumentView slip)
        {
            _slips.Remove(slip);
            _slips.Add(slip);
            for (int i = 0; i < _slips.Count; i++) _slips[i].SetOrder(FirstOrder + i * 2);
        }

        /// <summary>Whether another open paper lies over part of this one.</summary>
        public bool Covered(DocumentView paper)
        {
            for (int i = _slips.IndexOf(paper) + 1; i < _slips.Count; i++)
                if (!_slips[i].Filed && Overlap(_slips[i], Pixels(paper.transform.localPosition), paper) > 0) return true;
            return false;
        }

        private static float Overlap(DocumentView other, Vector2 at, DocumentView paper)
        {
            Vector2 p = Pixels(other.transform.localPosition);
            float w = (other.Width + paper.Width) / 2f - Mathf.Abs(p.x - at.x), h = (other.Height + paper.Height) / 2f - Mathf.Abs(p.y - at.y);
            return w <= 0 || h <= 0 ? 0 : Mathf.Min(w, paper.Width, other.Width) * Mathf.Min(h, paper.Height, other.Height);
        }

        // ---- The file along the top edge --------------------------------------------------------

        /// <summary>Put a paper away as a tab.</summary>
        public void File(DocumentView paper)
        {
            if (paper.Filed) return;
            _filed.Add(paper);
            paper.SetFiled(true);
            LayOutFile();
            Play(ControlSounds.Paper, 0.5f, 1.3f);
        }

        /// <summary>Take a paper out of the file; <paramref name="slide"/> lays it on the desk where it lay before, or on the emptiest spot.</summary>
        public void Open(DocumentView paper, bool slide)
        {
            if (!_filed.Remove(paper)) return;
            paper.SetFiled(false);
            LayOutFile();
            BringToFront(paper);
            if (!slide) return;
            paper.SlideTo(ToLocal(paper.OpenAt ?? FreeSpot(paper)));
            Play(ControlSounds.Paper, 0.6f, 1f);
        }

        private void LayOutFile()
        {
            if (_filed.Count == 0) return;
            int step = Mathf.Min(TabMost + 2, FileWidth / _filed.Count);
            for (int i = 0; i < _filed.Count; i++)
                _filed[i].SetTab(ToLocal(new Vector2(FileLeft + i * step + (step - 2) / 2, 135 - DocumentArt.TabHeight / 2)), step - 2);
        }

        /// <summary>Where a paper covers the least of the others, as near the middle of the chart as possible.</summary>
        private Vector2 FreeSpot(DocumentView paper)
        {
            float hw = paper.Width / 2f, hh = paper.Height / 2f;
            Vector2 best = Vector2.zero;
            float least = float.MaxValue;
            for (float x = _bounds.xMin + 6 + hw; x <= _bounds.xMax - 6 - hw; x += 12)
            for (float y = Mathf.Min(_bounds.yMin + 10, FileBottom - 2 * hh) + hh; y <= FileBottom - hh; y += 12)
            {
                var at = new Vector2(x, y);
                float cost = (at - new Vector2(0, 30)).magnitude;
                foreach (var other in _slips)
                    if (other != paper && !other.Filed) cost += Overlap(other, at, paper);
                if (cost >= least) continue;
                least = cost;
                best = at;
            }
            return best;
        }

        /// <summary>A held slip moved: open the bin's lid while it is over the bin. For an order still in play the lid stays shut.</summary>
        public void Hover(DocumentView slip)
        {
            BookOverSlot = OverSlot(slip);
            _bin.sprite = BookOverSlot || !OverBin(slip) ? _binIdle : MustKeep(slip) ? _binKeep : _binOpen;
        }

        private bool OverSlot(DocumentView slip) =>
            slip.Document is Simulation.Campaign.Rulebook && (_bookSlot.Contains(slip.Pointer) || _bookSlot.Contains(Pixels(slip.transform.localPosition)));

        /// <summary>Put the rulebook that lies on the desk or in the file back in its slot.</summary>
        public void ReturnBook()
        {
            var book = _slips.Find(s => s.Document is Simulation.Campaign.Rulebook);
            if (book == null) return;
            Remove(book);
            Play(ControlSounds.Thud, 0.35f, 1.3f);
        }

        private void Remove(DocumentView slip)
        {
            _slips.Remove(slip);
            if (_filed.Remove(slip)) LayOutFile();
            Destroy(slip.gameObject);
        }

        /// <summary>An order that is not decided and finished yet: the desk never loses it.</summary>
        private bool MustKeep(DocumentView slip) =>
            _ship != null && _ship.Campaign != null && _ship.Campaign.IsOpen(slip.Order);

        /// <summary>File an item that ran off the end of the printer's paper.</summary>
        public void Deliver(IntercomMessage message, Vector3 world)
        {
            var slip = Create($"Slip {message.Number:000}", message, null);
            slip.transform.localPosition = ToLocal(Pixels(transform.InverseTransformPoint(world)));
            BringToFront(slip);
            File(slip);
            slip.ForgetSpot(); // it never lay on the desk
        }

        public void Dropped(DocumentView slip)
        {
            _bin.sprite = _binIdle;
            BookOverSlot = false;
            if (slip.Document is Simulation.Campaign.Rulebook && (OverSlot(slip) || OverBin(slip)))
            {
                ReturnBook();
                return;
            }
            if (OverBin(slip) && MustKeep(slip))
            {
                // The lid is shut: the order slides back to where it was picked up.
                Play(ControlSounds.Rattle, 0.5f, 1f);
                slip.SlideTo(ToLocal(OnDesk(slip, Pixels(slip.PickedUpAt))));
                return;
            }
            if (OverBin(slip))
            {
                Remove(slip);
                Play(ControlSounds.Thud, 0.35f, 1.6f);
                return;
            }
            if (slip.Pointer.y > FileBottom)
            {
                File(slip);
                return;
            }
            slip.transform.localPosition = ToLocal(OnDesk(slip, Pixels(slip.transform.localPosition)));
            Play(ControlSounds.Paper, 0.5f, 1.1f); // paper laid down
        }

        /// <summary>The nearest spot that keeps at least most of the slip on the desk.</summary>
        private Vector2 OnDesk(DocumentView slip, Vector2 p)
        {
            float hw = slip.Width / 2f, hh = slip.Height / 2f;
            float x = Mathf.Clamp(p.x, _bounds.xMin + hw - slip.Width * 0.6f, _bounds.xMax - hw + slip.Width * 0.6f);
            float y = Mathf.Clamp(p.y, _bounds.yMin + hh - slip.Height * 0.6f, FileBottom - hh); // the file stays in sight
            return new Vector2(Mathf.Round(x), Mathf.Round(y));
        }

        /// <summary>The day is over: yesterday's papers go, and the rulebook goes back in its slot.</summary>
        public void Clear()
        {
            _filed.Clear();
            foreach (var slip in _slips) Destroy(slip.gameObject);
            _slips.Clear();
            _bin.sprite = _binIdle;
            BookOverSlot = false;
            Cleared?.Invoke();
        }

        private bool OverBin(DocumentView slip)
        {
            // The hand or the slip's centre over the bin's opening counts, so a long slip goes in easily.
            return OverBin(slip.Pointer) || OverBin(Pixels(slip.transform.localPosition));
        }

        private bool OverBin(Vector2 p)
        {
            return Mathf.Abs(p.x - _binCentre.x) <= BinWidth / 2f + 6 && Mathf.Abs(p.y - _binCentre.y) <= BinHeight / 2f + 6;
        }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }

        private static Vector2 Pixels(Vector3 local) => new Vector2(local.x, local.y) * PixelCanvas.PixelsPerUnit;

        private static Vector3 ToLocal(Vector2 pixels) =>
            new Vector3(Mathf.Round(pixels.x) / PixelCanvas.PixelsPerUnit, Mathf.Round(pixels.y) / PixelCanvas.PixelsPerUnit, 0);

        /// <summary>A small metal bin seen from the front, with BIN stencilled on it; the lid tilts open.</summary>
        private static Sprite DrawBin(bool open, bool keep = false)
        {
            var c = new PixelCanvas(BinWidth, BinHeight);
            int bodyTop = BinHeight - 6;
            c.Fill(3, 0, BinWidth - 6, bodyTop, PlaceholderPalette.PlateDark);
            c.Fill(4, 1, BinWidth - 8, bodyTop - 2, PlaceholderPalette.Plate);
            for (int x = 8; x < BinWidth - 6; x += 5) c.Fill(x, 3, 1, bodyTop - 6, PlaceholderPalette.PlateDark);
            c.Fill(BinWidth / 2 - 7, bodyTop / 2 - 3, 15, 7, PlaceholderPalette.Plate);
            string label = keep ? "KEEP" : "BIN";
            c.Text(BinWidth / 2 - PixelFont.Measure(label) / 2, bodyTop / 2 - 2, label, keep ? PlaceholderPalette.RedLight : PlaceholderPalette.Engraving);
            if (open)
            {
                c.Fill(3, bodyTop, BinWidth - 6, 2, PlaceholderPalette.Slot);
                c.Line(2, bodyTop + 2, BinWidth - 8, BinHeight - 1, PlaceholderPalette.PlateLight, 2);
            }
            else
            {
                c.Fill(1, bodyTop, BinWidth - 2, 3, PlaceholderPalette.PlateLight);
                c.Fill(BinWidth / 2 - 3, bodyTop + 3, 6, 2, PlaceholderPalette.PlateDark);
            }
            return c.ToSprite(keep ? "bin_keep" : open ? "bin_open" : "bin", BinWidth / 2, BinHeight / 2);
        }
    }
}
