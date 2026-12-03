using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using PianoGlass.Song;

namespace PianoGlass.UI
{
    /// <summary>One song in the list, as the view shows it.</summary>
    public sealed class SongListItem
    {
        public string Title, Detail, Best;
        /// <summary>From the player's own Songs folder: the "Your song" tag (#40).</summary>
        public bool Yours;
        public bool CanLoad = true;
        /// <summary>The song loaded right now: its row is lit.</summary>
        public bool IsCurrent;
    }

    /// <summary>
    /// The song list and the "which hand" step, on the overhaul's glass
    /// (approved previews 05 and 06, round 2b, 2026-12-02). Only builds and
    /// fills: SongPicker decides when it shows and what a press does, and
    /// the overhaul preview builds this same view with sample songs, so the
    /// pictures are the real thing. Canvas millimetres from the centre.
    /// </summary>
    public sealed class SongPickerView
    {
        // ---- The list (05) ---------------------------------------------------
        public const float ListW = 520f, Pad = 22f, RowH = 58f, RowGap = 8f, HeaderH = 67f, FooterH = 34f;
        private const float Inner = ListW - Pad * 2f, Left = -ListW * 0.5f + Pad;
        private const float TagW = 80f, TagH = 22f;

        // ---- The hand step (06), the same frame as the setup steps ----------
        public const float StepW = 560f, StepH = 420f, TileH = 170f, TileGap = 16f;

        /// <summary>Picked or current, softly lit (a big area: fainter than a pill).</summary>
        public static readonly Color LitSoft = new Color(0.80f, 0.84f, 0.90f, 0.13f);
        public static readonly Color Greyed = new Color(0.40f, 0.42f, 0.45f, 0.10f);
        private static readonly Color YourSongTint = new Color(0.70f, 0.61f, 0.94f, 0.40f);

        /// <summary>The list's height for <paramref name="rows"/> rows a page:
        /// header, rows, 14 mm, the footer, padding.</summary>
        public static float ListH(int rows)
        {
            int n = Mathf.Clamp(rows, 1, SongLibrary.RowsPerPage);
            return HeaderH + n * RowH + (n - 1) * RowGap + 14f + FooterH + Pad;
        }

        private sealed class Row
        {
            public GlassButton Button;
            public TextMeshProUGUI Title, Detail, Best, BestLabel;
            public GlassPanel Tag;
        }

        private readonly GlassBuilder _g;
        private readonly RectTransform _canvas;
        private readonly GameObject _list, _hands;
        private readonly Row[] _rows = new Row[SongLibrary.RowsPerPage];
        private readonly GlassButton _previous, _next;
        private readonly TextMeshProUGUI _footer;
        private TextMeshProUGUI _handSong;
        private readonly GlassButton[] _handTiles = new GlassButton[3];
        private readonly Transform[] _handKeys = new Transform[3];
        private int _rowsShown = SongLibrary.RowsPerPage;

        public event Action<int> RowPressed;
        public event Action<int> PagePressed;
        public event Action ClosePressed;
        public event Action<PracticeHand> HandPressed;
        public event Action BackPressed;

        public static readonly PracticeHand[] Hands = { PracticeHand.Left, PracticeHand.Right, PracticeHand.Both };

        public SongPickerView(GlassBuilder g, RectTransform canvas)
        {
            _g = g;
            _canvas = canvas;
            _list = Holder("List");
            _hands = Holder("Hand");

            // ---- List ----
            Transform root = _list.transform;
            float top = ListH(SongLibrary.RowsPerPage) * 0.5f;
            _g.Label(root, "<b>Songs</b>", 26f, _g.Primary, new Vector2(Left, top - 18f), GlassAnchor.TopLeft, 200f);
            _g.Button(root, new Vector2(-Left - 40f, top - 34f), new Vector2(80f, 34f), "Close", () => ClosePressed?.Invoke(),
                      out _, fontSize: 14.5f).name = "Close";
            for (int i = 0; i < _rows.Length; i++) _rows[i] = BuildRow(root, i);

            _previous = _g.Button(root, Vector2.zero, new Vector2(80f, FooterH), "Prev", () => PagePressed?.Invoke(-1),
                                  out _, fontSize: 14.5f);
            _next = _g.Button(root, Vector2.zero, new Vector2(80f, FooterH), "Next", () => PagePressed?.Invoke(+1),
                              out _, fontSize: 14.5f);
            _footer = _g.Label(root, "", 13f, _g.Secondary, Vector2.zero, GlassAnchor.Centre, 200f);

            // ---- Which hand ----
            BuildHandStep(_hands.transform);
            ShowHands(false);
        }

        /// <summary>The root of the list or the hand step: a full-size holder
        /// so the two swap as one.</summary>
        private GameObject Holder(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvas, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return go;
        }

        private Row BuildRow(Transform root, int slot)
        {
            var row = new Row();
            GlassPanel glass = _g.Glass(root, GlassStyle.Row, Vector2.zero, new Vector2(Inner, RowH), 1.4f, name: $"Row_{slot}");
            var button = glass.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.onClick.AddListener(() => RowPressed?.Invoke(slot));
            row.Button = glass.gameObject.AddComponent<GlassButton>();
            row.Button.Init(RowFill);
            Transform t = glass.transform;

            // Title and best share a baseline (same size, same y); the detail
            // and "best" share the lower one.
            const float upper = 11f, lower = -12f;
            float lowerBaseline = lower - _g.OnBaseline(0f, 13f);
            row.Title = _g.Label(t, "", 18f, _g.Primary, new Vector2(-Inner * 0.5f + 16f, upper), GlassAnchor.Left, 340f);
            row.Detail = _g.Label(t, "", 13f, _g.Secondary, new Vector2(-Inner * 0.5f + 16f, lower), GlassAnchor.Left, 340f);
            row.Best = _g.Label(t, "", 18f, _g.Primary, new Vector2(Inner * 0.5f - 16f, upper), GlassAnchor.Right, 80f);
            row.BestLabel = _g.Label(t, "best", 11.5f, _g.Secondary, new Vector2(Inner * 0.5f - 16f, _g.OnBaseline(lowerBaseline, 11.5f)),
                                     GlassAnchor.Right, 80f);
            row.Tag = _g.Glass(t, GlassStyle.Pill, new Vector2(0f, upper), new Vector2(TagW, TagH), 1f, YourSongTint, order: 3, name: "YourSong");
            _g.Label(row.Tag.transform, "Your song", 11.5f, _g.Primary, Vector2.zero, GlassAnchor.Centre, TagW);
            return row;
        }

        private Color RowFill => _g.Tokens != null ? _g.Tokens.row.tint : new Color(0.55f, 0.58f, 0.62f, 0.12f);

        /// <summary>Fills one page. <paramref name="rowsAPage"/> sets the
        /// panel's height (the most rows any page shows), so paging never
        /// resizes it; a short last page leaves its spare rows empty.</summary>
        public void ShowList(IReadOnlyList<SongListItem> items, int rowsAPage, int page, int pageCount, int totalSongs)
        {
            _rowsShown = Mathf.Clamp(rowsAPage, 1, SongLibrary.RowsPerPage);
            float h = ListH(_rowsShown), top = h * 0.5f, bottom = -top;
            if (!_hands.activeSelf) _canvas.sizeDelta = new Vector2(ListW, h);

            // Header: the title and Close hang from the top edge.
            Place(_list.transform.GetChild(0), new Vector2(Left, top - 18f));
            Place(_list.transform.Find("Close"), new Vector2(-Left - 40f, top - 34f));

            for (int i = 0; i < _rows.Length; i++)
            {
                Row row = _rows[i];
                SongListItem item = i < items.Count ? items[i] : null;
                row.Button.gameObject.SetActive(item != null && i < _rowsShown);
                if (item == null) continue;
                Place(row.Button.transform, new Vector2(0f, top - HeaderH - RowH * 0.5f - i * (RowH + RowGap)));
                row.Title.text = $"<b>{item.Title}</b>";
                row.Title.color = item.CanLoad ? _g.Primary : _g.Secondary;
                row.Detail.text = item.Detail;
                row.Best.text = $"<b>{item.Best}</b>";
                row.Best.gameObject.SetActive(item.CanLoad);
                row.BestLabel.gameObject.SetActive(item.CanLoad);
                row.Button.Button.interactable = item.CanLoad;
                row.Button.SetFill(!item.CanLoad ? Greyed : item.IsCurrent ? LitSoft : RowFill);

                // The tag sits 12 mm after the title's own width.
                row.Tag.gameObject.SetActive(item.Yours);
                float titleMax = Inner - 32f - 96f - (item.Yours ? TagW + 12f : 0f);
                float titleW = Mathf.Min(row.Title.GetPreferredValues(row.Title.text).x, titleMax);
                row.Title.rectTransform.sizeDelta = new Vector2(titleMax, row.Title.rectTransform.sizeDelta.y);
                if (item.Yours)
                    Place(row.Tag.transform, new Vector2(-Inner * 0.5f + 16f + titleW + 12f + TagW * 0.5f, 11f));
            }

            // Footer: Prev, "1 of 2", Next across the bottom when paged;
            // otherwise just how many songs there are.
            float fy = bottom + Pad + FooterH * 0.5f;
            bool paged = pageCount > 1;
            _previous.gameObject.SetActive(paged);
            _next.gameObject.SetActive(paged);
            Place(_previous.transform, new Vector2(Left + 40f, fy));
            Place(_next.transform, new Vector2(-Left - 40f, fy));
            Place(_footer.transform, new Vector2(0f, fy));
            _footer.text = paged ? $"{page + 1} of {pageCount}" : totalSongs == 1 ? "1 song" : $"{totalSongs} songs";
            if (paged)
            {
                GlassBuilder.Set(_previous, page > 0);
                GlassBuilder.Set(_next, page < pageCount - 1);
            }
        }

        private static void Place(Transform t, Vector2 at)
        {
            if (t != null) ((RectTransform)t).anchoredPosition = at;
        }

        // ------------------------------------------------------------------
        // Which hand
        // ------------------------------------------------------------------

        private void BuildHandStep(Transform root)
        {
            float top = StepH * 0.5f, left = -StepW * 0.5f + Pad, inner = StepW - Pad * 2f;
            _g.StepDots(root, new Vector2(0f, top - 28f), 2, 1);
            _g.Label(root, "<b>Which hand?</b>", 26f, _g.Primary, new Vector2(0f, top - 66f), GlassAnchor.Centre, 400f);
            _handSong = _g.Label(root, "", 15f, _g.Secondary, new Vector2(0f, top - 96f), GlassAnchor.Centre, 400f);

            string[] labels = { "Left hand", "Right hand", "Both hands" };
            float tileW = (inner - TileGap * 2f) / 3f, tileY = TileCentre(StepH);
            for (int i = 0; i < 3; i++)
            {
                PracticeHand hand = Hands[i];
                float cx = left + tileW * 0.5f + i * (tileW + TileGap);
                GlassPanel tile = _g.Glass(root, GlassStyle.Row, new Vector2(cx, tileY), new Vector2(tileW, TileH), 1.4f,
                                           name: labels[i]);
                var button = tile.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.onClick.AddListener(() => HandPressed?.Invoke(hand));
                _handTiles[i] = tile.gameObject.AddComponent<GlassButton>();
                _handTiles[i].Init(RowFill);
                // Picture and label as one group, centred in the tile.
                var keys = new GameObject("Keys", typeof(RectTransform)).transform;
                keys.SetParent(tile.transform, false);
                _handKeys[i] = keys;
                _g.Label(tile.transform, $"<b>{labels[i]}</b>", 17f, _g.Primary, new Vector2(0f, -44f), GlassAnchor.Centre, tileW);
            }
            // Back: 22 mm from the left and bottom edges, in line with the tiles.
            _g.Button(root, new Vector2(left + 50f, -top + Pad + 20f), new Vector2(100f, 40f), "Back",
                      () => BackPressed?.Invoke(), out _, fontSize: 15f);
        }

        /// <summary>Tiles sit centred between the question and the Back row,
        /// so the space above and below them is the same.</summary>
        public static float TileCentre(float h) => ((h * 0.5f - 108f) + (-h * 0.5f + Pad + 40f)) * 0.5f;

        /// <summary>The hand step for <paramref name="songTitle"/>: the last
        /// hand played lit, each keyboard in the player's hand colours.</summary>
        public void ShowHandStep(string songTitle, PracticeHand lastHand, Color left, Color right)
        {
            _handSong.text = songTitle;
            for (int i = 0; i < 3; i++)
            {
                _handTiles[i].SetFill(Hands[i] == lastHand ? LitSoft : RowFill);
                Transform keys = _handKeys[i];
                for (int c = keys.childCount - 1; c >= 0; c--)
                {
                    GameObject old = keys.GetChild(c).gameObject;
                    // The overhaul preview builds this in the editor, where Destroy waits forever.
                    if (Application.isPlaying) UnityEngine.Object.Destroy(old);
                    else UnityEngine.Object.DestroyImmediate(old);
                }
                bool l = Hands[i] != PracticeHand.Right, r = Hands[i] != PracticeHand.Left;
                _g.MiniKeys(keys, new Vector2(0f, 16f), 112f, l ? left : (Color?)null, r ? right : (Color?)null);
            }
            ShowHands(true);
        }

        public void ShowHands(bool on)
        {
            _list.SetActive(!on);
            _hands.SetActive(on);
            _canvas.sizeDelta = on ? new Vector2(StepW, StepH) : new Vector2(ListW, ListH(_rowsShown));
        }

        public bool HandsShowing => _hands.activeSelf;

        public IReadOnlyList<GlassButton> RowButtons
        {
            get
            {
                var list = new List<GlassButton>();
                foreach (Row r in _rows) list.Add(r.Button);
                return list;
            }
        }

        public GlassButton HandButton(PracticeHand hand) => _handTiles[Array.IndexOf(Hands, hand)];
    }
}
