using NUnit.Framework;
using PianoGlass.UI;

namespace PianoGlass.Tests.EditMode
{
    public class KeysTabTextTests
    {
        [Test]
        public void TheStepThatNeedsYouComesFirst()
        {
            Assert.AreEqual(KeysTabText.MiddleC, KeysTabText.For(true, true, true, "x"));
            Assert.AreEqual(KeysTabText.Confirm, KeysTabText.For(true, true, false, "x"));
            Assert.AreEqual(KeysTabText.Placed, KeysTabText.For(true, false, false, "Ready.  A = play/pause"));
        }

        [Test]
        public void BeforeTheKeysArePlacedTheCalibrationStepSpeaks()
        {
            Assert.AreEqual("Now the HIGHEST key", KeysTabText.For(false, false, false, "Now the HIGHEST key"));
            Assert.AreEqual("Press Calibrate to place the keys.", KeysTabText.For(false, false, false, ""));
        }
    }
}
