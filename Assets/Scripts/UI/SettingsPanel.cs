using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.Study;

namespace PianoGlass.UI
{
    /// <summary>
    /// Settings (#5, S1; overhaul pictures 07-08e): three tabs a fingertip
    /// can poke, so the app needs no controllers except to calibrate.
    /// Play: what shows while playing, how the keys light up, metronome
    /// volume. Keys: calibrate, "looks right", the Middle C fix, clear nudge
    /// and the nudge pad; in development builds also passthrough, the test
    /// checklist and recording mode (compiled out of release). Look: menu
    /// glass, the note colours (#10, a smooth colour ring each, similar
    /// colours allowed), presets, and putting the panels back.
    ///
    /// Opened from the song panel and shown in its place, within the same
    /// reach; its top edge stays put whichever page shows. The glass is
    /// SettingsView; built in code from the song picker's glass, no scene change.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        /// <summary>One poke of the nudge pad: metres, and degrees for turning.</summary>
        private const float NudgeStep = 0.002f, TurnStep = 0.2f;

        public static bool IsOpen { get; private set; }

        /// <summary>On show right now.</summary>
        public bool IsShowing => _canvas != null && _canvas.gameObject.activeSelf;

        /// <summary>The glass, for the song check.</summary>
        public SettingsView View => _view;

        private KeyboardCalibration _calibration;
        private CalibrationFlowController _flow;
        private PianoKeyHighlighter _highlighter;
        private OvrKeyOverlayInput _overlayInput;
        private Metronome _metronome;
        private CurrentSong _current;

        private RectTransform _canvas;
        private SettingsView _view;
        private GrabbablePanel _grab;
        private bool _dev;
        private float _maxHeight;
        private string _shown;

        // The colour page's colour.
        private NoteColourSlot _slot;
        private float _hue;
        private int _strength = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            IsOpen = false;
            var go = new GameObject(nameof(SettingsPanel));
            go.AddComponent<SettingsPanel>();
        }

        private void Start()
        {
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            _flow = FindAnyObjectByType<CalibrationFlowController>();
            _highlighter = FindAnyObjectByType<PianoKeyHighlighter>();
            _overlayInput = FindAnyObjectByType<OvrKeyOverlayInput>();
            _metronome = FindAnyObjectByType<Metronome>();
            _current = FindAnyObjectByType<CurrentSong>();
            var picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_calibration == null || picker == null)
            {
                Debug.LogWarning("[Settings] off: no calibration or song picker in the scene");
                enabled = false;
                return;
            }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _dev = Debug.isDebugBuild;
#endif
            Build(new GlassBuilder(picker));
            SongPanel.SettingsPressed += Open;
        }

        private void OnDestroy() => SongPanel.SettingsPressed -= Open;

        /// <summary>In a study session (#47), only while the player is free
        /// to practise, and with what the study sets greyed out (ApplyStudyLocks).</summary>
        public void Open()
        {
            if (StudyMode.Active && StudyMode.PlayerLocked) return;
            SetOpen(true);
        }

        /// <summary>The Keys tab always in a session; what shows while
        /// playing in Display-Only; how the keys light up always.</summary>
        private int _studyLocks = -1;

        private void ApplyStudyLocks()
        {
            if (_view == null) return;
            _view.SetStudyLocks(StudyMode.SessionLocked, StudyMode.DisplayLocked, StudyMode.SessionLocked);
            if (StudyMode.SessionLocked && _view.Page == SettingsPage.Keys) _view.Show(SettingsPage.Play);
        }
        public void Close() => SetOpen(false);

        private void SetOpen(bool open)
        {
            IsOpen = open;
            _shown = null;
            if (open && _view != null)
            {
                FillPlay();
                _view.Show(SettingsPage.Play);
                ApplyStudyLocks();
            }
            Debug.Log($"[Settings] {(open ? "open" : "closed")}");
        }

        private NotePalette Palette => _current != null ? _current.Palette : NotePalette.Active;

        private void Build(GlassBuilder g)
        {
            _maxHeight = SettingsView.MaxHeight(_dev);
            _canvas = g.Panel(transform, "SettingsCanvas", new Vector2(SettingsView.W, _maxHeight));
            _view = new SettingsView(g, _canvas, _dev);

            _view.DonePressed += Close;
            _view.PageShown += OnPage;

            // Play
            _view.StatChanged += (stat, on) => { if (!StudyMode.DisplayLocked) PlayDisplay.Set(stat, on); };
            _view.DisplayChosen += i =>
            {
                if (_highlighter != null && !StudyMode.SessionLocked) _highlighter.SetDisplayMode((PianoKeyHighlighter.DisplayMode)i);
            };
            _view.VolumeMoved += v => { if (_metronome != null) _metronome.SetVolumeLevel(v, false); };
            _view.VolumeChosen += v =>
            {
                if (_metronome == null) return;
                _metronome.SetVolumeLevel(v);
                Debug.Log($"[Settings] metronome volume {v:0.0} of 4");
            };

            // Keys
            _view.CalibratePressed += () => _calibration.Recalibrate();
            _view.LooksRightPressed += () => _calibration.Confirm();
            _view.MiddleCPressed += () => _calibration.ToggleCorrection();
            _view.ClearNudgePressed += () => _calibration.ClearNudge();
            _view.NudgePressed += Nudge;
            _view.TurnPressed += Turn;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _view.PassthroughPressed += () => { if (_overlayInput != null) _overlayInput.TogglePassthrough(); };
            _view.ChecklistPressed += PianoGlass.DevTools.DevOverlayController.ToggleChecklistFromMenu;
            _view.RecordingPressed += PianoGlass.DevTools.DevOverlayController.ToggleRecordingFromMenu;
            _view.SetupAgainPressed += () =>
            {
                Close();
                FirstRunSetup.RunAgain();
            };
#endif

            // Look
            _view.LookChosen += i =>
            {
                GlassTokens.ChooseLook((GlassLook)i);
                Debug.Log($"[Settings] menu glass: {(GlassLook)i} ({(GlassTokens.IsLight ? "light" : "dark")} now)");
            };
            _view.PutPanelsBackPressed += GrabbablePanel.ResetAll;
            _view.ColourRowPressed += OpenColour;
            _view.PresetsPressed += () => _view.Show(SettingsPage.Presets);
            _view.PresetChosen += PickPreset;
            _view.BackToLookPressed += () => _view.Show(SettingsPage.Look);
            _view.HueDragged += h =>
            {
                _hue = h;
                ApplyColour(false);
            };
            _view.HueDragEnded += () => NoteColours.Remember(Palette, NoteColours.Custom);
            _view.StrengthChosen += s =>
            {
                _strength = s;
                ApplyColour(true);
            };

            // It shares the song panel's spot (Ryan, 2026-11-14): always placed
            // like it below, and moving it moves the song panel. No spot of its own.
            _grab = GrabbablePanel.Add(_canvas.gameObject, null, _calibration);
            _grab.Released += _ =>
            {
                if (SongPanel.Instance == null) return;
                // Hand over where the tallest page's centre would be, so the
                // top edge the player put it at is the one kept.
                SongPanel.Instance.TakePlaceFrom(_canvas.position + _canvas.up * TopShift, _canvas.rotation, _maxHeight);
            };
            PlayerPrefs.DeleteKey("panel.Settings"); // its own saved spot from before
            _canvas.gameObject.SetActive(false);
        }

        /// <summary>Metres from the tallest page's centre down to this page's:
        /// every page hangs from the same top edge.</summary>
        private float TopShift => (_maxHeight - _view.Height) * 0.5f * 0.001f;

        private void OnPage(SettingsPage page)
        {
            _shown = null;
            switch (page)
            {
                case SettingsPage.Play: FillPlay(); break;
                case SettingsPage.Look: FillLook(); break;
                case SettingsPage.Presets: _view.FillPresets(PresetIndex()); break;
            }
        }

        private void FillPlay()
        {
            var stats = new bool[4];
            for (int i = 0; i < stats.Length; i++) stats[i] = PlayDisplay.IsOn((PlayStat)i);
            int display = _highlighter != null ? (int)_highlighter.Mode : 0;
            float volume = _metronome != null ? _metronome.VolumeLevel : Metronome.DefaultVolumeStep;
            _view.FillPlay(stats, display, volume);
        }

        private void FillLook()
        {
            string preset = NoteColours.RememberedPreset;
            _view.FillLook((int)GlassTokens.Look, NoteColours.Read(Palette), preset);
        }

        private static int PresetIndex()
        {
            string name = NoteColours.RememberedPreset;
            for (int i = 0; i < NoteColours.Presets.Length; i++)
                if (NoteColours.Presets[i].Name == name) return i;
            return -1;
        }

        private void PickPreset(int index)
        {
            NoteColours.Preset preset = NoteColours.Presets[index];
            NoteColours.Write(Palette, preset.Colours);
            NoteColours.Remember(Palette, preset.Name);
            Debug.Log($"[Settings] note colours: {preset.Name}");
            _view.Show(SettingsPage.Look);
        }

        private void OpenColour(NoteColourSlot slot)
        {
            _slot = slot;
            Color c = NoteColours.Get(Palette, slot);
            _hue = NoteColours.HueOf(c);
            _strength = NoteColours.NearestStrength(c, NoteColours.IsDim(slot));
            _view.Show(SettingsPage.Colour);
            _view.FillColour(slot, _hue, _strength, c, NoteColours.Read(Palette));
        }

        /// <summary>The ring's colour onto the notes and keys straight away;
        /// saved when the drag ends (or now, for a strength).</summary>
        private void ApplyColour(bool save)
        {
            Color c = NoteColours.FromHue(_hue, _strength, NoteColours.IsDim(_slot));
            NoteColours.Set(Palette, _slot, c);
            _view.FillColour(_slot, _hue, _strength, c, NoteColours.Read(Palette));
            if (save) NoteColours.Remember(Palette, NoteColours.Custom);
        }

        /// <summary>One step along the keys (x), up (y) or toward the player (z), saved straight away.</summary>
        private void Nudge(Vector3Int step)
        {
            _calibration.Nudge(new Vector3(step.x, step.y, step.z) * NudgeStep);
            _calibration.Save();
            Debug.Log($"[Settings] nudge -> {_calibration.NudgeMillimetres} mm");
        }

        private void Turn(int direction)
        {
            _calibration.AdjustYaw(direction * TurnStep);
            _calibration.Save();
            Debug.Log($"[Settings] turn -> {_calibration.YawDegrees:+0.00;-0.00;0} deg");
        }

        private void LateUpdate()
        {
            // A study session took the player's turn away (a test run is starting): close.
            if (IsOpen && StudyMode.Active && StudyMode.PlayerLocked) Close();
            int locks = (StudyMode.SessionLocked ? 1 : 0) | (StudyMode.DisplayLocked ? 2 : 0);
            if (IsOpen && locks != _studyLocks)
            {
                _studyLocks = locks;
                ApplyStudyLocks();
            }
            bool show = IsOpen && _calibration.Layout != null && !LaunchResync.WaitingForRecenter;
            if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
            if (!show) return;

            // In the song panel's place: same spot, same tilt, the top edge
            // where the tallest page's would be. Not while it is held: that
            // put it back every frame and it never reached the hand (2026-11-14).
            bool held = _grab != null && _grab.Held;
            if (!held && SongPanel.Instance != null)
            {
                SongPanel.Instance.PlaceLike(_canvas, _maxHeight);
                _canvas.position -= _canvas.up * TopShift;
            }
            if (_view.Page == SettingsPage.Keys) RefreshKeys();
        }

        private void RefreshKeys()
        {
            bool anchored = _flow != null && _flow.Active;
            bool correcting = anchored && _flow.IsCorrecting;
            bool calibrated = _calibration.IsCalibrated;
            bool confirm = _calibration.AwaitingConfirmation;
            string key = $"{_calibration.Prompt}|{confirm}|{correcting}|{calibrated}|{anchored}";
            if (key == _shown) return;
            _shown = key;
            _view.FillKeys(new KeysTabState
            {
                Text = KeysTabText.For(calibrated, confirm, correcting, _calibration.Prompt),
                CanConfirm = confirm,
                MiddleUsable = anchored && calibrated,
                MiddleOn = correcting,
                CanNudge = calibrated,
            });
        }
    }
}
