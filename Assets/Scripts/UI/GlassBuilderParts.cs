using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PianoGlass.UI
{
    /// <summary>
    /// The overhaul's building blocks (approved round 2b, 2026-12-02): the
    /// same parts, names and millimetre numbers as the preview tool
    /// (Assets/Editor/OverhaulPreview.cs), so a screen's layout moves from an
    /// approved picture to the app almost line for line. Each part is real:
    /// pressable with a poke or the controller ray. The maths is in
    /// GlassLayout (UI.Core), where the tests can reach it.
    /// </summary>
    public sealed partial class GlassBuilder
    {
        public const float Mm = 0.001f;

        /// <summary>Picked parts and lit buttons (picture 03).</summary>
        public static readonly Color LitFill = new Color(0.92f, 0.94f, 0.97f, 0.28f);
        public static readonly Color ToggleOn = new Color(0.24f, 0.86f, 0.59f, 0.85f);
        public static readonly Color Knob = new Color(0.97f, 0.98f, 1f, 0.95f);
        public static readonly Color Divider = new Color(1f, 1f, 1f, 0.22f);
        public static readonly Color ListDivider = new Color(1f, 1f, 1f, 0.18f);

        /// <summary>A panel of its own: a hidden world-space canvas
        /// <paramref name="size"/> mm, its glass exactly that size (the old
        /// Canvas() adds 12 mm all round, which the new layouts' padding
        /// already counts).</summary>
        public RectTransform Panel(Transform parent, string name, Vector2 size)
        {
            RectTransform rt = Canvas(parent, name, size);
            var glass = rt.GetComponent<GlassPanel>();
            glass.Init(GlassMaterial, Tokens, GlassStyle.Panel, Vector2.zero, 2f * Mm);
            glass.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel));
            return rt;
        }

        /// <summary>A new-style button usable or locked, and lit when on: the
        /// pill layer's tint at rest, LitFill and a bold label on. A locked
        /// button fades its label (a grey fill alone barely shows on glass),
        /// and keeps a faint light if it is on, so a locked metronome still
        /// reads as on.</summary>
        public void SetPill(GlassButton button, bool usable, bool on = false)
        {
            button.Button.interactable = usable;
            Color lit = LitFill;
            if (!usable) lit.a *= 0.5f;
            button.SetFill(on ? lit : usable ? PillFill : GreyedFill);
            SetLabel(button, usable, on);
        }

        /// <summary>A button's label: faded while it can't be pressed, bold when on.</summary>
        public static void SetLabel(GlassButton button, bool usable, bool bold)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return;
            Color c = label.color;
            c.a = usable ? 1f : LockedTextAlpha;
            label.color = c;
            label.fontStyle = bold ? label.fontStyle | FontStyles.Bold : label.fontStyle & ~FontStyles.Bold;
        }

        /// <summary>How much of a locked button's label shows.</summary>
        public const float LockedTextAlpha = 0.35f;

        /// <summary>One glass surface, centred at <paramref name="centre"/>
        /// (mm), <paramref name="depthMm"/> behind the canvas.</summary>
        public GlassPanel Glass(Transform parent, GlassStyle style, Vector2 centre, Vector2 size, float depthMm,
                                Color? tint = null, bool plain = false, int order = -1, float radiusMm = -1f,
                                string name = null)
        {
            GlassPanel glass = Glass(parent, name ?? $"Glass_{style}", style, centre, size, depthMm * Mm,
                                     GlassLayout.SortingOrder(style, order));
            if (tint.HasValue) glass.SetTint(tint);
            if (plain) glass.SetPlain(true);
            if (radiusMm >= 0f) glass.SetRadius(radiusMm * Mm);
            return glass;
        }

        /// <summary>A line of text. Centred anchors centre on the font's
        /// line, not on the letters, so every label in a row shares a baseline.</summary>
        public TextMeshProUGUI Label(Transform parent, string text, float size, Color colour, Vector2 at,
                                     GlassAnchor anchor, float width, float wrapHeight = 0f)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = GlassLayout.Pivot(anchor);
            rt.sizeDelta = new Vector2(width, wrapHeight > 0f ? wrapHeight : size * 1.6f);
            rt.anchoredPosition = at;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            if (TextMaterial != null) t.fontSharedMaterial = TextMaterial;
            t.text = text;
            t.fontSize = size;
            t.color = colour;
            t.alignment = Alignment(anchor);
            t.textWrappingMode = wrapHeight > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = wrapHeight > 0f ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>The alignment for an anchor. Centred ones use the line's
        /// middle, never Midline: Midline centres on each string's own
        /// letters, so labels with and without a g sat at different heights.</summary>
        public static TextAlignmentOptions Alignment(GlassAnchor anchor) => anchor switch
        {
            GlassAnchor.TopLeft => TextAlignmentOptions.TopLeft,
            GlassAnchor.Top => TextAlignmentOptions.Top,
            GlassAnchor.TopRight => TextAlignmentOptions.TopRight,
            GlassAnchor.Left => TextAlignmentOptions.Left,
            GlassAnchor.Right => TextAlignmentOptions.Right,
            _ => TextAlignmentOptions.Center,
        };

        /// <summary>The y to give a centred label of <paramref name="size"/> so
        /// its baseline lands on <paramref name="baselineY"/>: lines up texts of
        /// different sizes in one row.</summary>
        public float OnBaseline(float baselineY, float size) =>
            Font == null ? baselineY : GlassLayout.OnBaseline(baselineY, size, Font.faceInfo.ascentLine,
                                                              Font.faceInfo.descentLine, Font.faceInfo.pointSize);

        /// <summary>A pill button. <paramref name="prominent"/> lights it (the
        /// main action); <paramref name="free"/> is a button on its own, off
        /// any panel, which takes the panel's glass so it still reads on a
        /// white wall.</summary>
        public GlassButton Button(Transform parent, Vector2 centre, Vector2 size, string label, Action onClick,
                                  out TextMeshProUGUI labelText, bool prominent = false, float fontSize = 17f,
                                  int order = 2, bool free = false)
        {
            GlassPanel glass;
            Color fill;
            if (free)
            {
                Color body = Tokens != null ? Tokens.Layer(GlassStyle.Panel).tint : new Color(0.12f, 0.13f, 0.15f, 0.76f);
                if (prominent) body = new Color(0.30f, 0.32f, 0.36f, Mathf.Max(body.a, 0.80f));
                glass = Glass(parent, GlassStyle.Panel, centre, size, 1f, body, order: 0, radiusMm: size.y * 0.5f, name: label);
                fill = body;
            }
            else
            {
                fill = prominent ? LitFill : PillFill;
                glass = Glass(parent, GlassStyle.Pill, centre, size, 1f, fill, order: order, name: label);
            }
            labelText = Label(glass.transform, prominent ? $"<b>{label}</b>" : label, fontSize, Primary,
                              Vector2.zero, GlassAnchor.Centre, size.x);
            var button = glass.gameObject.AddComponent<Button>();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var glassButton = glass.gameObject.AddComponent<GlassButton>();
            glassButton.Init(fill);
            if (free) glassButton.FollowLayer(GlassStyle.Panel, prominent);
            return glassButton;
        }

        /// <summary>The pill layer's own tint: an ordinary button at rest.</summary>
        public Color PillFill => Tokens != null ? Tokens.pill.tint : ButtonFill;

        /// <summary>An iOS-style switch: a pill track, a white knob that sits
        /// at the right end when on.</summary>
        public sealed class Switch
        {
            public GlassButton Button;
            public RectTransform Knob;
            public bool On { get; private set; }
            private Color _offFill;

            public void Set(bool on)
            {
                On = on;
                Knob.anchoredPosition = new Vector2(GlassLayout.KnobOffset(on), 0f);
                Button.SetFill(on ? ToggleOn : _offFill);
            }

            internal void Init(Color offFill) => _offFill = offFill;
        }

        public Switch Toggle(Transform parent, Vector2 centre, bool on, Action<bool> changed)
        {
            var view = new Switch();
            GlassPanel track = Glass(parent, GlassStyle.Pill, centre, new Vector2(GlassLayout.SwitchW, GlassLayout.SwitchH), 1f,
                                    order: 3, name: "Switch");
            GlassPanel knob = Glass(track.transform, GlassStyle.Pill, Vector2.zero, new Vector2(GlassLayout.KnobSize, GlassLayout.KnobSize), 0.6f,
                                    Knob, order: 4, name: "Knob");
            view.Knob = (RectTransform)knob.transform;
            var button = track.gameObject.AddComponent<Button>();
            view.Button = track.gameObject.AddComponent<GlassButton>();
            view.Button.Init(PillFill);
            view.Init(PillFill);
            button.onClick.AddListener(() =>
            {
                view.Set(!view.On);
                changed?.Invoke(view.On);
            });
            view.Set(on);
            return view;
        }

        /// <summary>Picture 03's tab bar: pill segments in a pill, the picked
        /// one on its own lighter pill.</summary>
        public sealed class Segments
        {
            public GlassButton[] Buttons;
            public TextMeshProUGUI[] Labels;
            public GlassPanel Picked;
            public int Index { get; private set; } = -1;
            internal string[] Names;
            internal Color Primary, Secondary;
            internal float[] Centres;

            public void Set(int index)
            {
                Index = index;
                bool any = index >= 0 && index < Names.Length;
                Picked.gameObject.SetActive(any);
                if (any) ((RectTransform)Picked.transform).anchoredPosition =
                    new Vector2(Centres[index], ((RectTransform)Picked.transform).anchoredPosition.y);
                for (int i = 0; i < Names.Length; i++)
                {
                    Labels[i].text = i == index ? $"<b>{Names[i]}</b>" : Names[i];
                    Labels[i].color = i == index ? Primary : Secondary;
                }
            }
        }

        public Segments PillBar(Transform parent, Vector2 centre, Vector2 size, string[] labels, int picked,
                                Action<int> chosen, float fontSize = 15f)
        {
            Glass(parent, GlassStyle.Pill, centre, size, 1.4f, order: 2, name: "Bar");
            float cell = GlassLayout.SegmentWidth(size.x, labels.Length);
            var view = new Segments
            {
                Buttons = new GlassButton[labels.Length],
                Labels = new TextMeshProUGUI[labels.Length],
                Centres = new float[labels.Length],
                Names = labels,
                Primary = Primary,
                Secondary = Secondary,
            };
            view.Picked = Glass(parent, GlassStyle.Pill, new Vector2(centre.x, centre.y), new Vector2(cell, size.y - 8f), 1f,
                                LitFill, order: 3, name: "Picked");
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                view.Centres[i] = GlassLayout.SegmentCentre(centre.x, size.x, labels.Length, i);
                // An invisible hit area per segment, so a poke anywhere on it counts.
                GlassPanel hit = Glass(parent, GlassStyle.Pill, new Vector2(view.Centres[i], centre.y),
                                       new Vector2(cell, size.y - 8f), 1f, new Color(1f, 1f, 1f, 0f), plain: true,
                                       order: 3, name: labels[i]);
                view.Labels[i] = Label(hit.transform, labels[i], fontSize, Secondary, Vector2.zero, GlassAnchor.Centre, cell);
                var button = hit.gameObject.AddComponent<Button>();
                button.onClick.AddListener(() =>
                {
                    view.Set(index);
                    chosen?.Invoke(index);
                });
                view.Buttons[i] = hit.gameObject.AddComponent<GlassButton>();
                view.Buttons[i].Init(new Color(1f, 1f, 1f, 0f));
            }
            view.Set(picked);
            return view;
        }

        /// <summary>Picture 01's dotted slider: a track, step dots, a knob.
        /// One drag area over the whole track (round 18: each step was its
        /// own button, so the knob jumped, and the hovered step lit up as a
        /// fat shadow). The knob follows the finger, the ray or the mouse
        /// anywhere along it; the dots mark the old steps.</summary>
        public sealed class Steps
        {
            public RectTransform Knob;
            public RectTransform Track;
            public GameObject[] Dots;
            internal float Start, Pitch, Y;
            /// <summary>0 to steps - 1, anywhere in between.</summary>
            public float Value { get; private set; }

            public void Set(float value)
            {
                Value = Mathf.Clamp(value, 0f, Dots.Length - 1);
                Knob.anchoredPosition = new Vector2(Start + Value * Pitch, Y);
                // A dot under the knob would show through its glass.
                for (int i = 0; i < Dots.Length; i++) Dots[i].SetActive(Mathf.Abs(i - Value) * Pitch > 12f);
            }

            /// <summary>The value at a world point on the track.</summary>
            public float At(Vector3 world)
            {
                float x = ((RectTransform)Track.parent).InverseTransformPoint(world).x;
                return (x - Start) / Pitch;
            }
        }

        /// <param name="changed">Each move while dragging.</param>
        /// <param name="chosen">Let go: the value to keep.</param>
        public Steps Slider(Transform parent, Vector2 centre, float width, int steps, float value,
                            Action<float> changed, Action<float> chosen)
        {
            GlassPanel track = Glass(parent, GlassStyle.Pill, centre, new Vector2(width, 26f), 1f, order: 2, name: "Slider");
            var view = new Steps
            {
                Dots = new GameObject[steps],
                Start = centre.x - width * 0.5f + 13f,
                Pitch = (width - 26f) / (steps - 1),
                Y = centre.y,
            };
            for (int i = 0; i < steps; i++)
                view.Dots[i] = Glass(parent, GlassStyle.Pill, new Vector2(view.Start + i * view.Pitch, centre.y), new Vector2(5f, 5f), 0.8f,
                                     new Color(1f, 1f, 1f, 0.45f), plain: true, order: 3, name: "Dot").gameObject;

            // The drag area: the track plus a margin, so a finger a little
            // off it still catches it. A drag control never lights on hover.
            GlassPanel hit = Glass(parent, GlassStyle.Pill, centre, new Vector2(width + 16f, 40f), 1f,
                                   new Color(1f, 1f, 1f, 0f), plain: true, order: 3, name: "SliderHit");
            view.Track = (RectTransform)hit.transform;
            hit.gameObject.AddComponent<Button>();
            GlassButton drag = hit.gameObject.AddComponent<GlassButton>();
            drag.Init(new Color(1f, 1f, 1f, 0f));
            drag.Dragged = world =>
            {
                view.Set(view.At(world));
                changed?.Invoke(view.Value);
            };
            drag.DragEnded = () => chosen?.Invoke(view.Value);

            view.Knob = (RectTransform)Glass(parent, GlassStyle.Pill, centre, new Vector2(22f, 22f), 0.6f, Knob,
                                             order: 4, name: "Knob").transform;
            view.Set(value);
            return view;
        }

        /// <summary>A colour swatch; the picked one wears a ring.</summary>
        public GlassButton Swatch(Transform parent, Vector2 centre, float size, Color colour, bool picked,
                                  Action pressed, out GameObject ring)
        {
            ring = Glass(parent, GlassStyle.Pill, centre, new Vector2(size + 8f, size + 8f), 1.2f,
                         new Color(1f, 1f, 1f, 0.30f), order: 3, name: "Ring").gameObject;
            ring.SetActive(picked);
            colour.a = 0.95f;
            GlassPanel glass = Glass(parent, GlassStyle.Pill, centre, new Vector2(size, size), 0.8f, colour, order: 4, name: "Swatch");
            var button = glass.gameObject.AddComponent<Button>();
            if (pressed != null) button.onClick.AddListener(() => pressed());
            var glassButton = glass.gameObject.AddComponent<GlassButton>();
            glassButton.Init(colour);
            return glassButton;
        }

        /// <summary>A hairline between items: a tall thin size for a divider
        /// in a stat row, a wide thin one between list rows.</summary>
        public GlassPanel Hairline(Transform parent, Vector2 centre, Vector2 size, Color? colour = null) =>
            Glass(parent, GlassStyle.Pill, centre, size, 1f, colour ?? Divider, plain: true, order: 3, name: "Divider");

        /// <summary>Step dots: the current step a numbered circle, the rest dots.</summary>
        public void StepDots(Transform parent, Vector2 centre, int count, int current)
        {
            const float pitch = 26f;
            float x0 = centre.x - pitch * (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var c = new Vector2(x0 + i * pitch, centre.y);
                if (i == current)
                {
                    GlassPanel dot = Glass(parent, GlassStyle.Pill, c, new Vector2(22f, 22f), 1f,
                                           new Color(0.97f, 0.98f, 1f, 0.92f), order: 3, name: "Step");
                    TextMeshProUGUI n = Label(dot.transform, $"<b>{i + 1}</b>", 12.5f, new Color(0.10f, 0.11f, 0.13f),
                                              Vector2.zero, GlassAnchor.Centre, 22f);
                    if (Font != null && Font.material != null) n.fontSharedMaterial = Font.material; // no shadow on white
                }
                else
                    Glass(parent, GlassStyle.Pill, c, new Vector2(9f, 9f), 1f,
                          new Color(1f, 1f, 1f, i < current ? 0.8f : 0.32f), plain: true, order: 3, name: "Dot");
            }
        }

        /// <summary>A little keyboard (7 white keys, 5 black), the left and
        /// right halves optionally lit in the hand colours.</summary>
        public void MiniKeys(Transform parent, Vector2 c, float width, Color? leftTint, Color? rightTint, float dim = 1f)
        {
            float kw = width / 7f, kh = width * 0.6f;
            for (int i = 0; i < 7; i++)
            {
                Color? tint = i < 3 ? leftTint : i > 3 ? rightTint : null;
                Color col = tint ?? new Color(0.95f, 0.96f, 0.98f, 1f);
                col.a = 0.88f * dim;
                Glass(parent, GlassStyle.Row, new Vector2(c.x - width * 0.5f + kw * (i + 0.5f), c.y), new Vector2(kw - 2f, kh),
                      0.8f, col, plain: true, order: 5, radiusMm: 2.5f, name: "WhiteKey");
            }
            foreach (int i in new[] { 0, 1, 3, 4, 5 })
                Glass(parent, GlassStyle.Row, new Vector2(c.x - width * 0.5f + kw * (i + 1), c.y + kh * 0.19f),
                      new Vector2(kw * 0.58f, kh * 0.62f), 0.6f, new Color(0.07f, 0.08f, 0.10f, 0.92f * Mathf.Max(dim, 0.6f)),
                      plain: true, order: 6, radiusMm: 1.8f, name: "BlackKey");
        }
    }
}
