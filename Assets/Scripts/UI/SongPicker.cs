using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Scoring;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.Study;

namespace PianoGlass.UI
{
    /// <summary>
    /// The song list: one row per song, five rows to a page, each with its
    /// best score. Songs from the player's own Songs folder carry a "Your
    /// song" tag (#40). Tapping a song asks which hand next, Left, Right or
    /// Both, with the last choice lit (#39: picking the hand first was
    /// confusing); a song whose hands are unknown skips that step and plays
    /// all notes. Shows at launch once the keys are placed, and from the
    /// results card's Songs button. It hides while a song plays, and steps
    /// aside for calibration instructions the same way the results card
    /// does. SceneSetup makes the Canvas and its wiring.
    ///
    /// The glass itself is SongPickerView (the overhaul's approved pictures
    /// 05 and 06); this decides when it shows and what a press does.
    /// Pressed with a poke, the controller ray (OvrUiPointer), or the mouse
    /// in the editor (EditorUiPointer).
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class SongPicker : MonoBehaviour
    {
        [SerializeField] private CurrentSong current;
        [SerializeField] private SongTransport transport;
        [SerializeField] private KeyboardCalibration calibration;
        [SerializeField] private ControllerTipCalibration tip;
        [SerializeField] private GlassTokens tokens;
        [Tooltip("Assigned by SceneSetup, never looked up at runtime.")]
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Material textMaterial;
        [SerializeField] private Material glassMaterial;
        [Tooltip("Glass digits for the big numbers (GlassDigits.shader); none keeps plain text.")]
        [SerializeField] private Material digitMaterial;
        public Material DigitMaterial => digitMaterial;

        private Canvas _canvas;
        private SongPickerView _view;
        private ScoreKeeper _scores;
        private bool _wantOpen = true, _shown;
        /// <summary>The song tapped, waiting for its hand.</summary>
        private SongRow _pending;
        private PracticeHand _hand = PracticeHand.Right;
        private int _page;

        /// <summary>On show right now.</summary>
        public bool IsShowing => _shown;

        /// <summary>The picker's glass and type, for a panel built in code that
        /// is not in the scene (the development-build checklist), so it never
        /// looks anything up and matches the picker exactly.</summary>
        public (TMP_FontAsset font, Material text, Material glass, GlassTokens tokens) Style =>
            (font, textMaterial, glassMaterial, tokens);

        private void Awake()
        {
            if (current == null) current = FindAnyObjectByType<CurrentSong>();
            if (transport == null) transport = FindAnyObjectByType<SongTransport>();
            if (calibration == null) calibration = FindAnyObjectByType<KeyboardCalibration>();
            if (tip == null) tip = FindAnyObjectByType<ControllerTipCalibration>();
            _scores = FindAnyObjectByType<ScoreKeeper>();
            if (font == null || glassMaterial == null)
                Debug.LogError("[Songs] picker font or glass material missing -- run PianoGlass/Scene/Configure Songs.");

            Build();
            SetVisible(false);
        }

        /// <summary>Show the list. It waits if calibration needs the player
        /// first. The results card can come up while the last note is still
        /// sounding, so this stops the clock, or the list would close again
        /// because the song counts as playing.</summary>
        public void Open()
        {
            // A study session (#47) loads its own song.
            if (StudyMode.SessionLocked) return;
            _wantOpen = true;
            if (transport != null) transport.Pause();
        }

        /// <summary>Hide the list, keeping the current song.</summary>
        public void Close() => _wantOpen = false;

        private bool SongPlaying
        {
            get
            {
                if (transport == null) return false;
                SongTransport.State state = transport.CurrentState;
                return state == SongTransport.State.CountingIn || state == SongTransport.State.Playing;
            }
        }

        private bool CalibrationNeedsPlayer =>
            (calibration != null && calibration.NeedsPlayer) || (tip != null && tip.IsBusy);

        private void Update()
        {
            if (SongPlaying) _wantOpen = false;

            // Not before a launch recenter (#17): it would show a piano width off.
            bool show = _wantOpen && !CalibrationNeedsPlayer && !LaunchResync.WaitingForRecenter && !FirstRunSetup.Active &&
                        !PianoConnectionPanel.Showing;
            if (show == _shown) return;

            if (show) Refresh();
            SetVisible(show);
        }

        private void SetVisible(bool on)
        {
            _shown = on;
            if (!on) ShowHandStep(null);
            if (_canvas != null) _canvas.enabled = on;
            // Glass quads are renderers of their own, not part of the Canvas.
            foreach (GlassPanel g in GetComponentsInChildren<GlassPanel>(true)) g.enabled = on;
        }

        /// <summary>Reads the Songs folder again and lands on the current song.</summary>
        private void Refresh()
        {
            if (current == null) return;
            current.RefreshLibrary();
            if (current.Hand != PracticeHand.All) _hand = current.Hand;

            SongRow currentRow = current.Row != null ? current.Library.Find(current.Row.Key) : null;
            _page = currentRow != null ? current.Library.PageOf(currentRow) : 0;
            Fill();
        }

        private void Fill()
        {
            SongLibrary library = current.Library;
            _page = Mathf.Clamp(_page, 0, library.PageCount - 1);
            // The archive loads in the background; until then every best is a dash.
            Dictionary<string, double> best = _scores != null && _scores.Archive.IsLoaded
                ? AttemptHistory.BestBySong(_scores.Archive.AllExcept(null))
                : null;

            var items = new List<SongListItem>();
            for (int i = 0; i < SongLibrary.RowsPerPage; i++)
            {
                int index = _page * SongLibrary.RowsPerPage + i;
                if (index >= library.Rows.Count) break;
                SongRow row = library.Rows[index];
                items.Add(new SongListItem
                {
                    Title = row.Title,
                    Detail = row.Detail,
                    Best = AttemptHistory.BestText(best, row.Title),
                    Yours = !row.IsBuiltIn,
                    CanLoad = row.CanLoad,
                    IsCurrent = current.Row != null && current.Row.Key == row.Key,
                });
            }
            _view.ShowList(items, Mathf.Min(library.Rows.Count, SongLibrary.RowsPerPage), _page, library.PageCount,
                           library.Rows.Count);
        }

        private void OnHand(PracticeHand hand)
        {
            _hand = hand;
            SongRow row = _pending;
            ShowHandStep(null);
            if (row != null && current.Pick(row, hand)) Close();
        }

        private void OnRow(int slot)
        {
            int index = _page * SongLibrary.RowsPerPage + slot;
            if (index >= current.Library.Rows.Count) return;
            SongRow row = current.Library.Rows[index];
            if (!row.CanLoad) return;
            if (!row.OffersHands)
            {
                if (current.Pick(row, PracticeHand.All)) Close();
                return;
            }
            ShowHandStep(row);
        }

        /// <summary>The "which hand" step for <paramref name="row"/>, or the list (null).</summary>
        private void ShowHandStep(SongRow row)
        {
            _pending = row;
            if (_view == null) return;
            if (row == null)
            {
                _view.ShowHands(false);
                return;
            }
            NotePalette palette = current.Palette;
            _view.ShowHandStep(row.Title, _hand, palette.leftHand, palette.rightHand);
        }

        private void OnPage(int direction)
        {
            _page += direction;
            Fill();
        }

        private void Build()
        {
            if (_view != null) return;
            _canvas = GetComponent<Canvas>();
            if (TryGetComponent(out GlassPanel glass)) glass.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel));
            _view = new SongPickerView(new GlassBuilder(Style), (RectTransform)transform);
            _view.RowPressed += OnRow;
            _view.PagePressed += OnPage;
            _view.ClosePressed += Close;
            _view.HandPressed += OnHand;
            _view.BackPressed += () => ShowHandStep(null);
        }

#if UNITY_EDITOR
        // For the song check: the same buttons a player presses.

        public IReadOnlyList<GlassButton> RowButtonsForCheck() => _view.RowButtons;

        /// <summary>After a song's row: presses a hand. False if no hand was asked for.</summary>
        public bool PressHandForCheck(PracticeHand hand)
        {
            if (_pending == null) return false;
            _view.HandButton(hand == PracticeHand.Left || hand == PracticeHand.Both ? hand : PracticeHand.Right).Press();
            return true;
        }

        /// <summary>Goes to the song's page and presses its row. False if
        /// there is no such song or it can't be pressed.</summary>
        public bool PressSongForCheck(string titlePart)
        {
            IReadOnlyList<SongRow> rows = current.Library.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Title.IndexOf(titlePart, StringComparison.OrdinalIgnoreCase) < 0) continue;
                _page = i / SongLibrary.RowsPerPage;
                Fill();
                GlassButton button = _view.RowButtons[i % SongLibrary.RowsPerPage];
                if (!button.Button.interactable) return false;
                button.Press();
                return true;
            }
            return false;
        }
#endif
    }
}
