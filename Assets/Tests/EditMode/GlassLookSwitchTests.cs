using NUnit.Framework;
using PianoGlass.UI;

namespace PianoGlass.Tests.EditMode
{
    public class GlassLookSwitchTests
    {
        [Test]
        public void ABrightRoomTurnsLightAfterTheHold()
        {
            var s = new GlassLookSwitch();
            Assert.IsFalse(s.Feed(0.9f, 0.5f));
            Assert.IsFalse(s.Feed(0.9f, 0.5f));
            Assert.IsTrue(s.Feed(0.9f, 0.5f), "1.5 s of a white wall");
            Assert.IsTrue(s.Bright);
        }

        [Test]
        public void ALampPassingThroughViewChangesNothing()
        {
            var s = new GlassLookSwitch();
            s.Feed(0.9f, 0.5f);
            s.Feed(0.9f, 0.5f);
            s.Feed(0.05f, 0.5f);   // looked away again
            Assert.IsFalse(s.Feed(0.9f, 0.5f));
            Assert.IsFalse(s.Bright);
        }

        [Test]
        public void InTheGapItStaysAsItWas()
        {
            var bright = new GlassLookSwitch(startBright: true);
            var dim = new GlassLookSwitch(startBright: false);
            for (int i = 0; i < 10; i++)
            {
                bright.Feed(0.47f, 0.5f);
                dim.Feed(0.47f, 0.5f);
            }
            Assert.IsTrue(bright.Bright);
            Assert.IsFalse(dim.Bright);
        }

        [Test]
        public void ADimRoomTurnsClearAgain()
        {
            var s = new GlassLookSwitch(startBright: true);
            s.Feed(0.1f, 1f);
            Assert.IsTrue(s.Feed(0.1f, 1f));
            Assert.IsFalse(s.Bright);
        }
    }
}
