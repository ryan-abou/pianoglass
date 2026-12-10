using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using PianoGlass.Scoring;

namespace PianoGlass.Study
{
    /// <summary>
    /// Puts StudyCsv's rows in files: files/study/P3-runs.csv and the rest, on
    /// the headset (#47). Pull them after each session with
    ///   adb pull /sdcard/Android/data/com.ryanabourjeili.pianoglass/files/study
    /// then delete them from the headset (Session script, "After they leave").
    ///
    /// Notes, touches and events are added to the end as they happen. The runs
    /// file is written whole each time, because a hand switch turns the
    /// right-hand baseline already in it into "placement". A file that is
    /// already there (the same code started again after a crash) is kept and
    /// added to, never wiped. New files start with a byte-order mark so Excel
    /// reads them as UTF-8. Nothing here ever holds a name.
    /// </summary>
    public sealed class StudyCsvWriter
    {
        public const string Folder = "study";

        private static readonly Encoding WithMark = new UTF8Encoding(true), NoMark = new UTF8Encoding(false);

        private readonly string _participant;
        private readonly string _runsPath, _notesPath, _calibrationPath, _eventsPath;
        private readonly List<string> _runRows = new List<string>();
        /// <summary>Where this session's own rows start in _runRows (earlier ones came from the file).</summary>
        private readonly int _firstOwnRow;
        private readonly List<(int row, StudyRunInfo info, AttemptRecord rec, string file)> _ownRuns =
            new List<(int, StudyRunInfo, AttemptRecord, string)>();

        public string Directory { get; }

        public static string StudyDirectory => Path.Combine(Application.persistentDataPath, Folder);

        public StudyCsvWriter(string participant)
        {
            _participant = participant;
            Directory = StudyDirectory;
            System.IO.Directory.CreateDirectory(Directory);
            _runsPath = PathFor("runs");
            _notesPath = PathFor("notes");
            _calibrationPath = PathFor("calibration");
            _eventsPath = PathFor("events");

            if (File.Exists(_runsPath))
            {
                string[] lines = File.ReadAllLines(_runsPath, Encoding.UTF8);
                for (int i = 1; i < lines.Length; i++) if (lines[i].Length > 0) _runRows.Add(lines[i]);
            }
            _firstOwnRow = _runRows.Count;
            Ensure(_notesPath, StudyCsv.NoteHeader);
            Ensure(_calibrationPath, StudyCsv.CalibrationHeader);
            Ensure(_eventsPath, StudyCsv.EventHeader);
            WriteRuns();
        }

        private string PathFor(string kind) => Path.Combine(Directory, StudyCsv.FileName(_participant, kind));

        public static string NowUtc() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");

        public void Run(StudyRunInfo info, AttemptRecord rec, string attemptFile)
        {
            string file = attemptFile != null ? Path.GetFileName(attemptFile) : "";
            _runRows.Add(StudyCsv.RunRow(info, rec, file));
            _ownRuns.Add((_runRows.Count - 1, info, rec, file));
            WriteRuns();

            var rows = new List<string>(StudyCsv.NoteRows(info, rec));
            Append(_notesPath, rows);
        }

        /// <summary>The right-hand baseline(s) of this block become "placement"
        /// runs: the baseline is being done again with both hands.</summary>
        public void MarkBaselinesAsPlacement(int block)
        {
            for (int i = 0; i < _ownRuns.Count; i++)
            {
                (int row, StudyRunInfo info, AttemptRecord rec, string file) = _ownRuns[i];
                if (info.Block != block || info.RunType != StudyRunType.Baseline) continue;
                info.RunType = StudyRunType.Placement;
                _ownRuns[i] = (row, info, rec, file);
                _runRows[row] = StudyCsv.RunRow(info, rec, file);
            }
            WriteRuns();
        }

        public void Touch(int block, int set, int touch, Vector3 mm) =>
            Append(_calibrationPath, new[] { StudyCsv.CalibrationRow(_participant, block, set, touch, NowUtc(), mm.x, mm.y, mm.z) });

        public void Event(int block, StudyCondition? condition, string step, string evt, string detail) =>
            Append(_eventsPath, new[] { StudyCsv.EventRow(NowUtc(), _participant, block, condition, step, evt, detail) });

        private void WriteRuns()
        {
            var sb = new StringBuilder();
            sb.Append(StudyCsv.Header(StudyCsv.RunHeader)).Append("\r\n");
            foreach (string row in _runRows) sb.Append(row).Append("\r\n");
            Write(() => File.WriteAllText(_runsPath, sb.ToString(), WithMark));
        }

        private static void Ensure(string path, string[] header)
        {
            if (File.Exists(path)) return;
            Write(() => File.WriteAllText(path, StudyCsv.Header(header) + "\r\n", WithMark));
        }

        private static void Append(string path, IEnumerable<string> rows)
        {
            var sb = new StringBuilder();
            foreach (string row in rows) sb.Append(row).Append("\r\n");
            if (sb.Length == 0) return;
            Write(() => File.AppendAllText(path, sb.ToString(), NoMark));
        }

        private static void Write(Action write)
        {
            try { write(); }
            catch (Exception e) { Debug.LogError($"[Study] could not write the data: {e.Message}"); }
        }
    }
}
