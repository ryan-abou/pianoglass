using NUnit.Framework;
using PianoGlass.UI;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The strip's cells while playing (overhaul pictures 01 and 02).</summary>
    public class StripCellsTests
    {
        private static readonly StripPlay Playing = new StripPlay
        {
            Accuracy = 93.6, Combo = 23, Score = 12480, Rating = "perfect", Note = "C4", Pressed = true, ErrorMs = 8.2,
        };

        [Test]
        public void AccuracyAndComboByDefault()
        {
            var cells = StatusStripText.Cells(Playing, true, true, false, false);
            Assert.AreEqual(2, cells.Count);
            Assert.AreEqual("94<size=55%>%</size>", cells[0].Value);
            Assert.AreEqual("accuracy", cells[0].Label);
            Assert.AreEqual("23", cells[1].Value);
            Assert.AreEqual("combo", cells[1].Label);
        }

        [Test]
        public void AllFourInOrder()
        {
            var cells = StatusStripText.Cells(Playing, true, true, true, true);
            Assert.AreEqual(4, cells.Count);
            Assert.AreEqual("12,480", cells[2].Value);
            Assert.AreEqual("<color=#3DDC97>Perfect</color>", cells[3].Value);
            Assert.AreEqual("C4  ·  8 ms late", cells[3].Label);
            Assert.IsTrue(cells[3].Word);
        }

        [Test]
        public void HitWordsWaitForTheFirstNoteAndSkipWaitMode()
        {
            StripPlay none = Playing;
            none.Rating = null;
            Assert.AreEqual("–", StatusStripText.Cells(none, false, false, false, true)[0].Value);
            StripPlay wait = Playing;
            wait.PitchOnly = true;
            Assert.AreEqual(0, StatusStripText.Cells(wait, false, false, false, true).Count);
        }

        [Test]
        public void TimingInPlainWords()
        {
            Assert.AreEqual("D4  ·  12 ms early", StatusStripText.HitDetail("D4", true, -12.4));
            Assert.AreEqual("D4  ·  on time", StatusStripText.HitDetail("D4", true, 0.3));
            Assert.AreEqual("D4", StatusStripText.HitDetail("D4", false, 0));
            Assert.AreEqual("<color=#FF6B5B>Miss</color>", StatusStripText.HitWord("miss"));
        }

        [Test]
        public void NothingSwitchedOnMeansNoCells()
        {
            Assert.AreEqual(0, StatusStripText.Cells(Playing, false, false, false, false).Count);
        }
    }
}
