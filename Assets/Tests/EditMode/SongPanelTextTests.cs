using NUnit.Framework;
using PianoGlass.UI;

namespace PianoGlass.Tests.EditMode
{
    public class SongPanelTextTests
    {
        [Test]
        public void StateWordsInOrderOfWhatMatters()
        {
            Assert.AreEqual("Resuming", SongPanelText.State(true, true, false));
            Assert.AreEqual("Playing", SongPanelText.State(false, true, false));
            Assert.AreEqual("Finished", SongPanelText.State(false, false, true));
            Assert.AreEqual("Stopped", SongPanelText.State(false, false, false));
        }

        [Test]
        public void BarStaysInsideTheSong()
        {
            Assert.AreEqual("bar 5 of 16", SongPanelText.Bar(5, 16));
            Assert.AreEqual("bar 1 of 16", SongPanelText.Bar(0, 16), "the count-in");
            Assert.AreEqual("bar 1 of 16", SongPanelText.Bar(-2, 16));
            Assert.AreEqual("bar 16 of 16", SongPanelText.Bar(17, 16), "past the end");
            Assert.IsNull(SongPanelText.Bar(3, 0));
        }

        [Test]
        public void APracticeLineTakesTheBarsPlace()
        {
            Assert.AreEqual("Playing  ·  bar 5 of 16", SongPanelText.Status("Playing", null, 5, 16));
            Assert.AreEqual("Playing  ·  Looping bars 9–12, pass 2",
                            SongPanelText.Status("Playing", "Looping bars 9–12, pass 2", 10, 16));
            Assert.AreEqual("Stopped", SongPanelText.Status("Stopped", "", 1, 0));
        }
    }
}
