using System;
using System.Collections.Generic;
using PianoGlass.Song;

namespace PianoGlass.Scoring
{
    /// <summary>
    /// One attempt at one song: matches key presses to expected notes and
    /// keeps the running tally. Pure -- times in, results out -- so every rule
    /// below is tested headlessly. ScoreKeeper is the Unity shell that feeds
    /// it MIDI presses (already converted to song time) and the song clock.
    ///
    /// The rules:
    ///   * A press matches the EARLIEST unjudged note of the same pitch whose
    ///     time is within the GOOD window. One press judges one note, so a
    ///     key held through two repeated notes earns the second a MISS.
    ///   * A press that matches nothing is a wrong note: "wrong-pitch" if
    ///     another note was due within the window (the nearest one is named),
    ///     "extra" otherwise. A wrong note never judges the due note -- that
    ///     note can still be hit with the right key, or misses on its own.
    ///   * A note is a MISS once the song is past its GOOD window unpressed.
    ///   * Chords need nothing special: each note is matched on its own.
    ///   * Windows are real milliseconds; the tempo converts them to song
    ///     time, so half-speed practice is judged on the player's real timing.
    ///
    /// Wait mode (F22, pitchOnly) has its own rules, since the clock holds at
    /// each note until it is played: only the earliest unjudged note or chord
    /// is accepted, whenever it is pressed; the right key is Correct, never
    /// PERFECT or GREAT; any other key is wrong and names what is awaited.
    /// Nothing can be missed. A chord's keys may come in any order, but are
    /// only played once they are all held down together (Ryan, 2026-11-15:
    /// pressing them one at a time moved on); see <see cref="IsHeld"/>.
    /// </summary>
    public sealed class ScoringSession
    {
        public SongData Song { get; }
        public TimingWindows Windows { get; }

        public int Perfect { get; private set; }
        public int Great { get; private set; }
        public int Good { get; private set; }
        public int Miss { get; private set; }
        public int WrongPitchCount { get; private set; }
        public int ExtraCount { get; private set; }
        /// <summary>Wait mode's hits.</summary>
        public int Correct { get; private set; }
        /// <summary>Wait mode: judged on pitch alone, with the clock holding.</summary>
        public bool PitchOnly { get; }
        /// <summary>Which notes are this attempt's. The rest are never scored
        /// or waited for, and pressing one is a wrong key like any other.</summary>
        public PracticeHand Hand { get; }

        public int NotesHit => Perfect + Great + Good + Correct;
        public int NotesMissed => Miss;
        public int Score => AccuracyCalculator.Score(Perfect, Great, Good) + Correct * AccuracyCalculator.PerfectPoints;
        public double Accuracy => PitchOnly
            ? AccuracyCalculator.PitchAccuracy(Correct, WrongPitchCount + ExtraCount)
            : AccuracyCalculator.Accuracy(Perfect, Great, Good, Miss);

        /// <summary>Notes this keyboard can play; the ones it cannot are not scored.</summary>
        public int ScorableCount => _scorable.Count;
        public int JudgedCount => _results.Count;
        public bool IsComplete => _results.Count == _scorable.Count;

        public IReadOnlyList<JudgementResult> Results => _results;
        public IReadOnlyList<WrongNote> WrongNotes => _wrong;
        public JudgementResult LastResult { get; private set; }
        public WrongNote LastWrongNote { get; private set; }

        /// <summary>The slowest tempo this attempt was played at, from every
        /// OnNoteOn and Advance; +inf before either. Tempo can change while
        /// paused part-way (F26), and the attempt then records this one: it
        /// was not done at full speed until it was done at full speed
        /// throughout.</summary>
        public double LowestTempo { get; private set; } = double.PositiveInfinity;

        /// <summary>Song time of the first scorable note, or +inf if none.</summary>
        public double FirstNoteTime { get; }

        public event Action<JudgementResult> Judged;
        public event Action<WrongNote> WrongNotePlayed;

        /// <summary>Indices into Song.Notes, sorted by start time.</summary>
        private readonly List<int> _scorable = new List<int>();
        private readonly bool[] _judged;
        private readonly List<JudgementResult> _results = new List<JudgementResult>();
        private readonly List<WrongNote> _wrong = new List<WrongNote>();
        // Wait mode only. Presses there can share a song time, the clock being
        // held, so its streak is counted as they come rather than sorted after.
        private int _run, _bestRun;
        // The live combo (overhaul, 2026-12-02): hits since the latest miss
        // or wrong key, by when they happened, as StreakCalculator counts
        // the best one. A miss is judged after its window closes, so it can
        // come in after later hits: it then recounts from its own time.
        private int _combo;
        private double _lastBreak = double.NegativeInfinity;

        /// <summary>The run of hit notes going on right now: no miss and no
        /// wrong or extra key since its first. Ends where the results card's
        /// best streak would count it.</summary>
        public int Combo => PitchOnly ? _run : _combo;
        /// <summary>Wait mode: the awaited chord's pitches pressed since the
        /// last chord was played. Each still has to be held when the last comes.</summary>
        private readonly HashSet<int> _down = new HashSet<int>();

        /// <summary>Wait mode: whether a key is still held down (MidiInput).
        /// A chord is played once all its keys are down at the same moment.
        /// Null: every key pressed counts as still held, so a chord's keys may
        /// come one at a time.</summary>
        public Func<int, bool> IsHeld { get; set; }

        /// <summary>Where the song was paused before a resume count-in backed
        /// it up to the start of the beat (round 15). The notes before this
        /// were already judged; played again, they aren't judged again, and
        /// pressing one isn't a wrong note either.</summary>
        public double ReplayUntil { get; set; } = double.NegativeInfinity;

        /// <summary>A press of a note already judged before the back-up,
        /// within the GOOD window of it: not scored at all.</summary>
        private bool IsReplayPress(int pitch, double pressSongTime, double window)
        {
            if (pressSongTime > ReplayUntil + window) return false;
            foreach (int i in _scorable)
            {
                SongNote n = Song.Notes[i];
                if (n.StartTime >= ReplayUntil) break; // in start order
                if (_judged[i] && n.Pitch == pitch && Math.Abs(pressSongTime - n.StartTime) <= window) return true;
            }
            return false;
        }

        /// <param name="isPlayable">Whether a pitch is on the player's
        /// keyboard; null means every pitch is.</param>
        /// <param name="scoreNotesFrom">Song time before which notes are not
        /// part of this attempt at all -- neither hit nor missed. For an
        /// attempt that begins part-way through the song (the keys were
        /// confirmed while it was already playing): ScoreKeeper passes "now
        /// minus the GOOD window", so every note still hittable counts and
        /// none that went by unplayable is charged as a MISS.</param>
        /// <param name="scoreNotesUntil">Song time at and after which notes
        /// are not part of this attempt: the end of a practice loop.</param>
        /// <param name="pitchOnly">Wait mode's rules (see above).</param>
        /// <param name="hand">Goes by each note's own hand, not its pitch.</param>
        public ScoringSession(SongData song, TimingWindows windows, Func<int, bool> isPlayable = null,
                              double scoreNotesFrom = double.NegativeInfinity,
                              double scoreNotesUntil = double.PositiveInfinity,
                              bool pitchOnly = false, PracticeHand hand = PracticeHand.All)
        {
            Song = song ?? throw new ArgumentNullException(nameof(song));
            Windows = windows;
            PitchOnly = pitchOnly;
            Hand = hand;
            _judged = new bool[song.Notes.Count];

            for (int i = 0; i < song.Notes.Count; i++)
                if (song.Notes[i].BelongsTo(hand) &&
                    (isPlayable == null || isPlayable(song.Notes[i].Pitch)) &&
                    song.Notes[i].StartTime >= scoreNotesFrom - 1e-9 &&
                    song.Notes[i].StartTime < scoreNotesUntil - 1e-9)
                    _scorable.Add(i);
            _scorable.Sort((a, b) => song.Notes[a].StartTime.CompareTo(song.Notes[b].StartTime));

            FirstNoteTime = _scorable.Count > 0 ? song.Notes[_scorable[0]].StartTime : double.PositiveInfinity;
        }

        /// <summary>A key went down. <paramref name="pressSongTime"/> is when,
        /// in song seconds -- from the press's own timestamp, not the frame
        /// it was noticed in.</summary>
        public void OnNoteOn(int pitch, double pressSongTime, double tempo)
        {
            NoteTempo(tempo);
            double window = NoteJudge.WindowSongSeconds(Windows.goodMs, tempo);
            if (PitchOnly)
            {
                OnNoteOnWaiting(pitch, pressSongTime, window, tempo);
                return;
            }

            int match = -1;
            int nearestOther = -1;
            double nearestOtherGap = double.PositiveInfinity;

            foreach (int i in _scorable)
            {
                if (_judged[i]) continue;
                SongNote n = Song.Notes[i];
                double gap = Math.Abs(pressSongTime - n.StartTime);
                if (gap > window) continue;

                if (n.Pitch == pitch)
                {
                    // _scorable is in start order: the first in-window one is the earliest.
                    match = i;
                    break;
                }
                if (gap < nearestOtherGap)
                {
                    nearestOtherGap = gap;
                    nearestOther = i;
                }
            }

            if (match >= 0)
            {
                SongNote n = Song.Notes[match];
                double error = NoteJudge.ErrorMs(pressSongTime, n.StartTime, tempo);
                // Within the GOOD window by construction, so never a Miss here.
                Judgement j = NoteJudge.Judge(error, Windows);
                Record(JudgementResult.Hit(match, n.Pitch, Song.BarOf(n.StartTime), n.StartTime,
                                           pressSongTime, error, j));
                return;
            }
            if (IsReplayPress(pitch, pressSongTime, window)) return;

            var wrong = new WrongNote { pressedPitch = pitch, pressTime = pressSongTime };
            if (nearestOther >= 0)
            {
                SongNote due = Song.Notes[nearestOther];
                wrong.kind = WrongNote.WrongPitch;
                wrong.expectedPitch = due.Pitch;
                wrong.expectedNoteIndex = nearestOther;
                wrong.errorMs = NoteJudge.ErrorMs(pressSongTime, due.StartTime, tempo);
                wrong.bar = Song.BarOf(due.StartTime);
                WrongPitchCount++;
            }
            else
            {
                wrong.kind = WrongNote.Extra;
                wrong.bar = Song.BarOf(pressSongTime);
                ExtraCount++;
            }
            wrong.hand = wrong.expectedNoteIndex >= 0 ? HandOf(wrong.expectedNoteIndex) : "";
            _wrong.Add(wrong);
            Break(wrong.pressTime);
            LastWrongNote = wrong;
            WrongNotePlayed?.Invoke(wrong);
        }

        private void OnNoteOnWaiting(int pitch, double pressSongTime, double window, double tempo)
        {
            double due = NextDueTime;
            if (double.IsPositiveInfinity(due)) return;

            int first = -1;
            bool inChord = false;
            foreach (int i in _scorable)
            {
                SongNote n = Song.Notes[i];
                if (_judged[i] || Math.Abs(n.StartTime - due) > SameTimeSeconds) continue;
                if (first < 0) first = i;
                if (n.Pitch == pitch) inChord = true;
            }

            if (inChord)
            {
                // Too early: a wrong note, an extra press before it was due,
                // and it still has to be played when it comes (round 16: with
                // memory fade it went in 5 s early, racing ahead of the song).
                if (due - pressSongTime > WaitEarlySeconds * tempo + SameTimeSeconds)
                {
                    SongNote early = Song.Notes[first];
                    var tooEarly = new WrongNote
                    {
                        kind = WrongNote.Extra, pressedPitch = pitch, pressTime = pressSongTime,
                        expectedPitch = early.Pitch, expectedNoteIndex = first, bar = Song.BarOf(early.StartTime),
                        errorMs = NoteJudge.ErrorMs(pressSongTime, due, tempo),
                    };
                    ExtraCount++;
                    _run = 0;
                    tooEarly.hand = HandOf(first);
                    _wrong.Add(tooEarly);
                    Break(tooEarly.pressTime);
                    LastWrongNote = tooEarly;
                    WrongNotePlayed?.Invoke(tooEarly);
                    return;
                }
                _down.Add(pitch);
                // Every key of the chord pressed since the last one, and still down.
                foreach (int i in _scorable)
                {
                    SongNote n = Song.Notes[i];
                    if (_judged[i] || Math.Abs(n.StartTime - due) > SameTimeSeconds) continue;
                    if (n.Pitch == pitch) continue; // just pressed: down right now
                    if (!_down.Contains(n.Pitch) || (IsHeld != null && !IsHeld(n.Pitch))) return;
                }
                foreach (int i in new List<int>(_scorable))
                {
                    SongNote n = Song.Notes[i];
                    if (_judged[i] || Math.Abs(n.StartTime - due) > SameTimeSeconds) continue;
                    Record(JudgementResult.Hit(i, n.Pitch, Song.BarOf(n.StartTime), n.StartTime,
                                               pressSongTime, 0.0, Judgement.Correct));
                }
                _down.Clear();
                return;
            }
            if (IsReplayPress(pitch, pressSongTime, window)) return;

            SongNote awaited = Song.Notes[first];
            var wrong = new WrongNote
            {
                kind = WrongNote.WrongPitch, pressedPitch = pitch, pressTime = pressSongTime,
                expectedPitch = awaited.Pitch, expectedNoteIndex = first, bar = Song.BarOf(awaited.StartTime),
            };
            WrongPitchCount++;
            _run = 0;
            wrong.hand = wrong.expectedNoteIndex >= 0 ? HandOf(wrong.expectedNoteIndex) : "";
            _wrong.Add(wrong);
            Break(wrong.pressTime);
            LastWrongNote = wrong;
            WrongNotePlayed?.Invoke(wrong);
        }

        /// <summary>Notes this close together are one chord.</summary>
        private const double SameTimeSeconds = 1e-6;

        /// <summary>Wait mode: how early, in real seconds, the awaited note
        /// can be played before it reaches the keys. About when it is in
        /// sight and close; any earlier is guessing ahead of the song.</summary>
        public const double WaitEarlySeconds = 0.5;

        /// <summary>Song time of the earliest note not yet judged: where the
        /// clock holds in wait mode. +inf when every note is done.</summary>
        public double NextDueTime
        {
            get
            {
                foreach (int i in _scorable)
                    if (!_judged[i]) return Song.Notes[i].StartTime; // sorted by start time
                return double.PositiveInfinity;
            }
        }

        /// <summary>The pitches of that note or chord still to be pressed: not
        /// the ones already held down for it.</summary>
        public List<int> WaitingPitches()
        {
            var pitches = new List<int>();
            double due = NextDueTime;
            foreach (int i in _scorable)
            {
                if (_judged[i] || Math.Abs(Song.Notes[i].StartTime - due) > SameTimeSeconds) continue;
                int p = Song.Notes[i].Pitch;
                bool down = _down.Contains(p) && (IsHeld == null || IsHeld(p));
                if (!down) pitches.Add(p);
            }
            return pitches;
        }

        /// <summary>Every frame while playing: any note now past its GOOD
        /// window without a press is a MISS.</summary>
        public void Advance(double songTime, double tempo)
        {
            NoteTempo(tempo);
            double window = NoteJudge.WindowSongSeconds(Windows.goodMs, tempo);
            foreach (int i in _scorable)
            {
                SongNote n = Song.Notes[i];
                if (n.StartTime + window >= songTime) break; // sorted: none later can be due
                if (_judged[i]) continue;
                Record(JudgementResult.Missed(i, n.Pitch, Song.BarOf(n.StartTime), n.StartTime));
            }
        }

        private void NoteTempo(double tempo)
        {
            if (tempo > 0 && tempo < LowestTempo) LowestTempo = tempo;
        }

        /// <summary>The attempt file's name for a note's hand: "left", "right",
        /// or empty when the song doesn't say or both hands share it.</summary>
        private string HandOf(int noteIndex)
        {
            NoteHand h = Song.Notes[noteIndex].Hand;
            return h == NoteHand.Left ? AttemptHands.Left : h == NoteHand.Right ? AttemptHands.Right : "";
        }

        private void Record(JudgementResult r)
        {
            r.hand = HandOf(r.noteIndex);
            _judged[r.noteIndex] = true;
            _results.Add(r);
            switch (r.judgement)
            {
                case Judgement.Perfect: Perfect++; break;
                case Judgement.Great:   Great++;   break;
                case Judgement.Good:    Good++;    break;
                case Judgement.Correct: Correct++; break;
                default:                Miss++;    break;
            }
            if (PitchOnly && ++_run > _bestRun) _bestRun = _run;
            double at = r.pressed ? r.pressTime : r.expectedTime;
            if (!r.IsHit) Break(at);
            else if (at > _lastBreak) _combo++;
            LastResult = r;
            Judged?.Invoke(r);
        }

        /// <summary>A miss or wrong key at <paramref name="time"/>: the combo
        /// is the hits after the latest such moment.</summary>
        private void Break(double time)
        {
            if (time <= _lastBreak) return;
            _lastBreak = time;
            _combo = 0;
            foreach (JudgementResult r in _results)
                if (r.IsHit && (r.pressed ? r.pressTime : r.expectedTime) > time) _combo++;
        }

        // ------------------------------------------------------------------
        // Summaries
        // ------------------------------------------------------------------

        /// <summary>Mean and standard deviation of the signed error over
        /// pressed notes, real ms. A steady non-zero mean is latency.</summary>
        public (double mean, double sd, int count) ErrorStats()
        {
            double sum = 0, sumSq = 0;
            int n = 0;
            foreach (JudgementResult r in _results)
            {
                if (!r.pressed) continue;
                sum += r.errorMs;
                sumSq += r.errorMs * r.errorMs;
                n++;
            }
            if (n == 0) return (0, 0, 0);
            double mean = sum / n;
            double variance = Math.Max(0, sumSq / n - mean * mean);
            return (mean, Math.Sqrt(variance), n);
        }

        /// <summary>One entry per bar that has a scorable note, in order.</summary>
        public List<BarStats> Bars()
        {
            var byBar = new SortedDictionary<int, BarStats>();
            BarStats Get(int bar)
            {
                if (!byBar.TryGetValue(bar, out BarStats s)) byBar[bar] = s = new BarStats { bar = bar };
                return s;
            }

            foreach (int i in _scorable) Get(Song.BarOf(Song.Notes[i].StartTime)).notes++;
            foreach (JudgementResult r in _results)
            {
                BarStats s = Get(r.bar);
                switch (r.judgement)
                {
                    case Judgement.Perfect: s.perfect++; break;
                    case Judgement.Great:   s.great++;   break;
                    case Judgement.Good:    s.good++;    break;
                    case Judgement.Correct: s.correct++; break;
                    default:                s.miss++;    break;
                }
            }
            foreach (WrongNote w in _wrong) Get(w.bar).wrongNotes++;
            foreach (BarStats s in byBar.Values)
                s.accuracy = PitchOnly
                    ? AccuracyCalculator.PitchAccuracy(s.correct, s.wrongNotes)
                    : AccuracyCalculator.Accuracy(s.perfect, s.great, s.good, s.miss);

            return new List<BarStats>(byBar.Values);
        }

        /// <summary>The bar with the lowest accuracy among those fully or
        /// partly judged, ties to the one with more wrong notes; null if none.</summary>
        public BarStats WorstBar()
        {
            BarStats worst = null;
            foreach (BarStats s in Bars())
            {
                if (s.perfect + s.great + s.good + s.miss + s.correct == 0) continue;
                if (worst == null || s.accuracy < worst.accuracy ||
                    (s.accuracy == worst.accuracy && s.wrongNotes > worst.wrongNotes))
                    worst = s;
            }
            return worst;
        }

        public AttemptRecord ToRecord(string outcome, string startedUtc, string endedUtc,
                                      double tempo, double inputOffsetMs)
        {
            (double mean, double sd, _) = ErrorStats();
            var rec = new AttemptRecord
            {
                song = Song.Title, bpm = Song.Bpm,
                startedUtc = startedUtc, endedUtc = endedUtc, outcome = outcome,
                tempo = tempo, inputOffsetMs = inputOffsetMs, windows = Windows,
                score = Score, accuracy = Accuracy, rank = ResultRank.For(Accuracy),
                mode = PitchOnly ? AttemptRecord.Wait : AttemptRecord.Continuous,
                hand = AttemptHands.For(Hand),
                bestStreak = PitchOnly ? _bestRun : StreakCalculator.Best(_results, _wrong),
                perfect = Perfect, great = Great, good = Good, miss = Miss, correct = Correct,
                notesHit = NotesHit, notesMissed = NotesMissed,
                wrongPitch = WrongPitchCount, extra = ExtraCount,
                meanErrorMs = mean, errorSdMs = sd,
                wrongNotes = new List<WrongNote>(_wrong),
                bars = Bars(),
            };
            rec.notes.AddRange(_results);
            rec.notes.Sort((a, b) => a.expectedTime != b.expectedTime
                ? a.expectedTime.CompareTo(b.expectedTime)
                : a.pitch.CompareTo(b.pitch));
            return rec;
        }
    }
}
