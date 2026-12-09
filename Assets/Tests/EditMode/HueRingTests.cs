using NUnit.Framework;
using PianoGlass.UI;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    public class HueRingTests
    {
        [Test]
        public void PointingRoundTheRingGoesLikeAClock()
        {
            Assert.AreEqual(0f, HueRing.HueAt(new Vector2(0f, 90f)), 1e-3f, "top");
            Assert.AreEqual(90f, HueRing.HueAt(new Vector2(90f, 0f)), 1e-3f, "right");
            Assert.AreEqual(180f, HueRing.HueAt(new Vector2(0f, -90f)), 1e-3f, "bottom");
            Assert.AreEqual(270f, HueRing.HueAt(new Vector2(-90f, 0f)), 1e-3f, "left");
        }

        [Test]
        public void TheKnobLandsWhereThePointerWas()
        {
            foreach (float hue in new[] { 0f, 40f, 135f, 210f, 359f })
            {
                Vector2 at = HueRing.KnobAt(hue, 92f);
                Assert.AreEqual(92f, at.magnitude, 1e-3f);
                Assert.AreEqual(hue, HueRing.HueAt(at), 1e-2f);
            }
        }

        [Test]
        public void TheMiddleSteersNothing()
        {
            Assert.IsFalse(HueRing.Steers(new Vector2(3f, 4f)));
            Assert.IsTrue(HueRing.Steers(new Vector2(0f, 80f)));
        }

        [Test]
        public void TheRingIsABandWithSoftEdges()
        {
            const int size = 64;
            Color32[] px = HueRing.RingPixels(size, 1f, 0.6f, h => Color.HSVToRGB(h / 360f, 1f, 1f));
            Assert.AreEqual(0, px[(size / 2) * size + size / 2].a, "hole in the middle");
            Assert.AreEqual(0, px[0].a, "corner outside");
            Color32 top = px[(size - 3) * size + size / 2];   // just inside the top edge
            Assert.Greater(top.a, 200);
            Assert.Greater(top.r, top.b, "red at the top");
            bool soft = false;
            foreach (Color32 c in px) if (c.a > 0 && c.a < 255) soft = true;
            Assert.IsTrue(soft, "edges blend over a pixel");
        }

        [Test]
        public void TheDiscIsRound()
        {
            Color32[] px = HueRing.DiscPixels(32);
            Assert.AreEqual(255, px[16 * 32 + 16].a);
            Assert.AreEqual(0, px[0].a);
        }
    }
}
