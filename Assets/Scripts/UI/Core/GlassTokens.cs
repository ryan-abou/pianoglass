using System;
using PianoGlass.Song;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>Which layer of glass a surface is: the panel itself, a row
    /// nested inside it (iOS grouped style), or a pill (buttons, chips,
    /// heat cells).</summary>
    public enum GlassStyle { Panel, Row, Pill }

    /// <summary>How bright the player's room is, which picks the panel glass
    /// (decided 2026-12-02): Bright uses the dense body that reads on a white
    /// wall; Dim uses the lit body, a little lighter than the room, so the
    /// keys show through it.</summary>
    public enum RoomLight { Bright, Dim }

    /// <summary>The per-layer look. Radii in metres; a pill's radius is
    /// always half its height and ignores <see cref="cornerRadius"/>.</summary>
    [Serializable]
    public struct GlassLayer
    {
        [Tooltip("Body colour; alpha is how much of the room it covers. Dark enough " +
                 "that light text reads over a bright window.")]
        public Color tint;
        [Tooltip("Corner radius, metres. Nested layers use a smaller one so the " +
                 "curves stay concentric.")]
        public float cornerRadius;
        [Tooltip("Width of the thick-glass edge, metres: where the bevel catches light.")]
        public float bevelWidth;
        [Range(0f, 2f)] public float bevelLight;
        [Range(0f, 0.3f)] public float topGlow;

        [Header("Thick glass (v3)")]
        [Tooltip("How much cloudier the thick edge is than the clear middle.")]
        [Range(0f, 0.6f)] public float edgeMilk;
        [Tooltip("The bright rim all the way round the edge.")]
        [Range(0f, 1.5f)] public float rimLight;
        [Tooltip("The sharp highlight where the curved edge faces the light.")]
        [Range(0f, 2f)] public float glint;
        [Tooltip("The thin dark line just inside the rim, away from the light.")]
        [Range(0f, 0.6f)] public float innerShadow;
        [Tooltip("The soft shadow outside the shape, darkening the room. 0 for none.")]
        [Range(0f, 0.6f)] public float shadow;

        [Header("The room camera (v4)")]
        [Tooltip("How much of the blurred room from the room camera replaces the " +
                 "passthrough behind this glass. 0 keeps the plain look.")]
        [Range(0f, 1f)] public float room;
        [Tooltip("A milky white lift over that room (9:41's body is 12-20%).")]
        [Range(0f, 0.8f)] public float lift;
        [Tooltip("How far in the edge takes the room from, metres at the room: " +
                 "the rim magnifies like a lens.")]
        [Range(0f, 0.1f)] public float refract;
    }

    /// <summary>
    /// The shared look of every menu and panel (Liquid Glass, decided
    /// 2026-10-30; v2 on 2026-11-03 after Ryan's reference images: Apple's
    /// WWDC25 glass, the iOS 26 grouped settings, ElementsKit's hairline
    /// card). One asset, Assets/UI/GlassTokens.asset, made by SceneSetup,
    /// that every glass surface reads -- a tuning round edits one file.
    ///
    /// v3 (2026-12-02, the visual overhaul): thick glass after Apple's
    /// "9:41" (bright rim all round, glints, milky edge, soft shadow, no
    /// rainbow), and two panel bodies picked by <see cref="Room"/>.
    ///
    /// The outcome colours are not copied here: they come straight from
    /// OutcomeTint, so a results card can never show a different mint from
    /// the slabs.
    /// </summary>
    [CreateAssetMenu(menuName = "PianoGlass/Glass Tokens", fileName = "GlassTokens")]
    public sealed class GlassTokens : ScriptableObject
    {
        public static readonly Color DefaultTextPrimary = Hex("#F4F6F8");
        /// <summary>Was #A3AEBA; lifted again on 2026-12-02 because grey labels
        /// faded on the dense glass over a white wall in the overhaul previews.</summary>
        public static readonly Color DefaultTextSecondary = Hex("#D3D9E0");

        /// <summary>The player's room light, app-wide, like NotePalette.Active.
        /// Changing it raises <see cref="RoomChanged"/> so every panel redraws.</summary>
        public static RoomLight Room
        {
            get => _room;
            set
            {
                if (value == _room) return;
                _room = value;
                RoomChanged?.Invoke();
            }
        }
        private static RoomLight _room = RoomLight.Bright;
        public static event Action RoomChanged;

        /// <summary>PlayerPrefs key for the player's answer. Missing means
        /// never asked: the first-time setup asks, and until then it is Bright.</summary>
        public const string RoomKey = "glass.room";

        /// <summary>True once the player has answered "bright or dim?".</summary>
        public static bool RoomChosen => PlayerPrefs.HasKey(RoomKey);

        /// <summary>The player's answer, from setup or Settings: applied and saved.</summary>
        public static void ChooseRoom(RoomLight room)
        {
            PlayerPrefs.SetInt(RoomKey, (int)room);
            PlayerPrefs.Save();
            Room = room;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadRoom()
        {
            int saved = PlayerPrefs.GetInt(RoomKey, (int)RoomLight.Bright);
            _room = saved == (int)RoomLight.Dim ? RoomLight.Dim : RoomLight.Bright;
        }

        [Header("Layers")]
        [Tooltip("The panel body in a bright room: covers 76% of the room so " +
                 "white text reads even on a white wall (overhaul previews, 2026-12-02).")]
        public GlassLayer panel = new GlassLayer
        {
            tint = new Color(0.12f, 0.13f, 0.15f, 0.76f),
            cornerRadius = 0.030f, bevelWidth = 0.011f, bevelLight = 0.45f, topGlow = 0.05f,
            edgeMilk = 0.16f, rimLight = 1.1f, glint = 2.2f, innerShadow = 0.25f, shadow = 0.25f,
        };
        [Tooltip("The panel body in a dim room: a little lighter than the room " +
                 "and only 36% cover, so the keys show through (the 9:41 look).")]
        public GlassLayer panelDim = new GlassLayer
        {
            tint = new Color(0.46f, 0.48f, 0.52f, 0.36f),
            cornerRadius = 0.030f, bevelWidth = 0.011f, bevelLight = 0.45f, topGlow = 0.05f,
            edgeMilk = 0.30f, rimLight = 1.1f, glint = 2.2f, innerShadow = 0.25f, shadow = 0.25f,
        };
        public GlassLayer row = new GlassLayer
        {
            tint = new Color(0.55f, 0.58f, 0.62f, 0.12f),
            cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.3f, topGlow = 0.03f,
            edgeMilk = 0.10f, rimLight = 0.35f, glint = 0.45f,
        };
        public GlassLayer pill = new GlassLayer
        {
            tint = new Color(0.62f, 0.65f, 0.70f, 0.18f),
            cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.4f, topGlow = 0.05f,
            edgeMilk = 0.16f, rimLight = 0.6f, glint = 0.8f, innerShadow = 0.08f, shadow = 0.10f,
        };

        [Header("Light")]
        [Tooltip("Where the light comes from, in the panel's plane: x right, y up.")]
        public Vector2 lightDirection = new Vector2(-0.45f, 1f);
        [Tooltip("How far the highlights slide as the head moves.")]
        [Range(0f, 2f)] public float parallax = 0.8f;
        [Tooltip("The opposite edge's inner reflection, as a fraction of the lit edge.")]
        [Range(0f, 1f)] public float backLight = 0.35f;

        [Tooltip("How tight the glint is: higher keeps it nearer the corner facing the light.")]
        [Range(1f, 16f)] public float glintPower = 3.5f;
        [Tooltip("How far the soft shadow reaches, metres.")]
        public float shadowSize = 0.014f;
        [Tooltip("How far below the shape the shadow is dropped, metres.")]
        public float shadowDrop = 0.005f;

        [Tooltip("The rim on edges facing away from the light, as a fraction of the lit " +
                 "edge (9:41: sides about 35%).")]
        [Range(0f, 1f)] public float rimFloor = 0.55f;
        [Tooltip("How much the rim on the edge facing down catches (9:41: 65% of the top).")]
        [Range(0f, 1f)] public float rimBack = 0f;
        [Tooltip("How much of the room's colour the rim takes, with the room camera.")]
        [Range(0f, 1f)] public float rimTint = 0f;

        [Header("Hairline")]
        public Color hairlineColor = new Color(1f, 1f, 1f, 0.55f);
        [Tooltip("Metres. Kept above a pixel by the shader so it never shimmers.")]
        public float hairlineWidth = 0.0006f;

        [Header("Sheen")]
        [Tooltip("The soft diagonal highlight across the body.")]
        [Range(0f, 0.5f)] public float sheenStrength = 0.025f;
        [Tooltip("Fresnel at grazing angles.")]
        [Range(0f, 1f)] public float fresnelStrength = 0.12f;

        [Header("Edge colour")]
        [Tooltip("The faint rainbow fringe along the bottom edge (WWDC). 0 turns it off; " +
                 "off since v3, because 9:41 has none.")]
        [Range(0f, 1f)] public float chromaStrength = 0f;

        [Header("Text")]
        public Color textPrimary = DefaultTextPrimary;
        public Color textSecondary = DefaultTextSecondary;

        public Color Hit => OutcomeTint.Hit;
        public Color Missed => OutcomeTint.Missed;
        public Color Wrong => OutcomeTint.Wrong;

        /// <summary>The look of one layer; the panel body follows <see cref="Room"/>.</summary>
        public GlassLayer Layer(GlassStyle style) =>
            style == GlassStyle.Row ? row : style == GlassStyle.Pill ? pill
            : Room == RoomLight.Dim ? panelDim : panel;

        /// <summary>"#RRGGBB" or "#RRGGBBAA"; magenta for anything else, so a
        /// typo is obvious on the headset rather than silently black.</summary>
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}
