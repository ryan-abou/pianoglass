using System;
using System.Collections.Generic;

namespace PianoGlass.Scoring
{
    /// <summary>
    /// What happened to one expected note. Plain serializable data: this is
    /// what the attempt file stores, and what anything later -- per-bar
    /// practice, fading hints, personal bests, XP -- reads. Nothing here
    /// knows about rendering.
    /// </summary>
    [Serializable]
    public sealed class JudgementResult
    {
        /// <summary>Index into SongData.Notes.</summary>
        public int noteIndex;
        public int pitch;
        public int bar;
        /// <summary>When the note was due, song seconds.</summary>
        public double expectedTime;
        /// <summary>False for a MISS that nobody pressed for.</summary>
        public bool pressed;
        /// <summary>When it was pressed, song seconds; 0 when not pressed.</summary>
        public double pressTime;
        /// <summary>Real milliseconds, positive = late; 0 when not pressed.</summary>
        public double errorMs;
        public Judgement judgement;
        /// <summary>The judgement's name, so the file reads without a lookup table.</summary>
        public string rating;
        /// <summary>The note's hand, "left" or "right"; empty when the song
        /// doesn't say or both hands share it (#6). Empty in files from before
        /// 2026-11-21.</summary>
        public string hand = "";

        public bool IsHit => judgement != Judgement.Miss;

        public static JudgementResult Hit(int noteIndex, int pitch, int bar, double expectedTime,
                                          double pressTime, double errorMs, Judgement j) =>
            new JudgementResult
            {
                noteIndex = noteIndex, pitch = pitch, bar = bar, expectedTime = expectedTime,
                pressed = true, pressTime = pressTime, errorMs = errorMs, judgement = j, rating = j.ToString(),
            };

        public static JudgementResult Missed(int noteIndex, int pitch, int bar, double expectedTime) =>
            new JudgementResult
            {
                noteIndex = noteIndex, pitch = pitch, bar = bar, expectedTime = expectedTime,
                judgement = Judgement.Miss, rating = nameof(Judgement.Miss),
            };
    }

    /// <summary>
    /// A press that matched no expected note of its pitch. "wrong-pitch" when
    /// another note was due at that moment (D instead of D#: the feedback the
    /// app exists to give), "extra" when nothing was due at all.
    /// </summary>
    [Serializable]
    public sealed class WrongNote
    {
        public const string WrongPitch = "wrong-pitch";
        public const string Extra = "extra";

        public string kind;
        public int pressedPitch;
        public double pressTime;
        public int bar;
        /// <summary>The note that was due instead; -1 for an extra press with
        /// nothing due. A wait mode press of the right key more than half a
        /// second early is extra, and names the note it was early for.</summary>
        public int expectedPitch = -1;
        public int expectedNoteIndex = -1;
        /// <summary>Real ms from the due note, positive = late; 0 for an extra press.</summary>
        public double errorMs;
        /// <summary>The due note's hand, "left" or "right"; empty for an extra
        /// press, or when the song doesn't say (#6).</summary>
        public string hand = "";
    }

    [Serializable]
    public sealed class BarStats
    {
        public int bar;
        public int notes;
        public int perfect, great, good, miss;
        /// <summary>Wait mode's hits (F22).</summary>
        public int correct;
        public int wrongNotes;
        /// <summary>Percent, 0-100, over the notes judged in this bar.</summary>
        public double accuracy;
    }

    /// <summary>
    /// One play-through, as written to the headset. schema bumps on any
    /// change a reader would trip over.
    ///
    /// v2 (2026-11-03) adds how the attempt was practised -- mode, loop
    /// range, hand, metronome -- all at once, ahead of the features that set
    /// them, so the results card can compare like with like. Load files with
    /// <see cref="Parse"/>: a v1 file has none of these fields, and every
    /// initializer below is what a v1 attempt actually was (continuous, no
    /// loop, both hands, no metronome). The version stays in the existing
    /// "schema" field: v1 files store it explicitly, so it tells them apart,
    /// where a new field would take its v2 initializer when missing.
    ///
    /// v3 (2026-11-04) adds rank and bestStreak for the results card. Parse
    /// works both out for older files, from what those files already hold.
    ///
    /// v4 (2026-11-05) adds correct: wait mode's hits, which have no timing to
    /// be rated PERFECT or GREAT (F22). Older files have none, and read as 0.
    ///
    /// v5 (2026-12-09) adds the usability study's fields (#47): participant,
    /// block, condition, runType and runNo. Empty or 0 outside a study
    /// session, and in older files.
    /// </summary>
    [Serializable]
    public sealed class AttemptRecord
    {
        public const string Completed = "completed";
        public const string Abandoned = "abandoned";

        public const int CurrentSchema = 5;
        public const string Continuous = "continuous";
        public const string Wait = "wait";
        public const string BothHands = "both";
        public const int NoLoop = -1;

        public int schema = CurrentSchema;
        public string song;
        public float bpm;
        public string startedUtc;
        public string endedUtc;
        /// <summary>Completed, or Abandoned (restarted part-way).</summary>
        public string outcome;
        /// <summary>The slowest tempo the attempt was played at (tempo can
        /// change while paused part-way).</summary>
        public double tempo;
        public double inputOffsetMs;
        /// <summary>How far ahead the highway was drawn when the attempt was
        /// saved (render-to-display latency, from the runtime); 0 in the editor.</summary>
        public double displayLatencyMs;
        public TimingWindows windows;

        /// <summary>"continuous" or "wait" (F22). Never compared across modes.</summary>
        public string mode = Continuous;
        /// <summary>First and last bar of a loop (F33), inclusive; -1 = no loop.</summary>
        public int loopFromBar = NoLoop;
        public int loopToBar = NoLoop;
        /// <summary>"left", "right", or "both" for every note at once.</summary>
        public string hand = BothHands;
        /// <summary>Metronome (F27) clicking during the attempt.</summary>
        public bool metronome;

        /// <summary>Study session (#47): the participant's code ("P3"), empty
        /// outside a session. Never a name.</summary>
        public string participant = "";
        /// <summary>Study block, 1 or 2; 0 outside a session.</summary>
        public int block;
        /// <summary>"full" or "display"; empty outside a session.</summary>
        public string condition = "";
        /// <summary>"baseline", "placement", "practice", "final" or "other"; empty outside a session.</summary>
        public string runType = "";
        /// <summary>Which baseline, practice run or final this was, from 1.</summary>
        public int runNo;

        public bool IsStudy => !string.IsNullOrEmpty(participant);

        public int score;
        public double accuracy;
        /// <summary>The letter shown (ResultRank). Accuracy is the data; this
        /// is only what the player saw.</summary>
        public string rank;
        /// <summary>Longest run of hit notes with no miss or wrong key.</summary>
        public int bestStreak;
        public int perfect, great, good, miss;
        /// <summary>Wait mode's hits; the four above stay 0 there.</summary>
        public int correct;
        public int notesHit, notesMissed;
        public int wrongPitch, extra;

        /// <summary>Right keys out of everything that went wrong or right,
        /// ignoring timing: whether the player knew the notes.</summary>
        public double KeysRightPercent =>
            AccuracyCalculator.PitchAccuracy(notesHit, notesMissed + wrongPitch + extra);
        /// <summary>Over pressed notes: a consistent non-zero mean is input
        /// latency to subtract, not the player.</summary>
        public double meanErrorMs;
        public double errorSdMs;

        public List<JudgementResult> notes = new List<JudgementResult>();
        public List<WrongNote> wrongNotes = new List<WrongNote>();
        public List<BarStats> bars = new List<BarStats>();

        public bool IsLoop => loopFromBar != NoLoop && loopToBar != NoLoop;

        /// <summary>A copy with everything but the note lists, which are most
        /// of a file: comparing attempts (AttemptHistory) only needs the rest.</summary>
        public AttemptRecord HeaderOnly()
        {
            var copy = (AttemptRecord)MemberwiseClone();
            copy.notes = new List<JudgementResult>();
            copy.wrongNotes = new List<WrongNote>();
            copy.bars = new List<BarStats>();
            return copy;
        }

        /// <summary>Reads an attempt file of any schema so far. Fields a file
        /// lacks keep their v1-meaning defaults; empty strings (a hand-edited
        /// or truncated file) get the same treatment. Null for unreadable JSON.</summary>
        public static AttemptRecord Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            AttemptRecord rec;
            try { rec = UnityEngine.JsonUtility.FromJson<AttemptRecord>(json); }
            catch (ArgumentException) { return null; }
            if (rec == null) return null;

            if (string.IsNullOrEmpty(rec.mode)) rec.mode = Continuous;
            if (string.IsNullOrEmpty(rec.hand)) rec.hand = BothHands;
            if (rec.participant == null) rec.participant = "";
            if (rec.condition == null) rec.condition = "";
            if (rec.runType == null) rec.runType = "";
            if (rec.loopFromBar < 0 || rec.loopToBar < 0) rec.loopFromBar = rec.loopToBar = NoLoop;
            if (rec.notes == null) rec.notes = new List<JudgementResult>();
            if (rec.wrongNotes == null) rec.wrongNotes = new List<WrongNote>();
            if (rec.bars == null) rec.bars = new List<BarStats>();
            if (string.IsNullOrEmpty(rec.rank)) rec.rank = ResultRank.For(rec.accuracy);
            if (rec.schema < 3) rec.bestStreak = StreakCalculator.Best(rec.notes, rec.wrongNotes);
            return rec;
        }
    }
}
