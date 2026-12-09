using System.Collections.Generic;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>The maths behind TextShade (readability idea A, 2026-12-06):
    /// which lines of text share one soft patch.</summary>
    public static class TextBlocks
    {
        /// <summary>Joins rectangles closer than <paramref name="gap"/> into
        /// their bounding box, again and again until none are that close, so
        /// soft edges never overlap.</summary>
        public static List<Rect> Merge(IList<Rect> rects, float gap)
        {
            var list = new List<Rect>(rects);
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < list.Count && !merged; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        Rect a = list[i], b = list[j];
                        bool near = a.xMin - gap < b.xMax && b.xMin - gap < a.xMax
                                 && a.yMin - gap < b.yMax && b.yMin - gap < a.yMax;
                        if (!near) continue;
                        list[i] = Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                                                  Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
                        list.RemoveAt(j);
                        merged = true;
                        break;
                    }
            }
            return list;
        }
    }
}
