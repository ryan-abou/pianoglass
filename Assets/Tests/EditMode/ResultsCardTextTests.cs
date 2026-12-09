using NUnit.Framework;
using PianoGlass.Scoring;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The results card's words (overhaul pictures 03 and 04).</summary>
    public class ResultsCardTextTests
    {
        private static ResultsSummary Sample(string name) => ResultsSamples.Summary(name);

        [Test]
        public void TheStatRowIsAlwaysWrongMissedCombo()
        {
            ResultCell[] cells = ResultsCardText.Stats(Sample(ResultsSamples.EightBars));
            Assert.AreEqual(3, cells.Length);
            Assert.AreEqual("wrong notes", cells[0].Label);
            Assert.AreEqual("missed notes", cells[1].Label);
            Assert.AreEqual("best combo", cells[2].Label);
        }

        [Test]
        public void EachHandShowsUnderTheBigNumberOnlyForBothHands()
        {
            ResultsSummary one = Sample(ResultsSamples.EightBars);
            Assert.AreEqual("accuracy", ResultsCardText.HeroLine(one, "E8B86D", "66ADF2"));
            ResultsSummary both = Sample(ResultsSamples.BothHandsLeftWeak);
            string line = ResultsCardText.HeroLine(both, "E8B86D", "66ADF2");
            StringAssert.StartsWith("<color=#E8B86D>left</color> " + both.LeftHandText, line);
            StringAssert.EndsWith("<color=#66ADF2>right</color> " + both.RightHandText, line);
        }

        [Test]
        public void NotesAndPercentsInPlainWords()
        {
            Assert.AreEqual("1 note", ResultsCardText.NoteTotal(1));
            Assert.AreEqual("48 notes", ResultsCardText.NoteTotal(48));
            Assert.AreEqual("62%", ResultsCardText.BarPercent(62.7, 8));
            Assert.AreEqual("62", ResultsCardText.BarPercent(62.7, 16));
            Assert.AreEqual(4, ResultsCardText.Notes(Sample(ResultsSamples.EightBars)).Length);
        }

        [Test]
        public void TheRampRunsCoralAmberMint()
        {
            Assert.AreEqual(new Color32(0xFF, 0x6B, 0x5B, 0xFF), (Color32)BarGrouping.Ramp(0));
            Assert.AreEqual(new Color32(0xF2, 0xC2, 0x4F, 0xFF), (Color32)BarGrouping.Ramp(70));
            Assert.AreEqual(new Color32(0x3D, 0xDC, 0x97, 0xFF), (Color32)BarGrouping.Ramp(100));
            Assert.AreEqual((Color32)BarGrouping.Ramp(100), (Color32)BarGrouping.Ramp(140));
        }
    }
}
