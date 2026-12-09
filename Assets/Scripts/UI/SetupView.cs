using System;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>Which screen of the first-time setup is on show.</summary>
    public enum SetupPage { Room, Piano, KeysAsk, KeysPlaced, Song }

    /// <summary>
    /// The first-time setup's glass (#43; overhaul pictures 11 and 13,
    /// approved 2026-12-02, in picture 20's style). Every step shares one
    /// frame: "Setup", the step dots and the question at the top, big
    /// picture tiles centred between the question and the Back row, Back 22
    /// mm from the left and bottom edges. The keys and first song steps
    /// follow the same frame.
    ///
    /// Only builds and fills; FirstRunSetup runs it, and the overhaul preview
    /// builds this same view. Buttons are named by their words, for the song
    /// check. Canvas millimetres from the centre.
    /// </summary>
    public sealed class SetupView
    {
        public const float W = 560f, H = 420f, Pad = 22f, TileH = 190f, TileGap = 16f;
        private const float Top = H * 0.5f, Left = -W * 0.5f + Pad, Inner = W - Pad * 2f;
        private static readonly float TileY = SongPickerView.TileCentre(H), TileW = (Inner - TileGap) * 0.5f;
        private static readonly float RowY = -Top + Pad + 20f;
        private static readonly Color Blue = GlassTokens.Hex("#66ADF2"), Mint = GlassTokens.Hex("#3DDC97");
        private static readonly Color Ink = new Color(0.08f, 0.09f, 0.11f);

        public event Action<bool> RoomPicked;          // dim?
        public event Action<bool> PianoPicked;         // with a piano?
        public event Action BackPressed, StartPressed, NextPressed, SongPressed;

        private readonly GlassBuilder _g;
        private readonly Transform[] _pages = new Transform[5];
        private readonly GlassButton[] _roomTiles = new GlassButton[2], _pianoTiles = new GlassButton[2];
        private TextMeshProUGUI _pianoSub;

        public SetupPage Page { get; private set; }

        public SetupView(GlassBuilder g, RectTransform canvas)
        {
            _g = g;
            canvas.sizeDelta = new Vector2(W, H);
            _pages[(int)SetupPage.Room] = BuildRoom(NewPage(canvas, "Room"));
            _pages[(int)SetupPage.Piano] = BuildPiano(NewPage(canvas, "Piano"));
            _pages[(int)SetupPage.KeysAsk] = BuildKeys(NewPage(canvas, "KeysAsk"), false);
            _pages[(int)SetupPage.KeysPlaced] = BuildKeys(NewPage(canvas, "KeysPlaced"), true);
            _pages[(int)SetupPage.Song] = BuildSong(NewPage(canvas, "Song"));
            Show(SetupPage.Room);
        }

        public void Show(SetupPage page)
        {
            Page = page;
            for (int i = 0; i < _pages.Length; i++) _pages[i].gameObject.SetActive(i == (int)page);
        }

        /// <summary>The room light picked so far, lit.</summary>
        public void SetRoom(bool dim)
        {
            for (int i = 0; i < 2; i++) _roomTiles[i].SetFill(i == 1 == dim ? SongPickerView.LitSoft : RowFill);
        }

        /// <summary>The piano tile says when the keyboard is plugged in.</summary>
        public void SetConnected(bool connected)
        {
            _pianoSub.text = connected ? $"<color=#{ColorUtility.ToHtmlStringRGB(Mint)}>Connected</color>" : "Plug its USB cable into the headset";
        }

        // ------------------------------------------------------------------
        // Steps
        // ------------------------------------------------------------------

        private Transform BuildRoom(Transform root)
        {
            Header(root, 0, "Is your room bright or dim?");
            (string title, string sub)[] choices = { ("Bright", "Daylight or ceiling lights on"), ("Dim", "A lamp, or evening light") };
            for (int i = 0; i < 2; i++)
            {
                bool dim = i == 1;
                GlassPanel tile = Tile(root, i, choices[i].title, () => RoomPicked?.Invoke(dim), out _roomTiles[i]);
                // The little wall (as tall as the keyboard picture on the other
                // steps), and what shows through a little menu on it.
                Transform t = tile.transform;
                var wall = new Vector2(0f, 25f);
                _g.Glass(t, GlassStyle.Row, wall, new Vector2(150f, 84f), 0.9f,
                         dim ? new Color(0.07f, 0.075f, 0.09f, 0.95f) : new Color(0.93f, 0.90f, 0.84f, 0.97f),
                         true, order: 4, radiusMm: 8f, name: "Wall");
                if (dim) _g.MiniKeys(t, wall, 112f, null, null, 0.3f);
                Color card = dim ? new Color(0.46f, 0.48f, 0.52f, 0.36f) : new Color(0.12f, 0.13f, 0.15f, 0.76f);
                _g.Glass(t, GlassStyle.Row, wall, new Vector2(88f, 52f), 0.5f, card, order: 7, radiusMm: 7f, name: "Menu");
                for (int line = 0; line < 2; line++)
                    _g.Glass(t, GlassStyle.Pill, wall + new Vector2(line == 0 ? -8f : -16f, 7f - line * 14f),
                             new Vector2(line == 0 ? 56f : 40f, 7f), 0.3f, new Color(0.96f, 0.97f, 0.98f, line == 0 ? 0.95f : 0.7f),
                             true, order: 8, name: "Line");
                TileText(t, choices[i].title, choices[i].sub);
            }
            // Where Back sits on the other steps (the first step has none).
            _g.Label(root, "You can change this in Settings.", 12.5f, _g.Secondary, new Vector2(0f, RowY), GlassAnchor.Centre, 300f);
            return root;
        }

        private Transform BuildPiano(Transform root)
        {
            Header(root, 1, "How will you play?");
            (string title, string sub)[] choices = { ("With my piano", "Plug its USB cable into the headset"), ("Without a piano", "Follow along, no score") };
            for (int i = 0; i < 2; i++)
            {
                bool with = i == 0;
                GlassPanel tile = Tile(root, i, choices[i].title, () => PianoPicked?.Invoke(with), out _pianoTiles[i]);
                _g.MiniKeys(tile.transform, new Vector2(0f, 25f), 140f, with ? Blue : (Color?)null, null, with ? 1f : 0.45f);
                TextMeshProUGUI sub = TileText(tile.transform, choices[i].title, choices[i].sub);
                if (with) _pianoSub = sub;
            }
            // Playing with the piano is the way the app is meant to be used.
            _pianoTiles[0].SetFill(SongPickerView.LitSoft);
            BackButton(root);
            return root;
        }

        /// <summary>Placing the keys: what to touch, then Move to calibration. Or, placed
        /// on an earlier launch, Next and Place again.</summary>
        private Transform BuildKeys(Transform root, bool placed)
        {
            Header(root, 2, placed ? "Your keys are placed" : "Place the keys");
            GlassPanel tile = _g.Glass(root, GlassStyle.Row, new Vector2(0f, TileY), new Vector2(Inner, TileH), 1.4f, name: "KeysTile");
            Transform t = tile.transform;
            // As big as the keyboard picture on the other steps.
            const float keysW = 140f;
            var keys = new Vector2(0f, 25f);
            _g.MiniKeys(t, keys, keysW, null, null);
            float kw = keysW / 7f, kh = keysW * 0.6f;
            if (placed)
            {
                // A soft glow over them, like the real keys once placed.
                Color glow = Mint;
                glow.a = 0.45f;
                _g.Glass(t, GlassStyle.Row, keys, new Vector2(keysW, kh), 0.3f, glow, true, order: 8, radiusMm: 4f, name: "Glow");
            }
            else
            {
                // 1 on the lowest key, 2 on the highest, near their front edges.
                float y = keys.y - kh * 0.5f + 12f;
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? -keysW * 0.5f + kw * 0.5f : keysW * 0.5f - kw * 0.5f;
                    GlassPanel mark = _g.Glass(t, GlassStyle.Pill, new Vector2(x, y), new Vector2(18f, 18f), 0.4f, Mint, true, order: 8, name: "Mark");
                    TextMeshProUGUI n = _g.Label(mark.transform, $"<b>{i + 1}</b>", 11f, Ink, Vector2.zero, GlassAnchor.Centre, 18f);
                    if (_g.Font != null) n.fontSharedMaterial = _g.Font.material;
                }
            }
            TileText(t, placed ? "They line up with your piano" : "Touch the lowest key, then the highest",
                     placed ? "Saved from last time. You can place them again in Settings."
                            : "Right controller's tip, then the trigger. No controller? Hold each key down.", Inner - 20f);

            BackButton(root);
            float right = Left + Inner;
            if (placed)
            {
                Action place = () => StartPressed?.Invoke(), next = () => NextPressed?.Invoke();
                _g.Button(root, new Vector2(right - 60f, RowY), new Vector2(120f, 40f), "Next", next, out _, true, 15f);
                _g.Button(root, new Vector2(right - 120f - 10f - 70f, RowY), new Vector2(140f, 40f), "Place again", place, out _, false, 15f);
            }
            else
                _g.Button(root, new Vector2(right - 110f, RowY), new Vector2(220f, 40f), "Move to calibration", () => StartPressed?.Invoke(), out _, true, 15f);
            return root;
        }

        private Transform BuildSong(Transform root)
        {
            Header(root, 3, "Play your first song");
            _g.Glass(root, GlassStyle.Row, new Vector2(0f, TileY), new Vector2(Inner, TileH), 1.4f, name: "Tips");
            string[] tips =
            {
                "Notes fall toward your keys. Play each one as it lands.",
                "Your accuracy and combo show just above the keys.",
                "The panel on your left has tempo, the metronome and Settings.",
            };
            for (int i = 0; i < tips.Length; i++)
            {
                float y = TileY + 52f - i * 52f, x = Left + 22f;
                GlassPanel dot = _g.Glass(root, GlassStyle.Pill, new Vector2(x + 13f, y), new Vector2(26f, 26f), 1f,
                                          GlassBuilder.LitFill, order: 3, name: "TipNumber");
                _g.Label(dot.transform, $"<b>{i + 1}</b>", 13f, _g.Primary, Vector2.zero, GlassAnchor.Centre, 26f);
                _g.Label(root, tips[i], 15f, _g.Primary, new Vector2(x + 42f, y), GlassAnchor.Left, Inner - 80f);
            }
            BackButton(root);
            _g.Button(root, new Vector2(Left + Inner - 75f, RowY), new Vector2(150f, 40f), "Pick a song",
                      () => SongPressed?.Invoke(), out _, true, 15f);
            return root;
        }

        // ------------------------------------------------------------------
        // The shared frame
        // ------------------------------------------------------------------

        /// <summary>"Setup", the step dots and the question.</summary>
        private void Header(Transform root, int step, string question)
        {
            _g.Label(root, "Setup", 13f, _g.Secondary, new Vector2(0f, Top - 24f), GlassAnchor.Centre, 200f);
            _g.StepDots(root, new Vector2(0f, Top - 48f), SetupFlow.Steps, step);
            _g.Label(root, $"<b>{question}</b>", 26f, _g.Primary, new Vector2(0f, Top - 92f), GlassAnchor.Centre, 480f);
        }

        /// <summary>One of two tiles side by side, pressable, named by its title.</summary>
        private GlassPanel Tile(Transform root, int i, string name, Action pressed, out GlassButton button)
        {
            float cx = Left + TileW * 0.5f + i * (TileW + TileGap);
            GlassPanel tile = _g.Glass(root, GlassStyle.Row, new Vector2(cx, TileY), new Vector2(TileW, TileH), 1.4f, name: name);
            tile.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => pressed());
            button = tile.gameObject.AddComponent<GlassButton>();
            button.Init(RowFill);
            return tile;
        }

        /// <summary>A tile's title and line, under its 84 mm picture; picture,
        /// title and line are one group centred in the tile.</summary>
        private TextMeshProUGUI TileText(Transform tile, string title, string sub, float width = 0f)
        {
            float w = width > 0f ? width : TileW - 20f;
            _g.Label(tile, $"<b>{title}</b>", 17f, _g.Primary, new Vector2(0f, -40f), GlassAnchor.Centre, w);
            return _g.Label(tile, sub, 12.5f, _g.Secondary, new Vector2(0f, -62f), GlassAnchor.Centre, w);
        }

        private void BackButton(Transform root) =>
            _g.Button(root, new Vector2(Left + 50f, RowY), new Vector2(100f, 40f), "Back", () => BackPressed?.Invoke(), out _, fontSize: 15f);

        private Color RowFill => _g.Tokens != null ? _g.Tokens.row.tint : new Color(0.55f, 0.58f, 0.62f, 0.12f);

        private static Transform NewPage(Transform canvas, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }
    }
}
