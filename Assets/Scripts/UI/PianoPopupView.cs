using System;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// The piano popup's glass (#44; overhaul picture 10, approved
    /// 2026-12-02), in picture 27's shape: one big icon, one headline, one
    /// line, one button. The icon is a few keys with a USB tag, red while the
    /// piano is missing and green once it is back. The text column and the
    /// button share a left edge; the popup grows to fit the words.
    /// Only builds and fills: PianoConnectionPanel decides what it says, and
    /// the overhaul preview builds this same view. Canvas millimetres.
    /// </summary>
    public sealed class PianoPopupView
    {
        public const float W = 520f, MinH = 190f;
        private const float Pad = 24f, Icon = 132f, ButtonH = 46f, ButtonMinW = 200f, LabelSize = 16f;
        private const float TextX = -W * 0.5f + Pad + Icon + 24f, TextW = W * 0.5f - Pad - TextX;
        private static readonly Color Missing = new Color(1f, 0.42f, 0.36f, 0.85f), Back = new Color(0.24f, 0.86f, 0.59f, 0.85f);

        public event Action Pressed;

        private readonly RectTransform _canvas;
        private readonly RectTransform _icon;
        private readonly GlassPanel _tag;
        private readonly TextMeshProUGUI _title, _detail, _buttonLabel;
        private readonly GlassButton _button;

        public GlassButton Button => _button;

        public PianoPopupView(GlassBuilder g, RectTransform canvas)
        {
            _canvas = canvas;
            float ix = -W * 0.5f + Pad + Icon * 0.5f;
            _icon = (RectTransform)g.Glass(canvas, GlassStyle.Pill, new Vector2(ix, 0f), new Vector2(Icon, Icon), 1.4f, order: 1, name: "Icon").transform;
            g.MiniKeys(_icon, new Vector2(0f, 8f), 92f, null, null, 0.55f);
            _tag = g.Glass(_icon, GlassStyle.Pill, new Vector2(0f, -34f), new Vector2(46f, 22f), 1f, Missing, order: 7, name: "UsbTag");
            g.Label(_tag.transform, "<b>USB</b>", 11f, g.Primary, Vector2.zero, GlassAnchor.Centre, 46f);

            _title = g.Label(canvas, "", 21f, g.Primary, Vector2.zero, GlassAnchor.TopLeft, TextW);
            _detail = g.Label(canvas, "", 15f, g.Secondary, Vector2.zero, GlassAnchor.TopLeft, TextW - 16f, 60f);
            _button = g.Button(canvas, Vector2.zero, new Vector2(ButtonMinW, ButtonH), "", () => Pressed?.Invoke(),
                               out _buttonLabel, true, LabelSize);
        }

        /// <param name="back">The piano is plugged in again: a green tag.</param>
        public void Show(string title, string detail, string button, bool back)
        {
            _title.text = $"<b>{title}</b>";
            _detail.text = detail;
            float detailH = _detail.GetPreferredValues(detail, TextW - 16f, 0f).y;
            float h = Mathf.Max(MinH, Mathf.Ceil(Pad + 32f + detailH + 16f + ButtonH + Pad));
            _canvas.sizeDelta = new Vector2(W, h);
            float top = h * 0.5f - Pad;

            Place(_title.transform, new Vector2(TextX, top + 2f));
            ((RectTransform)_detail.transform).sizeDelta = new Vector2(TextW - 16f, detailH + 4f);
            Place(_detail.transform, new Vector2(TextX, top - 32f));

            _buttonLabel.text = $"<b>{button}</b>";
            // The long "Continue without piano (not recommended)" keeps its
            // words: a smaller size, just enough to fit the column.
            _buttonLabel.fontSize = LabelSize;
            float wants = _buttonLabel.GetPreferredValues(_buttonLabel.text).x;
            if (wants + 24f > TextW) _buttonLabel.fontSize = LabelSize * (TextW - 24f) / wants;
            float bw = Mathf.Clamp(Mathf.Ceil(Mathf.Min(wants, TextW) + 40f), ButtonMinW, TextW);
            var rt = (RectTransform)_button.transform;
            rt.sizeDelta = new Vector2(bw, ButtonH);
            Place(rt, new Vector2(TextX + bw * 0.5f, -h * 0.5f + Pad + ButtonH * 0.5f));
            ((RectTransform)_buttonLabel.transform).sizeDelta = new Vector2(bw, 16f * 1.6f);

            _tag.SetTint(back ? Back : Missing);
        }

        private static void Place(Transform t, Vector2 at) => ((RectTransform)t).anchoredPosition = at;
    }
}
