using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Study;

namespace PianoGlass.Transport
{
    /// <summary>
    /// Play/pause/restart for the song clock, callable from whatever input
    /// wants to drive it -- OvrSongTransport for controllers, and this
    /// class's own MIDI listener for the keyboard itself.
    ///
    /// Deliberately Meta-free, like KeyboardCalibration: it compiles and runs
    /// in the editor with MidiEditorSimulator, no headset required.
    ///
    /// Tempo (F26), 25-200% in 5% steps (TempoStep, pure), the metronome
    /// (F27), wait mode (F22) and memory fade (F36) change only while the song
    /// is stopped or paused, and are saved. A tempo change while paused
    /// part-way keeps the song where it is and the attempt going; the attempt
    /// then records the slowest tempo it was played at
    /// (ScoringSession.LowestTempo, Ryan 2026-11-03). Turning wait mode on or
    /// off while paused part-way starts a new attempt from there.
    ///
    /// The song panel's buttons and the controllers call these. The A0 piano
    /// chords that did the same were removed (#41, 2026-11-21): every one had
    /// a button, and nobody new would ever find them.
    /// </summary>
    public class SongTransport : MonoBehaviour
    {
        /// <summary>What the panel shows so an empty highway (silent lead-in,
        /// or paused) doesn't read as broken. Finished takes priority over
        /// everything else -- even a manual pause after the last note still
        /// reads as Finished, since there's nothing left to play.</summary>
        public enum State { Stopped, CountingIn, Playing, Finished }

        [Header("Wiring")]
        [SerializeField] private SongClock clock;
        [SerializeField] private KeyboardCalibration calibration;
        [SerializeField] private CurrentSong current;

        [Header("Metronome")]
        [SerializeField] private Metronome metronome;

        private const string TempoPrefsKey = "PianoGlass.TempoPercent";
        private const string WaitPrefsKey = "PianoGlass.WaitMode";
        private const string MemoryFadePrefsKey = "PianoGlass.MemoryFade";

        /// <summary>The clock holds at each note until it is played (F22).</summary>
        public bool WaitMode { get; private set; }

        /// <summary>The tempo the player chose, which auto-tempo in a loop
        /// leaves alone: leaving the loop goes back to it.</summary>
        private float _chosenTempo = 1f;

        /// <summary>The song loaded.</summary>
        public SongData Song => current != null ? current.Song : null;

        // ---- Resuming, and playing without a piano (#44) ------------------

        /// <summary>A piano popup is up (PianoConnection): nothing starts
        /// playing until the player answers it.</summary>
        public static bool PlayBlocked { get; set; }

        /// <summary>No-piano mode: notes fall and keys light up, nothing is
        /// scored, and wait mode and memory fade are off (both need to hear
        /// what was played).</summary>
        public static bool NoPiano { get; private set; }

        private readonly ResumeCountdown _countdown = new ResumeCountdown();
        /// <summary>The count-in's glide back: from where it was paused to the beat.</summary>
        /// <summary>The count-in's roll: from where it was paused, in to where it plays again.</summary>
        private double _rollFrom, _rollTo;
        private bool _rolling;
        /// <summary>Played since the top: a stop now is a pause part-way.</summary>
        private bool _underWay;

        private static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>3, 2, 1 before a paused song goes on.</summary>
        public bool CountingDownToResume => _countdown.Running;
        /// <summary>The count itself, for drawing its dots (ResumeCountdownView).</summary>
        public ResumeCountdown Countdown => _countdown;
        /// <summary>3, 2 or 1 while counting down, else 0.</summary>
        public int CountdownNumber => _countdown.Number(Now);

        /// <summary>Playing, counting down, or paused part-way: an unplug interrupts something.</summary>
        public bool SongUnderWay =>
            clock != null && (clock.IsPlaying || (_underWay && CurrentState != State.Finished));

        private void Awake()
        {
            if (clock == null) clock = FindAnyObjectByType<SongClock>();
            if (calibration == null) calibration = FindAnyObjectByType<KeyboardCalibration>();
            if (metronome == null) metronome = FindAnyObjectByType<Metronome>();
            if (current == null) current = FindAnyObjectByType<CurrentSong>();
            WaitMode = PlayerPrefs.GetInt(WaitPrefsKey, 0) == 1;

            if (clock != null)
            {
                int stored = PlayerPrefs.GetInt(TempoPrefsKey, 100);
                clock.TempoMultiplier = _chosenTempo = TempoStep.Sanitize(stored / 100f);
                Debug.Log($"[Transport] {TempoStep.Label(clock.TempoMultiplier)} (saved {stored}%)");
                clock.MemoryFadeOn = PlayerPrefs.GetInt(MemoryFadePrefsKey, 0) == 1;
            }
        }

        /// <summary>Derived fresh from clock + song each read, not cached --
        /// cheap (a couple of comparisons) and the only alternative is another
        /// piece of state that could fall out of sync with the clock.</summary>
        public State CurrentState
        {
            get
            {
                if (clock == null) return State.Stopped;
                if (Song != null && clock.SongTime >= Song.Duration) return State.Finished;
                if (!clock.IsPlaying) return State.Stopped;
                return clock.SongTime < 0.0 ? State.CountingIn : State.Playing;
            }
        }

        private void OnEnable()
        {
            if (current != null) current.SongChanged += StopAtTop;
        }

        private void OnDisable()
        {
            if (current != null) current.SongChanged -= StopAtTop;
        }

        private void Update()
        {
            if (_countdown.Running && _rolling && clock != null)
                clock.ShowAt(_countdown.ShownAt(Now, _rollFrom, _rollTo, clock.TempoMultiplier));
            if (_countdown.Finished(Now) && clock != null)
            {
                _rolling = false;
                clock.Play();
                Debug.Log($"[Transport] resumed at t = {clock.SongTime:0.00}s after the countdown");
            }
        }

        /// <summary>Only a song paused part-way counts down; from the top it
        /// has its lead-in already.
        /// With the metronome on it is a count-in in the song's tempo: the
        /// song backs up to the start of the beat it was paused in, and every
        /// beat of the count has its own click (round 15, ResumeCountdown).</summary>
        private void StartCountdown(string why)
        {
            SongData song = Song;
            double pausedAt = clock.SongTime;
            _rollFrom = _rollTo = pausedAt;
            if (metronome != null && metronome.IsOn && song != null && song.TempoMap.HasBeats && clock.TempoMultiplier > 0f)
            {
                ResumeCountdown.CountIn plan = ResumeCountdown.Plan(song.TempoMap, pausedAt, clock.TempoMultiplier);
                double delay = metronome.OutputLatencySeconds;
                _countdown.Start(Now, delay, plan.Step, plan.Beats);

                // The song backs up to the beat now; the highway glides back
                // further and rolls in with the count (round 18).
                _rollTo = plan.RewindTo;
                clock.RewindForResume(_rollTo);
                StartRoll();

                // A click with every beat, and one more on the beat the song
                // comes back in on: its own, the "play now".
                var clicks = new double[plan.Beats + 1];
                for (int i = 0; i < clicks.Length; i++) clicks[i] = delay + i * plan.Step;
                metronome.CountIn(clicks, plan.OnBarLine, plan.RewindTo);
                Debug.Log($"[Transport] resume count-in ({why}) at t = {pausedAt:0.00}s: {plan.Beats} beats of " +
                          $"{plan.Step * 1000:0} ms ({plan.Seconds:0.00} s), back to the beat at {plan.RewindTo:0.00}s");
                return;
            }
            _countdown.Start(Now);
            StartRoll();
            Debug.Log($"[Transport] resume countdown ({why}) at t = {clock.SongTime:0.00}s");
        }

        /// <summary>The highway rolls in to the resume spot over the count,
        /// with the notes before it, already played, left out.</summary>
        private void StartRoll()
        {
            _rolling = true;
            clock.HideBefore(_rollTo);
            clock.ShowAt(_countdown.ShownAt(Now, _rollFrom, _rollTo, clock.TempoMultiplier));
        }

        private void CancelCountdown(string why)
        {
            if (!_countdown.Running) return;
            _countdown.Cancel();
            // Drawn where it really is again: backed up at the beat, where
            // the next resume starts.
            if (_rolling && clock != null)
            {
                clock.ShowAt(null);
                clock.HideBefore(null);
            }
            _rolling = false;
            if (metronome != null) metronome.StopCountIn();
            Debug.Log($"[Transport] resume countdown cancelled: {why}");
        }

        private bool Blocked(string what)
        {
            if (!PlayBlocked) return false;
            Debug.Log($"[Transport] {what} ignored: the piano popup is up");
            return true;
        }

        /// <summary>A study session (#47) has set this for now: the player's
        /// button does nothing. The session itself uses StudyRun.</summary>
        private static bool StudyRefuses(bool locked, string what)
        {
            if (!locked) return false;
            Debug.Log($"[Transport] {what} ignored: set for the study");
            return true;
        }

        /// <summary>A study run (#47): from the top, at this tempo, wait mode
        /// on or off, no loop, no memory fade; playing, or stopped at the top
        /// for the player to start (practice). Nothing is saved as the
        /// player's own choice, and the player's locks don't apply: the
        /// session is the one asking. False if the keys aren't placed or the
        /// piano popup is up.</summary>
        public bool StudyRun(int tempoPercent, bool waitMode, bool metronomeOn, bool play = true)
        {
            if (!CanAcceptInput || clock == null || (play && Blocked("study run"))) return false;
            CancelCountdown("a study run");
            clock.TempoMultiplier = _chosenTempo = TempoStep.Sanitize(tempoPercent / 100f);
            WaitMode = waitMode;
            clock.MemoryFadeOn = false;
            if (metronome != null && metronome.IsOn != metronomeOn) metronome.Toggle();
            clock.Restart();
            if (play) clock.Play();
            else clock.Pause();
            _underWay = play;
            Debug.Log($"[Transport] study run: {tempoPercent}%, wait mode {(waitMode ? "on" : "off")}, " +
                      $"metronome {(metronomeOn ? "on" : "off")}");
            return true;
        }

        /// <summary>A study session stopped the song where it is: stopped at the top.</summary>
        public void StudyStop()
        {
            CancelCountdown("study");
            if (clock == null) return;
            clock.Pause();
            clock.Restart();
            _underWay = false;
        }

        /// <summary>After a study session: the player's own saved tempo,
        /// wait mode and memory fade again.</summary>
        public void RestorePlayerSettings()
        {
            WaitMode = PlayerPrefs.GetInt(WaitPrefsKey, 0) == 1;
            if (clock == null) return;
            clock.TempoMultiplier = _chosenTempo = TempoStep.Sanitize(PlayerPrefs.GetInt(TempoPrefsKey, 100) / 100f);
            clock.MemoryFadeOn = PlayerPrefs.GetInt(MemoryFadePrefsKey, 0) == 1;
        }

        /// <summary>False while the keyboard's placement isn't trustworthy --
        /// mid-calibration, or (later) while an anchor is unresolved. There's
        /// no visible highway to control then, and calibration owns the
        /// controllers' buttons and the player's attention.</summary>
        private bool CanAcceptInput => calibration != null && calibration.IsPlacementValid;

        public void TogglePlayPause()
        {
            if (!CanAcceptInput || clock == null || StudyRefuses(StudyMode.PlayerLocked, "play/pause")) return;
            // That A belongs to "looks right". Both checks, because which of
            // OvrCalibrationInput and OvrSongTransport updates first is not
            // fixed: before the confirm it is still awaited, after it the
            // confirm happened this frame.
            if (calibration.AwaitingConfirmation || calibration.ConfirmedThisFrame) return;
            if (_countdown.Running)
            {
                CancelCountdown("paused again");
                return;
            }
            if (clock.IsPlaying)
            {
                clock.Pause();
                return;
            }
            if (Blocked("play")) return;
            if (_underWay && CurrentState != State.Finished)
            {
                StartCountdown("Play");
                return;
            }
            clock.Play();
            _underWay = true;
        }

        /// <summary>Stops the clock where it is, and any resume countdown.</summary>
        public void Pause()
        {
            CancelCountdown("paused");
            if (clock != null) clock.Pause();
        }

        /// <summary>The popup's Resume (or Continue without piano): from
        /// exactly where it stopped, after the countdown.</summary>
        public void ResumeAfterPopup()
        {
            if (!CanAcceptInput || clock == null || clock.IsPlaying || _countdown.Running) return;
            if (_underWay && CurrentState != State.Finished) StartCountdown("piano popup");
        }

        /// <summary>Turns no-piano mode on or off. On also turns wait mode and
        /// memory fade off: both go by what was played.</summary>
        public void SetNoPiano(bool on)
        {
            if (NoPiano == on || StudyRefuses(on && StudyMode.Active, "no-piano mode")) return;
            NoPiano = on;
            if (on && WaitMode)
            {
                WaitMode = false;
                PlayerPrefs.SetInt(WaitPrefsKey, 0);
            }
            if (on && clock != null && clock.MemoryFadeOn)
            {
                clock.MemoryFadeOn = false;
                PlayerPrefs.SetInt(MemoryFadePrefsKey, 0);
            }
            PlayerPrefs.Save();
            Debug.Log($"[Transport] no-piano mode {(on ? "on: follow along, no score, wait mode and memory fade off" : "off")}");
        }

        /// <summary>A new song is loaded: stopped at the top, out of any loop.</summary>
        private void StopAtTop()
        {
            if (clock == null) return;
            CancelCountdown("a new song");
            _underWay = false;
            if (clock.Loop.HasValue) clock.TempoMultiplier = _chosenTempo;
            clock.Pause();
            clock.Restart();
        }

        public void RestartAndPlay()
        {
            if (!CanAcceptInput || clock == null || Blocked("restart") || StudyRefuses(StudyMode.PlayerLocked, "restart")) return;
            CancelCountdown("restarted");
            if (clock.Loop.HasValue) clock.TempoMultiplier = _chosenTempo;
            clock.Restart();
            clock.Play();
            _underWay = true;
        }

        /// <summary>Restart from the top at this tempo, saved like any tempo
        /// change: the results card's "Try 90% tempo". It works while the
        /// clock is still running past the last note, which StepTempo would
        /// refuse, because restarting ends that anyway.</summary>
        public void RestartAtTempo(int percent)
        {
            if (!CanAcceptInput || clock == null || StudyRefuses(StudyMode.SessionLocked, "tempo")) return;
            float tempo = TempoStep.Sanitize(percent / 100f);
            clock.TempoMultiplier = _chosenTempo = tempo;
            PlayerPrefs.SetInt(TempoPrefsKey, TempoStep.ToPercent(tempo));
            PlayerPrefs.Save();
            Debug.Log($"[Transport] restarting at {TempoStep.Label(tempo)}");
            RestartAndPlay();
        }

        /// <summary>The results card's "Play in time": wait mode off, and the
        /// song again from the top. Like RestartAtTempo it works while the
        /// clock is still running past the last note, which ToggleWaitMode
        /// would refuse, because restarting ends that anyway.</summary>
        public void PlayInTime()
        {
            if (!CanAcceptInput || clock == null || StudyRefuses(StudyMode.ToolsLocked || StudyMode.PlayerLocked, "play in time")) return;
            if (WaitMode)
            {
                WaitMode = false;
                PlayerPrefs.SetInt(WaitPrefsKey, 0);
                PlayerPrefs.Save();
                Debug.Log("[Transport] wait mode off: playing in time");
            }
            RestartAndPlay();
        }

        /// <summary>Loop these bars, starting from the count-in before them.
        /// False if the keys are not ready. Restarting from the top leaves
        /// the loop (SongClock.Restart).</summary>
        public bool StartLoop(int fromBar, int toBar)
        {
            if (!CanAcceptInput || clock == null || Song == null || Blocked("loop") ||
                StudyRefuses(StudyMode.ToolsLocked || StudyMode.PlayerLocked, "loop")) return false;
            CancelCountdown("a loop started");
            clock.StartLoop(LoopRange.Between(Song, fromBar, toBar));
            clock.Play();
            _underWay = true;
            return true;
        }

        /// <summary>One 5% tempo step (direction -1 or +1). Ignored while
        /// playing; while paused part-way the song stays where it is.</summary>
        public void StepTempo(int direction)
        {
            if (!CanAcceptInput || clock == null || StudyRefuses(StudyMode.SessionLocked, "tempo")) return;
            if (clock.IsPlaying)
            {
                Debug.Log($"[Transport] tempo change ignored while playing ({TempoStep.Label(clock.TempoMultiplier)})");
                return;
            }

            float before = clock.TempoMultiplier;
            float after = TempoStep.Step(before, direction);
            if (Mathf.Approximately(before, after))
            {
                Debug.Log($"[Transport] {TempoStep.Label(after)} -- already at the limit");
                return;
            }

            clock.TempoMultiplier = _chosenTempo = after;
            PlayerPrefs.SetInt(TempoPrefsKey, TempoStep.ToPercent(after));
            PlayerPrefs.Save();
            Debug.Log($"[Transport] {TempoStep.Label(before)} -> {TempoStep.Label(after)} " +
                      $"at t = {clock.SongTime:0.0}s");
        }

        /// <summary>Metronome on/off. Ignored while playing, so an attempt
        /// either has it or does not.</summary>
        public void ToggleMetronome()
        {
            if (!CanAcceptInput || metronome == null || StudyRefuses(StudyMode.MetronomeLocked, "metronome")) return;
            if (clock != null && clock.IsPlaying)
            {
                Debug.Log("[Transport] metronome toggle ignored while playing");
                return;
            }
            metronome.Toggle();
        }

        /// <summary>Wait mode on/off. Ignored while playing, so what the
        /// clock is doing never changes under the player's hands.</summary>
        public void ToggleWaitMode()
        {
            if (!CanAcceptInput || StudyRefuses(StudyMode.ToolsLocked, "wait mode")) return;
            if (NoPiano)
            {
                Debug.Log("[Transport] wait mode needs a piano keyboard");
                return;
            }
            if (clock != null && clock.IsPlaying)
            {
                Debug.Log("[Transport] wait mode toggle ignored while playing");
                return;
            }
            WaitMode = !WaitMode;
            PlayerPrefs.SetInt(WaitPrefsKey, WaitMode ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log($"[Transport] wait mode {(WaitMode ? "on" : "off")}");
        }

        /// <summary>Memory fade on/off, only while stopped or paused.</summary>
        public void ToggleMemoryFade()
        {
            if (!CanAcceptInput || clock == null || StudyRefuses(StudyMode.SessionLocked, "memory fade")) return;
            if (NoPiano)
            {
                Debug.Log("[Transport] memory fade needs a piano keyboard");
                return;
            }
            if (clock.IsPlaying)
            {
                Debug.Log("[Transport] memory fade toggle ignored while playing");
                return;
            }
            clock.MemoryFadeOn = !clock.MemoryFadeOn;
            PlayerPrefs.SetInt(MemoryFadePrefsKey, clock.MemoryFadeOn ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log($"[Transport] memory fade {(clock.MemoryFadeOn ? "on" : "off")}");
        }
    }
}
