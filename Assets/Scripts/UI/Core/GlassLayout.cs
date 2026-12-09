using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>Where a label hangs from its point: the top corners for
    /// titles, the middle of a line for everything else.</summary>
    public enum GlassAnchor { TopLeft, Top, TopRight, Left, Centre, Right }

    /// <summary>
    /// The layout maths behind the overhaul's building blocks (GlassBuilder):
    /// draw order, text pivots, baselines, tab segments and the switch knob,
    /// in canvas millimetres. Pure, so the tests can check it matches the
    /// approved preview pictures.
    /// </summary>
    public static class GlassLayout
    {
        public const float SwitchW = 46f, SwitchH = 26f, KnobSize = 22f;

        /// <summary>The preview's draw order for a layer (panel 0, row 1,
        /// pill 2, controls 3-9) minus 10: all glass draws before the canvas
        /// text (order 0), and a pill off to the side of its panel is never
        /// dimmed by it.</summary>
        public static int SortingOrder(GlassStyle style, int previewOrder = -1) =>
            (previewOrder >= 0 ? previewOrder : style == GlassStyle.Panel ? 0 : style == GlassStyle.Row ? 1 : 2) - 10;

        /// <summary>The label's pivot: its point is a top corner or the middle
        /// of the line.</summary>
        public static Vector2 Pivot(GlassAnchor anchor) => anchor switch
        {
            GlassAnchor.TopLeft => new Vector2(0f, 1f),
            GlassAnchor.Top => new Vector2(0.5f, 1f),
            GlassAnchor.TopRight => new Vector2(1f, 1f),
            GlassAnchor.Left => new Vector2(0f, 0.5f),
            GlassAnchor.Right => new Vector2(1f, 0.5f),
            _ => new Vector2(0.5f, 0.5f),
        };

        /// <summary>The y to give a line-centred label of <paramref name="size"/>
        /// so its baseline lands on <paramref name="baselineY"/>, from the
        /// font's ascent, descent and point size: lines up texts of different
        /// sizes in one row.</summary>
        public static float OnBaseline(float baselineY, float size, float ascent, float descent, float pointSize) =>
            pointSize <= 0f ? baselineY : baselineY + (ascent + descent) * 0.5f / pointSize * size;

        /// <summary>The x centre of segment <paramref name="i"/> of
        /// <paramref name="count"/> in a bar <paramref name="width"/> wide,
        /// centred at <paramref name="centreX"/>, 4 mm inside each end.</summary>
        public static float SegmentCentre(float centreX, float width, int count, int i)
        {
            float cell = (width - 8f) / count;
            return centreX - width * 0.5f + 4f + cell * (i + 0.5f);
        }

        /// <summary>A segment's width in that bar.</summary>
        public static float SegmentWidth(float width, int count) => (width - 8f) / count;

        /// <summary>Where the switch's knob sits from the track's centre, mm.</summary>
        public static float KnobOffset(bool on) => on ? 10f : -10f;
    }
}
