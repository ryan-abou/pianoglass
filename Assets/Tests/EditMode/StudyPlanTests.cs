using NUnit.Framework;
using PianoGlass.Song;
using PianoGlass.Study;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The study's order table (#47), typed here from the plan, not from the code.</summary>
    public class StudyPlanTests
    {
        private const StudyCondition Full = StudyCondition.Full, Display = StudyCondition.Display;
        private const StudySong Ode = StudySong.Ode, Minuet = StudySong.Minuet;

        [TestCase(1, Full, Ode, Display, Minuet)]
        [TestCase(2, Display, Ode, Full, Minuet)]
        [TestCase(3, Full, Minuet, Display, Ode)]
        [TestCase(4, Display, Minuet, Full, Ode)]
        [TestCase(5, Full, Ode, Display, Minuet)]
        [TestCase(9, Full, Ode, Display, Minuet)]
        public void EachCodeGetsItsRowOfTheOrderTable(int code, StudyCondition c1, StudySong s1, StudyCondition c2, StudySong s2)
        {
            var blocks = StudyPlan.BlocksFor(code);
            Assert.AreEqual(2, blocks.Count);
            Assert.AreEqual(c1, blocks[0].Condition, "block 1 version");
            Assert.AreEqual(s1, blocks[0].Song, "block 1 song");
            Assert.AreEqual(c2, blocks[1].Condition, "block 2 version");
            Assert.AreEqual(s2, blocks[1].Song, "block 2 song");
        }

        [Test]
        public void EveryPersonTriesBothVersionsAndBothSongs()
        {
            for (int code = StudyPlan.MinCode; code <= StudyPlan.MaxCode; code++)
            {
                var b = StudyPlan.BlocksFor(code);
                Assert.AreNotEqual(b[0].Condition, b[1].Condition, $"P{code} versions");
                Assert.AreNotEqual(b[0].Song, b[1].Song, $"P{code} songs");
            }
        }

        [Test]
        public void AcrossP1ToP4NeitherVersionAlwaysGoesFirst()
        {
            int fullFirst = 0, odeFirst = 0;
            for (int code = 1; code <= 4; code++)
            {
                if (StudyPlan.BlocksFor(code)[0].Condition == Full) fullFirst++;
                if (StudyPlan.BlocksFor(code)[0].Song == Ode) odeFirst++;
            }
            Assert.AreEqual(2, fullFirst);
            Assert.AreEqual(2, odeFirst);
        }

        [TestCase(0)]
        [TestCase(10)]
        public void CodesOutsideP1ToP9AreRefused(int code) =>
            Assert.Throws<System.ArgumentOutOfRangeException>(() => StudyPlan.BlocksFor(code));

        [Test]
        public void TheFixedRules()
        {
            Assert.AreEqual(75, StudyPlan.TempoPercent);
            Assert.AreEqual(600.0, StudyPlan.PracticeSeconds);
            Assert.AreEqual(2, StudyPlan.FinalRuns);
            Assert.AreEqual(8, StudyPlan.LastBar);
            Assert.AreEqual("P3", StudyPlan.Code(3));
            Assert.AreEqual("OdeToJoy.mid", StudyPlan.FileFor(Ode));
            Assert.AreEqual("MinuetInG.mid", StudyPlan.FileFor(Minuet));
            Assert.AreEqual("right", StudyPlan.HandsName(PracticeHand.Right));
            Assert.AreEqual("both", StudyPlan.HandsName(PracticeHand.Both));
            Assert.AreEqual("display", StudyPlan.Name(Display));
        }

        [Test]
        public void APassageKeepsOnlyItsBarsAndCutsTheLastNoteAtTheLine()
        {
            // 4/4 at 120 BPM: a bar is 2 s. A note held across bar 3's line
            // is cut at it; one starting in bar 3 is left out.
            var song = new SongData("Test", 120f, new[]
            {
                new SongNote(60, 0.0, 1.0, NoteHand.Right),
                new SongNote(62, 3.0, 2.0, NoteHand.Right),
                new SongNote(64, 4.0, 1.0, NoteHand.Left),
            });
            SongData p = StudyPassage.Trim(song, 2);
            Assert.AreEqual(2, p.Notes.Count);
            Assert.AreEqual(1.0, p.Notes[1].Duration, 1e-9, "cut at 4.0 s");
            Assert.AreEqual(4.0, p.Duration, 1e-9);
            Assert.AreEqual("Test (bars 1-2)", p.Title);
            Assert.AreEqual(NoteHand.Right, p.Notes[1].Hand);
        }
    }
}
