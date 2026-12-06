using NUnit.Framework;
using PianoGlass.Song;
using PianoGlass.UI;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    public class GlassTests
    {
        // ------------------------------------------------------------------
        // GlassShape
        // ------------------------------------------------------------------

        [Test]
        public void HalfSizeIsRectTimesScalePlusPadding()
        {
            // The status canvas: 600 x 600 units at 0.001 m per unit.
            Vector2 half = GlassShape.HalfSizeMetres(new Vector2(600, 400), 0.001f, new Vector2(0.01f, 0.02f));
            Assert.AreEqual(0.31f, half.x, 1e-6f);
            Assert.AreEqual(0.22f, half.y, 1e-6f);
        }

        [Test]
        public void HalfSizeNeverNegative()
        {
            Vector2 half = GlassShape.HalfSizeMetres(new Vector2(10, 10), 0.001f, new Vector2(-1f, -1f));
            Assert.AreEqual(Vector2.zero, half);
        }

        [Test]
        public void QuadLeavesRoomForTheEdge()
        {
            Vector2 quad = GlassShape.QuadHalfMetres(new Vector2(0.3f, 0.2f));
            Assert.AreEqual(0.3f + GlassShape.EdgeMargin, quad.x, 1e-6f);
            Assert.AreEqual(0.2f + GlassShape.EdgeMargin, quad.y, 1e-6f);
        }

        [Test]
        public void QuadGrowsToHoldTheShadow()
        {
            // A 14 mm shadow dropped 5 mm: the quad reaches 21 mm past the glass.
            Vector2 quad = GlassShape.QuadHalfMetres(new Vector2(0.3f, 0.2f), 0.014f, 0.005f);
            Assert.AreEqual(0.3f + GlassShape.EdgeMargin + 0.019f, quad.x, 1e-6f);
            Assert.AreEqual(0.2f + GlassShape.EdgeMargin + 0.019f, quad.y, 1e-6f);
        }

        [Test]
        public void NoShadowMeansNoExtraQuad()
        {
            // The drop alone grows nothing: without a shadow there is nothing to hold.
            Vector2 quad = GlassShape.QuadHalfMetres(new Vector2(0.3f, 0.2f), 0f, 0.005f);
            Assert.AreEqual(0.3f + GlassShape.EdgeMargin, quad.x, 1e-6f);
        }

        [Test]
        public void BrightRoomPanelReadsOnAWhiteWall()
        {
            // The Quest adds the app to the room in linear light: below about
            // 70% cover a white wall stays light grey behind white text.
            GlassTokens t = NewTokens();
            Assert.GreaterOrEqual(t.panel.tint.a, 0.7f);
            Object.DestroyImmediate(t);
        }

        [Test]
        public void DimRoomPanelIsClearerAndLighter()
        {
            GlassTokens t = NewTokens();
            Assert.Less(t.panelDim.tint.a, t.panel.tint.a, "the keys show through in a dim room");
            Assert.Greater(t.panelDim.tint.grayscale, t.panel.tint.grayscale, "lighter than the room, like 9:41");
            Object.DestroyImmediate(t);
        }

        [Test]
        public void RoomLightPicksOnlyThePanelBody()
        {
            GlassTokens t = NewTokens();
            try
            {
                RoomGlass.Off();
                GlassTokens.Look = GlassLook.Dark;
                GlassTokens.Room = RoomLight.Bright;
                Assert.AreEqual(t.panel.tint, t.Layer(GlassStyle.Panel).tint);
                GlassTokens.Room = RoomLight.Dim;
                Assert.AreEqual(t.panelDim.tint, t.Layer(GlassStyle.Panel).tint);
                Assert.AreEqual(t.row.tint, t.Layer(GlassStyle.Row).tint, "rows are the same in both rooms");
                Assert.AreEqual(t.pill.tint, t.Layer(GlassStyle.Pill).tint, "pills are the same in both rooms");
            }
            finally
            {
                GlassTokens.Room = RoomLight.Bright;
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void LightGlassPicksTheLightLayersAndDarkText()
        {
            GlassTokens t = NewTokens();
            try
            {
                GlassTokens.Look = GlassLook.Light;
                Assert.IsTrue(GlassTokens.IsLight);
                Assert.AreEqual(t.panelLight.tint, t.Layer(GlassStyle.Panel).tint);
                Assert.AreEqual(t.rowLight.tint, t.Layer(GlassStyle.Row).tint);
                Assert.AreEqual(t.pillLight.tint, t.Layer(GlassStyle.Pill).tint);
                Assert.AreEqual(t.textPrimaryLight, t.TextPrimary);
                Assert.Less(t.TextPrimary.grayscale, 0.2f, "dark text on light glass");
                GlassTokens.Look = GlassLook.Dark;
                Assert.AreEqual(t.textPrimary, t.TextPrimary);
            }
            finally
            {
                GlassTokens.Look = GlassLook.Dark;
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void AutoFollowsTheCameraElseTheSetupRoom()
        {
            Assert.IsTrue(GlassTokens.LightFor(GlassLook.Auto, false, false, RoomLight.Bright), "no camera, bright room");
            Assert.IsFalse(GlassTokens.LightFor(GlassLook.Auto, false, true, RoomLight.Dim), "no camera, dim room");
            Assert.IsFalse(GlassTokens.LightFor(GlassLook.Auto, true, false, RoomLight.Bright), "the camera sees a dim room");
            Assert.IsTrue(GlassTokens.LightFor(GlassLook.Auto, true, true, RoomLight.Dim), "the camera sees a bright room");
            Assert.IsFalse(GlassTokens.LightFor(GlassLook.Dark, true, true, RoomLight.Bright));
            Assert.IsTrue(GlassTokens.LightFor(GlassLook.Light, false, false, RoomLight.Dim));
        }

        [Test]
        public void CameraGlassHasFainterRowsAndPills()
        {
            GlassTokens t = NewTokens();
            try
            {
                GlassTokens.Look = GlassLook.Dark;
                RoomGlass.Set(Texture2D.blackTexture, Matrix4x4.identity, Color.white);
                Assert.AreEqual(t.rowCamera.tint, t.Layer(GlassStyle.Row).tint);
                Assert.AreEqual(t.pillCamera.tint, t.Layer(GlassStyle.Pill).tint);
                Assert.Less(t.rowCamera.tint.a, t.row.tint.a);
                Assert.Less(t.pillCamera.tint.a, t.pill.tint.a);
            }
            finally
            {
                RoomGlass.Off();
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void ChangingTheLookRedrawsOnlyOnARealChange()
        {
            int calls = 0;
            void Count() => calls++;
            GlassTokens.Look = GlassLook.Dark;
            GlassTokens.RoomChanged += Count;
            try
            {
                GlassTokens.Look = GlassLook.Light;
                GlassTokens.Look = GlassLook.Light;
                Assert.AreEqual(1, calls);
            }
            finally
            {
                GlassTokens.RoomChanged -= Count;
                GlassTokens.Look = GlassLook.Dark;
            }
        }

        [Test]
        public void RoomChangedFiresOnlyOnARealChange()
        {
            int calls = 0;
            void Count() => calls++;
            GlassTokens.RoomChanged += Count;
            try
            {
                GlassTokens.Room = RoomLight.Bright;   // already Bright
                Assert.AreEqual(0, calls);
                GlassTokens.Room = RoomLight.Dim;
                GlassTokens.Room = RoomLight.Dim;
                Assert.AreEqual(1, calls);
            }
            finally
            {
                GlassTokens.RoomChanged -= Count;
                GlassTokens.Room = RoomLight.Bright;
            }
        }

        [Test]
        public void NoRainbowEdgeSinceV3()
        {
            GlassTokens t = NewTokens();
            Assert.AreEqual(0f, t.chromaStrength);
            Object.DestroyImmediate(t);
        }

        [Test]
        public void RadiusClampedToTheShorterHalf()
        {
            Assert.AreEqual(0.05f, GlassShape.ClampRadius(0.2f, new Vector2(0.3f, 0.05f)), 1e-6f);
            Assert.AreEqual(0.02f, GlassShape.ClampRadius(0.02f, new Vector2(0.3f, 0.05f)), 1e-6f);
            Assert.AreEqual(0f, GlassShape.ClampRadius(-1f, new Vector2(0.3f, 0.05f)), 1e-6f);
        }

        // ------------------------------------------------------------------
        // GlassTokens
        // ------------------------------------------------------------------

        private static GlassTokens NewTokens() => ScriptableObject.CreateInstance<GlassTokens>();

        [Test]
        public void TextColoursAreTheDesignHexes()
        {
            GlassTokens t = NewTokens();
            Assert.AreEqual("F4F6F8", ColorUtility.ToHtmlStringRGB(t.textPrimary));
            Assert.AreEqual("D3D9E0", ColorUtility.ToHtmlStringRGB(t.textSecondary));
            Object.DestroyImmediate(t);
        }

        [Test]
        public void OutcomeColoursAreOutcomeTintsOwn()
        {
            GlassTokens t = NewTokens();
            Assert.AreEqual(OutcomeTint.Hit, t.Hit);
            Assert.AreEqual(OutcomeTint.Missed, t.Missed);
            Assert.AreEqual(OutcomeTint.Wrong, t.Wrong);
            Object.DestroyImmediate(t);
        }

        [Test]
        public void PanelIsTranslucentAndDarkEnoughForLightText()
        {
            GlassTokens t = NewTokens();
            Assert.Greater(t.panel.tint.a, 0.3f, "light text must stay readable over a bright window");
            Assert.Less(t.panel.tint.a, 0.9f, "it is glass: the room shows through");
            Assert.Less(t.panel.tint.grayscale, 0.3f);
            Object.DestroyImmediate(t);
        }

        [Test]
        public void NestedLayersAreLighterAndSmaller()
        {
            GlassTokens t = NewTokens();
            Assert.Less(t.row.cornerRadius, t.panel.cornerRadius, "concentric curves");
            Assert.Less(t.row.bevelWidth, t.panel.bevelWidth);
            Assert.Less(t.row.tint.a, t.panel.tint.a, "a row is a lighter frost on the panel");
            Assert.AreEqual(t.row.cornerRadius, t.Layer(GlassStyle.Row).cornerRadius);
            Assert.AreEqual(t.pill.tint, t.Layer(GlassStyle.Pill).tint);
            Assert.AreEqual(t.panel.tint, t.Layer(GlassStyle.Panel).tint);
            Object.DestroyImmediate(t);
        }

        [Test]
        public void HairlineIsBrightAndThin()
        {
            GlassTokens t = NewTokens();
            Assert.Greater(t.hairlineColor.grayscale, 0.9f);
            Assert.Less(t.hairlineWidth, 0.002f);
            Object.DestroyImmediate(t);
        }

        // ------------------------------------------------------------------
        // Radii
        // ------------------------------------------------------------------

        [Test]
        public void APillIsAlwaysFullyRound()
        {
            Assert.AreEqual(0.014f, GlassShape.RadiusFor(GlassStyle.Pill, 0f, new Vector2(0.06f, 0.014f)), 1e-6f);
            Assert.AreEqual(0.02f, GlassShape.RadiusFor(GlassStyle.Panel, 0.02f, new Vector2(0.2f, 0.1f)), 1e-6f);
            Assert.AreEqual(0.05f, GlassShape.RadiusFor(GlassStyle.Row, 0.2f, new Vector2(0.2f, 0.05f)), 1e-6f);
        }

        [Test]
        public void ConcentricRadiusIsParentMinusInset()
        {
            Assert.AreEqual(0.016f, GlassShape.Concentric(0.028f, 0.012f), 1e-6f);
            Assert.AreEqual(0.004f, GlassShape.Concentric(0.010f, 0.020f), 1e-6f, "never below the minimum");
        }

        [Test]
        public void HexParsesAndFlagsTypos()
        {
            Assert.AreEqual("3DDC97", ColorUtility.ToHtmlStringRGB(GlassTokens.Hex("#3DDC97")));
            Assert.AreEqual(Color.magenta, GlassTokens.Hex("#nothex"));
        }
    }
}
