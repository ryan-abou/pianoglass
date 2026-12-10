using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PianoGlass.Scoring;
using PianoGlass.Study;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The study's CSV files (goal G6): they open cleanly, every row
    /// has every column, and there is nothing but a code to say who played.</summary>
    public class StudyCsvTests
    {
        private static StudyRunInfo Info(StudyRunType type = StudyRunType.Final, int no = 1) => new StudyRunInfo
        {
            Participant = "P2", Block = 1, Condition = StudyCondition.Display, Song = StudySong.Ode, Hands = "right",
            RunType = type, RunNo = no, Try = 1,
        };

        private static AttemptRecord Record()
        {
            var rec = new AttemptRecord
            {
                song = "Ode to Joy (bars 1-8)", outcome = AttemptRecord.Completed, tempo = 0.75,
                startedUtc = "2026-12-10T15:00:00.0000000Z", endedUtc = "2026-12-10T15:00:30.0000000Z",
                notesHit = 2, notesMissed = 1, wrongPitch = 1, accuracy = 61.5, meanErrorMs = 10, errorSdMs = 20,
                participant = "P2",
            };
            rec.notes.Add(JudgementResult.Hit(0, 64, 1, 0.0, 0.03, 40.0, Judgement.Perfect));
            rec.notes.Add(JudgementResult.Hit(1, 64, 1, 0.67, 0.65, -20.0, Judgement.Perfect));
            rec.notes.Add(JudgementResult.Missed(2, 65, 1, 1.33));
            rec.wrongNotes.Add(new WrongNote { kind = WrongNote.WrongPitch, pressedPitch = 66, pressTime = 1.3, bar = 1, expectedPitch = 65, errorMs = -40 });
            return rec;
        }

        private static int Columns(string row)
        {
            // Good enough for these rows: no quoted commas in them.
            return row.Split(',').Length;
        }

        [Test]
        public void ARunRowHasEveryColumnAndTheNumbersTheAnalysisUses()
        {
            string row = StudyCsv.RunRow(Info(), Record(), "attempts/x.json");
            Assert.AreEqual(StudyCsv.RunHeader.Length, Columns(row));
            string[] f = row.Split(',');
            int Col(string name) => System.Array.IndexOf(StudyCsv.RunHeader, name);
            Assert.AreEqual("P2", f[Col("participant")]);
            Assert.AreEqual("display", f[Col("condition")]);
            Assert.AreEqual("Ode to Joy", f[Col("song")]);
            Assert.AreEqual("final", f[Col("run_type")]);
            Assert.AreEqual("75", f[Col("tempo_percent")]);
            Assert.AreEqual("3", f[Col("notes_due")]);
            Assert.AreEqual("50", f[Col("keys_right_percent")], "2 right of 4 (1 missed, 1 wrong)");
            Assert.AreEqual("30", f[Col("mean_abs_error_ms")], "|40| and |-20|");
            Assert.AreEqual("2", f[Col("timed_presses")]);
            Assert.AreEqual("", f[Col("loop_from_bar")], "no loop");
        }

        [Test]
        public void WaitModeHasNoTimingColumns()
        {
            AttemptRecord rec = Record();
            rec.mode = AttemptRecord.Wait;
            string[] f = StudyCsv.RunRow(Info(StudyRunType.Practice, 4), rec, null).Split(',');
            Assert.AreEqual("", f[System.Array.IndexOf(StudyCsv.RunHeader, "mean_error_ms")]);
            Assert.AreEqual("0", f[System.Array.IndexOf(StudyCsv.RunHeader, "timed_presses")]);
        }

        [Test]
        public void EveryNoteAndEveryWrongKeyGetsARow()
        {
            List<string> rows = StudyCsv.NoteRows(Info(), Record()).ToList();
            Assert.AreEqual(4, rows.Count);
            foreach (string r in rows) Assert.AreEqual(StudyCsv.NoteHeader.Length, Columns(r), r);
            StringAssert.Contains(",note,1,,64,E4,64,0,0.03,40,Perfect", rows[0]);
            StringAssert.Contains(",wrong-pitch,1,,66,F#4,65,,1.3,-40,", rows[3]);
        }

        [Test]
        public void ACalibrationTouchSaysWhetherItIsWithinOneKey()
        {
            string row = StudyCsv.CalibrationRow("P1", 2, 1, 3, "t", 3.0, 0.0, 4.0);
            Assert.AreEqual("P1,2,1,3,t,3,0,4,5,yes", row);
            StringAssert.EndsWith(",no", StudyCsv.CalibrationRow("P1", 2, 1, 3, "t", -23.5, 0.0, 0.0));
        }

        [Test]
        public void TextWithCommasOrQuotesIsQuotedAndFormulasAreDefused()
        {
            Assert.AreEqual("\"a, b\"", StudyCsv.Field("a, b"));
            Assert.AreEqual("\"say \"\"hi\"\"\"", StudyCsv.Field("say \"hi\""));
            Assert.AreEqual("'=1+1", StudyCsv.Field("=1+1"));
            Assert.AreEqual("-3.5", StudyCsv.Field(-3.5));
            Assert.AreEqual("", StudyCsv.Field(double.NaN));
        }

        [Test]
        public void NumbersUseADotEvenWhereTheLanguageUsesAComma()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.AreEqual("12.35", StudyCsv.Field(12.345678));
                Assert.AreEqual("1000", StudyCsv.Field(1000));
            }
            finally { Thread.CurrentThread.CurrentCulture = before; }
        }

        [Test]
        public void NoHeaderAsksForAName()
        {
            foreach (string[] header in new[] { StudyCsv.RunHeader, StudyCsv.NoteHeader, StudyCsv.CalibrationHeader, StudyCsv.EventHeader })
                foreach (string column in header)
                    Assert.IsFalse(column.Contains("name") || column.Contains("email"), column);
        }

        [Test]
        public void FilesAreNamedByCodeOnly()
        {
            Assert.AreEqual("P4-runs.csv", StudyCsv.FileName("P4", "runs"));
            Assert.AreEqual("other", StudyCsv.RunType(StudyRunType.None));
            Assert.AreEqual("placement", StudyCsv.RunType(StudyRunType.Placement));
            Assert.AreEqual("C4", StudyCsv.NoteName(60));
            Assert.AreEqual("A0", StudyCsv.NoteName(21));
        }
    }
}
