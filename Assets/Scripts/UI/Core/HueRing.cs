using System;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// The maths behind the colour ring (#10, picture 08e): where a pointer
    /// on the ring points, where the knob goes, and the ring and round
    /// pictures themselves, drawn into small textures in code. No new shader,
    /// so nothing can be stripped from the build. Angles are degrees, 0 at
    /// the top, going round like a clock; positions are canvas mm from the
    /// ring's centre.
    /// </summary>
    public static class HueRing
    {
        /// <summary>The hue a point on the ring picks.</summary>
        public static float HueAt(Vector2 local) =>
            Mathf.Repeat(Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg, 360f);

        /// <summary>Where the knob sits for <paramref name="hue"/> on a ring
        /// of <paramref name="radius"/>.</summary>
        public static Vector2 KnobAt(float hue, float radius)
        {
            float a = hue * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
        }

        /// <summary>A pointer this close to the centre (mm) has no clear
        /// direction: it changes nothing.</summary>
        public const float DeadCentreMm = 12f;

        public static bool Steers(Vector2 local) => local.magnitude >= DeadCentreMm;

        /// <summary>How much of a pixel <paramref name="distance"/> pixels
        /// from an edge is inside it: smooth over one pixel, so edges don't
        /// look jagged.</summary>
        public static float Coverage(float insideBy) => Mathf.Clamp01(insideBy + 0.5f);

        /// <summary>A band of colour <paramref name="size"/> pixels square:
        /// the ring between <paramref name="inner"/> and <paramref name="outer"/>
        /// (fractions of the half size), each pixel coloured by its hue.</summary>
        public static Color32[] RingPixels(int size, float outer, float inner, Func<float, Color> colourAt)
        {
            var pixels = new Color32[size * size];
            float half = size * 0.5f, ro = outer * half, ri = inner * half;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Texture rows run bottom to top.
                var p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float r = p.magnitude;
                float a = Mathf.Min(Coverage(ro - r), Coverage(r - ri));
                Color c = a > 0f ? colourAt(HueAt(p)) : Color.clear;
                c.a = a;
                pixels[y * size + x] = c;
            }
            return pixels;
        }

        /// <summary>A white disc with soft edges, tinted in the UI to make
        /// the knob and the small dots.</summary>
        public static Color32[] DiscPixels(int size)
        {
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Coverage(half - 1f - r));
            }
            return pixels;
        }
    }
}
