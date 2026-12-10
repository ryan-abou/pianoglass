using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.UI;
using PianoGlass.Study;

namespace PianoGlass.Scoring
{
    /// <summary>
    /// The end-of-song results screen on Liquid Glass: the main card, the
    /// buttons under it, and More info to its right (overhaul pictures 03 and
    /// 04; the glass is ResultsCardView). Appears when an attempt completes,
    /// disappears when the next one resets.
    ///
    /// Everything it says comes from ResultsSummary (pure, tested), worked
    /// out from the attempt just saved plus the earlier ones in the attempts
    /// folder. This class decides what shows and when. SceneSetup (Configure Results Card)
    /// makes the world-space Canvas and its wiring; everything else is built
    /// here in code. Canvas units are millimetres (scale 0.001).
    ///
    /// The card and the status panel take turns, because they share the same
    /// space above the keys: the status panel hides while the card is up, and
    /// when calibration has instructions for the player the card steps aside
    /// and comes back afterwards. Nudging leaves the card up. The song picker
    /// takes the same space, so the card and the status panel both give way
    /// to it, and the card comes back if the picker closes with no new song.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class ResultsCard : MonoBehaviour
    {
        [SerializeField] private ScoreKeeper scoreKeeper;
        [SerializeField] private SongTransport transport;
        [SerializeField] private KeyboardCalibration calibration;
        [SerializeField] private ControllerTipCalibration tip;
        [Tooltip("The status panel's Canvas, hidden while the card is up. Assigned by SceneSetup.")]
        [SerializeField] private Canvas statusCanvas;
        [SerializeField] private GlassTokens tokens;
        [Tooltip("Assigned by SceneSetup, never looked up at runtime.")]
        [SerializeField] private TMP_FontAsset font;
        [Tooltip("The shared glass text material (soft underlay). Assigned by SceneSetup.")]
        [SerializeField] private Material textMaterial;
        [Tooltip("LiquidGlass material for every surface the card builds.")]
        [SerializeField] private Material glassMaterial;
        [Tooltip("Opened by the Songs button. Assigned by SceneSetup.")]
        [SerializeField] private SongPicker picker;

        /// <summary>First and last bar. PracticeLoop starts it.</summary>
        public event Action<int, int> LoopRequested;
        /// <summary>"left" or "right". CurrentSong switches and restarts.</summary>
        public event Action<string> SwitchHandRequested;

        /// <summary>The "mastered" suggestion's button opens the picker.</summary>
        private const bool HasSongs = true;

        private Canvas _canvas;
        private bool _built;
        private ResultsCardView _view;
        private DetailsPanelTransition _details;

        private Suggestion _current;
        private Suggestion _suggested;
        private IReadOnlyList<BarGroup> _groups;
        private readonly BarSelection _selection = new BarSelection();
        private bool _hasResult;
        private bool? _statusOn;
        private bool _pickerWasUp;
        private bool _recenterWas;
        private float _shownAt;

        public bool IsShowing => _canvas != null && _canvas.enabled;
        public ResultsSummary Last { get; private set; }

        private void Awake()
        {
            if (scoreKeeper == null) scoreKeeper = FindAnyObjectByType<ScoreKeeper>();
            if (transport == null) transport = FindAnyObjectByType<SongTransport>();
            if (calibration == null) calibration = FindAnyObjectByType<KeyboardCalibration>();
            if (tip == null) tip = FindAnyObjectByType<ControllerTipCalibration>();
            if (picker == null) picker = FindAnyObjectByType<SongPicker>();
            if (font == null || glassMaterial == null)
                Debug.LogError("[Results] font or glass material missing -- run PianoGlass/Scene/Configure Results Card.");
            EnsureBuilt();
            Hide();
        }

        /// <summary>Builds the card if it has not been. Awake does this at
        /// runtime; the layout preview calls it in edit mode, with
        /// <see cref="UsePreviewAssets"/> first.</summary>
        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            _canvas = GetComponent<Canvas>();
            if (TryGetComponent(out GlassPanel cardGlass)) cardGlass.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel));
            var builder = new GlassBuilder((font, textMaterial, glassMaterial, tokens))
            {
                DigitMaterial = picker != null ? picker.DigitMaterial : null,   // glass digits (2026-12-06)
            };
            _view = new ResultsCardView(builder, (RectTransform)transform);
            _details = _view.Details;
            _view.RetryPressed += OnRetry;
            _view.SongsPressed += OnSongs;
            _view.MoreInfoPressed += OnMoreInfo;
            _view.SuggestionPressed += OnSuggestion;
            _view.PillPressed += OnPill;
        }

        public void UsePreviewAssets(GlassTokens glassTokens, TMP_FontAsset fontAsset, Material text, Material glass)
        {
            tokens = glassTokens;
            font = fontAsset;
            textMaterial = text;
            glassMaterial = glass;
        }

        private void OnEnable()
        {
            if (scoreKeeper == null) return;
            scoreKeeper.AttemptEnded += OnAttemptEnded;
            scoreKeeper.AttemptReset += Hide;
        }

        private void OnDisable()
        {
            if (scoreKeeper == null) return;
            scoreKeeper.AttemptEnded -= OnAttemptEnded;
            scoreKeeper.AttemptReset -= Hide;
        }

        private void OnAttemptEnded(AttemptRecord rec, string path)
        {
            // An abandoned attempt is a restart: there is no result to show.
            if (rec.outcome != AttemptRecord.Completed) return;
            // A loop pass: the next one is already coming, and the card would
            // cover it. The status panel shows how it went.
            if (rec.IsLoop) return;
            // A study's Display-Only and test runs (#47): no result, nothing to read into.
            if (StudyMode.FeedbackOff) return;
            if (rec.IsStudy)
            {
                // Only this person's practice in this block counts as earlier
                // tries: never Ryan's own, another participant's, or a test.
                var earlier = scoreKeeper.Archive.AllExcept(path).FindAll(r =>
                    r.participant == rec.participant && r.block == rec.block && r.runType == rec.runType);
                Show(ResultsSummary.From(rec, earlier, false, studyLocked: true));
                return;
            }
            Show(ResultsSummary.From(rec, scoreKeeper.Archive.AllExcept(path), HasSongs));
        }

        /// <summary>One more fact for this result's line under the title.</summary>
        public void AddToSubLine(string text) => _view?.AddToSubLine(text);

        public void Show(ResultsSummary s)
        {
            EnsureBuilt();
            Last = s;
            _suggested = s.Suggestion;
            _groups = s.Groups;
            _selection.Clear();

            NotePalette palette = NotePalette.Active;
            Color left = palette != null ? palette.leftHand : NotePalette.DefaultLeftHand;
            Color right = palette != null ? palette.rightHand : NotePalette.DefaultRightHand;
            _view.Fill(s, ColorUtility.ToHtmlStringRGB(left), ColorUtility.ToHtmlStringRGB(right));
            ApplySuggestion(s.Suggestion);
            ApplyRings();

            _details.SetInstant(false);
            _view.SetMoreInfo(false);
            _shownAt = Time.unscaledTime;

            _hasResult = true;
            ApplyVisibility();
            // Parts made while the card was hidden must match it.
            SetGlass(IsShowing);
            bool hands = s.Hands != null;
            Debug.Log($"[Results] {s.AccuracyText} {s.Rank} | {s.ChangeText ?? "first"} | {s.TimingText} | " +
                      $"{s.WrongNotes} wrong | {s.Miss} missed | combo {s.BestStreak} | " +
                      (hands ? $"left {s.LeftHandText} ({s.Hands[0].Mistakes} mistakes), right {s.RightHandText} ({s.Hands[1].Mistakes}) | " : "") +
                      s.Suggestion.Message);
        }

        private void ApplySuggestion(Suggestion suggestion)
        {
            _current = suggestion;
            _view.SetSuggestion(suggestion);
        }

        private void ApplyRings() =>
            // Only bars the player picked: a ring on the weakest before any
            // tap read as already chosen (round 18). The suggestion still names them.
            _view.SetRings(i => _selection.Contains(i));

        /// <summary>A bar pill pressed: choose it, or put the suggestion back
        /// if that cleared the choice.</summary>
        private void OnPill(int index)
        {
            _selection.Tap(index);
            ApplySuggestion(_selection.ToSuggestion(_groups, _suggested.Rule) ?? _suggested);
            ApplyRings();
        }

        public void Hide()
        {
            _hasResult = false;
            ApplyVisibility();
        }

        private void Update()
        {
            if (IsShowing) _view.TickPetals(Time.unscaledTime - _shownAt);
            if (_hasResult || PickerUp != _pickerWasUp || LaunchResync.WaitingForRecenter != _recenterWas ||
                PianoConnectionPanel.Showing != _popupWas)
                ApplyVisibility();
        }

        /// <summary>Whether a status panel may show now: not while the card,
        /// the song picker or the launch recenter prompt is up. The status
        /// strip (#37) reads it.</summary>
        public static bool StatusShown { get; private set; } = true;

        private bool PickerUp => picker != null && picker.IsShowing;
        /// <summary>A piano popup takes the middle spot (round 18): the card waits under it.</summary>
        private bool _popupWas;

        private bool CalibrationNeedsPlayer =>
            (calibration != null && calibration.NeedsPlayer) || (tip != null && tip.IsBusy);

        /// <summary>Who is on show: the card, or the status panel. Only acts
        /// when that changes, except that closing is always safe to repeat.</summary>
        private void ApplyVisibility()
        {
            bool pickerUp = PickerUp;
            _pickerWasUp = pickerUp;
            // Neither shows before a launch recenter (#17): until then the
            // keys, and every panel placed on them, are a piano width off.
            bool waiting = LaunchResync.WaitingForRecenter;
            _recenterWas = waiting;
            bool popup = PianoConnectionPanel.Showing;
            _popupWas = popup;
            bool card = _hasResult && !CalibrationNeedsPlayer && !pickerUp && !waiting && !popup;
            bool status = !card && !pickerUp && !waiting;
            StatusShown = status;
            if (!card && _details != null)
            {
                _details.SetInstant(false);
                _view.SetMoreInfo(false);
            }
            if (_canvas != null && _canvas.enabled == card && _statusOn == status) return;
            _statusOn = status;

            if (_canvas != null) _canvas.enabled = card;
            SetGlass(card);
            if (statusCanvas != null)
            {
                statusCanvas.enabled = status;
                foreach (GlassPanel g in statusCanvas.GetComponentsInChildren<GlassPanel>(true)) g.enabled = status;
            }
        }

        /// <summary>For the layout preview: details open with no animation.</summary>
        public void SetDetailsInstant(bool open)
        {
            _details.SetInstant(open);
            _view.SetMoreInfo(open);
        }

        /// <summary>Glass quads are renderers of their own, not part of the
        /// Canvas, so hiding the Canvas does not hide them.</summary>
        private void SetGlass(bool on)
        {
            foreach (GlassPanel g in GetComponentsInChildren<GlassPanel>(true)) g.enabled = on;
        }

        // ------------------------------------------------------------------
        // Button actions
        // ------------------------------------------------------------------

        private void OnRetry()
        {
            if (transport != null) transport.RestartAndPlay();
        }

        private void OnMoreInfo()
        {
            _details.Toggle();
            _view.SetMoreInfo(_details.IsOpen);
        }

        private void OnSongs()
        {
            if (StudyMode.SessionLocked) return;
            if (picker != null) picker.Open();
        }

        private void OnSuggestion()
        {
            if (_current == null) return;
            switch (_current.Action)
            {
                case SuggestionAction.LoopBars:
                    Debug.Log($"[Results] loop requested: bars {_current.FromBar}-{_current.ToBar}");
                    LoopRequested?.Invoke(_current.FromBar, _current.ToBar);
                    break;
                case SuggestionAction.TryTempo:
                    if (transport != null) transport.RestartAtTempo(_current.TargetTempoPercent);
                    break;
                case SuggestionAction.SwitchHand:
                    Debug.Log($"[Results] switch to {_current.TargetHand} hand requested");
                    SwitchHandRequested?.Invoke(_current.TargetHand);
                    break;
                case SuggestionAction.NextSong:
                    OnSongs();
                    break;
                case SuggestionAction.PlayInTime:
                    if (transport != null) transport.PlayInTime();
                    break;
            }
        }

#if UNITY_EDITOR
        // Play mode, with this component selected: fill the card with sample
        // data. PianoGlass/Preview/Results Card renders the same samples to
        // PNGs without entering play mode.
        [ContextMenu("Sample: 8 bars")]
        private void Sample8() => Show(ResultsSamples.Summary(ResultsSamples.EightBars, HasSongs));
        [ContextMenu("Sample: 32 bars")]
        private void Sample32() => Show(ResultsSamples.Summary(ResultsSamples.ThirtyTwoBars, HasSongs));
        [ContextMenu("Sample: 97 bars")]
        private void Sample97() => Show(ResultsSamples.Summary(ResultsSamples.NinetySevenBars, HasSongs));
        [ContextMenu("Sample: perfect, other hand next (rule d)")]
        private void SampleD() => Show(ResultsSamples.Summary(ResultsSamples.PerfectOtherHand, HasSongs));
        [ContextMenu("Sample: perfect, mastered (rule e)")]
        private void SampleE() => Show(ResultsSamples.Summary(ResultsSamples.PerfectMastered, HasSongs));

        /// <summary>For the song check: the same button a player presses.</summary>
        public void PressSongsForCheck() => _view.PressSongs();
#endif
    }
}
