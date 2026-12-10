using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PianoGlass.Scoring;

namespace PianoGlass.Study
{
    /// <summary>Which run an attempt was, for its rows.</summary>
    public struct StudyRunInfo
    {
        public string Participant;
        /// <summary>1 or 2.</summary>
        public int Block;
        public StudyCondition Condition;
        public StudySong Song;
        /// <summary>"right" or "both".</summary>
        public string Hands;
        public StudyRunType RunType;
        public int RunNo;
        /// <summary>1, or more after a redo.</summary>
        public int Try;
        /// <summary>Seconds into practice when it ended; empty outside practice.</summary>
        public double? PracticeSeconds;
    }

    /// <summary>
    /// The study's four CSV files (goal G6): plain comma-separated text that
    /// opens cleanly in Excel, one header row, numbers with a dot whatever the
    /// headset's language, and the participant code on every row. No names:
    /// the app never asks for one. Pure; StudyCsvWriter puts the rows in files
    /// under files/study/ on the headset.
    ///
    ///   P3-runs.csv          one row per attempt: the numbers the analysis uses
    ///   P3-notes.csv         every note of every run, and every wrong key
    ///   P3-calibration.csv   each Middle C touch, in mm
    ///   P3-events.csv        Ryan's presses, steps, and every setting the player changed
    /// </summary>
    public static class StudyCsv
    {
        public static readonly string[] RunHeader =
        {
            "participant", "block", "condition", "song", "hands", "run_type", "run_no", "try", "outcome",
            "started_utc", "ended_utc", "tempo_percent", "mode", "loop_from_bar", "loop_to_bar",
            "notes_due", "notes_hit", "notes_missed", "wrong_pitch", "extra", "keys_right_percent", "accuracy_percent",
            "mean_error_ms", "mean_abs_error_ms", "error_sd_ms", "timed_presses",
            "perfect", "great", "good", "miss", "correct", "best_streak", "practice_seconds", "metronome", "attempt_file",
        };

        public static readonly string[] NoteHeader =
        {
            "participant", "block", "condition", "run_type", "run_no", "try", "attempt_started_utc",
            "kind", "bar", "hand", "pitch", "note", "expected_pitch", "expected_time_s", "press_time_s", "error_ms", "rating",
        };

        public static readonly string[] CalibrationHeader =
        {
            "participant", "block", "set", "touch", "time_utc",
            "sideways_mm", "up_mm", "toward_player_mm", "total_mm", "within_one_key",
        };

        public static readonly string[] EventHeader = { "time_utc", "participant", "block", "condition", "step", "event", "detail" };

        /// <summary>A white key, the G2 limit: sideways error up to this is "within one key".</summary>
        public const double OneKeyMm = 23.0;

        public static string FileName(string participant, string kind) => $"{participant}-{kind}.csv";

        public static string RunType(StudyRunType t) => t == StudyRunType.None ? "other" : t.ToString().ToLowerInvariant();

        // ---- Rows -----------------------------------------------------------

        public static string RunRow(StudyRunInfo info, AttemptRecord rec, string attemptFile)
        {
            (double meanAbs, int timed) = MeanAbsoluteError(rec);
            bool wait = rec.mode == AttemptRecord.Wait;
            return Row(
                info.Participant, info.Block, StudyPlan.Name(info.Condition), StudyPlan.Title(info.Song), info.Hands,
                RunType(info.RunType), info.RunNo, info.Try, rec.outcome,
                rec.startedUtc, rec.endedUtc, (int)Math.Round(rec.tempo * 100.0), rec.mode,
                rec.IsLoop ? (object)rec.loopFromBar : "", rec.IsLoop ? (object)rec.loopToBar : "",
                rec.notesHit + rec.notesMissed, rec.notesHit, rec.notesMissed, rec.wrongPitch, rec.extra,
                rec.KeysRightPercent, rec.accuracy,
                wait || timed == 0 ? "" : (object)rec.meanErrorMs, wait || timed == 0 ? "" : (object)meanAbs,
                wait || timed == 0 ? "" : (object)rec.errorSdMs, timed,
                rec.perfect, rec.great, rec.good, rec.miss, rec.correct, rec.bestStreak,
                info.PracticeSeconds.HasValue ? (object)info.PracticeSeconds.Value : "", rec.metronome ? "yes" : "no",
                attemptFile ?? "");
        }

        /// <summary>Every judged note, then every wrong or extra key, of one attempt.</summary>
        public static IEnumerable<string> NoteRows(StudyRunInfo info, AttemptRecord rec)
        {
            object[] head = { info.Participant, info.Block, StudyPlan.Name(info.Condition), RunType(info.RunType), info.RunNo, info.Try, rec.startedUtc };
            bool wait = rec.mode == AttemptRecord.Wait;
            foreach (JudgementResult n in rec.notes)
                yield return Row(Join(head, "note", n.bar, n.hand, n.pitch, NoteName(n.pitch), n.pitch, n.expectedTime,
                                      n.pressed ? (object)n.pressTime : "", n.pressed && !wait ? (object)n.errorMs : "", n.rating));
            foreach (WrongNote w in rec.wrongNotes)
                yield return Row(Join(head, w.kind, w.bar, w.hand, w.pressedPitch, NoteName(w.pressedPitch),
                                      w.expectedPitch >= 0 ? (object)w.expectedPitch : "", "",
                                      w.pressTime, w.expectedPitch >= 0 && !wait ? (object)w.errorMs : "", ""));
        }

        /// <summary>One Middle C touch: the keys' error along the keys (x),
        /// up (y) and toward the player (z), in mm.</summary>
        public static string CalibrationRow(string participant, int block, int set, int touch, string timeUtc,
                                            double x, double y, double z)
        {
            double total = Math.Sqrt(x * x + y * y + z * z);
            return Row(participant, block, set, touch, timeUtc, x, y, z, total, Math.Abs(x) <= OneKeyMm ? "yes" : "no");
        }

        public static string EventRow(string timeUtc, string participant, int block, StudyCondition? condition,
                                      string step, string evt, string detail) =>
            Row(timeUtc, participant, block > 0 ? (object)block : "", condition.HasValue ? StudyPlan.Name(condition.Value) : "",
                step, evt, detail);

        // ---- Plain CSV ------------------------------------------------------

        public static string Header(string[] columns) => Row(columns);

        /// <summary>One line, no line break at the end. Numbers in the
        /// invariant culture, to 2 decimals at most; a field with a comma,
        /// quote or line break is quoted, its quotes doubled.</summary>
        public static string Row(params object[] fields)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Field(fields[i]));
            }
            return sb.ToString();
        }

        public static string Field(object value)
        {
            string s;
            switch (value)
            {
                case null: s = ""; break;
                case double d: s = double.IsNaN(d) || double.IsInfinity(d) ? "" : Math.Round(d, 2).ToString("0.##", CultureInfo.InvariantCulture); break;
                case float f: s = float.IsNaN(f) || float.IsInfinity(f) ? "" : Math.Round(f, 2).ToString("0.##", CultureInfo.InvariantCulture); break;
                case IFormattable n: s = n.ToString(null, CultureInfo.InvariantCulture); break;
                default: s = value.ToString(); break;
            }
            // A cell starting with = + - @ is a formula to Excel; a minus
            // number is fine, text starting that way is not ours to run.
            bool number = value is IFormattable;
            if (!number && s.Length > 0 && "=+@".IndexOf(s[0]) >= 0) s = "'" + s;
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) s = "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        /// <summary>Mean of |error| over the pressed notes, and how many there
        /// were. Wait mode has no timing: (0, 0).</summary>
        public static (double meanAbs, int count) MeanAbsoluteError(AttemptRecord rec)
        {
            if (rec.mode == AttemptRecord.Wait) return (0.0, 0);
            double sum = 0.0;
            int n = 0;
            foreach (JudgementResult r in rec.notes)
            {
                if (!r.pressed) continue;
                sum += Math.Abs(r.errorMs);
                n++;
            }
            return n > 0 ? (sum / n, n) : (0.0, 0);
        }

        private static readonly string[] Names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        /// <summary>Middle C (60) is C4.</summary>
        public static string NoteName(int pitch) => pitch < 0 ? "" : Names[pitch % 12] + (pitch / 12 - 1);

        private static object[] Join(object[] head, params object[] tail)
        {
            var all = new object[head.Length + tail.Length];
            head.CopyTo(all, 0);
            tail.CopyTo(all, head.Length);
            return all;
        }
    }
}
