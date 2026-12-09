using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// Readability idea A (2026-12-06): a soft dark patch behind each block of
    /// light text on a panel, so the glass itself can stay as clear as 9:41.
    /// Lines that sit close together share one patch, so a block of text gets
    /// one calm shape instead of a stripe per line, and patches never stack
    /// into darker spots. GlassScrim.shader draws them, only as dark as the
    /// room behind needs.
    ///
    /// Built on demand (<see cref="Rebuild"/>), in the panel's own units (mm).
    /// </summary>
    public sealed class TextShade : MonoBehaviour
    {
        /// <summary>Room around the text, and the soft edge past that (mm).</summary>
        public const float PadX = 8f, PadY = 6f, Feather = 22f, Radius = 18f;
        /// <summary>Text closer than this shares one patch (mm). Small patches
        /// looked like dirty boxes on a white wall (round 8 previews): a big
        /// soft one per group reads as smoked glass with a clear rim.</summary>
        public const float Join = 44f;

        private MeshFilter _filter;
        private readonly List<Rect> _rects = new List<Rect>();
        private readonly List<Rect> _pills = new List<Rect>();
        private readonly HashSet<GlassPanel> _seenPills = new HashSet<GlassPanel>();

        public static TextShade Add(Transform panel, Material material, int sortingOrder)
        {
            var go = new GameObject("TextShade");
            go.transform.SetParent(panel, false);
            var shade = go.AddComponent<TextShade>();
            shade._filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return shade;
        }

        /// <summary>Gathers the light text under the panel and redraws the patches.</summary>
        public void Rebuild()
        {
            Transform plane = transform.parent;
            _rects.Clear();
            _pills.Clear();
            _seenPills.Clear();
            var pills = new List<(GlassPanel Panel, Rect Rect)>();
            foreach (GlassPanel g in plane.GetComponentsInChildren<GlassPanel>())
                if (g.transform != plane && g.Style == GlassStyle.Pill && g.isActiveAndEnabled)
                    pills.Add((g, PlaneRect(plane, (RectTransform)g.transform)));
            foreach (TMP_Text text in plane.GetComponentsInChildren<TMP_Text>())
            {
                if (!text.isActiveAndEnabled || string.IsNullOrEmpty(text.text)) continue;
                if (Luma(text.color) < 0.5f) continue;   // dark text on a light pill needs no shade
                // Folded away (More info behind the card) or faded out.
                if (text is TextMeshProUGUI ui && ui.canvasRenderer.GetInheritedAlpha() < 0.05f) continue;
                Bounds b = text.textBounds;
                if (b.size.x <= 0f || b.size.y <= 0f) continue;
                // Text on a pill (a button, the countdown circle): shade the
                // pill's own shape, not a smudge or box (round 8 previews).
                Vector2 middle = plane.InverseTransformPoint(text.transform.TransformPoint(b.center));
                int on = pills.FindIndex(p => p.Rect.Contains(middle));
                if (on >= 0)
                {
                    if (_seenPills.Add(pills[on].Panel)) _pills.Add(pills[on].Rect);
                    continue;
                }
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i < 2 ? b.min.y : b.max.y, 0f);
                    Vector3 p = plane.InverseTransformPoint(text.transform.TransformPoint(corner));
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                _rects.Add(Rect.MinMaxRect(min.x - PadX, min.y - PadY, max.x + PadX, max.y + PadY));
            }
            List<Rect> blocks = TextBlocks.Merge(_rects, Join);
            _filter.sharedMesh = BuildMesh(_filter.sharedMesh, blocks, _pills);
        }

        private static Rect PlaneRect(Transform plane, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (Vector3 c in corners)
            {
                Vector2 p = plane.InverseTransformPoint(c);
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Mesh BuildMesh(Mesh mesh, List<Rect> blocks, List<Rect> pills)
        {
            if (mesh == null) mesh = new Mesh { name = "TextShade" };
            mesh.Clear();
            var verts = new List<Vector3>();
            var offset = new List<Vector2>();
            var half = new List<Vector2>();
            var shape = new List<Vector2>();
            var tris = new List<int>();
            for (int n = 0; n < blocks.Count + pills.Count; n++)
            {
                bool isPill = n >= blocks.Count;
                Rect r = isPill ? pills[n - blocks.Count] : blocks[n];
                float feather = isPill ? 1.5f : Feather;
                Vector2 c = r.center, h = r.size * 0.5f, grow = h + Vector2.one * feather;
                float radius = isPill ? Mathf.Min(h.x, h.y) : Radius;
                int start = verts.Count;
                for (int i = 0; i < 4; i++)
                {
                    var o = new Vector2(i == 0 || i == 3 ? -grow.x : grow.x, i < 2 ? -grow.y : grow.y);
                    // A hair behind the text and in front of the glass.
                    verts.Add(new Vector3(c.x + o.x, c.y + o.y, 0.3f));
                    offset.Add(o);
                    half.Add(h);
                    shape.Add(new Vector2(feather, radius));
                }
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, offset);
            mesh.SetUVs(1, half);
            mesh.SetUVs(2, shape);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
