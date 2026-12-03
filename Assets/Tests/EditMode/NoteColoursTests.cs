using NUnit.Framework;
using PianoGlass.Song;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>#10 Note color themes: presets, the colour ring and saving.</summary>
    public class NoteColoursTests
    {
        [Test]
        public void EveryPresetKeepsItsColoursApart()
        {
            foreach (NoteColours.Preset preset in NoteColours.Presets)
            {
                Assert.AreEqual(NoteColours.SlotCount + 1, preset.Colours.Length, preset.Name);
                var palette = ScriptableObject.CreateInstance<NotePalette>();
                NoteColours.Write(palette, preset.Colours);
                Assert.IsNull(palette.FindClash(), preset.Name);
                for (int i = 0; i < preset.Colours.Length; i++)
                for (int j = i + 1; j < preset.Colours.Length; j++)
                    Assert.GreaterOrEqual(NotePalette.Distance(preset.Colours[i], preset.Colours[j]), 0.30f,
                                          $"{preset.Name}: colours {i} and {j}");
                Object.DestroyImmediate(palette);
            }
        }

        [Test]
        public void ClassicIsTheOriginalPalette()
        {
            Color[] c = NoteColours.Presets[0].Colours;
            Assert.AreEqual("Classic", NoteColours.Presets[0].Name);
            Assert.AreEqual(NotePalette.DefaultLeftHand, c[0]);
            Assert.AreEqual(NotePalette.DefaultRightHand, c[1]);
            Assert.AreEqual(NotePalette.DefaultHit, c[2]);
            Assert.AreEqual(NotePalette.DefaultWrong, c[3]);
            Assert.AreEqual(NotePalette.DefaultMissed, c[4]);
            Assert.AreEqual(NotePalette.DefaultAllNotes, c[5]);
        }

        [Test]
        public void TheRingGoesRoundLikeAClock()
        {
            Color red = NoteColours.FromHue(0f, 2, false);
            Assert.Greater(red.r, red.g);
            Assert.Greater(red.r, red.b);
            Color blue = NoteColours.FromHue(220f, 1, false);
            Assert.Greater(blue.b, blue.r);
            Assert.AreEqual(220f, NoteColours.HueOf(blue), 0.5f);
            Assert.AreEqual(NoteColours.FromHue(10f, 1, false), NoteColours.FromHue(370f, 1, false));
        }

        [Test]
        public void StrengthsGetStrongerAndMissedStaysDim()
        {
            Color.RGBToHSV(NoteColours.FromHue(100f, 0, false), out _, out float soft, out _);
            Color.RGBToHSV(NoteColours.FromHue(100f, 2, false), out _, out float bold, out _);
            Assert.Greater(bold, soft);
            for (int s = 0; s < 3; s++)
            {
                Color.RGBToHSV(NoteColours.FromHue(100f, s, true), out _, out _, out float v);
                Assert.Less(v, 0.55f, "missed notes look faded");
                Assert.AreEqual(s, NoteColours.NearestStrength(NoteColours.FromHue(100f, s, true), true));
                Assert.AreEqual(s, NoteColours.NearestStrength(NoteColours.FromHue(100f, s, false), false));
            }
        }

        [Test]
        public void SavedColoursComeBackTheSame()
        {
            Color[] colours = NoteColours.Presets[4].Colours;
            Assert.IsTrue(NoteColours.TryLoad(NoteColours.Save(colours), out Color[] back));
            for (int i = 0; i < colours.Length; i++)
                Assert.AreEqual((Color32)colours[i], (Color32)back[i]);
        }

        [Test]
        public void ABrokenSaveIsIgnored()
        {
            Assert.IsFalse(NoteColours.TryLoad("", out _));
            Assert.IsFalse(NoteColours.TryLoad("E8B86D,66ADF2", out _), "too few");
            Assert.IsFalse(NoteColours.TryLoad("E8B86D,66ADF2,3DDC97,FF6B5B,5A636E,ZZZZZZ", out _), "not hex");
            Assert.IsFalse(NoteColours.TryLoad("E8B86D,66ADF2,3DDC97,FF6B5B,5A636E,B49CF", out _), "short");
        }

        [Test]
        public void SettingOneSlotChangesOnlyThatColour()
        {
            var palette = ScriptableObject.CreateInstance<NotePalette>();
            NoteColours.Set(palette, NoteColourSlot.Wrong, Color.magenta);
            Assert.AreEqual(Color.magenta, palette.wrong);
            Assert.AreEqual(NotePalette.DefaultHit, palette.hit);
            Assert.AreEqual(Color.magenta, NoteColours.Get(palette, NoteColourSlot.Wrong));
            Object.DestroyImmediate(palette);
        }
    }
}
