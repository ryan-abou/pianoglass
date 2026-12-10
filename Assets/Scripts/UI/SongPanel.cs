using System;
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.Study;

namespace PianoGlass.UI
{
    /// <summary>
    /// The song panel (#5, F12 + F24): the song and where it is, play/pause,
    /// restart, songs, tempo, metronome, wait mode, memory fade and settings
    /// on Liquid Glass at the left end of the keyboard, tipped back toward
    /// the player. The glass is SongPanelView (overhaul picture 09). Every button works
    /// with a fingertip poke (HandPokePointer) or the controller ray, so a song
    /// can be run with the controllers put down.
    ///
    /// While a song plays only play/pause and restart can be pressed, so a hand
    /// near the panel can't change anything mid-song (the transport ignores
    /// those changes while playing anyway). Registered on the keyboard like
    /// every other canvas: hidden until the keys are placed. Built in code from
    /// the song picker's glass; no scene change.
    /// </summary>
    public sealed class SongPanel : MonoBehaviour
    {
        /// <summary>From A0's front edge, metres: left of the keyboard, a hand
        /// above it, clear of where hands rest.</summary>
        private const float Leftward = 0.20f, Above = 0.13f, Nearer = 0.03f;
        /// <summary>Tipped back so its face points up toward the eyes.</summary>
        private const float TiltDegrees = -30f;

        private static Vector2 Size => SongPanelView.Size;

        public static SongPanel Instance { get; private set; }

        /// <summary>Settings asked for: SettingsPanel listens.</summary>
        public static event Action SettingsPressed;

        private KeyboardCalibration _calibration;
        private SongTransport _transport;
        private SongClock _clock;
        private Metronome _metronome;
        private SongPicker _picker;
        private PracticeLoop _loop;
        private CurrentSong _current;

        private RectTransform _canvas;
        private SongPanelView _view;
        private PianoKeyLayout _placedFor;
        private GrabbablePanel _grab;
        private string _shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            var go = new GameObject(nameof(SongPanel));
            go.AddComponent<SongPanel>();
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            _transport = FindAnyObjectByType<SongTransport>();
            _clock = FindAnyObjectByType<SongClock>();
            _metronome = FindAnyObjectByType<Metronome>();
            _picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            _loop = FindAnyObjectByType<PracticeLoop>();
            _current = FindAnyObjectByType<CurrentSong>();
            if (_calibration == null || _transport == null || _clock == null || _picker == null)
            {
                Debug.LogWarning("[SongPanel] off: no calibration, transport, clock or song picker in the scene");
                enabled = false;
                return;
            }
            Build(new GlassBuilder(_picker));
        }

        private void Build(GlassBuilder g)
        {
            _canvas = g.Panel(transform, "SongPanelCanvas", Size);
            _view = new SongPanelView(g, _canvas);
            _view.PlayPressed += () => _transport.TogglePlayPause();
            _view.RestartPressed += () => _transport.RestartAndPlay();
            _view.SongsPressed += () => _picker.Open();
            _view.TempoPressed += direction => _transport.StepTempo(direction);
            _view.MetronomePressed += () => _transport.ToggleMetronome();
            _view.WaitPressed += () => _transport.ToggleWaitMode();
            _view.FadePressed += () => _transport.ToggleMemoryFade();
            _view.SettingsPressed += () => SettingsPressed?.Invoke();

            foreach (GlassButton b in _view.Buttons) b.AlwaysShown = true;
            _grab = GrabbablePanel.Add(_canvas.gameObject, "SongPanel", _calibration,
                                       () => { if (_placedFor != null) Place(_placedFor); });
        }

        private void LateUpdate()
        {
            bool placed = _calibration.IsPlacementValid && _calibration.Layout != null;
            // Settings takes this spot while it is open. Nothing shows before a
            // launch recenter (#17): until then it would be a piano width off.
            bool show = placed && !SettingsPanel.IsOpen && !LaunchResync.WaitingForRecenter;
            if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
            if (!placed) return;

            PianoKeyLayout layout = _calibration.Layout;
            if (layout != _placedFor)
            {
                _placedFor = layout;
                // Its saved spot if it has one: switched off while settings is
                // open, nothing else puts it there (2026-11-20).
                if (_grab == null || !_grab.TryPlaceSaved()) Place(layout);
            }
            if (show) Refresh();
        }

        private void Place(PianoKeyLayout layout)
        {
            float rad = TiltDegrees * Mathf.Deg2Rad;
            Vector3 up = layout.Up * Mathf.Cos(rad) + layout.Forward * Mathf.Sin(rad);
            Vector3 towardPlayer = layout.Forward * Mathf.Cos(rad) - layout.Up * Mathf.Sin(rad);
            Vector3 pos = layout.LowFrontEdge - layout.Right * Leftward + layout.Up * Above + layout.Forward * Nearer;
            // A canvas is read from behind its +Z: +Z points away from the player.
            _canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(-towardPlayer, up));
        }

        /// <summary>Puts another panel in this one's place: same tilt, bottom
        /// edges level, so a taller panel grows upward, away from the keys.</summary>
        public void PlaceLike(Transform other, float otherHeightMm)
        {
            if (_placedFor == null) return;
            // The keys move a little whenever the headset finds the anchor
            // again (looking away and back): follow them to the saved spot.
            if (_grab != null) _grab.TryPlaceSaved();
            Vector3 up = _canvas.up;
            other.SetPositionAndRotation(_canvas.position + up * ((otherHeightMm - Size.y) * 0.5f * 0.001f), _canvas.rotation);
        }

        /// <summary>Settings was moved: this panel takes the same spot (bottom
        /// edges level, as in <see cref="PlaceLike"/>), so the two always share
        /// one place (Ryan, 2026-11-14).</summary>
        public void TakePlaceFrom(Transform other, float otherHeightMm) =>
            TakePlaceFrom(other.position, other.rotation, otherHeightMm);

        /// <summary>The same, for a panel <paramref name="otherHeightMm"/> tall
        /// centred at <paramref name="position"/>.</summary>
        public void TakePlaceFrom(Vector3 position, Quaternion rotation, float otherHeightMm)
        {
            if (_grab == null) return;
            Vector3 up = rotation * Vector3.up;
            _grab.PutAt(new Pose(position - up * ((otherHeightMm - Size.y) * 0.5f * 0.001f), rotation));
        }

        /// <summary>A loop's bars and pass, and the memory fade step, moved
        /// here from the old status panel (#37); null when neither is on.</summary>
        private string PracticeLine()
        {
            string fade = _clock.IsFading
                ? $"{MemoryFade.Label(_clock.Fade.ShownStep)}{(_clock.Fade.Help > 0 ? " (helping)" : "")}"
                : null;
            if (_loop != null && _loop.IsActive)
            {
                string loop = $"Looping {_loop.Range.Value.Label}, pass {_loop.Pass}";
                return fade != null ? $"{loop}, {fade}" : loop;
            }
            return fade != null ? $"Memory fade: {fade}" : null;
        }

        /// <summary>Labels and which buttons work, only when something changed:
        /// a glass tint change rebuilds its quad.</summary>
        private void Refresh()
        {
            SongTransport.State state = _transport.CurrentState;
            bool running = state == SongTransport.State.Playing || state == SongTransport.State.CountingIn;
            bool counting = _transport.CountingDownToResume;
            SongData song = _current != null ? _current.Song : null;
            int bars = song != null ? song.BarCount : 0;
            int bar = song != null && bars > 0 ? song.BarOf(System.Math.Max(0.0, _clock.SongTime)) : 0;
            int tempo = TempoStep.ToPercent(_clock.TempoMultiplier);

            var view = new SongPanelState
            {
                Title = song != null ? song.Title : "No song",
                Status = SongPanelText.Status(
                    SongPanelText.State(counting, running, state == SongTransport.State.Finished),
                    PracticeLine(), bar, bars),
                Tempo = StudyMode.SessionLocked ? $"Tempo <b>{tempo}%</b>  ·  {StudyMode.LockedNote.ToLowerInvariant()}"
                                                : $"Tempo <b>{tempo}%</b>",
                Running = running || counting,
                Locked = running,
                Metronome = _metronome != null && _metronome.IsOn,
                Wait = _transport.WaitMode,
                Fade = _clock.MemoryFadeOn,
                NoPiano = SongTransport.NoPiano,
                CanSlower = tempo > TempoStep.MinPercent,
                CanFaster = tempo < TempoStep.MaxPercent,
                StudyPlayLocked = StudyMode.Active && StudyMode.PlayerLocked,
                StudySet = StudyMode.SessionLocked,
                StudyWaitLocked = StudyMode.Active && (StudyMode.ToolsLocked || StudyMode.PlayerLocked),
                StudyMetronomeLocked = StudyMode.MetronomeLocked,
            };
            string key = $"{view.Title}|{view.Status}|{view.Tempo}|{view.Running}|{view.Locked}|{view.Metronome}|" +
                         $"{view.Wait}|{view.Fade}|{view.NoPiano}|{view.StudyPlayLocked}|{view.StudySet}|" +
                         $"{view.StudyWaitLocked}|{view.StudyMetronomeLocked}";
            if (key == _shown) return;
            _shown = key;
            _view.Show(view);
        }
    }
}
