using System.Collections.Generic;
using NUnit.Framework;
using PianoGlass.Scoring;
using PianoGlass.Song;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The live combo on the status strip (overhaul, 2026-12-02).</summary>
    public class ComboTests
    {
        private static SongData Scale()
        {
            var notes = new List<SongNote>();
            for (int i = 0; i < 8; i++) notes.Add(new SongNote(60 + i, 1.0 + i * 0.5, 0.25));
            return new SongData("scale", 120f, notes);
        }

        [Test]
        public void HitsCountUpAndAWrongKeyStartsOver()
        {
            var s = new ScoringSession(Scale(), TimingWindows.Default);
            s.OnNoteOn(60, 1.0, 1.0);
            s.OnNoteOn(61, 1.5, 1.0);
            s.OnNoteOn(62, 2.0, 1.0);
            Assert.AreEqual(3, s.Combo);
            s.OnNoteOn(70, 2.2, 1.0);   // a key no note wants
            Assert.AreEqual(0, s.Combo);
            s.OnNoteOn(63, 2.5, 1.0);
            Assert.AreEqual(1, s.Combo);
        }

        [Test]
        public void AMissJudgedLateStillOnlyBreaksFromItsOwnTime()
        {
            var s = new ScoringSession(Scale(), TimingWindows.Default);
            s.OnNoteOn(60, 1.0, 1.0);
            s.OnNoteOn(61, 1.5, 1.0);
            // 62 at 2.0 is skipped; 63 and 64 are hit before it is judged missed.
            s.OnNoteOn(63, 2.5, 1.0);
            s.OnNoteOn(64, 3.0, 1.0);
            s.Advance(3.1, 1.0);
            Assert.AreEqual(1, s.Miss);
            Assert.AreEqual(2, s.Combo, "63 and 64 came after the missed 62");
        }

        [Test]
        public void ItEndsWhereTheBestStreakWouldCountIt()
        {
            var s = new ScoringSession(Scale(), TimingWindows.Default);
            s.OnNoteOn(60, 1.0, 1.0);
            s.OnNoteOn(70, 1.2, 1.0);   // wrong key
            s.OnNoteOn(61, 1.5, 1.0);
            // 62 missed, then the rest hit to the end.
            for (int i = 3; i < 8; i++) s.OnNoteOn(60 + i, 1.0 + i * 0.5, 1.0);
            s.Advance(10.0, 1.0);
            Assert.AreEqual(5, s.Combo);
            Assert.AreEqual(StreakCalculator.Best(s.Results, s.WrongNotes), s.Combo);
        }
    }
}
