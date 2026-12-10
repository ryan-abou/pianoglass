using System;
using System.Collections.Generic;
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Scoring;
using PianoGlass.Song;
using PianoGlass.Transport;
using PianoGlass.UI;

namespace PianoGlass.Study
{
    /// <summary>
    /// Runs a usability study session (#47) on the headset: the steps come
    /// from StudySequencer, Ryan's presses from StudyControls (left grip + X
    /// and Y) or the study panel, and every run is written to the attempt
    /// files and to the CSVs under files/study/ (StudyCsvWriter).
    ///
    /// What it does with the rest of the app:
    ///  - loads each block's passage (bars 1-8 of Ode to Joy or the Minuet)
    ///    with the participant's hands, at 75%, wait mode off, no loop, no
    ///    memory fade, and the metronome off for the tests;
    ///  - opens practice stopped at the top, wait mode on for Full Feedback,
    ///    and leaves starting and restarting to the player for 10 minutes;
    ///  - sets StudyMode's flags every frame, which lock buttons and turn
    ///    feedback off everywhere else;
    ///  - during the Middle C check, measures each right-trigger touch and
    ///    moves nothing;
    ///  - puts back Ryan's own song, tempo, wait mode, fade, metronome, note
    ///    colours and play stats when the session stops.
    ///
    /// Built in code at launch, like StatusStrip; no scene change.
    /// </summary>
    public sealed class StudySession : MonoBehaviour
    {
        public const string CodeKey = "PianoGlass.Study.Code", BothKey = "PianoGlass.Study.Both";

        /// <summary>Log lines worth keeping in the events file: what the
        /// player tried (a locked button logs "ignored: set for the study"),
        /// loops, the piano popup, the keyboard coming and going.</summary>
        private static readonly string[] EventLogPrefixes =
            { "[Transport]", "[Results]", "[Loop]", "[Piano]", "[MidiInput]", "[Metronome]" };

        public static StudySession Instance { get; private set; }

        private CurrentSong _current;
        private SongTransport _transport;
        private ScoreKeeper _score;
        private KeyboardCalibration _calibration;
        private CalibrationFlowController _flow;
        private Metronome _metronome;
        private SongPicker _picker;
        private SettingsPanel _settings;

        private readonly StudyControls _controls = new StudyControls();
        private StudySequencer _seq;
        private StudyCsvWriter _writer;
        private readonly Dictionary<AttemptRecord, StudyRunInfo> _infoFor = new Dictionary<AttemptRecord, StudyRunInfo>();
        private StepWatch _lastStep;

        // What the session changed, to put back.
        private SongRow _oldRow;
        private PracticeHand _oldHand;
        private bool _oldMetronome;
        private Color[] _oldColours;
        private string _oldPreset;
        private GlassLook _oldLook;
        private readonly bool[] _oldStats = new bool[PlayDisplay.Names.Length];

        /// <summary>The last Middle C touch, keyboard mm, for the panel.</summary>
        public Vector3? LastTouchMm { get; private set; }
        /// <summary>Why the last Start didn't start, for the panel; null when it did.</summary>
        public string StartProblem { get; private set; }
        /// <summary>Stop was pressed once; the second press stops.</summary>
        public bool StopArmed => Time.unscaledTime < _stopArmedUntil;
        private float _stopArmedUntil;

        /// <summary>The participant code chosen on the panel, 1-9.</summary>
        public int Code { get; private set; } = 1;
        /// <summary>Both hands chosen on the panel (right hand otherwise).</summary>
        public bool Both { get; private set; }
        /// <summary>0 for block 1; 1 to start again at block 2 after a stop
        /// part-way through it. Back to block 1 whenever the code changes.</summary>
        public int StartBlock { get; private set; }
        public StudySequencer Sequencer => _seq;
        public bool Running => _seq != null && _seq.Started;
        public string DataFolder => StudyCsvWriter.StudyDirectory;

        /// <summary>The panel opens or closes (left grip + stick click).</summary>
        public event Action PanelToggled;

        private struct StepWatch
        {
            public StudyStep Step;
            public int Block;
            public bool Over;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            StudyMode.Clear();
            ScoreKeeper.StudyTagForNewAttempt = null;
            Instance = new GameObject(nameof(StudySession)).AddComponent<StudySession>();
        }

        private void Start()
        {
            _current = FindAnyObjectByType<CurrentSong>();
            _transport = FindAnyObjectByType<SongTransport>();
            _score = FindAnyObjectByType<ScoreKeeper>();
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            _flow = FindAnyObjectByType<CalibrationFlowController>();
            _metronome = FindAnyObjectByType<Metronome>();
            _picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            _settings = FindAnyObjectByType<SettingsPanel>(FindObjectsInactive.Include);
            if (_current == null || _transport == null || _score == null || _calibration == null)
            {
                Debug.LogWarning("[Study] off: the song, transport, score or calibration is missing");
                enabled = false;
                return;
            }
            Code = Mathf.Clamp(PlayerPrefs.GetInt(CodeKey, 1), StudyPlan.MinCode, StudyPlan.MaxCode);
            Both = PlayerPrefs.GetInt(BothKey, 0) == 1;

            _controls.NextPressed += () => Next(longHold: false);
            _controls.NextHeldLong += () => Next(longHold: true);
            _controls.RedoPressed += Redo;
            _controls.PanelPressed += () => PanelToggled?.Invoke();
            _score.AttemptEnded += OnAttemptEnded;
            _calibration.PlacedTouch += OnPlacedTouch;
        }

        private void OnDestroy()
        {
            if (_score != null) _score.AttemptEnded -= OnAttemptEnded;
            if (_calibration != null) _calibration.PlacedTouch -= OnPlacedTouch;
            Application.logMessageReceived -= OnLog;
            ScoreKeeper.StudyTagForNewAttempt = null;
            StudyMode.Clear();
            if (Instance == this) Instance = null;
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private void Update()
        {
            bool running = Running;
            bool longHold = running && _seq.Step == StudyStep.Practice && !_seq.PracticeOver;
            _controls.Update(running, longHold);
            if (!running) return;

            // The clock runs on past the last note, so a finished song is not a run under way.
            bool runUnderWay = _transport.SongUnderWay && _transport.CurrentState != SongTransport.State.Finished;
            Do(_seq.Tick(Now, runUnderWay));
            StudyMode.Set(_seq);
            WatchStep();
        }

        // ---- The panel's choices ------------------------------------------

        public void StepCode(int by)
        {
            if (Running) return;
            Code = Mathf.Clamp(Code + by, StudyPlan.MinCode, StudyPlan.MaxCode);
            StartBlock = 0;
            PlayerPrefs.SetInt(CodeKey, Code);
            PlayerPrefs.Save();
        }

        public void SetBoth(bool both)
        {
            if (Running) return;
            Both = both;
            PlayerPrefs.SetInt(BothKey, both ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetStartBlock(int block)
        {
            if (Running) return;
            StartBlock = Mathf.Clamp(block, 0, StudyPlan.Blocks - 1);
        }

        // ---- Starting and stopping ----------------------------------------

        /// <summary>Starts a session for the chosen code and hands. False,
        /// with <see cref="StartProblem"/>, if it can't start yet.</summary>
        public bool Begin()
        {
            if (Running) return false;
            StartProblem = WhyNotStart();
            if (StartProblem != null)
            {
                Debug.Log($"[Study] can't start: {StartProblem}");
                _controls.No();
                return false;
            }

            _seq = new StudySequencer(Code, StudyPlan.Hands(Both));
            _writer = new StudyCsvWriter(_seq.CodeText);
            _infoFor.Clear();
            Remember();
            if (_settings != null) _settings.Close();
            if (_picker != null) _picker.Close();

            Application.logMessageReceived += OnLog;
            ScoreKeeper.StudyTagForNewAttempt = TagNewAttempt;
            IReadOnlyList<StudyBlock> blocks = StudyPlan.BlocksFor(Code);
            Event("session start", $"{StudyPlan.HandsName(_seq.Hands)} hand(s); block 1 {blocks[0]}; block 2 {blocks[1]}; " +
                                   $"from block {StartBlock + 1}; app {Application.version}");
            StudyCommand cmd = _seq.Start(StartBlock);
            StudyMode.Set(_seq);
            Do(cmd);
            _controls.Ok();
            Debug.Log($"[Study] {_seq.CodeText} started: {blocks[0]}, then {blocks[1]}; data in {_writer.Directory}");
            return true;
        }

        private string WhyNotStart()
        {
            if (FirstRunSetup.Active) return "finish the first-time setup first";
            if (!_calibration.IsCalibrated || !_calibration.IsPlacementValid || _calibration.NeedsPlayer)
                return "place the keys first";
            if (SongTransport.NoPiano) return "plug in the piano: no-piano mode is on";
            if (Row(StudySong.Ode) == null || Row(StudySong.Minuet) == null) return "Ode to Joy or the Minuet is missing";
            return null;
        }

        /// <summary>The first press arms it, a second within 3 s stops.</summary>
        public void StopPressed()
        {
            if (!Running) return;
            if (!StopArmed && _seq.Step != StudyStep.Done)
            {
                _stopArmedUntil = Time.unscaledTime + 3f;
                return;
            }
            Stop();
        }

        public void Stop()
        {
            if (!Running) return;
            Event("session stop", _seq.Step == StudyStep.Done ? "finished" : $"stopped in {_seq.StepText(Now)}");
            Debug.Log($"[Study] {_seq.CodeText} stopped at {_seq.Status(Now)}");
            // Stopped in block 2: starting again goes straight back to it.
            StartBlock = _seq.Step == StudyStep.Done ? 0 : _seq.Block;
            Application.logMessageReceived -= OnLog;
            ScoreKeeper.StudyTagForNewAttempt = null;
            _seq = null;
            _writer = null;
            _infoFor.Clear();
            _stopArmedUntil = 0f;
            StudyMode.Clear();
            _transport.StudyStop();
            Restore();
        }

        private void Remember()
        {
            _oldRow = _current.Row;
            _oldHand = _current.Hand;
            _oldMetronome = _metronome != null && _metronome.IsOn;
            _oldPreset = NoteColours.RememberedPreset;
            _oldLook = GlassTokens.Look;
            NotePalette palette = NotePalette.Active;
            if (palette != null)
            {
                _oldColours = NoteColours.Read(palette);
                // Every participant sees the same colours: the first preset,
                // not whatever Ryan picked. Not saved, so his come back.
                Color[] classic = (Color[])_oldColours.Clone();
                Color[] preset = NoteColours.Presets[0].Colours;
                Array.Copy(preset, classic, Math.Min(preset.Length, classic.Length));
                NoteColours.Write(palette, classic);
            }
            for (int i = 0; i < _oldStats.Length; i++)
            {
                _oldStats[i] = PlayDisplay.IsOn((PlayStat)i);
                PlayDisplay.Set((PlayStat)i, PlayDisplay.DefaultOn((PlayStat)i));
            }
        }

        private void Restore()
        {
            NotePalette palette = NotePalette.Active;
            // Full Feedback has Settings: a participant may have changed the
            // colours or the menu glass, and those save themselves.
            if (palette != null && _oldColours != null)
            {
                NoteColours.Write(palette, _oldColours);
                NoteColours.Remember(palette, _oldPreset);
            }
            if (GlassTokens.Look != _oldLook) GlassTokens.ChooseLook(_oldLook);
            for (int i = 0; i < _oldStats.Length; i++) PlayDisplay.Set((PlayStat)i, _oldStats[i]);
            _transport.RestorePlayerSettings();
            if (_metronome != null && _metronome.IsOn != _oldMetronome) _metronome.Toggle();
            if (_oldRow != null) _current.Pick(_oldRow, _oldHand);
        }

        // ---- Ryan's presses -----------------------------------------------

        public void Next(bool longHold = false)
        {
            if (!Running) return;
            StudyStep before = _seq.Step;
            StudyCommand cmd = _seq.Next(Now, longHold);
            Answer(cmd);
            if (cmd == StudyCommand.Refused) Event("next refused", _seq.StepText(Now));
            else if (longHold) Event("practice ended early", $"{_seq.PracticeElapsed(Now):0} s in");
            else Event("next", $"{before} -> {_seq.Step}");
            Do(cmd);
        }

        public void Redo()
        {
            if (!Running) return;
            StudyCommand cmd = _seq.Redo();
            Answer(cmd);
            Event(cmd == StudyCommand.Refused ? "redo refused" : "redo",
                  _seq.Step == StudyStep.Check ? $"touch set {_seq.TouchSet}" : $"try {_seq.Tries}");
            Do(cmd);
        }

        /// <summary>Block 1's baseline was too easy with the right hand:
        /// both hands from here, and the baseline again.</summary>
        public void SwitchToBothHands()
        {
            if (!Running) return;
            StudyCommand cmd = _seq.SwitchToBothHands();
            Answer(cmd);
            if (cmd == StudyCommand.Refused) return;
            _writer.MarkBaselinesAsPlacement(_seq.Block + 1);
            Event("both hands", "the right-hand baseline is kept as placement");
            LoadPassage();
            Do(cmd);
        }

        private void Answer(StudyCommand cmd)
        {
            if (cmd == StudyCommand.Refused) _controls.No();
            else _controls.Ok();
        }

        // ---- What a step asks for -----------------------------------------

        private void Do(StudyCommand cmd)
        {
            switch (cmd)
            {
                case StudyCommand.PrepareBlock:
                    LastTouchMm = null;
                    LoadPassage();
                    _transport.StudyRun(StudyPlan.TempoPercent, waitMode: false, metronomeOn: false, play: false);
                    Event("block start", $"{_seq.Current}, {StudyPlan.HandsName(_seq.Hands)} hand(s)");
                    break;
                case StudyCommand.StartRun:
                    if (!_transport.StudyRun(StudyPlan.TempoPercent, waitMode: false, metronomeOn: false))
                    {
                        _controls.No();
                        Event("run not started", "the keys aren't placed or the piano popup is up; press redo");
                    }
                    break;
                case StudyCommand.OpenPractice:
                    bool full = _seq.Current.Condition == StudyCondition.Full;
                    _transport.StudyRun(StudyPlan.TempoPercent, waitMode: full, metronomeOn: false, play: false);
                    Event("practice open", $"{StudyPlan.PracticeSeconds / 60:0} minutes, wait mode {(full ? "on" : "off")}");
                    break;
                case StudyCommand.StopClock:
                    _transport.Pause();
                    break;
            }
            StudyMode.Set(_seq);
        }

        private void LoadPassage()
        {
            StudySong song = _seq.Current.Song;
            SongRow row = Row(song);
            if (row == null)
            {
                Debug.LogError($"[Study] {StudyPlan.FileFor(song)} is missing");
                return;
            }
            SongData passage = StudyPassage.Trim(row.Song, StudyPlan.LastBar);
            _current.PickForStudy(row, passage, _seq.Hands);
        }

        private SongRow Row(StudySong song)
        {
            SongLibrary library = _current.Library;
            return library?.Find(SongLibrary.KeyFor(StudyPlan.FileFor(song), true));
        }

        /// <summary>Logs a step change once, whatever caused it.</summary>
        private void WatchStep()
        {
            var now = new StepWatch { Step = _seq.Step, Block = _seq.Block, Over = _seq.PracticeOver };
            if (now.Step == _lastStep.Step && now.Block == _lastStep.Block && now.Over == _lastStep.Over) return;
            if (now.Step == StudyStep.Practice && now.Over && !_lastStep.Over) Event("practice over", $"{_seq.PracticeRuns} runs");
            _lastStep = now;
        }

        // ---- Runs -----------------------------------------------------------

        /// <summary>ScoreKeeper asks when an attempt begins: what to write into it.</summary>
        private Action<AttemptRecord> TagNewAttempt()
        {
            if (!Running) return null;
            (StudyRunType type, int runNo) = _seq.Tag();
            var info = new StudyRunInfo
            {
                Participant = _seq.CodeText,
                Block = _seq.Block + 1,
                Condition = _seq.Current.Condition,
                Song = _seq.Current.Song,
                Hands = StudyPlan.HandsName(_seq.Hands),
                RunType = type,
                RunNo = runNo,
                Try = _seq.IsTestStep ? Math.Max(1, _seq.Tries) : 1,
            };
            return rec =>
            {
                rec.participant = info.Participant;
                rec.block = info.Block;
                rec.condition = StudyPlan.Name(info.Condition);
                rec.runType = StudyCsv.RunType(info.RunType);
                rec.runNo = info.RunNo;
                _infoFor[rec] = info;
            };
        }

        private void OnAttemptEnded(AttemptRecord rec, string path)
        {
            if (!Running || _writer == null || !rec.IsStudy) return;
            if (!_infoFor.TryGetValue(rec, out StudyRunInfo info)) return;
            _infoFor.Remove(rec);
            if (info.RunType == StudyRunType.Practice && _seq.Step == StudyStep.Practice)
                info.PracticeSeconds = _seq.PracticeElapsed(Now);
            _writer.Run(info, rec, path);
            Debug.Log($"[Study] {StudyCsv.RunType(info.RunType)} {info.RunNo} ({rec.outcome}): {rec.KeysRightPercent:0.0}% keys right");
            Do(_seq.RunEnded(info.RunType, rec.outcome == AttemptRecord.Completed));
        }

        // ---- The Middle C check -------------------------------------------

        private void OnPlacedTouch(Vector3 point, bool byHand)
        {
            if (!Running || byHand || _seq.Step != StudyStep.Check) return;
            Vector3? mm = Measure(point);
            if (!mm.HasValue || !_seq.Touch())
            {
                _controls.No();
                return;
            }
            LastTouchMm = mm;
            _writer.Touch(_seq.Block + 1, _seq.TouchSet, _seq.Touches, mm.Value);
            StudyControls.TouchBuzz();
            Invoke(nameof(StopTouchBuzz), 0.15f);
            Debug.Log($"[Study] Middle C touch {_seq.Touches}: {mm.Value.magnitude:0.0} mm " +
                      $"({(Mathf.Abs(mm.Value.x) <= StudyCsv.OneKeyMm ? "within" : "more than")} one key sideways)");
        }

        private void StopTouchBuzz() => StudyControls.StopTouchBuzz();

        /// <summary>Keyboard mm from Middle C's front edge: the anchored
        /// session's own measure (with the touch bias off), or the plain
        /// layout when the keys aren't anchored.</summary>
        private Vector3? Measure(Vector3 point)
        {
            if (_flow != null && _flow.Active && _flow.Session != null) return _flow.Session.MeasureMiddleCMm(point);
            PianoKeyLayout layout = _calibration.Layout;
            if (layout == null) return null;
            Vector3 d = point - layout.FrontEdgeCenter(AnchoredKeyboard.MiddleC);
            return AnchoredKeyboard.NudgeToKeyboardMm(d, layout.Right, layout.Up, layout.Forward);
        }

        // ---- Events ---------------------------------------------------------

        private void Event(string what, string detail)
        {
            if (_writer == null || _seq == null) return;
            _writer.Event(_seq.Block + 1, _seq.Started ? _seq.Current.Condition : (StudyCondition?)null,
                          _seq.Step.ToString(), what, detail);
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (!Running || string.IsNullOrEmpty(message)) return;
            foreach (string prefix in EventLogPrefixes)
            {
                if (!message.StartsWith(prefix, StringComparison.Ordinal)) continue;
                Event("log", message.Length > 300 ? message.Substring(0, 300) : message);
                return;
            }
        }
    }
}
