using System.Collections.Generic;
using UnityEngine;
using PianoGlass.Midi;
using PianoGlass.Piano;
using PianoGlass.Scoring;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.Study;

namespace PianoGlass.UI
{
    /// <summary>
    /// The status strip (#37): one small Liquid Glass panel that says only
    /// what matters right now, and is hidden when there is nothing to say.
    ///
    ///   setting up       the next step, problems, and the keys' numbers
    ///                    (key width, span, nudge, turn) in plain words
    ///   playing          the score like a game, as cells (overhaul pictures
    ///                    01 and 02): accuracy and combo, and score and the
    ///                    last hit's word if Settings' Play tab turns them
    ///                    on; under them a wrong note's name for a few seconds
    ///   no piano         that there is no score (#44)
    ///
    /// It replaces the old status panel for players: release builds switch
    /// that panel off, and development builds keep it as test info (hidden
    /// by recording mode). The keys' numbers show while setting up or
    /// checking the keys, in Settings, and for a few seconds after a nudge.
    ///
    /// It never follows the head (Ryan, round 11). It sits above the note
    /// wall, or wherever it was last put (GrabbablePanel), and moves in
    /// front of the player only once at launch before the keys are placed,
    /// and once when they start a calibration, so the steps are readable.
    /// The glass is StatusStripView. Built in code from the song picker's
    /// glass; no scene change.
    /// </summary>
    public sealed class StatusStrip : MonoBehaviour
    {
        /// <summary>Above the keys and behind them, metres: the bottom edge
        /// sits just over the 0.5 m note wall.</summary>
        private const float Above = 0.56f, Behind = 0.05f;
        /// <summary>In front of the eyes, and below them, when placed there.</summary>
        private const float FrontDistance = 0.8f, FrontDrop = 0.15f;
        /// <summary>Seconds a wrong note's name, or the keys' numbers after a nudge, stay up.</summary>
        private const float WrongSeconds = 4f, NudgeSeconds = 4f;

        private KeyboardCalibration _calibration;
        private CalibrationFlowController _flow;
        private ControllerTipCalibration _tip;
        private ScoreKeeper _score;
        private SongTransport _transport;
        private SongClock _clock;
        private PracticeLoop _loop;

        private RectTransform _canvas;
        private StatusStripView _view;
        private GrabbablePanel _grab;
        private PianoKeyLayout _placedFor;
        private bool _everPlaced, _wasCalibrating;
        private string _shown;

        private WrongNote _lastWrong;
        private float _wrongUntil;
        private Vector3 _lastNudge;
        private float _lastYaw;
        private float _nudgeUntil;

        private readonly List<string> _lines = new List<string>();
        private List<StripCell> _cells = new List<StripCell>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add() => new GameObject(nameof(StatusStrip)).AddComponent<StatusStrip>();

        private void Start()
        {
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            _flow = FindAnyObjectByType<CalibrationFlowController>();
            _tip = FindAnyObjectByType<ControllerTipCalibration>();
            _score = FindAnyObjectByType<ScoreKeeper>();
            _transport = FindAnyObjectByType<SongTransport>();
            _clock = FindAnyObjectByType<SongClock>();
            _loop = FindAnyObjectByType<PracticeLoop>();
            var picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_calibration == null || picker == null)
            {
                Debug.LogWarning("[StatusStrip] off: no calibration or song picker in the scene");
                enabled = false;
                return;
            }
            Build(new GlassBuilder(picker));
            HideOldPanelForPlayers();
        }

        /// <summary>The old status panel is test info now: release builds
        /// never show it. Development builds keep it, and recording mode
        /// hides it, so recording mode shows what a player sees.</summary>
        private static void HideOldPanelForPlayers()
        {
            var old = FindAnyObjectByType<CalibrationPanel>(FindObjectsInactive.Include);
            Canvas canvas = old != null ? old.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null) return;
            if (!Debug.isDebugBuild)
            {
                canvas.gameObject.SetActive(false);
                return;
            }
            // Development builds: off to the right of C8, clear of the strip.
            var follower = canvas.GetComponent<CanvasCalibrationFollower>();
            if (follower == null) return;
            follower.ExtraRight = OldPanelRight;
            follower.PlaceNow();
        }

        /// <summary>The old panel's centre, metres right of the keyboard's
        /// centre: past C8, as it is 0.6 m wide.</summary>
        private const float OldPanelRight = 0.95f;

        private void Build(GlassBuilder g)
        {
            _canvas = g.Panel(transform, "StatusStripCanvas", new Vector2(StatusStripView.MinW, StatusStripView.RowH));
            _canvas.pivot = new Vector2(0.5f, 0f); // grows upward, away from the keys
            _view = new StatusStripView(g, _canvas);
            PlayDisplay.Changed += Redraw;
            _grab = GrabbablePanel.Add(_canvas.gameObject, "StatusStrip", _calibration, PlaceOnKeys);
        }

        private void OnDestroy() => PlayDisplay.Changed -= Redraw;

        /// <summary>A Play tab switch changed: draw again next frame.</summary>
        private void Redraw() => _shown = null;

        private void LateUpdate()
        {
            Compose();
            bool show = (_lines.Count > 0 || _cells.Count > 0) && ResultsCard.StatusShown && !LaunchResync.WaitingForRecenter &&
                        !FirstRunSetup.Showing && !PianoConnectionPanel.Showing;
            if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
            Place();
            if (!show) return;

            string text = string.Join("\n", _lines);
            var key = new System.Text.StringBuilder(text);
            foreach (StripCell c in _cells) key.Append('|').Append(c.Value).Append('|').Append(c.Label);
            string shown = key.ToString();
            if (shown == _shown) return;
            _shown = shown;
            _view.Show(_cells, text);
        }

        // ------------------------------------------------------------------
        // What it says
        // ------------------------------------------------------------------

        private void Compose()
        {
            _lines.Clear();
            _cells.Clear();
            bool setup = AddSetup();
            // A study session's step (#47), above everything but setting up.
            if (!setup && !string.IsNullOrEmpty(StudyMode.Banner)) _lines.Add($"<b>{StudyMode.Banner}</b>");
            if (ShowKeys(setup)) AddKeys();
            // Display-Only and the study's tests: no score, no wrong notes.
            if (!setup && !StudyMode.FeedbackOff) AddScore();
            if (!setup) AddNoPiano();
        }

        /// <summary>The next step, and any problem. True while setting up.</summary>
        private bool AddSetup()
        {
            if (_tip != null && _tip.IsBusy)
            {
                _lines.Add(_tip.Status);
                return true;
            }

            bool anchored = _flow != null && _flow.Active;
            if (anchored && !string.IsNullOrEmpty(_flow.LastProblem))
                _lines.Add(StatusStripText.Colour(_flow.LastProblem, StatusStripText.Red));

            if (!_calibration.NeedsPlayer) return false;

            if (anchored && _flow.Status == AnchorPanelStatus.Verifying)
            {
                _lines.Add("<b>Do the keys line up with your piano?</b>");
                _lines.Add(AnchorStatusText.VerifyBanner);
            }
            else if (!string.IsNullOrEmpty(_calibration.Prompt))
            {
                _lines.Add($"<b>{_calibration.Prompt}</b>");
            }
            return true;
        }

        private bool ShowKeys(bool setup)
        {
            PianoKeyLayout layout = _calibration.Layout;
            if (layout == null || !_calibration.IsPlacementValid) return false;

            Vector3 nudge = _calibration.NudgeMillimetres;
            float yaw = _calibration.YawDegrees;
            if ((nudge - _lastNudge).sqrMagnitude > 0.0025f || Mathf.Abs(yaw - _lastYaw) > 0.001f)
            {
                _nudgeUntil = Time.unscaledTime + NudgeSeconds;
                _lastNudge = nudge;
                _lastYaw = yaw;
            }
            return setup || SettingsPanel.IsOpen || Time.unscaledTime < _nudgeUntil;
        }

        private void AddKeys()
        {
            PianoKeyLayout layout = _calibration.Layout;
            Vector3 n = _calibration.NudgeMillimetres;
            int whites = PianoKeyLayout.CountWhiteKeys(layout.LowestNote, layout.HighestNote);
            _lines.AddRange(StatusStripText.Keys(new StripKeys
            {
                KeyCount = layout.KeyCount,
                Lowest = MidiInput.NoteName(layout.LowestNote),
                Highest = MidiInput.NoteName(layout.HighestNote),
                KeyWidthMm = layout.WhiteKeySpacing * 1000f,
                SpanCm = (whites - 1) * layout.WhiteKeySpacing * 100f,
                ExpectedSpanCm = (whites - 1) * StatusStripText.RealKeyWidthMm / 10f,
                Plausible = layout.Warning == null,
                NudgeRightMm = n.x, NudgeUpMm = n.y, NudgeNearerMm = n.z,
                YawDegrees = _calibration.YawDegrees,
            }));
        }

        /// <summary>While a song is under way, paused included; the results
        /// card takes over once it is saved.</summary>
        private void AddScore()
        {
            if (_score == null || _transport == null) return;
            ScoringSession s = _score.Session;
            if (s == null || _score.AttemptSaved) return;
            SongTransport.State state = _transport.CurrentState;
            bool running = state == SongTransport.State.Playing || state == SongTransport.State.CountingIn;
            if (!running && s.JudgedCount + s.WrongNotes.Count == 0) return;

            // No piano, no score (#44): its own line says so.
            if (!SongTransport.NoPiano)
            {
                JudgementResult r = s.LastResult;
                _cells = StatusStripText.Cells(new StripPlay
                {
                    Accuracy = s.Accuracy,
                    Combo = s.Combo,
                    Score = s.Score,
                    PitchOnly = s.PitchOnly,
                    Rating = r?.rating,
                    Note = r != null ? MidiInput.NoteName(r.pitch) : null,
                    Pressed = r != null && r.pressed,
                    ErrorMs = r != null ? r.errorMs : 0.0,
                }, PlayDisplay.IsOn(PlayStat.Accuracy), PlayDisplay.IsOn(PlayStat.Combo), PlayDisplay.IsOn(PlayStat.Score),
                   PlayDisplay.IsOn(PlayStat.HitWords));
            }

            WrongNote w = s.LastWrongNote;
            if (w != _lastWrong)
            {
                _lastWrong = w;
                _wrongUntil = Time.unscaledTime + WrongSeconds;
            }
            if (w != null && Time.unscaledTime < _wrongUntil)
            {
                bool hidden = _clock != null && _clock.NoteOpacity <= 0f;
                _lines.Add(StatusStripText.Wrong(MidiInput.NoteName(w.pressedPitch),
                                                 w.expectedPitch < 0 ? null : MidiInput.NoteName(w.expectedPitch),
                                                 w.bar, hidden));
            }

            if (_loop != null && _loop.IsActive && _loop.LastPassLine != null)
                _lines.Add(StatusStripText.Colour($"Last pass: {_loop.LastPassLine}", StatusStripText.Yellow));
        }

        /// <summary>No-piano mode (#44), while a song is under way: why
        /// there is no score. The piano popup does the asking.</summary>
        private void AddNoPiano()
        {
            if (!SongTransport.NoPiano || _transport == null || !_transport.SongUnderWay) return;
            _lines.Add(StatusStripText.Colour("No piano: follow along, no score", StatusStripText.Yellow));
        }

        // ------------------------------------------------------------------
        // Where it is
        // ------------------------------------------------------------------

        private void Place()
        {
            bool calibrating = _calibration.CurrentStage == KeyboardCalibration.Stage.AwaitingLowest;
            if (calibrating && !_wasCalibrating) PlaceInFront("a calibration started");
            _wasCalibrating = calibrating;

            PianoKeyLayout layout = _calibration.IsPlacementValid ? _calibration.Layout : null;
            if (layout != null)
            {
                // A spot of its own: GrabbablePanel keeps it there, on the keys as they are now.
                if (_grab != null && _grab.KeepsItsOwnSpot) { _placedFor = layout; _everPlaced = true; return; }
                if (layout != _placedFor) PlaceOnKeys();
                return;
            }

            // Never placed yet (launch, before the keys): once, in front, when the head is tracked.
            if (!_everPlaced && Time.realtimeSinceStartup > 1f) PlaceInFront("launch, before the keys are placed");
        }

        private void PlaceOnKeys()
        {
            PianoKeyLayout layout = _calibration.IsPlacementValid ? _calibration.Layout : null;
            if (layout == null || !layout.TryGetKey(layout.LowestNote, out PianoKey low) ||
                !layout.TryGetKey(layout.HighestNote, out PianoKey high))
                return;
            Vector3 centre = (low.Center + high.Center) * 0.5f;
            Vector3 pos = centre - layout.Forward * (layout.WhiteKeyDepth * 0.5f + Behind) + layout.Up * Above;
            // A canvas is read from behind its +Z: +Z points away from the player.
            _canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(-layout.Forward, layout.Up));
            _placedFor = layout;
            _everPlaced = true;
        }

        private void PlaceInFront(string why)
        {
            Camera head = Camera.main;
            if (head == null) return;
            Vector3 forward = head.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) return;
            forward.Normalize();
            Vector3 pos = head.transform.position + forward * FrontDistance + Vector3.down * FrontDrop;
            _canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, Vector3.up));
            _placedFor = null;
            _everPlaced = true;
            Debug.Log($"[StatusStrip] in front of the player: {why}");
        }
    }
}
