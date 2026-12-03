using NUnit.Framework;
using PianoGlass.UI;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The overhaul's building blocks: the layout maths that has to
    /// match the approved preview pictures.</summary>
    public class GlassLayoutTests
    {
        [Test]
        public void GlassDrawsBeforeTextInLayerOrder()
        {
            // Panel, row, pill, then controls; all below the canvas text (0).
            Assert.AreEqual(-10, GlassLayout.SortingOrder(GlassStyle.Panel));
            Assert.AreEqual(-9, GlassLayout.SortingOrder(GlassStyle.Row));
            Assert.AreEqual(-8, GlassLayout.SortingOrder(GlassStyle.Pill));
            Assert.AreEqual(-6, GlassLayout.SortingOrder(GlassStyle.Pill, 4));
            Assert.Less(GlassLayout.SortingOrder(GlassStyle.Pill, 9), 0);
        }

        [Test]
        public void CentredLabelsHangFromTheMiddleOfTheLine()
        {
            // Midline centres on each string's own letters, so labels with
            // and without a g or y sat at different heights.
            // Here: the centred anchors hang from the line's middle.
            Assert.AreEqual(new Vector2(0.5f, 0.5f), GlassLayout.Pivot(GlassAnchor.Centre));
            Assert.AreEqual(new Vector2(0f, 0.5f), GlassLayout.Pivot(GlassAnchor.Left));
            Assert.AreEqual(new Vector2(1f, 0.5f), GlassLayout.Pivot(GlassAnchor.Right));
            Assert.AreEqual(new Vector2(0f, 1f), GlassLayout.Pivot(GlassAnchor.TopLeft));
        }

        [Test]
        public void OnBaselineLiftsBiggerTextMore()
        {
            // A font 100 units tall with ascent 100, descent -30: the line's
            // middle is 35 units above the baseline at size 100.
            Assert.AreEqual(3.5f, GlassLayout.OnBaseline(0f, 10f, 100f, -30f, 100f), 1e-5f);
            Assert.AreEqual(7f, GlassLayout.OnBaseline(0f, 20f, 100f, -30f, 100f), 1e-5f);
            Assert.AreEqual(5f, GlassLayout.OnBaseline(5f, 10f, 100f, -30f, 0f), 1e-5f, "no font size: unchanged");
        }

        [Test]
        public void SegmentsSplitTheBarEvenly()
        {
            // A 300 mm bar, 4 mm inside each end, three segments of 97.33 mm.
            float cell = GlassLayout.SegmentWidth(300f, 3);
            Assert.AreEqual((300f - 8f) / 3f, cell, 1e-4f);
            Assert.AreEqual(-150f + 4f + cell * 0.5f, GlassLayout.SegmentCentre(0f, 300f, 3, 0), 1e-4f);
            Assert.AreEqual(0f, GlassLayout.SegmentCentre(0f, 300f, 3, 1), 1e-4f);
            Assert.AreEqual(150f - 4f - cell * 0.5f, GlassLayout.SegmentCentre(0f, 300f, 3, 2), 1e-4f);
            Assert.AreEqual(10f, GlassLayout.SegmentCentre(10f, 300f, 3, 1), 1e-4f);
        }

        [Test]
        public void KnobSitsInsideTheTrack()
        {
            float reach = (GlassLayout.SwitchW - GlassLayout.KnobSize) * 0.5f;
            Assert.LessOrEqual(Mathf.Abs(GlassLayout.KnobOffset(true)), reach);
            Assert.Greater(GlassLayout.KnobOffset(true), 0f, "on is to the right");
            Assert.Less(GlassLayout.KnobOffset(false), 0f);
        }
    }
}
