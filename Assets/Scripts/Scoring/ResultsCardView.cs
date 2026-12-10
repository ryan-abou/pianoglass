using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using PianoGlass.UI;
using PianoGlass.Study;

namespace PianoGlass.Scoring
{
    /// <summary>
    /// The results card's glass (overhaul pictures 03 and 04, approved
    /// 2026-12-02). The card, top to bottom: the title and its line, a
    /// "New best" chip; the grade tile and the big accuracy, each hand under
    /// it on a both-hands attempt; wrong notes, missed notes, best combo; the
    /// suggestion and its button. Retry, Songs and More info under the card,
    /// exactly as wide as it. More info slides out to the right: the bar
    /// pills (tap to choose bars to loop), the note counts, the timing spread
    /// and recent attempts; its top lines up with the card's and its bottom
    /// with the buttons. A few see-through petals float around a New best.
    ///
    /// Only builds and fills: ResultsCard decides what it says and when it
    /// shows, and the overhaul preview builds this same view. Canvas
    /// millimetres from the card's centre.
    /// </summary>
    public sealed class ResultsCardView
    {
        public const float W = 460f, H = 330f, Pad = 24f, Gap = 14f, ButtonH = 46f, ButtonGap = 10f;
        public const float InfoW = 360f, InfoPad = 22f, InfoH = H + Gap + ButtonH;
        private const float Left = -W * 0.5f + Pad, Right = W * 0.5f - Pad, Inner = W - Pad * 2f, Top = H * 0.5f;
        private const float Tile = 84f, HeroY = Top - 84f - Tile * 0.5f;
        private const float StatH = 58f, SugH = 50f;
        private const float RowY = HeroY - Tile * 0.5f - Gap - StatH * 0.5f;
        private const float SugY = RowY - StatH * 0.5f - Gap - SugH * 0.5f;
        private const float LoopH = 34f, LoopInset = (SugH - LoopH) * 0.5f, LoopMinW = 120f;
        private const float InfoLeft = -InfoW * 0.5f + InfoPad, InfoInner = InfoW - InfoPad * 2f, InfoTop = InfoH * 0.5f;
        /// <summary>The panel sits this far behind the card, in mm: tucked, it hides behind it.</summary>
        private const float InfoBehind = 6f;
        private const float BarsY = InfoTop - 66f, NotesY = BarsY - 96f, TimingY = NotesY - 52f;
        private const float SpreadBase = TimingY - 70f, SpreadTall = 50f, SpreadGap = 6f;
        private const float RecentY = SpreadBase - 34f, RecentBase = -InfoTop + InfoPad, RecentTall = 30f, RecentGap = 14f;

        public static readonly Color Gold = GlassTokens.Hex("#FFE3A3");
        private static readonly Color UpGreen = GlassTokens.Hex("#B6E8CC");
        private static readonly Color ChipGold = new Color(0.98f, 0.86f, 0.55f, 0.30f);
        private static readonly Color Ink = new Color(0.08f, 0.09f, 0.11f);
        private static readonly Color Ring = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color Empty = new Color(0.5f, 0.55f, 0.6f, 0.3f);

        public event Action RetryPressed, SongsPressed, MoreInfoPressed, SuggestionPressed;
        /// <summary>A bar pill, by its index in the groups.</summary>
        public event Action<int> PillPressed;

        private readonly GlassBuilder _g;
        private readonly RectTransform _card;
        private readonly TextMeshProUGUI _title, _sub, _rank, _accuracy, _heroLine, _suggestion;
        private readonly TextMeshProUGUI[] _stats = new TextMeshProUGUI[3];
        private readonly GameObject _chip;
        private readonly GlassButton _suggestionButton, _retry, _songs, _moreInfo;
        private readonly TextMeshProUGUI _suggestionLabel, _moreInfoLabel;

        private readonly RectTransform _petals;
        private readonly CanvasGroup _petalGroup;
        private readonly List<(RectTransform rt, Vector2 at, float angle)> _petalParts = new List<(RectTransform, Vector2, float)>();

        private readonly RectTransform _info, _bars, _recent;
        private readonly TextMeshProUGUI _noteTotal, _average, _trend, _onlyOne;
        private readonly TextMeshProUGUI[] _noteValues = new TextMeshProUGUI[4], _noteLabels = new TextMeshProUGUI[4];
        private readonly GlassPanel[] _noteLines = new GlassPanel[4];
        private readonly GlassPanel[] _spread = new GlassPanel[TimingSpread.Bins];
        /// <summary>The chart's early / on time / late, and the line that
        /// takes the chart's place in wait mode (round 18).</summary>
        private readonly List<GameObject> _spreadLabels = new List<GameObject>();
        private TextMeshProUGUI _waitTiming;
        private readonly List<GameObject> _barParts = new List<GameObject>(), _recentParts = new List<GameObject>();
        private readonly List<GameObject> _rings = new List<GameObject>();
        private readonly List<TextMeshProUGUI> _barPercents = new List<TextMeshProUGUI>();
        /// <summary>More info's contents, and the sections under the bars:
        /// a second row of bar pills pushes them down and the panel grows.</summary>
        private RectTransform _infoContent;
        private RectTransform[] _underBars;
        /// <summary>Bar pills: at most this many a row; a second row below.</summary>
        private const int PillsARow = 8;
        private const float PillH = 38f, PillRowPitch = 44f, BarRowExtra = 34f;

        /// <summary>Opens and closes More info.</summary>
        public DetailsPanelTransition Details { get; }

        public ResultsCardView(GlassBuilder g, RectTransform card)
        {
            _g = g;
            _card = card;
            card.sizeDelta = new Vector2(W, H);

            // More info first: earlier in sibling order, so its text draws under the card's.
            _info = BuildInfo(out CanvasGroup[] sections, out _noteTotal, out _average, out _trend, out _onlyOne, out _bars, out _recent);
            Details = _info.gameObject.AddComponent<DetailsPanelTransition>();
            Details.Configure(new Vector2(W * 0.5f + Gap, Top - InfoTop), new Vector2(W * 0.5f - InfoW * 0.92f, Top - InfoTop),
                              sections, null);

            _petals = Container(card, "Petals");
            _petalGroup = _petals.gameObject.AddComponent<CanvasGroup>();
            _petalGroup.blocksRaycasts = false;
            BuildPetals();

            _title = g.Label(card, "", 21f, g.Primary, new Vector2(Left, Top - 22f), GlassAnchor.TopLeft, Inner);
            _sub = g.Label(card, "", 13.5f, g.Secondary, new Vector2(Left, Top - 50f), GlassAnchor.TopLeft, Inner);
            // The chip is centred on the title's line.
            float chipY = Top - 22f - 21f * 0.8f;
            _chip = g.Glass(card, GlassStyle.Pill, new Vector2(Right - 50f, chipY), new Vector2(100f, 30f), 1f, ChipGold, name: "NewBest").gameObject;
            // Overflow, not cut off: the star comes from a fallback font with a
            // taller line, and a cut-off label blanked the whole chip.
            g.Label(_chip.transform, "<b>★ New best</b>", 14f, g.Primary, Vector2.zero, GlassAnchor.Centre, 100f)
                .overflowMode = TextOverflowModes.Overflow;

            // Hero: the tile, and the number block centred on it.
            g.Glass(card, GlassStyle.Row, new Vector2(Left + Tile * 0.5f, HeroY), new Vector2(Tile, Tile), 1.4f, name: "RankTile");
            _rank = g.Label(card, "", 50f, g.Primary, new Vector2(Left + Tile * 0.5f, HeroY), GlassAnchor.Centre, Tile);
            _accuracy = g.Label(card, "", 64f, g.Primary, new Vector2(Left + Tile + 18f, HeroY + 12f), GlassAnchor.Left, 220f);
            g.Digits(_rank);
            g.Digits(_accuracy);
            _heroLine = g.Label(card, "", 15f, g.Secondary, new Vector2(Left + Tile + 21f, HeroY - 27f), GlassAnchor.Left, 280f);

            // The stat row: always the same three cells.
            g.Glass(card, GlassStyle.Row, new Vector2(0f, RowY), new Vector2(Inner, StatH), 1.4f, name: "Stats");
            string[] labels = { "wrong notes", "missed notes", "best combo" };
            for (int i = 0; i < 3; i++)
            {
                float cx = Left + Inner / 3f * (i + 0.5f);
                _stats[i] = g.Label(card, "", 21f, g.Primary, new Vector2(cx, RowY + 9f), GlassAnchor.Centre, 130f);
                g.Label(card, labels[i], 12f, g.Secondary, new Vector2(cx, RowY - 13f), GlassAnchor.Centre, 130f);
                if (i > 0) g.Hairline(card, new Vector2(cx - Inner / 6f, RowY), new Vector2(1f, 34f));
            }

            // The suggestion: one message, at most one button, inset from the
            // row's end as much as from its top.
            g.Glass(card, GlassStyle.Row, new Vector2(0f, SugY), new Vector2(Inner, SugH), 1.4f, name: "Suggestion");
            _suggestion = g.Label(card, "", 15f, g.Primary, new Vector2(Left + 14f, SugY), GlassAnchor.Left, 260f);
            _suggestionButton = g.Button(card, new Vector2(Right - LoopInset - LoopMinW * 0.5f, SugY), new Vector2(LoopMinW, LoopH),
                                         "", () => SuggestionPressed?.Invoke(), out _suggestionLabel, true, 13.5f, 3);

            // Retry, Songs, More info: together exactly the card's width.
            float bw = (W - 2f * ButtonGap) / 3f, by = -Top - Gap - ButtonH * 0.5f;
            _retry = g.Button(card, new Vector2(-(bw + ButtonGap), by), new Vector2(bw, ButtonH), "Retry",
                              () => RetryPressed?.Invoke(), out _, true, free: true);
            _songs = g.Button(card, new Vector2(0f, by), new Vector2(bw, ButtonH), "Songs",
                              () => SongsPressed?.Invoke(), out _, free: true);
            _moreInfo = g.Button(card, new Vector2(bw + ButtonGap, by), new Vector2(bw, ButtonH), "More info",
                                 () => MoreInfoPressed?.Invoke(), out _moreInfoLabel, free: true);
        }

        // ------------------------------------------------------------------
        // Filling
        // ------------------------------------------------------------------

        /// <param name="leftHex">The left hand's note colour, for its % under the big number.</param>
        public void Fill(ResultsSummary s, string leftHex, string rightHex)
        {
            _title.text = $"<b>{s.Title}</b>";
            // Clear of the chip when there is one.
            ((RectTransform)_title.transform).sizeDelta = new Vector2(s.IsNewBest ? Inner - 110f : Inner, 21f * 1.6f);
            _sub.text = s.SubLine.Replace(" · ", "  ·  ");
            _chip.SetActive(s.IsNewBest);
            _petals.gameObject.SetActive(s.IsNewBest);
            _petalGroup.alpha = 0f;

            Color hero = s.IsTopRank ? Gold : _g.Primary;
            _rank.text = $"<b>{s.Rank}</b>";
            _rank.color = hero;
            _accuracy.text = $"<b>{s.AccuracyText}</b>";
            _accuracy.color = hero;
            _heroLine.text = ResultsCardText.HeroLine(s, leftHex, rightHex);

            ResultCell[] stats = ResultsCardText.Stats(s);
            for (int i = 0; i < 3; i++) _stats[i].text = $"<b>{stats[i].Value}</b>";

            // Mastered: moving on is the main thing to do.
            // In a study session (#47) the song is set: Songs is greyed out, and Retry stays the main button.
            bool songsLocked = StudyMode.SessionLocked;
            bool mastered = s.Suggestion != null && s.Suggestion.Rule == SuggestionRule.Mastered && !songsLocked;
            SetMain(_retry, !mastered);
            SetMain(_songs, mastered);
            if (songsLocked) _g.SetPill(_songs, false);
            else
            {
                _songs.Button.interactable = true;
                GlassBuilder.SetLabel(_songs, true, mastered);
            }

            FillInfo(s);
        }

        public void SetSuggestion(Suggestion suggestion)
        {
            bool hasButton = suggestion.Action != SuggestionAction.None && !string.IsNullOrEmpty(suggestion.ButtonText);
            _suggestion.text = suggestion.Message;
            _suggestionButton.gameObject.SetActive(hasButton);
            float textW = Inner - 28f;
            if (hasButton)
            {
                _suggestionLabel.text = $"<b>{suggestion.ButtonText}</b>";
                float w = Mathf.Max(LoopMinW, Mathf.Ceil(_suggestionLabel.GetPreferredValues(_suggestionLabel.text).x + 28f));
                var rt = (RectTransform)_suggestionButton.transform;
                rt.sizeDelta = new Vector2(w, LoopH);
                rt.anchoredPosition = new Vector2(Right - LoopInset - w * 0.5f, SugY);
                ((RectTransform)_suggestionLabel.transform).sizeDelta = new Vector2(w, 13.5f * 1.6f);
                textW = Inner - 14f - LoopInset - w - 10f;
            }
            // Tall enough for a fallback font's star ("mastered this song ★"),
            // or the line is cut off at it.
            ((RectTransform)_suggestion.transform).sizeDelta = new Vector2(textW, 15f * 2.4f);
        }

        /// <summary>The ringed bar pills: the ones the player chose.</summary>
        public void SetRings(Func<int, bool> ringed)
        {
            for (int i = 0; i < _rings.Count; i++)
            {
                bool on = ringed(i);
                if (_rings[i] != null) _rings[i].SetActive(on);
                if (_barPercents[i] != null) _barPercents[i].color = on ? _g.Primary : _g.Secondary;
            }
        }

        /// <summary>One more fact for the line under the title (a loop's bars).</summary>
        public void AddToSubLine(string text) => _sub.text += "  ·  " + text;

        /// <summary>For the song check: the same button a player presses.</summary>
        public void PressSongs() => _songs.Press();

        public void SetMoreInfo(bool open)
        {
            _moreInfoLabel.text = open ? "<b>Less info</b>" : "More info";
            _moreInfo.FollowLayer(GlassStyle.Panel, open);
            // The celebration is over once you dig in, and More info opens
            // where some of the petals float.
            if (open) _petals.gameObject.SetActive(false);
        }

        private void SetMain(GlassButton button, bool main)
        {
            button.FollowLayer(GlassStyle.Panel, main);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            string text = label.text.Replace("<b>", "").Replace("</b>", "");
            label.text = main ? $"<b>{text}</b>" : text;
        }

        /// <summary>The petals fade in and drift a little; call every frame
        /// with the seconds since the card appeared.</summary>
        public void TickPetals(float seconds)
        {
            if (!_petals.gameObject.activeSelf) return;
            _petalGroup.alpha = Mathf.Clamp01(seconds / 0.8f);
            for (int i = 0; i < _petalParts.Count; i++)
            {
                (RectTransform rt, Vector2 at, float angle) = _petalParts[i];
                float phase = seconds * 0.45f + i * 1.7f;
                rt.anchoredPosition = at + new Vector2(Mathf.Sin(phase * 0.7f) * 3f, Mathf.Sin(phase) * 5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, angle + Mathf.Sin(phase * 0.8f) * 4f);
            }
        }

        // ------------------------------------------------------------------
        // More info
        // ------------------------------------------------------------------

        private RectTransform BuildInfo(out CanvasGroup[] sections, out TextMeshProUGUI noteTotal, out TextMeshProUGUI average,
                                        out TextMeshProUGUI trend, out TextMeshProUGUI onlyOne, out RectTransform bars,
                                        out RectTransform recent)
        {
            GlassBuilder g = _g;
            var go = new GameObject("MoreInfo", typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_card, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);       // turns about its left edge
            rt.sizeDelta = new Vector2(InfoW, InfoH);
            rt.localPosition = new Vector3(0f, 0f, InfoBehind);
            var glass = go.AddComponent<GlassPanel>();
            glass.Init(g.GlassMaterial, g.Tokens, GlassStyle.Panel, Vector2.zero, 2f * GlassBuilder.Mm);
            // Before the card's glass, so it stays behind it while tucked.
            glass.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel) - 1);

            RectTransform content = Container(rt, "Content");
            _infoContent = content;
            g.Label(content, "<b>More info</b>", 20f, g.Primary, new Vector2(InfoLeft, InfoTop - 22f), GlassAnchor.TopLeft, 200f);
            noteTotal = g.Label(content, "", 13f, g.Secondary, new Vector2(-InfoLeft, InfoTop - 36f), GlassAnchor.Right, 120f);

            // Bars
            RectTransform barSection = Section(content, "Bars");
            g.Label(barSection, "Bars  ·  tap one or two to loop them", 12.5f, g.Secondary, new Vector2(InfoLeft, BarsY), GlassAnchor.Left, 300f);
            bars = Container(barSection, "Pills");

            // Notes, with lines between like the card's stat row.
            RectTransform notes = Section(content, "Notes");
            g.Glass(notes, GlassStyle.Row, new Vector2(0f, NotesY), new Vector2(InfoInner, 56f), 1.4f, name: "NotesRow");
            for (int i = 0; i < 4; i++)
            {
                _noteValues[i] = g.Label(notes, "", 19f, g.Primary, new Vector2(0f, NotesY + 9f), GlassAnchor.Centre, 80f);
                _noteLabels[i] = g.Label(notes, "", 12f, g.Secondary, new Vector2(0f, NotesY - 13f), GlassAnchor.Centre, 80f);
                if (i > 0) _noteLines[i] = g.Hairline(notes, new Vector2(0f, NotesY), new Vector2(1f, 34f));
            }

            // Timing: the chart starts and ends exactly at the content edges.
            RectTransform timing = Section(content, "Timing");
            g.Label(timing, "Timing", 12.5f, g.Secondary, new Vector2(InfoLeft, TimingY), GlassAnchor.Left, 150f);
            average = g.Label(timing, "", 13f, g.Primary, new Vector2(-InfoLeft, TimingY), GlassAnchor.Right, 200f);
            float bw = (InfoInner + SpreadGap) / TimingSpread.Bins;
            for (int i = 0; i < TimingSpread.Bins; i++)
            {
                Color c = new Color(0.92f, 0.94f, 0.97f, i == TimingSpread.CentreBin ? 0.75f : 0.42f);
                _spread[i] = g.Glass(timing, GlassStyle.Row, new Vector2(InfoLeft + bw * i + (bw - SpreadGap) * 0.5f, SpreadBase + 1.5f),
                                     new Vector2(bw - SpreadGap, 3f), 1f, c, true, order: 3, radiusMm: 2f, name: $"Spread_{i}");
            }
            _spreadLabels.Add(g.Label(timing, "early", 11f, g.Secondary, new Vector2(InfoLeft, SpreadBase - 10f), GlassAnchor.Left, 60f).gameObject);
            _spreadLabels.Add(g.Label(timing, "on time", 11f, g.Secondary,
                    new Vector2(InfoLeft + bw * TimingSpread.CentreBin + (bw - SpreadGap) * 0.5f, SpreadBase - 10f), GlassAnchor.Centre, 60f).gameObject);
            _spreadLabels.Add(g.Label(timing, "late", 11f, g.Secondary, new Vector2(-InfoLeft, SpreadBase - 10f), GlassAnchor.Right, 60f).gameObject);
            _waitTiming = g.Label(timing, "In wait mode the song waits for you,\nso timing isn't scored. Only the notes are.", 13f,
                                  g.Secondary, new Vector2(0f, SpreadBase + SpreadTall * 0.5f - 6f), GlassAnchor.Centre, InfoInner, 40f);

            // Recent attempts
            RectTransform attempts = Section(content, "Recent");
            _underBars = new[] { notes, timing, attempts };
            g.Label(attempts, "Recent attempts", 12.5f, g.Secondary, new Vector2(InfoLeft, RecentY), GlassAnchor.Left, 200f);
            trend = g.Label(attempts, "", 12.5f, g.Secondary, new Vector2(-InfoLeft, RecentY), GlassAnchor.Right, 180f);
            onlyOne = g.Label(attempts, "Play again to start tracking your progress", 13f, g.Secondary,
                              new Vector2(0f, RecentBase + 14f), GlassAnchor.Centre, InfoInner);
            recent = Container(attempts, "Chart");

            sections = new[]
            {
                barSection.GetComponent<CanvasGroup>(), notes.GetComponent<CanvasGroup>(),
                timing.GetComponent<CanvasGroup>(), attempts.GetComponent<CanvasGroup>(),
            };
            return rt;
        }

        private void FillInfo(ResultsSummary s)
        {
            _noteTotal.text = ResultsCardText.NoteTotal(s.TotalNotes);
            SetInfoExtra(FillBars(s.Groups) > 1 ? BarRowExtra : 0f);

            ResultCell[] notes = ResultsCardText.Notes(s);
            float pitch = InfoInner / notes.Length;
            for (int i = 0; i < 4; i++)
            {
                bool on = i < notes.Length;
                _noteValues[i].gameObject.SetActive(on);
                _noteLabels[i].gameObject.SetActive(on);
                if (_noteLines[i] != null) _noteLines[i].gameObject.SetActive(on);
                if (!on) continue;
                float cx = InfoLeft + pitch * (i + 0.5f);
                _noteValues[i].text = $"<b>{notes[i].Value}</b>";
                _noteLabels[i].text = notes[i].Label;
                Place(_noteValues[i], new Vector2(cx, NotesY + 9f));
                Place(_noteLabels[i], new Vector2(cx, NotesY - 13f));
                if (_noteLines[i] != null) Place(_noteLines[i].transform, new Vector2(cx - pitch * 0.5f, NotesY));
            }

            _average.text = ResultsCardText.Average(s);
            _waitTiming.gameObject.SetActive(s.IsWaitMode);
            foreach (GameObject l in _spreadLabels) l.SetActive(!s.IsWaitMode);
            foreach (GlassPanel bar in _spread) bar.gameObject.SetActive(!s.IsWaitMode);
            int max = 1;
            foreach (int c in s.Histogram) max = Mathf.Max(max, c);
            for (int i = 0; i < TimingSpread.Bins; i++)
            {
                float h = Mathf.Max(3f, SpreadTall * s.Histogram[i] / max);
                var rt = (RectTransform)_spread[i].transform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, SpreadBase + h * 0.5f);
            }

            FillRecent(s);
        }

        /// <summary>More info this much taller, growing downward: its top stays
        /// level with the card's.</summary>
        private void SetInfoExtra(float extra)
        {
            _info.sizeDelta = new Vector2(InfoW, InfoH + extra);
            _infoContent.anchoredPosition = new Vector2(0f, extra * 0.5f);
            foreach (RectTransform section in _underBars) section.anchoredPosition = new Vector2(0f, -extra);
            float y = Top - InfoTop - extra * 0.5f;
            Details.Move(new Vector2(W * 0.5f + Gap, y), new Vector2(W * 0.5f - InfoW * 0.92f, y));
            GlassPanel glass = _info.GetComponent<GlassPanel>();
            if (glass != null) glass.RebuildNow();
        }

        /// <summary>The bar pills, each named by its bars ("5–8") with its
        /// worst bar's accuracy under (round 18: "1, 5, 9" read as bars
        /// 2-4 gone missing). Up to 8 a row; more go in two even rows.</summary>
        /// <returns>How many rows.</returns>
        private int FillBars(IReadOnlyList<BarGroup> groups)
        {
            Clear(_barParts);
            _rings.Clear();
            _barPercents.Clear();
            int n = groups?.Count ?? 0;
            if (n == 0) return 1;

            int rows = n > PillsARow ? 2 : 1;
            int perRow = (n + rows - 1) / rows;
            float pitch = InfoInner / perRow;
            float rangeSize = perRow > 6 ? 10.5f : 12f;
            for (int i = 0; i < n; i++)
            {
                BarGroup b = groups[i];
                int row = i / perRow, col = i % perRow;
                float cx = InfoLeft + pitch * (col + 0.5f), py = BarsY - 30f - row * PillRowPitch;
                GameObject ring = _g.Glass(_bars, GlassStyle.Pill, new Vector2(cx, py), new Vector2(pitch - 2f, PillH + 6f), 1.2f, Ring,
                                           order: 3, name: $"Ring_{b.FirstBar}").gameObject;
                _rings.Add(ring);
                _barParts.Add(ring);
                _barPercents.Add(null);

                var size = new Vector2(Mathf.Max(6f, pitch - 8f), PillH);
                string range = b.FirstBar == b.LastBar ? $"{b.FirstBar}" : $"{b.FirstBar}–{b.LastBar}";
                TextMeshProUGUI label;
                if (b.HasNotes)
                {
                    int index = i;
                    Color tint = BarGrouping.Ramp(b.WorstAccuracy);
                    tint.a = 0.80f;
                    GlassButton pill = _g.Button(_bars, new Vector2(cx, py), size, "", () => PillPressed?.Invoke(index),
                                                 out label, false, rangeSize, 4);
                    pill.SetFill(tint);
                    Dark(label, $"<b>{range}</b>\n<size=90%>{ResultsCardText.BarPercent(b.WorstAccuracy, perRow)}</size>");
                    _barParts.Add(pill.gameObject);
                }
                else
                {
                    GlassPanel pill = _g.Glass(_bars, GlassStyle.Pill, new Vector2(cx, py), size, 1f, Empty, order: 4, name: $"Pill_{b.FirstBar}");
                    label = _g.Label(pill.transform, $"<b>{range}</b>", rangeSize, _g.Secondary, Vector2.zero, GlassAnchor.Centre, size.x);
                    _barParts.Add(pill.gameObject);
                }
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                label.lineSpacing = -18f;
                label.rectTransform.sizeDelta = new Vector2(size.x, PillH);
            }
            return rows;
        }

        private void FillRecent(ResultsSummary s)
        {
            Clear(_recentParts);
            _onlyOne.gameObject.SetActive(!s.HasChart);
            _trend.gameObject.SetActive(s.HasChart);
            if (!s.HasChart) return;

            _trend.text = s.TrendText;
            _trend.color = Math.Round(s.TrendChange, MidpointRounding.AwayFromZero) > 0 ? UpGreen : _g.Secondary;

            // Right-aligned: this attempt always sits at the right end.
            int n = s.Recent.Count, slots = AttemptHistory.ChartAttempts;
            float rp = (InfoInner + RecentGap) / slots;
            for (int i = 0; i < n; i++)
            {
                RecentAttempt a = s.Recent[i];
                float h = Mathf.Max(3f, RecentTall * (float)a.Height);
                float cx = InfoLeft + rp * (slots - n + i) + (rp - RecentGap) * 0.5f;
                var c = new Color(0.92f, 0.94f, 0.97f, a.IsCurrent ? 0.80f : 0.38f);
                _recentParts.Add(_g.Glass(_recent, GlassStyle.Row, new Vector2(cx, RecentBase + h * 0.5f), new Vector2(rp - RecentGap, h), 1f,
                                          c, true, order: 3, radiusMm: 3f, name: $"Attempt_{a.Number}").gameObject);
                _recentParts.Add(_g.Label(_recent, a.IsCurrent ? $"<b>{a.AccuracyText}</b>" : a.AccuracyText, 10.5f,
                                          a.IsCurrent ? _g.Primary : _g.Secondary, new Vector2(cx, RecentBase + h + 8f),
                                          GlassAnchor.Centre, rp).gameObject);
            }
        }

        // ------------------------------------------------------------------
        // Petals
        // ------------------------------------------------------------------

        /// <summary>Picture 22's feel with a few shapes, not hundreds: soft
        /// see-through petals around a New best, behind the card.</summary>
        private void BuildPetals()
        {
            Color sand = GlassTokens.Hex("#E8B86D"), blue = GlassTokens.Hex("#66ADF2");
            Color lavender = GlassTokens.Hex("#B49CF0"), mint = GlassTokens.Hex("#3DDC97");
            (float x, float y, float w, float h, float a, Color c, float d)[] petals =
            {
                (-310f, 140f, 74f, 46f, 30f, sand, 70f), (-345f, -40f, 58f, 36f, -20f, blue, 110f),
                (-285f, -175f, 80f, 50f, 55f, lavender, 50f), (315f, 165f, 66f, 42f, -35f, mint, 90f),
                (350f, 10f, 84f, 52f, 15f, sand, 60f), (300f, -160f, 60f, 38f, -60f, blue, 100f),
                (-90f, 225f, 50f, 32f, 70f, lavender, 130f), (170f, 230f, 62f, 40f, -10f, blue, 80f),
            };
            foreach (var p in petals)
            {
                Color c = p.c;
                c.a = 0.30f;
                GlassPanel petal = _g.Glass(_petals, GlassStyle.Pill, new Vector2(p.x, p.y), new Vector2(p.w, p.h), p.d, c, name: "Petal");
                // First of all: nothing of the card is ever behind a petal.
                petal.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel) - 2);
                var rt = (RectTransform)petal.transform;
                rt.localRotation = Quaternion.Euler(0f, 0f, p.a);
                _petalParts.Add((rt, new Vector2(p.x, p.y), p.a));
            }
        }

        // ------------------------------------------------------------------
        // Parts
        // ------------------------------------------------------------------

        /// <summary>Dark text on a bright pill, without the soft shadow.</summary>
        private void Dark(TextMeshProUGUI label, string text)
        {
            label.text = text;
            label.color = Ink;
            if (_g.Font != null) label.fontSharedMaterial = _g.Font.material;
        }

        private static RectTransform Section(Transform parent, string name)
        {
            RectTransform rt = Container(parent, name);
            rt.gameObject.AddComponent<CanvasGroup>();
            return rt;
        }

        private static RectTransform Container(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static void Place(Component c, Vector2 at) => ((RectTransform)c.transform).anchoredPosition = at;

        private static void Clear(List<GameObject> parts)
        {
            foreach (GameObject go in parts)
            {
                if (go == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
            parts.Clear();
        }
    }
}
