using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// The resume count's glass (overhaul picture 12, approved 2026-12-02):
    /// a glass circle with the digit and its three dots as one group, "Get
    /// ready" under it. A metronome count-in longer than three beats starts
    /// with a row of dots that fill one per click (round 15, Ryan's design),
    /// then 3, 2, 1, each with one more of the three dots filled.
    ///
    /// Only builds and fills; ResumeCountdownView runs it, and the overhaul
    /// preview builds this same view. Millimetres as in the picture, which
    /// was drawn 0.55 m away; the headset's copy floats further off and is
    /// scaled up to look the same size.
    /// </summary>
    public sealed class CountdownView
    {
        public const float Circle = 96f, DistanceDrawn = 0.55f;
        private const float DigitSize = 52f, DigitY = 8f, SmallDot = 7f, SmallPitch = 14f, SmallY = -24f;
        private const float RowWidth = 70f, BigDot = 11f;
        private static readonly Color Filled = new Color(1f, 1f, 1f, 0.9f), Empty = new Color(1f, 1f, 1f, 0.30f);

        private readonly GlassBuilder _g;
        private readonly RectTransform _canvas;
        private readonly TextMeshProUGUI _digit;
        private readonly List<GlassPanel> _dots = new List<GlassPanel>();

        public CountdownView(GlassBuilder g, RectTransform canvas)
        {
            _g = g;
            _canvas = canvas;
            g.Glass(canvas, GlassStyle.Pill, Vector2.zero, new Vector2(Circle, Circle), 2f, order: 0, name: "Circle");
            _digit = g.Label(canvas, "", DigitSize, g.Primary, new Vector2(0f, DigitY), GlassAnchor.Centre, Circle);
            g.Digits(_digit);
            g.Label(canvas, "Get ready", 14f, g.Secondary, new Vector2(0f, -66f), GlassAnchor.Centre, 160f);
        }

        /// <summary>A digit (3, 2, 1) with its three dots, <c>3 - number</c>
        /// of them filled; or with <paramref name="number"/> 0, a row of
        /// <paramref name="dots"/> beats with <paramref name="filled"/> filled.</summary>
        public void Show(int number, int dots, int filled)
        {
            bool digit = number > 0;
            _digit.text = digit ? $"<b>{number}</b>" : "";
            int count = digit ? 3 : Mathf.Max(0, dots);
            int lit = digit ? 3 - number : filled;
            // The digit's dots sit under it; a row on its own sits in the middle.
            float size = digit ? SmallDot : Mathf.Min(BigDot, RowWidth / (1.5f * count - 0.5f));
            float pitch = digit ? SmallPitch : size * 1.5f, y = digit ? SmallY : 0f;

            while (_dots.Count < count)
                _dots.Add(_g.Glass(_canvas, GlassStyle.Pill, Vector2.zero, new Vector2(SmallDot, SmallDot), 1f, Empty, true,
                                   order: 3, name: "Dot"));
            for (int i = 0; i < _dots.Count; i++)
            {
                GlassPanel dot = _dots[i];
                bool used = i < count;
                dot.gameObject.SetActive(used);
                if (!used) continue;
                var rt = (RectTransform)dot.transform;
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * pitch, y);
                rt.localScale = Vector3.one;
                dot.SetTint(i < lit ? Filled : Empty);
            }
        }

        /// <summary>The dot that just filled grows with its click.</summary>
        public void Pulse(int index, float scale)
        {
            if (index >= 0 && index < _dots.Count) _dots[index].transform.localScale = Vector3.one * scale;
        }
    }
}
