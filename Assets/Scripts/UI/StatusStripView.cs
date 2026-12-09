using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// The status strip's glass (overhaul pictures 01 and 02, approved
    /// 2026-12-02): a row of cells while playing, each a big value on one
    /// baseline over a small label, with thin lines between; under them, in
    /// the same glass behind a divider, any message (a setup step, the keys'
    /// numbers, a wrong note, a loop's pass). Only messages while setting up.
    /// It grows sideways only when a message needs the room, and upward from
    /// its bottom edge, away from the keys. Only builds and fills;
    /// StatusStrip decides what it says, and the overhaul preview builds
    /// this same view. Canvas millimetres from the centre.
    /// </summary>
    public sealed class StatusStripView
    {
        public const float Cell = 104f, RowH = 62f, Side = 8f, MessagePad = 20f, MaxW = 470f, MinW = 160f;
        private const float ValueSize = 28f, WordSize = 20f, LabelSize = 11.5f, MessageSize = 14.5f;

        private readonly GlassBuilder _g;
        private readonly RectTransform _canvas;
        private readonly TextMeshProUGUI[] _values = new TextMeshProUGUI[4], _labels = new TextMeshProUGUI[4];
        private readonly GlassPanel[] _lines = new GlassPanel[4];
        private readonly TextMeshProUGUI _message;
        private readonly GlassPanel _divider;

        public StatusStripView(GlassBuilder g, RectTransform canvas)
        {
            _g = g;
            _canvas = canvas;
            for (int i = 0; i < 4; i++)
            {
                _values[i] = g.Label(canvas, "", ValueSize, g.Primary, Vector2.zero, GlassAnchor.Centre, Cell);
                _labels[i] = g.Label(canvas, "", LabelSize, g.Secondary, Vector2.zero, GlassAnchor.Centre, Cell);
                if (i > 0) _lines[i] = g.Hairline(canvas, Vector2.zero, new Vector2(1f, 34f));
            }
            _message = g.Label(canvas, "", MessageSize, g.Primary, Vector2.zero, GlassAnchor.Top, MaxW - MessagePad * 2f, 40f);
            _message.richText = true;
            _divider = g.Hairline(canvas, Vector2.zero, new Vector2(100f, 0.8f), GlassBuilder.ListDivider);
        }

        /// <summary>Fills and sizes the strip. False when there is nothing to show.</summary>
        public bool Show(IReadOnlyList<StripCell> cells, string message)
        {
            int n = cells != null ? Mathf.Min(cells.Count, 4) : 0;
            bool hasMessage = !string.IsNullOrEmpty(message);
            if (n == 0 && !hasMessage) return false;

            float cellsW = n > 0 ? Cell * n + Side * 2f : 0f;
            float w = Mathf.Max(cellsW, MinW);
            float messageH = 0f;
            if (hasMessage)
            {
                // As wide as the message wants, up to the cap; past that it wraps.
                float wants = _message.GetPreferredValues(message).x + MessagePad * 2f;
                w = Mathf.Clamp(Mathf.Max(w, wants), MinW, Mathf.Max(MaxW, cellsW));
                messageH = _message.GetPreferredValues(message, w - MessagePad * 2f, 0f).y;
            }
            float h = (n > 0 ? RowH : 0f) + (hasMessage ? (n > 0 ? 12f : 16f) + messageH + 16f : 0f);
            // Whole millimetres: the glass only rebuilds on a real change.
            _canvas.sizeDelta = new Vector2(Mathf.Ceil(w), Mathf.Ceil(h));
            float top = Mathf.Ceil(h) * 0.5f, rowY = top - RowH * 0.5f;

            for (int i = 0; i < 4; i++)
            {
                bool on = i < n;
                _values[i].gameObject.SetActive(on);
                _labels[i].gameObject.SetActive(on);
                if (_lines[i] != null) _lines[i].gameObject.SetActive(on);
                if (!on) continue;
                float cx = -cellsW * 0.5f + Side + Cell * (i + 0.5f);
                float size = cells[i].Word ? WordSize : ValueSize;
                // Every value sits on one baseline, whatever its size.
                _values[i].fontSize = size;
                _values[i].text = $"<b>{cells[i].Value}</b>";
                Place(_values[i].transform, new Vector2(cx, _g.OnBaseline(rowY - 2f, size)));
                _labels[i].text = cells[i].Label;
                Place(_labels[i].transform, new Vector2(cx, rowY - 17f));
                if (_lines[i] != null) Place(_lines[i].transform, new Vector2(cx - Cell * 0.5f, rowY));
            }

            _message.gameObject.SetActive(hasMessage);
            _divider.gameObject.SetActive(hasMessage && n > 0);
            if (hasMessage)
            {
                float messageTop = n > 0 ? top - RowH - 12f : top - 16f;
                _message.text = message;
                ((RectTransform)_message.transform).sizeDelta = new Vector2(w - MessagePad * 2f, messageH + 4f);
                Place(_message.transform, new Vector2(0f, messageTop));
                if (n > 0)
                {
                    ((RectTransform)_divider.transform).sizeDelta = new Vector2(w - MessagePad * 2f, 0.8f);
                    Place(_divider.transform, new Vector2(0f, top - RowH));
                }
            }
            return true;
        }

        private static void Place(Transform t, Vector2 at) => ((RectTransform)t).anchoredPosition = at;
    }
}
