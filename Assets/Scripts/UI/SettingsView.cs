using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PianoGlass.Song;

namespace PianoGlass.UI
{
    public enum SettingsPage { Play, Keys, Look, Colour, Presets }

    /// <summary>What the Keys tab shows, filled by SettingsPanel.</summary>
    public struct KeysTabState
    {
        public string Text;
        public bool CanConfirm, MiddleUsable, MiddleOn, CanNudge;
    }

    /// <summary>
    /// Settings' glass (overhaul pictures 07, 07b, 08c and 08e, approved
    /// 2026-12-02): three tabs, Play, Keys and Look, and two pages Look
    /// opens, one colour's ring and the presets. One spacing rule
    /// everywhere: 20 mm padding, a section label 14 mm above its control,
    /// 26 mm from one control to the next label. Each page is as tall as its
    /// content and SettingsPanel keeps the top edge still, so the tabs never
    /// move under your finger.
    ///
    /// Only builds and fills; SettingsPanel says what a press does, and the
    /// overhaul preview builds this same view. Canvas millimetres from the
    /// centre of each page.
    /// </summary>
    public sealed class SettingsView
    {
        public const float W = 340f, Pad = 20f, LabelGap = 14f, SectionGap = 26f, RowH = 44f;
        public const float HeaderH = 98f, SubHeaderH = 62f, RingArea = 262f, RingRadius = 92f, RingBand = 22f;
        private const float Inner = W - Pad * 2f, Left = -W * 0.5f + Pad, Right = W * 0.5f - Pad;
        private const float Section = SectionGap + LabelGap;

        public static readonly string[] Tabs = { "Play", "Keys", "Look" };
        public static readonly string[] DisplayModes = { "All", "Faint", "Next notes", "Edges" };
        public static readonly string[] SlotNames = { "Left hand", "Right hand", "Correct", "Wrong", "Missed" };

        public static float PageHeight(SettingsPage page, bool dev) => page switch
        {
            SettingsPage.Play => HeaderH + Section + RowH * 4f + Section + 40f + Section + 26f + Pad,
            SettingsPage.Keys => HeaderH + Section + 40f + 10f + 40f + 8f + 40f + Section + 40f * 3f + 16f +
                                 (dev ? Section + 40f + 8f + 40f : 0f) + Pad,
            SettingsPage.Look => HeaderH + Section + 40f + Section + RowH * 5f + 10f + RowH + Section + 40f + Pad,
            SettingsPage.Colour => SubHeaderH + RingArea + Section + 40f + Pad,
            _ => SubHeaderH + Section + RowH * NoteColours.Presets.Length + 22f + Pad,
        };

        /// <summary>The tallest page: where the top edge is kept.</summary>
        public static float MaxHeight(bool dev)
        {
            float max = 0f;
            foreach (SettingsPage p in (SettingsPage[])Enum.GetValues(typeof(SettingsPage)))
                max = Mathf.Max(max, PageHeight(p, dev));
            return max;
        }

        // ---- Events: SettingsPanel decides what each does --------------------
        public event Action DonePressed;
        public event Action<SettingsPage> PageShown;
        public event Action<PlayStat, bool> StatChanged;
        public event Action<int> DisplayChosen, LookChosen, StrengthChosen, PresetChosen;
        /// <summary>The volume slider: moved (still dragging), then let go.</summary>
        public event Action<float> VolumeMoved, VolumeChosen;
        public event Action CalibratePressed, LooksRightPressed, MiddleCPressed, ClearNudgePressed;
        public event Action<Vector3Int> NudgePressed;
        public event Action<int> TurnPressed;
        public event Action PassthroughPressed, ChecklistPressed, RecordingPressed, SetupAgainPressed;
        public event Action<NoteColourSlot> ColourRowPressed;
        public event Action PresetsPressed, PutPanelsBackPressed, BackToLookPressed;
        public event Action<float> HueDragged;
        public event Action HueDragEnded;

        private readonly GlassBuilder _g;
        private readonly RectTransform _canvas;
        private readonly bool _dev;
        private readonly Dictionary<SettingsPage, GameObject> _pages = new Dictionary<SettingsPage, GameObject>();
        private readonly Dictionary<SettingsPage, GlassBuilder.Segments> _tabBars = new Dictionary<SettingsPage, GlassBuilder.Segments>();

        // Play
        private readonly GlassBuilder.Switch[] _stats = new GlassBuilder.Switch[4];
        private readonly TextMeshProUGUI[] _statNames = new TextMeshProUGUI[4];
        private GlassBuilder.Segments _display;
        private GlassBuilder.Steps _volume;
        // Keys
        private TextMeshProUGUI _keysText, _middleLabel;
        private GlassButton _calibrate, _confirm, _middle, _clearNudge;
        private readonly List<GlassButton> _nudge = new List<GlassButton>();
        // Look
        private GlassBuilder.Segments _look;
        private readonly GlassPanel[] _rowDots = new GlassPanel[NoteColours.SlotCount];
        private TextMeshProUGUI _presetName;
        // Colour
        private TextMeshProUGUI _colourTitle;
        private RectTransform _ring, _knob;
        private RawImage _knobFill;
        private readonly RawImage[] _others = new RawImage[NoteColours.SlotCount - 1];
        private GlassPanel _note;
        private GlassBuilder.Segments _strength;
        private Texture2D _ringTexture, _discTexture;
        private int _ringStrength = -1;
        private bool _ringDim;
        // Presets
        private readonly GameObject[] _presetLit = new GameObject[NoteColours.Presets.Length];

        public SettingsPage Page { get; private set; } = SettingsPage.Play;
        public float Height => PageHeight(Page, _dev);

        public SettingsView(GlassBuilder g, RectTransform canvas, bool dev)
        {
            _g = g;
            _canvas = canvas;
            _dev = dev;
            _discTexture = Texture(HueRing.DiscPixels(64), 64);
            BuildPlay(Holder(SettingsPage.Play));
            BuildKeys(Holder(SettingsPage.Keys));
            BuildLook(Holder(SettingsPage.Look));
            BuildColour(Holder(SettingsPage.Colour));
            BuildPresets(Holder(SettingsPage.Presets));
            Show(SettingsPage.Play);
        }

        public void Show(SettingsPage page)
        {
            Page = page;
            foreach (KeyValuePair<SettingsPage, GameObject> p in _pages) p.Value.SetActive(p.Key == page);
            if (_tabBars.TryGetValue(page, out GlassBuilder.Segments bar)) bar.Set((int)page);
            _canvas.sizeDelta = new Vector2(W, Height);
            PageShown?.Invoke(page);
        }

        private Transform Holder(SettingsPage page)
        {
            var go = new GameObject(page.ToString(), typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvas, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            _pages[page] = go;
            return rt;
        }

        // ------------------------------------------------------------------
        // Shared pieces
        // ------------------------------------------------------------------

        /// <summary>Title, Done and the tab bar: 98 mm.</summary>
        private void Header(Transform root, SettingsPage page, float top)
        {
            _g.Label(root, "<b>Settings</b>", 21f, _g.Primary, new Vector2(Left, top - 18f), GlassAnchor.TopLeft, 200f);
            Done(root, top);
            _tabBars[page] = _g.PillBar(root, new Vector2(0f, top - 78f), new Vector2(Inner, 40f), Tabs, (int)page,
                                        i => Show((SettingsPage)i), 15f);
        }

        /// <summary>A page Look opens: back to Look, its title, Done: 62 mm.</summary>
        private TextMeshProUGUI SubHeader(Transform root, float top, string title)
        {
            float y = top - 32f;
            _g.Button(root, new Vector2(Left + 38f, y), new Vector2(76f, 32f), "‹  Look", () => BackToLookPressed?.Invoke(),
                      out _, fontSize: 14f).name = "BackToLook";
            TextMeshProUGUI t = _g.Label(root, $"<b>{title}</b>", 19f, _g.Primary, new Vector2(0f, y), GlassAnchor.Centre, 170f);
            Done(root, top);
            return t;
        }

        private void Done(Transform root, float top) =>
            _g.Button(root, new Vector2(Right - 36f, top - 32f), new Vector2(72f, 32f), "Done", () => DonePressed?.Invoke(),
                      out _, prominent: true, fontSize: 14f).name = "Done";

        /// <summary>A section label, 26 mm below the last control and 14 mm above its own.</summary>
        private void Label(Transform root, ref float y, string text)
        {
            y -= SectionGap;
            _g.Label(root, text, 12.5f, _g.Secondary, new Vector2(Left + 2f, y), GlassAnchor.Left, 280f);
            y -= LabelGap;
        }

        /// <summary>A grouped list's glass; dividers start where the text
        /// starts and run to the edge.</summary>
        private void Group(Transform root, float top, int rows)
        {
            float gh = RowH * rows;
            _g.Glass(root, GlassStyle.Row, new Vector2(0f, top - gh * 0.5f), new Vector2(Inner, gh), 1.4f, name: "Group");
            for (int i = 1; i < rows; i++)
                _g.Hairline(root, new Vector2((Left + 14f + Right) * 0.5f, top - RowH * i),
                            new Vector2(Right - (Left + 14f), 0.8f), GlassBuilder.ListDivider);
        }

        /// <summary>A whole list row you can press: invisible until hovered.</summary>
        private GlassButton RowButton(Transform root, float y, string name, Action pressed)
        {
            var clear = new Color(1f, 1f, 1f, 0f);
            GlassPanel hit = _g.Glass(root, GlassStyle.Pill, new Vector2(0f, y), new Vector2(Inner - 4f, RowH - 4f), 1.2f, clear,
                                      plain: true, order: 3, name: name);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(() => pressed());
            var b = hit.gameObject.AddComponent<GlassButton>();
            b.Init(clear);
            return b;
        }

        /// <summary>Buttons side by side, as wide as the card together, 10 mm
        /// apart. A null label leaves its place empty.</summary>
        private GlassButton[] Buttons(Transform root, ref float y, float h, float font, params (string label, Action act)[] buttons)
        {
            var made = new GlassButton[buttons.Length];
            float bw = (Inner - 10f * (buttons.Length - 1)) / buttons.Length;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].label == null) continue;
                Action act = buttons[i].act;
                made[i] = _g.Button(root, new Vector2(Left + bw * 0.5f + i * (bw + 10f), y - h * 0.5f), new Vector2(bw, h),
                                    buttons[i].label, () => act?.Invoke(), out _, fontSize: font);
            }
            y -= h;
            return made;
        }

        private GlassPanel Dot(Transform root, Vector2 at, float size, Color colour, string name = "Dot")
        {
            colour.a = 0.95f;
            return _g.Glass(root, GlassStyle.Pill, at, new Vector2(size, size), 0.8f, colour, order: 4, name: name);
        }

        private static Texture2D Texture(Color32[] pixels, int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "SettingsRing",
            };
            t.SetPixels32(pixels);
            t.Apply(false);
            return t;
        }

        private RawImage Image(Transform parent, string name, Texture texture, Vector2 at, float size, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = at;
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        // ------------------------------------------------------------------
        // Play
        // ------------------------------------------------------------------

        private void BuildPlay(Transform root)
        {
            float top = PageHeight(SettingsPage.Play, _dev) * 0.5f, y = top - HeaderH;
            Header(root, SettingsPage.Play, top);

            Label(root, ref y, "While playing, show");
            Group(root, y, 4);
            for (int i = 0; i < 4; i++)
            {
                var stat = (PlayStat)i;
                float ry = y - RowH * (i + 0.5f);
                _statNames[i] = _g.Label(root, PlayDisplay.Names[i], 15f, _g.Primary, new Vector2(Left + 14f, ry), GlassAnchor.Left, 200f);
                // The switch is inset from the right as far as the text is from the left.
                _stats[i] = _g.Toggle(root, new Vector2(Right - 14f - GlassLayout.SwitchW * 0.5f, ry), PlayDisplay.DefaultOn(stat),
                                      on => StatChanged?.Invoke(stat, on));
            }
            y -= RowH * 4f;

            Label(root, ref y, "Keys light up");
            _display = _g.PillBar(root, new Vector2(0f, y - 20f), new Vector2(Inner, 40f), DisplayModes, 0,
                                  i => DisplayChosen?.Invoke(i), 13f);
            y -= 40f;

            Label(root, ref y, "Metronome volume");
            _volume = _g.Slider(root, new Vector2(0f, y - 13f), Inner, 5, 3f, v => VolumeMoved?.Invoke(v),
                                v => VolumeChosen?.Invoke(v));
        }

        /// <summary>
        /// A study session (#47): the Keys tab, what shows while playing, and
        /// how the keys light up can be set for the study. Each is greyed out
        /// and can't be pressed; false gives it back.
        /// </summary>
        public void SetStudyLocks(bool keysTab, bool stats, bool display)
        {
            foreach (GlassBuilder.Segments bar in _tabBars.Values) Lock(bar.Buttons[(int)SettingsPage.Keys], keysTab);
            for (int i = 0; i < _stats.Length; i++)
            {
                _stats[i].Button.Button.interactable = !stats;
                Fade(_statNames[i], stats);
            }
            foreach (GlassButton b in _display.Buttons) Lock(b, display);
        }

        private static void Lock(GlassButton b, bool locked)
        {
            b.Button.interactable = !locked;
            Fade(b.GetComponentInChildren<TMP_Text>(true), locked);
        }

        private static void Fade(TMP_Text label, bool locked)
        {
            if (label == null) return;
            Color c = label.color;
            c.a = locked ? GlassBuilder.LockedTextAlpha : 1f;
            label.color = c;
        }

        public void FillPlay(bool[] stats, int display, float volume)
        {
            for (int i = 0; i < _stats.Length; i++) _stats[i].Set(stats[i]);
            _display.Set(display);
            _volume.Set(volume);
        }

        // ------------------------------------------------------------------
        // Keys
        // ------------------------------------------------------------------

        private void BuildKeys(Transform root)
        {
            float top = PageHeight(SettingsPage.Keys, _dev) * 0.5f, y = top - HeaderH;
            Header(root, SettingsPage.Keys, top);

            // Where the keys stand, the two ways to fix them, then the nudge
            // pad laid out like the piano seen from the bench.
            Label(root, ref y, "Calibration");
            _keysText = _g.Label(root, "", 13.5f, _g.Primary, new Vector2(Left + 2f, y + 2f), GlassAnchor.TopLeft, Inner - 4f, 40f);
            y -= 40f + 10f;
            GlassButton[] row = Buttons(root, ref y, 40f, 14.5f, ("Calibrate", () => CalibratePressed?.Invoke()),
                                        ("Looks right", () => LooksRightPressed?.Invoke()));
            _calibrate = row[0];
            _confirm = row[1];
            y -= 8f;
            row = Buttons(root, ref y, 40f, 14.5f, ("Middle C fix", () => MiddleCPressed?.Invoke()),
                          ("Clear nudge", () => ClearNudgePressed?.Invoke()));
            _middle = row[0];
            _clearNudge = row[1];
            _middleLabel = _middle.GetComponentInChildren<TextMeshProUGUI>();

            Label(root, ref y, "Move the keys  ·  2 mm a press");
            Nudge(Buttons(root, ref y, 40f, 14f, ("Turn left", () => TurnPressed?.Invoke(-1)),
                          ("Further", () => NudgePressed?.Invoke(new Vector3Int(0, 0, -1))),
                          ("Turn right", () => TurnPressed?.Invoke(1))));
            y -= 8f;
            Nudge(Buttons(root, ref y, 40f, 14f, ("Left", () => NudgePressed?.Invoke(new Vector3Int(-1, 0, 0))), (null, null),
                          ("Right", () => NudgePressed?.Invoke(new Vector3Int(1, 0, 0)))));
            y -= 8f;
            Nudge(Buttons(root, ref y, 40f, 14f, ("Down", () => NudgePressed?.Invoke(new Vector3Int(0, -1, 0))),
                          ("Nearer", () => NudgePressed?.Invoke(new Vector3Int(0, 0, 1))),
                          ("Up", () => NudgePressed?.Invoke(new Vector3Int(0, 1, 0)))));

            if (_dev)
            {
                Label(root, ref y, "Testing  ·  development builds only");
                Buttons(root, ref y, 40f, 13.5f, ("Passthrough", () => PassthroughPressed?.Invoke()),
                        ("Checklist", () => ChecklistPressed?.Invoke()), ("Recording", () => RecordingPressed?.Invoke()));
                y -= 8f;
                Buttons(root, ref y, 40f, 13.5f, ("Run setup again", () => SetupAgainPressed?.Invoke()));
            }
        }

        private void Nudge(GlassButton[] buttons)
        {
            foreach (GlassButton b in buttons) if (b != null) _nudge.Add(b);
        }

        public void FillKeys(KeysTabState s)
        {
            _keysText.text = s.Text;
            // The next thing to press is lit: Looks right while the keys wait
            // for it, otherwise Calibrate (picture 07b).
            _g.SetPill(_calibrate, true, !s.CanConfirm && !s.MiddleOn);
            _g.SetPill(_confirm, s.CanConfirm, s.CanConfirm);
            _g.SetPill(_middle, s.MiddleUsable, s.MiddleOn);
            _middleLabel.text = s.MiddleOn ? "Cancel fix" : "Middle C fix";
            _g.SetPill(_clearNudge, s.CanNudge);
            foreach (GlassButton b in _nudge) _g.SetPill(b, s.CanNudge);
        }

        // ------------------------------------------------------------------
        // Look
        // ------------------------------------------------------------------

        private void BuildLook(Transform root)
        {
            float top = PageHeight(SettingsPage.Look, _dev) * 0.5f, y = top - HeaderH;
            Header(root, SettingsPage.Look, top);

            // Light or dark glass (2026-12-06, round 8 pick B). Auto: light in
            // a bright room, dark in a dim one. In GlassLook order.
            Label(root, ref y, "Menu glass");
            _look = _g.PillBar(root, new Vector2(0f, y - 20f), new Vector2(Inner, 40f), new[] { "Auto", "Light", "Dark" }, 0,
                               i => LookChosen?.Invoke(i), 14f);
            y -= 40f;

            Label(root, ref y, "Note colours");
            Group(root, y, NoteColours.SlotCount);
            for (int i = 0; i < NoteColours.SlotCount; i++)
            {
                var slot = (NoteColourSlot)i;
                float ry = y - RowH * (i + 0.5f);
                RowButton(root, ry, SlotNames[i], () => ColourRowPressed?.Invoke(slot));
                _g.Label(root, SlotNames[i], 15f, _g.Primary, new Vector2(Left + 14f, ry), GlassAnchor.Left, 180f);
                _rowDots[i] = Dot(root, new Vector2(Right - 14f - 18f - 11f, ry), 22f, Color.white);
                Chevron(root, ry);
            }
            y -= RowH * NoteColours.SlotCount + 10f;

            Group(root, y, 1);
            float py = y - RowH * 0.5f;
            RowButton(root, py, "Presets", () => PresetsPressed?.Invoke());
            _g.Label(root, "Start from a preset", 15f, _g.Primary, new Vector2(Left + 14f, py), GlassAnchor.Left, 180f);
            _presetName = _g.Label(root, "", 14f, _g.Secondary, new Vector2(Right - 14f - 18f, py), GlassAnchor.Right, 120f);
            Chevron(root, py);
            y -= RowH;

            // Moved here from the old panel: where the panels sit is part of the look.
            Label(root, ref y, "Panels");
            Buttons(root, ref y, 40f, 14.5f, ("Put panels back", () => PutPanelsBackPressed?.Invoke()));
        }

        private void Chevron(Transform root, float y) =>
            _g.Label(root, "›", 20f, _g.Secondary, new Vector2(Right - 14f, y + 1f), GlassAnchor.Right, 20f);

        public void FillLook(int look, Color[] colours, string preset)
        {
            _look.Set(look);
            for (int i = 0; i < _rowDots.Length; i++)
            {
                Color c = colours[i];
                c.a = 0.95f;
                _rowDots[i].SetTint(c);
            }
            _presetName.text = preset;
        }

        // ------------------------------------------------------------------
        // One colour: the smooth ring (picture 08e)
        // ------------------------------------------------------------------

        private void BuildColour(Transform root)
        {
            float top = PageHeight(SettingsPage.Colour, _dev) * 0.5f;
            _colourTitle = SubHeader(root, top, "");
            // Centred in its area: the same space above the ring as below it.
            var c = new Vector2(0f, top - SubHeaderH - RingArea * 0.5f);
            float outer = RingRadius + RingBand * 0.5f;

            // The band, the small dots for your other colours, the knob. A
            // drag anywhere on the square around the ring steers it.
            _ringTexture = new Texture2D(256, 256, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "HueRing",
            };
            RawImage ring = Image(root, "Ring", _ringTexture, c, outer * 2f, Color.white);
            _ring = ring.rectTransform;
            for (int i = 0; i < _others.Length; i++)
                _others[i] = Image(root, "Other", _discTexture, c, 9f, Color.white);
            _knob = Image(root, "Knob", _discTexture, c, 36f, new Color(0.97f, 0.98f, 1f, 0.95f)).rectTransform;
            _knobFill = Image(_knob, "Fill", _discTexture, Vector2.zero, 26f, Color.white);

            var clear = new Color(1f, 1f, 1f, 0f);
            GlassPanel hit = _g.Glass(root, GlassStyle.Pill, c, new Vector2(outer * 2f + 30f, outer * 2f + 30f), 1.2f, clear,
                                      plain: true, order: 3, name: "RingHit");
            hit.gameObject.AddComponent<Button>();
            var drag = hit.gameObject.AddComponent<GlassButton>();
            drag.Init(clear);
            RingButton = drag;
            drag.Dragged = world =>
            {
                Vector3 local = _ring.InverseTransformPoint(world);
                if (HueRing.Steers(local)) HueDragged?.Invoke(HueRing.HueAt(local));
            };
            drag.DragEnded = () => HueDragEnded?.Invoke();

            // The middle: the colour as it falls on the highway.
            _note = _g.Glass(root, GlassStyle.Pill, c + new Vector2(0f, 12f), new Vector2(30f, 64f), 0.6f, Color.white,
                             plain: true, order: 4, radiusMm: 7f, name: "Note");
            _g.Label(root, "Drag around the ring", 12f, _g.Secondary, c + new Vector2(0f, -40f), GlassAnchor.Centre, 150f);

            float y = c.y - RingArea * 0.5f;
            Label(root, ref y, "Strength");
            _strength = _g.PillBar(root, new Vector2(0f, y - 20f), new Vector2(Inner, 40f), NoteColours.StrengthNames, 1,
                                   i => StrengthChosen?.Invoke(i), 14f);
        }

        /// <summary>The ring itself, and the world point at a hue on it: the
        /// song check drags it the way a pointer would.</summary>
        public GlassButton RingButton { get; private set; }
        public Vector3 RingPoint(float hue) => _ring.TransformPoint(HueRing.KnobAt(hue, RingRadius));

        /// <summary>One colour's page: its name, where it is on the ring and
        /// how strong, and where the other colours sit (small dots outside).</summary>
        public void FillColour(NoteColourSlot slot, float hue, int strength, Color colour, Color[] allColours)
        {
            bool dim = NoteColours.IsDim(slot);
            _colourTitle.text = $"<b>{SlotNames[(int)slot]}</b>";
            if (strength != _ringStrength || dim != _ringDim)
            {
                _ringStrength = strength;
                _ringDim = dim;
                float inner = (RingRadius - RingBand * 0.5f) / (RingRadius + RingBand * 0.5f);
                _ringTexture.SetPixels32(HueRing.RingPixels(256, 1f, inner, h => NoteColours.FromHue(h, strength, dim)));
                _ringTexture.Apply(false);
            }
            Vector2 c = _ring.anchoredPosition;
            _knob.anchoredPosition = c + HueRing.KnobAt(hue, RingRadius);
            colour.a = 1f;
            _knobFill.color = colour;
            Color noteTint = colour;
            noteTint.a = 0.95f;
            _note.SetTint(noteTint);
            _strength.Set(strength);

            int o = 0;
            for (int i = 0; i < NoteColours.SlotCount && o < _others.Length; i++)
            {
                if (i == (int)slot) continue;
                Color other = allColours[i];
                _others[o].rectTransform.anchoredPosition = c + HueRing.KnobAt(NoteColours.HueOf(other), RingRadius + 24f);
                other.a = 1f;
                _others[o].color = other;
                o++;
            }
        }

        // ------------------------------------------------------------------
        // Presets
        // ------------------------------------------------------------------

        private void BuildPresets(Transform root)
        {
            float top = PageHeight(SettingsPage.Presets, _dev) * 0.5f, y = top - SubHeaderH;
            SubHeader(root, top, "Presets");
            Label(root, ref y, "Start from a set, then change any colour");
            int n = NoteColours.Presets.Length;
            Group(root, y, n);
            const float sw = 18f, sp = 25f;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                float ry = y - RowH * (i + 0.5f);
                _presetLit[i] = _g.Glass(root, GlassStyle.Pill, new Vector2(0f, ry), new Vector2(Inner - 8f, RowH - 8f), 1.2f,
                                         SongPickerView.LitSoft, order: 2, name: "Picked").gameObject;
                RowButton(root, ry, NoteColours.Presets[i].Name, () => PresetChosen?.Invoke(index));
                _g.Label(root, NoteColours.Presets[i].Name, 14.5f, _g.Primary, new Vector2(Left + 14f, ry), GlassAnchor.Left, 160f);
                float last = Right - 14f - sw * 0.5f;
                for (int j = 0; j < NoteColours.SlotCount; j++)
                    Dot(root, new Vector2(last - (NoteColours.SlotCount - 1 - j) * sp, ry), sw, NoteColours.Presets[i].Colours[j]);
            }
            y -= RowH * n + 8f;
            // The dots' order, under the list.
            _g.Label(root, "Left  ·  Right  ·  Correct  ·  Wrong  ·  Missed", 11.5f, _g.Secondary,
                     new Vector2(Right - 14f + 4f, y - 7f), GlassAnchor.Right, 280f);
        }

        /// <summary>Lights the preset in use; -1 (custom) lights none.</summary>
        public void FillPresets(int picked)
        {
            for (int i = 0; i < _presetLit.Length; i++) _presetLit[i].SetActive(i == picked);
        }
    }
}
