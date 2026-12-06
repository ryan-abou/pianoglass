using System;
using System.Collections.Generic;
using System.IO;
using PianoGlass.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PianoGlass.EditorTools
{
    /// <summary>
    /// Preview pictures for the visual overhaul (2026-12-02), for Ryan to
    /// approve before anything goes on the headset. Mock layouts, but drawn
    /// with the real LiquidGlass shader, GlassPanel's own quad and property
    /// code, and the real Outfit font, then composited over a backdrop the
    /// way the Quest puts the app over passthrough (GlassPreview.CaptureOver).
    ///
    ///   Unity.exe -batchmode -quit -projectPath ... -buildTarget Android
    ///     -executeMethod PianoGlass.EditorTools.OverhaulPreview.RenderGlassSheet
    ///     -previewBackdrops "room.png;white.png;dark.png" -previewOut folder
    ///
    /// Not -nographics: it needs a GPU device to render.
    /// </summary>
    public static partial class OverhaulPreview
    {
        private const string TokensPath = "Assets/UI/GlassTokens.asset";
        private const string MaterialPath = "Assets/LiquidGlass.mat";
        private const float Mm = 0.001f;

        // ------------------------------------------------------------------
        // Glass variants
        // ------------------------------------------------------------------

        public static readonly string[] Variants =
            { "dense", "lit", "clear", "balanced", "airy", "nine41-fake", "nine41-camA", "nine41-camB", "shipped", "shipped-nocam" };

        /// <summary>The token set for a variant. "dense" and "lit" are the
        /// shipped asset in a bright and a dim room (exactly what ships, and
        /// they set <see cref="GlassTokens.Room"/> to match); "today" is the
        /// asset as it is; the rest are round 1 experiments.</summary>
        public static GlassTokens Variant(string name)
        {
            name = name.Replace("+halo", "");
            GlassTokens.Room = name == "lit" ? RoomLight.Dim : RoomLight.Bright;
            // "shipped": the code defaults exactly as SceneSetup writes them,
            // with Auto glass deciding light or dark from the backdrop. The
            // older tries keep dark glass and do their own light glass.
            bool asShipped = name.StartsWith("shipped");
            GlassTokens.Look = asShipped && Kit.LightGlass ? GlassLook.Light : GlassLook.Dark;
            if (asShipped)
            {
                var fresh = ScriptableObject.CreateInstance<GlassTokens>();
                fresh.hideFlags = HideFlags.HideAndDontSave;
                return fresh;
            }
            var shipped = AssetDatabase.LoadAssetAtPath<GlassTokens>(TokensPath);
            GlassTokens t = shipped != null ? UnityEngine.Object.Instantiate(shipped) : ScriptableObject.CreateInstance<GlassTokens>();
            // A new scene unloads unused assets; without this the copy is
            // destroyed and GlassPanel.Apply silently falls back to defaults.
            t.hideFlags = HideFlags.HideAndDontSave;
            if (name == "today" || name == "dense" || name == "lit") return t;
            if (name == "airy") return Airy(t);
            if (name.StartsWith("nine41")) return Nine41(t, name != "nine41-fake", Kit.LightGlass);

            float body = name == "clearest" ? 0.15f : name == "clear" ? 0.30f : name == "dense" ? 0.76f : 0.50f;
            float milk = name == "clearest" ? 0.32f : name == "clear" ? 0.30f : name == "dense" ? 0.16f : 0.22f;
            // "lit": lighter than a dim room, like 9:41's digits over the
            // dark leaves. What light-sensing glass could use in a dim room.
            bool lit = name == "lit";
            if (lit) { body = 0.36f; milk = 0.30f; }
            t.panel = new GlassLayer
            {
                tint = lit ? new Color(0.46f, 0.48f, 0.52f, body) : new Color(0.12f, 0.13f, 0.15f, body),
                cornerRadius = 0.030f, bevelWidth = 0.011f, bevelLight = 0.45f, topGlow = 0.05f,
                edgeMilk = milk, rimLight = 1.1f, glint = 2.2f, innerShadow = 0.25f, shadow = 0.25f,
            };
            t.row = new GlassLayer
            {
                tint = new Color(0.55f, 0.58f, 0.62f, 0.12f),
                cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.3f, topGlow = 0.03f,
                edgeMilk = 0.10f, rimLight = 0.35f, glint = 0.45f, innerShadow = 0f, shadow = 0f,
            };
            t.pill = new GlassLayer
            {
                tint = new Color(0.62f, 0.65f, 0.70f, 0.18f),
                cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.4f, topGlow = 0.05f,
                edgeMilk = 0.16f, rimLight = 0.6f, glint = 0.8f, innerShadow = 0.08f, shadow = 0.10f,
            };
            t.hairlineColor = new Color(1f, 1f, 1f, 0.55f);
            t.sheenStrength = 0.025f;
            t.fresnelStrength = 0.12f;
            t.chromaStrength = 0f;     // 9:41 has no rainbow
            t.glintPower = 3.5f;
            t.shadowSize = 0.014f;
            t.shadowDrop = 0.005f;
            t.textPrimary = GlassTokens.Hex("#F4F6F8");
            t.textSecondary = GlassTokens.Hex("#D3D9E0");
            return t;
        }

        /// <summary>Round 18's "clean, crisp, airy" try, with no camera (so no
        /// real blur of the room): a lighter, cooler body that covers less,
        /// a brighter rim and top glint that read as a cut glass edge, a soft
        /// sheen down the face, and a faint colour fringe at the edge.</summary>
        private static GlassTokens Airy(GlassTokens t)
        {
            t.panel = new GlassLayer
            {
                tint = new Color(0.30f, 0.33f, 0.38f, 0.58f),
                cornerRadius = 0.030f, bevelWidth = 0.012f, bevelLight = 0.75f, topGlow = 0.12f,
                edgeMilk = 0.26f, rimLight = 1.8f, glint = 3.4f, innerShadow = 0.12f, shadow = 0.18f,
            };
            t.panelDim = t.panel;
            t.row.tint = new Color(0.70f, 0.74f, 0.80f, 0.14f);
            t.row.rimLight = 0.6f;
            t.row.glint = 0.9f;
            t.pill.rimLight = 0.9f;
            t.pill.glint = 1.3f;
            t.hairlineColor = new Color(1f, 1f, 1f, 0.80f);
            t.sheenStrength = 0.07f;
            t.fresnelStrength = 0.22f;
            t.chromaStrength = 0.12f;
            t.glintPower = 5f;
            return t;
        }

        /// <summary>
        /// Apple's "9:41" (2026-12-06), measured from the picture and turned
        /// into linear light, which is what the shader adds (screen values sit
        /// on a curve: 40 of 255 on screen is only 2% of the light). Lit from
        /// straight above: the rim is 0.80 on top, 0.38 below, 0.06-0.20 on
        /// the sides; a hard edge, no shadow, no dark inner line; a soft ramp
        /// under the rim about 0.05 over the body; the body lifts black by
        /// only 0.01-0.03. With the room camera the body is the blurred room,
        /// bent at the edge; without it, airy's frosted body.
        /// <paramref name="lightGlass"/> is idea B in a bright room: milky
        /// white glass with dark text, like iOS light mode.
        /// </summary>
        private static GlassTokens Nine41(GlassTokens t, bool camera, bool lightGlass)
        {
            t.lightDirection = new Vector2(0f, 1f);
            t.backLight = 0.45f;
            t.rimFloor = 0.15f;
            t.rimBack = 0.45f;
            t.rimTint = camera ? 0.3f : 0f;
            t.hairlineColor = new Color(1f, 1f, 1f, 0.85f);
            t.hairlineWidth = 0.0008f;
            t.sheenStrength = 0.01f;
            t.fresnelStrength = 0.10f;
            t.chromaStrength = 0f;
            t.glintPower = 6f;
            // Without the camera: today's bodies (dense in a bright room, lit in a
            // dim one, picked by GlassTokens.Room), only the light is 9:41's.
            // The airy body made white text vanish on a white wall.
            t.panel = new GlassLayer
            {
                tint = camera ? new Color(0.30f, 0.33f, 0.38f, 0.58f) : t.panel.tint,
                cornerRadius = 0.030f, bevelWidth = 0.014f, bevelLight = camera ? 0.12f : 0.55f, topGlow = 0.02f,
                edgeMilk = camera ? 0.04f : 0.14f, rimLight = 1.5f, glint = 0.6f, innerShadow = 0f, shadow = 0f,
                room = camera ? 1f : 0f, lift = lightGlass ? 0.62f : 0.03f, refract = 0.04f,
            };
            Color dimBody = t.panelDim.tint;
            t.panelDim = t.panel;
            if (!camera) t.panelDim.tint = dimBody;
            Color rowBody = t.row.tint, pillBody = t.pill.tint;
            t.row = new GlassLayer
            {
                tint = !camera ? rowBody : lightGlass ? new Color(0.10f, 0.11f, 0.13f, 0.07f) : new Color(0.80f, 0.83f, 0.88f, 0.04f),
                cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.12f, topGlow = 0.01f,
                edgeMilk = 0.03f, rimLight = 0.5f, glint = 0.3f,
            };
            t.pill = new GlassLayer
            {
                tint = !camera ? pillBody : lightGlass ? new Color(0.12f, 0.13f, 0.15f, 0.10f) : new Color(0.80f, 0.83f, 0.88f, 0.06f),
                cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.15f, topGlow = 0.02f,
                edgeMilk = 0.05f, rimLight = 0.8f, glint = 0.5f,
            };
            if (lightGlass)
            {
                t.textPrimary = new Color(0.08f, 0.09f, 0.11f);
                t.textSecondary = new Color(0.25f, 0.28f, 0.32f);
            }
            return t;
        }

        /// <summary>Sets the kit up for one variant over one backdrop: the
        /// room picture, text shade (A), light glass with dark text in a
        /// bright room (B), glass digits.</summary>
        private static void Prepare(string variant, string backdrop)
        {
            bool nine = variant.StartsWith("nine41"), shipped = variant.StartsWith("shipped");
            Kit.RoomFromBackdrop = (nine && variant != "nine41-fake") || variant == "shipped";
            Kit.ShadeText = variant == "nine41-camA";
            float luma = BackdropLuma(backdrop);
            Kit.LightGlass = (variant == "nine41-camB" || shipped) && luma > 0.5f;
            Kit.Digits = nine || shipped;
            // Rows and pills are built before the capture sets the real room
            // picture: say now whether there will be one.
            if (Kit.RoomFromBackdrop) RoomGlass.Set(Texture2D.blackTexture, Matrix4x4.identity, Color.white);
            else RoomGlass.Off();
            Debug.Log($"[OverhaulPreview] {variant} over {Slug(backdrop)}: backdrop brightness {luma:0.00}" +
                      (Kit.LightGlass ? ", light glass" : ""));
        }

        /// <summary>How bright the middle of a backdrop is, 0 to 1, as the
        /// camera glass would measure the room behind a panel.</summary>
        private static float BackdropLuma(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return 0.45f;
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            float sum = 0f;
            int n = 0;
            for (int y = tex.height / 5; y < tex.height * 4 / 5; y += 8)
                for (int x = tex.width / 5; x < tex.width * 4 / 5; x += 8)
                {
                    Color c = tex.GetPixel(x, y);
                    sum += 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                    n++;
                }
            UnityEngine.Object.DestroyImmediate(tex);
            return n > 0 ? sum / n : 0.45f;
        }

        // ------------------------------------------------------------------
        // Entry points
        // ------------------------------------------------------------------

        /// <summary>The sample card in every variant over every backdrop:
        /// glass-{variant}-{backdrop}.png.</summary>
        [MenuItem("PianoGlass/Preview/Overhaul Glass Sheet")]
        public static void RenderGlassSheet() => Run(output =>
        {
            string list = GlassPreview.Arg("-previewVariants");
            string[] variants = string.IsNullOrEmpty(list) ? Variants : list.Split(';');
            foreach (string backdrop in Backdrops())
                foreach (string variant in variants)
                {
                    Kit.WideHalo = variant.EndsWith("+halo");
                    Prepare(variant, backdrop);
                    var k = new Kit(Variant(variant), new Vector3(0f, 0f, -0.75f));
                    SampleCard(k);
                    k.Capture(backdrop, Path.Combine(output, $"glass-{variant}-{Slug(backdrop)}.png"));
                }
        });

        // ------------------------------------------------------------------
        // Layouts
        // ------------------------------------------------------------------

        /// <summary>A settings card in picture 01's style: one toggle row, a
        /// dotted slider, colour swatches and a pill bar (picture 03).</summary>
        private static void SampleCard(Kit k)
        {
            Transform root = k.Root(Vector3.zero);
            const float w = 320f, h = 300f, left = -w * 0.5f + 22f, inner = w - 44f;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);

            float y = h * 0.5f - 24f;
            k.Glass(root, GlassStyle.Row, new Vector2(left + 18f, y - 18f), new Vector2(36f, 36f), 1.4f);
            k.Text(root, "<b>C</b>", 20f, k.Primary, new Vector2(left + 18f, y - 18f), Anchor.Centre, 36f);
            k.Text(root, "<b>Note colours</b>", 19f, k.Primary, new Vector2(left + 48f, y - 1f), Anchor.TopLeft, 220f);
            k.Text(root, "How the falling notes look", 13f, k.Secondary, new Vector2(left + 48f, y - 22f), Anchor.TopLeft, 220f);

            y -= 66f;
            k.Glass(root, GlassStyle.Row, new Vector2(0f, y), new Vector2(inner, 40f), 1.4f);
            k.Text(root, "Show combo", 15f, k.Primary, new Vector2(left + 14f, y), Anchor.Left, 200f);
            k.Toggle(root, new Vector2(left + inner - 34f, y), true);

            y -= 40f;
            k.Text(root, "Note size", 13f, k.Secondary, new Vector2(left + 2f, y), Anchor.Left, 200f);
            y -= 22f;
            k.Slider(root, new Vector2(0f, y), inner, 5, 1);

            y -= 34f;
            k.Text(root, "Colours", 13f, k.Secondary, new Vector2(left + 2f, y), Anchor.Left, 200f);
            y -= 26f;
            Color[] swatches =
            {
                GlassTokens.Hex("#E8B86D"), GlassTokens.Hex("#66ADF2"), GlassTokens.Hex("#B49CF0"),
                GlassTokens.Hex("#3DDC97"), GlassTokens.Hex("#FF6B5B"), GlassTokens.Hex("#F4F6F8"),
            };
            for (int i = 0; i < swatches.Length; i++)
                k.Swatch(root, new Vector2(left + 16f + i * 44f, y), 30f, swatches[i], i == 1);

            y -= 46f;
            k.PillBar(root, new Vector2(0f, y), new Vector2(inner, 40f), new[] { "Left", "Right", "Both" }, 1);
        }

        // ------------------------------------------------------------------
        // Plumbing
        // ------------------------------------------------------------------

        private static void Run(Action<string> body)
        {
            int exit = 0;
            try
            {
                string output = GlassPreview.Arg("-previewOut") ?? "Logs/overhaul-preview";
                Directory.CreateDirectory(output);
                body(output);
                Debug.Log($"[OverhaulPreview] wrote {Path.GetFullPath(output)}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[OverhaulPreview] failed: {e}");
                exit = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(exit);
        }

        private static IEnumerable<string> Backdrops()
        {
            string arg = GlassPreview.Arg("-previewBackdrops");
            if (string.IsNullOrEmpty(arg)) return new[] { "" };
            return arg.Split(';');
        }

        private static string Slug(string path) =>
            string.IsNullOrEmpty(path) ? "grey" : Path.GetFileNameWithoutExtension(path);

        public enum Anchor { TopLeft, Top, TopRight, Left, Centre, Right }

        /// <summary>A throwaway scene with a preview camera, and helpers that
        /// lay glass and text out in canvas millimetres.</summary>
        private sealed class Kit
        {
            public readonly GlassTokens Tokens;
            public readonly Color Primary, Secondary;
            private readonly Camera _cam;
            private readonly Material _glass, _textMat;
            private readonly TMP_FontAsset _font;

            public Kit(GlassTokens tokens, Vector3 cameraPosition, float fov = 40f)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Tokens = tokens;
                Primary = tokens.TextPrimary;
                Secondary = tokens.TextSecondary;
                _glass = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                _font = GlassFont.GetOrCreate();
                _textMat = GlassTextMaterial.GetOrCreate(_font);


                var camGo = new GameObject("PreviewCamera");
                _cam = camGo.AddComponent<Camera>();
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _cam.fieldOfView = fov;
                _cam.nearClipPlane = 0.05f;
                _cam.allowHDR = false;
                _cam.allowMSAA = true;
                camGo.transform.position = cameraPosition;
                if (WideHalo && HaloFont.Get(_font, out TMP_FontAsset halo, out Material haloMat))
                {
                    _font = halo;
                    _textMat = haloMat;
                }
                // Dark text on light glass: no dark shadow under it.
                if (LightGlass && _font != null) _textMat = _font.material;
                _cam.aspect = GlassPreview.Width / (float)GlassPreview.Height;
                if (Digits)
                {
                    Material shared = GlassDigitsMaterial.GetOrCreate(_font);
                    if (shared != null)
                    {
                        _digits = new Material(shared) { hideFlags = HideFlags.HideAndDontSave };
                        if (LightGlass)
                        {
                            _digits.SetFloat("_Ink", 1f);
                            _digits.SetFloat("_Shade", 0f);
                        }
                    }
                }
            }

            public void LookAt(Vector3 target) => _cam.transform.LookAt(target);

            /// <summary>A root in canvas millimetres at a world position (metres).</summary>
            public Transform Root(Vector3 position, float yawDegrees = 0f, float pitchDegrees = 0f)
            {
                var root = new GameObject("Root").transform;
                root.localScale = Vector3.one * Mm;
                root.position = position;
                root.rotation = Quaternion.Euler(pitchDegrees, yawDegrees, 0f);
                return root;
            }

            /// <summary>One glass surface, centred at <paramref name="centre"/>
            /// (mm), <paramref name="depth"/> mm behind the root's plane.</summary>
            public void Glass(Transform parent, GlassStyle style, Vector2 centre, Vector2 size, float depth,
                              Color? tint = null, bool plain = false, int order = -1, float angle = 0f,
                              float radiusMm = -1f)
            {
                var go = new GameObject($"Glass_{style}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(centre.x, centre.y, depth);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                var mesh = new Mesh();
                Vector2 half = size * 0.5f * Mm;
                GlassLayer layer = Tokens.Layer(style);
                bool shadowed = !plain && layer.shadow > 0f;
                GlassPanel.BuildQuad(mesh, half, Mm, shadowed ? Tokens.shadowSize : 0f, shadowed ? Tokens.shadowDrop : 0f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _glass;
                // Transparent things sort by distance, and a pill off to the
                // side of a panel is further from the eye than the panel's
                // centre: without an order the panel draws over it.
                renderer.sortingOrder = order >= 0 ? order : style == GlassStyle.Panel ? 0 : style == GlassStyle.Row ? 1 : 2;
                var block = new MaterialPropertyBlock();
                GlassPanel.Apply(block, Tokens, style, half, tint);
                if (plain)
                {
                    foreach (string p in new[] { "_BevelLight", "_BackLight", "_SheenStrength", "_FresnelStrength",
                                                 "_ChromaStrength", "_TopGlow", "_EdgeMilk", "_RimLight", "_Glint",
                                                 "_InnerShadow", "_ShadowStrength" })
                        block.SetFloat(p, 0f);
                    block.SetColor("_HairlineColor", Color.clear);
                }
                if (radiusMm >= 0f) block.SetFloat("_Radius", GlassShape.ClampRadius(radiusMm * Mm, half));
                renderer.SetPropertyBlock(block);
                if (style == GlassStyle.Panel && DebugLog)
                {
                    var check = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(check);
                    Debug.Log($"[OverhaulPreview] panel: token alpha {layer.tint.a}, block tint {check.GetColor("_Tint")}, " +
                              $"chroma {check.GetFloat("_ChromaStrength")}, glint {check.GetFloat("_Glint")}, " +
                              $"shader {_glass.shader.name} has _Glint: {_glass.shader.FindPropertyIndex("_Glint") >= 0}, " +
                              $"mat chroma {_glass.GetFloat("_ChromaStrength")}");
                }
            }

            public static bool DebugLog = false;
            /// <summary>Set per render (2026-12-06): the backdrop, blurred, is
            /// the room camera's picture; light text gets a soft shade (A);
            /// the glass is light with dark text (B, bright room); the big
            /// numbers are glass digits.</summary>
            public static bool RoomFromBackdrop, ShadeText, LightGlass, Digits;
            public Material DigitMaterial => _digits;
            private Material _digits;
            /// <summary>Set per render: text gets a wide soft dark glow, so
            /// the glass behind it can stay clear.</summary>
            public static bool WideHalo;

            public TextMeshPro Text(Transform parent, string text, float size, Color colour, Vector2 at,
                                    Anchor anchor, float width, float wrapHeight = 0f, bool noShadow = false)
            {
                var go = new GameObject("Text");
                go.transform.SetParent(parent, false);
                var tmp = go.AddComponent<TextMeshPro>();
                if (_font != null) tmp.font = _font;
                if (noShadow && _font != null) tmp.fontSharedMaterial = _font.material;
                else if (_textMat != null) tmp.fontSharedMaterial = _textMat;
                tmp.text = text;
                tmp.fontSize = size * 10f;   // a 3D TextMeshPro's size is in tenths of a unit
                tmp.color = colour;
                tmp.textWrappingMode = wrapHeight > 0f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                tmp.sortingOrder = 10;
                float hgt = wrapHeight > 0f ? wrapHeight : size * 1.6f;
                (Vector2 pivot, TextAlignmentOptions align) = anchor switch
                {
                    Anchor.TopLeft => (new Vector2(0f, 1f), TextAlignmentOptions.TopLeft),
                    Anchor.Top => (new Vector2(0.5f, 1f), TextAlignmentOptions.Top),
                    Anchor.TopRight => (new Vector2(1f, 1f), TextAlignmentOptions.TopRight),
                    // Middle, not Midline: Midline centres each string on its own
                    // letters, so "wrong notes" (a g that hangs down) sat higher
                    // than "missed notes". Middle centres on the font's line, so
                    // every label in a row shares one baseline.
                    Anchor.Left => (new Vector2(0f, 0.5f), TextAlignmentOptions.Left),
                    Anchor.Right => (new Vector2(1f, 0.5f), TextAlignmentOptions.Right),
                    _ => (new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center),
                };
                tmp.alignment = align;
                tmp.rectTransform.pivot = pivot;
                tmp.rectTransform.sizeDelta = new Vector2(width, hgt);
                go.transform.localPosition = new Vector3(at.x, at.y, -0.5f);
                return tmp;
            }

            /// <summary>The y to give a centred text of <paramref name="size"/>
            /// so its baseline lands on <paramref name="baselineY"/>: lines up
            /// texts of different sizes in one row.</summary>
            public float OnBaseline(float baselineY, float size)
            {
                if (_font == null) return baselineY;
                var f = _font.faceInfo;
                return baselineY + (f.ascentLine + f.descentLine) * 0.5f / f.pointSize * size;
            }

            /// <summary>An iOS-style switch: a pill track, a white knob.</summary>
            public void Toggle(Transform parent, Vector2 centre, bool on)
            {
                Glass(parent, GlassStyle.Pill, centre, new Vector2(46f, 26f), 1.0f,
                      on ? new Color(0.24f, 0.86f, 0.59f, 0.85f) : (Color?)null, order: 3);
                Glass(parent, GlassStyle.Pill, centre + new Vector2(on ? 10f : -10f, 0f), new Vector2(22f, 22f), 0.6f,
                      new Color(0.97f, 0.98f, 1f, 0.95f), order: 4);
            }

            /// <summary>Picture 01's dotted slider: a track, step dots, a knob.</summary>
            public void Slider(Transform parent, Vector2 centre, float width, int steps, int value)
            {
                Glass(parent, GlassStyle.Pill, centre, new Vector2(width, 26f), 1.0f, order: 2);
                float start = centre.x - width * 0.5f + 13f, pitch = (width - 26f) / (steps - 1);
                for (int i = 0; i < steps; i++)
                    if (i != value)
                        Glass(parent, GlassStyle.Pill, new Vector2(start + i * pitch, centre.y), new Vector2(5f, 5f), 0.8f,
                              new Color(1f, 1f, 1f, 0.45f), true, order: 3);
                Glass(parent, GlassStyle.Pill, new Vector2(start + value * pitch, centre.y), new Vector2(22f, 22f), 0.6f,
                      new Color(0.97f, 0.98f, 1f, 0.95f), order: 4);
            }

            /// <summary>A colour swatch; the picked one wears a ring.</summary>
            public void Swatch(Transform parent, Vector2 centre, float size, Color colour, bool picked, bool faded = false)
            {
                if (picked)
                    Glass(parent, GlassStyle.Pill, centre, new Vector2(size + 8f, size + 8f), 1.2f, new Color(1f, 1f, 1f, 0.30f), order: 3);
                colour.a = faded ? 0.22f : 0.95f;
                Glass(parent, GlassStyle.Pill, centre, new Vector2(size, size), 0.8f, colour, order: 4);
            }

            /// <summary>Picture 03: pill buttons in a pill bar; the picked one
            /// gets its own lighter pill.</summary>
            public void PillBar(Transform parent, Vector2 centre, Vector2 size, string[] labels, int picked,
                                float fontSize = 15f)
            {
                Glass(parent, GlassStyle.Pill, centre, size, 1.4f, order: 2);
                float cell = (size.x - 8f) / labels.Length;
                for (int i = 0; i < labels.Length; i++)
                {
                    float cx = centre.x - size.x * 0.5f + 4f + cell * (i + 0.5f);
                    if (i == picked)
                        Glass(parent, GlassStyle.Pill, new Vector2(cx, centre.y), new Vector2(cell, size.y - 8f), 1.0f,
                              new Color(0.92f, 0.94f, 0.97f, 0.28f), order: 3);
                    Text(parent, i == picked ? $"<b>{labels[i]}</b>" : labels[i], fontSize,
                         i == picked ? Primary : Secondary, new Vector2(cx, centre.y), Anchor.Centre, cell);
                }
            }

            /// <summary>A free pill button.</summary>
            public void Button(Transform parent, Vector2 centre, Vector2 size, string label, bool prominent = false,
                               float fontSize = 17f, int order = 2, bool free = false)
            {
                if (free)
                {
                    // On its own, not on a panel: the panel's dense glass, or
                    // it vanishes against a white wall.
                    Color body = Tokens.Layer(GlassStyle.Panel).tint;
                    if (prominent) body = new Color(0.30f, 0.32f, 0.36f, Mathf.Max(body.a, 0.80f));
                    Glass(parent, GlassStyle.Panel, centre, size, 1.0f, body, order: 0, radiusMm: size.y * 0.5f);
                }
                else
                    Glass(parent, GlassStyle.Pill, centre, size, 1.0f,
                          prominent ? new Color(0.92f, 0.94f, 0.97f, 0.28f) : (Color?)null, order: order);
                Text(parent, prominent ? $"<b>{label}</b>" : label, fontSize, Primary, centre, Anchor.Centre, size.x);
            }

            /// <summary>The app's own glass parts, for building a real screen's
            /// view here: the picture is then the shipping code, not a copy.</summary>
            public GlassBuilder Builder => new GlassBuilder((_font, _textMat, _glass, Tokens)) { DigitMaterial = _digits };

            /// <summary>A world-space canvas like the app's panels (1 unit = 1 mm),
            /// with panel glass exactly its size, at a world position (metres).</summary>
            public RectTransform Canvas(Vector3 position, Vector2 size)
            {
                var go = new GameObject("Canvas", typeof(RectTransform));
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = _cam;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = size;
                rt.position = position;
                rt.localScale = Vector3.one * Mm;
                var glass = go.AddComponent<GlassPanel>();
                glass.Init(_glass, Tokens, GlassStyle.Panel, Vector2.zero, 0.002f);
                glass.SetSortingOrder(GlassLayout.SortingOrder(GlassStyle.Panel));
                return rt;
            }

            public void Capture(string backdrop, string output)
            {
                // Real screens: glass is built in LateUpdate in the app, which
                // edit mode never runs, and canvases draw their text on demand.
                foreach (GlassPanel g in UnityEngine.Object.FindObjectsByType<GlassPanel>())
                    if (g.isActiveAndEnabled) g.RebuildNow();
                UnityEngine.Canvas.ForceUpdateCanvases();
                foreach (TMP_Text t in UnityEngine.Object.FindObjectsByType<TMP_Text>())
                    t.ForceMeshUpdate();
                if (ShadeText) Shade();
                RenderTexture room = RoomFromBackdrop ? Room(backdrop) : null;
                try
                {
                    GlassPreview.CaptureOver(_cam, backdrop, output);
                }
                finally
                {
                    RoomGlass.Off();
                    if (room != null) room.Release();
                }
            }

            /// <summary>Idea A: a TextShade on every surface that holds text, as
            /// the app would put one on each panel.</summary>
            private void Shade()
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/GlassScrim.shader");
                if (shader == null) throw new Exception("GlassScrim.shader not found");
                var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                var planes = new HashSet<Transform>();
                foreach (TMP_Text t in UnityEngine.Object.FindObjectsByType<TMP_Text>())
                {
                    var canvas = t.GetComponentInParent<UnityEngine.Canvas>();
                    planes.Add(canvas != null ? canvas.rootCanvas.transform : t.transform.parent);
                }
                foreach (Transform plane in planes)
                {
                    // Under the pills, over the panel and rows: app canvases
                    // sort glass -6..-3; the mock-ups 0..4.
                    bool app = plane.GetComponent<UnityEngine.Canvas>() != null;
                    TextShade.Add(plane, mat, app ? -4 : 1).Rebuild();
                }
            }

            /// <summary>The backdrop, blurred the way RoomCamera blurs the real
            /// room, mapped so each pixel finds the backdrop right behind it.</summary>
            private RenderTexture Room(string backdrop)
            {
                var src = new Texture2D(2, 2);
                if (!string.IsNullOrEmpty(backdrop) && File.Exists(backdrop)) src.LoadImage(File.ReadAllBytes(backdrop));
                else
                {
                    src = new Texture2D(4, 4);
                    var grey = new Color[16];
                    for (int i = 0; i < 16; i++) grey[i] = new Color(0.45f, 0.45f, 0.45f, 1f);
                    src.SetPixels(grey);
                    src.Apply();
                }
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/RoomBlur.shader");
                if (shader == null) throw new Exception("RoomBlur.shader not found");
                var blur = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                float fovX = 2f * Mathf.Atan(Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * _cam.aspect) * Mathf.Rad2Deg;
                RenderTexture target = RoomBlur.MakeTarget(RoomBlur.SizeFor(fovX, _cam.aspect));
                RoomBlur.Run(src, target, blur);
                UnityEngine.Object.DestroyImmediate(src);
                UnityEngine.Object.DestroyImmediate(blur);
                RoomGlass.Set(target, RoomProjection.FromCamera(_cam.projectionMatrix, _cam.worldToCameraMatrix), Color.white);
                return target;
            }
        }
    }
}
