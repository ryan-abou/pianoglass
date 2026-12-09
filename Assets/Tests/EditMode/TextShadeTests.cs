using System.Collections.Generic;
using NUnit.Framework;
using PianoGlass.UI;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    public class TextShadeTests
    {
        [Test]
        public void LinesCloseTogetherShareOnePatch()
        {
            // A title and the line under it, 4 mm apart: one block.
            var rects = new List<Rect>
            {
                Rect.MinMaxRect(0f, 20f, 100f, 40f),
                Rect.MinMaxRect(0f, 0f, 80f, 16f),
            };
            List<Rect> blocks = TextBlocks.Merge(rects, 9f);
            Assert.AreEqual(1, blocks.Count);
            Assert.AreEqual(Rect.MinMaxRect(0f, 0f, 100f, 40f), blocks[0]);
        }

        [Test]
        public void FarApartTextKeepsItsOwnPatch()
        {
            var rects = new List<Rect>
            {
                Rect.MinMaxRect(0f, 0f, 50f, 20f),
                Rect.MinMaxRect(200f, 0f, 250f, 20f),
            };
            Assert.AreEqual(2, TextBlocks.Merge(rects, 9f).Count);
        }

        [Test]
        public void AMergedBlockPicksUpTextItNowReaches()
        {
            // A and B merge into a box that now reaches C, which neither did alone.
            var rects = new List<Rect>
            {
                Rect.MinMaxRect(0f, 0f, 40f, 10f),
                Rect.MinMaxRect(30f, 15f, 90f, 40f),
                Rect.MinMaxRect(0f, 44f, 20f, 60f),
            };
            List<Rect> blocks = TextBlocks.Merge(rects, 9f);
            Assert.AreEqual(1, blocks.Count);
            Assert.AreEqual(Rect.MinMaxRect(0f, 0f, 90f, 60f), blocks[0]);
        }
    }
}
