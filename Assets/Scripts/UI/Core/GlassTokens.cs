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

    /// <summary>The player's glass setting (2026-12-06, Ryan's pick after the
    /// round 8 previews): Light is milky white glass with dark text, like iOS
    /// light mode; Dark is clear glass with white text, like 9:41; Auto picks
    /// Light in a bright room and Dark in a dim one, from the room camera.</summary>
    public enum GlassLook { Auto, Light, Dark }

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
        /// <summary>Dark text for light glass (round 8 preview B).</summary>
        public static readonly Color DefaultTextPrimaryLight = new Color(0.08f, 0.09f, 0.11f);
        public static readonly Color DefaultTextSecondaryLight = new Color(0.25f, 0.28f, 0.32f);

        /// <summary>The player's Light / Dark / Auto setting (not saved: see
        /// <see cref="ChooseLook"/>).</summary>
        public static GlassLook Look
        {
            get => _look;
            set
            {
                if (value == _look) return;
                _look = value;
                UpdateLook();
            }
        }
        private static GlassLook _look = GlassLook.Auto;
        public const string LookKey = "glass.look";

        /// <summary>What the glass is right now: light glass with dark text, or
        /// not. Auto follows the room camera, or without it the room light
        /// picked in setup (a bright room gets light glass).</summary>
        public static bool IsLight { get; private set; }
        private static bool _roomWasOn;

        /// <summary>The room camera's verdict, for Auto (RoomCamera sets it).</summary>
        public static bool RoomIsBright { get; private set; }

        public static void ChooseLook(GlassLook look)
        {
            PlayerPrefs.SetInt(LookKey, (int)look);
            PlayerPrefs.Save();
            Look = look;
        }

        public static void SetRoomBright(bool bright)
        {
            RoomIsBright = bright;
            UpdateLook();
        }

        /// <summary>Works out <see cref="IsLight"/> again (also when the room
        /// camera starts or stops) and redraws every panel if it changed.</summary>
        public static void UpdateLook() => UpdateLook(false);

        private static void UpdateLook(bool force)
        {
            bool light = LightFor(_look, RoomGlass.On, RoomIsBright, _room);
            if (!force && light == IsLight && RoomGlass.On == _roomWasOn) return;
            IsLight = light;
            _roomWasOn = RoomGlass.On;
            RoomChanged?.Invoke();
        }

        /// <summary>Light glass or not, for a setting and what is known of the room.</summary>
        public static bool LightFor(GlassLook look, bool cameraOn, bool cameraSaysBright, RoomLight setupRoom) =>
            look == GlassLook.Light
            || (look == GlassLook.Auto && (cameraOn ? cameraSaysBright : setupRoom == RoomLight.Bright));

        /// <summary>The player's room light, app-wide, like NotePalette.Active.
        /// Changing it raises <see cref="RoomChanged"/> so every panel redraws.</summary>
        public static RoomLight Room
        {
            get => _room;
            set
            {
                if (value == _room) return;
                _room = value;
                UpdateLook(true);
            }
        }
        private static RoomLight _room = RoomLight.Bright;
        /// <summary>The glass look changed: the room light, or light and dark glass.</summary>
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
            int look = PlayerPrefs.GetInt(LookKey, (int)GlassLook.Auto);
            _look = look >= 0 && look <= (int)GlassLook.Dark ? (GlassLook)look : GlassLook.Auto;
            IsLight = LightFor(_look, false, false, _room);
            RoomIsBright = _roomWasOn = false;
        }

        [Header("Layers")]
        [Tooltip("The panel body in a bright room without the room camera: covers 76% " +
                 "so white text reads even on a white wall. With the camera, the blurred " +
                 "room with a faint milky lift, like 9:41 (round 8, 2026-12-06).")]
        public GlassLayer panel = new GlassLayer
        {
            tint = new Color(0.12f, 0.13f, 0.15f, 0.76f),
            cornerRadius = 0.030f, bevelWidth = 0.014f, bevelLight = 0.55f, topGlow = 0.03f,
            edgeMilk = 0.14f, rimLight = 1.5f, glint = 0.6f, innerShadow = 0f, shadow = 0f,
            room = 1f, lift = 0.03f, refract = 0.04f,
        };
        [Tooltip("The panel body in a dim room without the room camera: a little lighter " +
                 "than the room and only 36% cover, so the keys show through.")]
        public GlassLayer panelDim = new GlassLayer
        {
            tint = new Color(0.46f, 0.48f, 0.52f, 0.36f),
            cornerRadius = 0.030f, bevelWidth = 0.014f, bevelLight = 0.55f, topGlow = 0.03f,
            edgeMilk = 0.30f, rimLight = 1.5f, glint = 0.6f, innerShadow = 0f, shadow = 0f,
            room = 1f, lift = 0.03f, refract = 0.04f,
        };
        public GlassLayer row = new GlassLayer
        {
            tint = new Color(0.62f, 0.65f, 0.70f, 0.10f),
            cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.2f, topGlow = 0.02f,
            edgeMilk = 0.06f, rimLight = 0.5f, glint = 0.3f,
        };
        public GlassLayer pill = new GlassLayer
        {
            tint = new Color(0.70f, 0.73f, 0.78f, 0.14f),
            cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.25f, topGlow = 0.03f,
            edgeMilk = 0.10f, rimLight = 0.8f, glint = 0.5f,
        };
        [Tooltip("Rows and pills on camera glass: fainter, since the blurred room " +
                 "behind already separates them (the round 8 previews).")]
        public GlassLayer rowCamera = new GlassLayer
        {
            tint = new Color(0.80f, 0.83f, 0.88f, 0.04f),
            cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.12f, topGlow = 0.01f,
            edgeMilk = 0.03f, rimLight = 0.5f, glint = 0.3f,
        };
        public GlassLayer pillCamera = new GlassLayer
        {
            tint = new Color(0.80f, 0.83f, 0.88f, 0.06f),
            cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.15f, topGlow = 0.02f,
            edgeMilk = 0.05f, rimLight = 0.8f, glint = 0.5f,
        };

        [Header("Light glass (round 8 B)")]
        [Tooltip("Milky white glass for dark text: the room shows through softly " +
                 "with the camera; a white frosted body without it.")]
        public GlassLayer panelLight = new GlassLayer
        {
            tint = new Color(0.93f, 0.94f, 0.96f, 0.80f),
            cornerRadius = 0.030f, bevelWidth = 0.014f, bevelLight = 0.3f, topGlow = 0.03f,
            edgeMilk = 0.10f, rimLight = 1.5f, glint = 0.6f,
            room = 1f, lift = 0.62f, refract = 0.04f,
        };
        public GlassLayer rowLight = new GlassLayer
        {
            tint = new Color(0.10f, 0.11f, 0.13f, 0.07f),
            cornerRadius = 0.018f, bevelWidth = 0.005f, bevelLight = 0.12f, topGlow = 0.01f,
            edgeMilk = 0.03f, rimLight = 0.5f, glint = 0.3f,
        };
        public GlassLayer pillLight = new GlassLayer
        {
            tint = new Color(0.12f, 0.13f, 0.15f, 0.10f),
            cornerRadius = 0f, bevelWidth = 0.004f, bevelLight = 0.15f, topGlow = 0.02f,
            edgeMilk = 0.05f, rimLight = 0.8f, glint = 0.5f,
        };

        [Header("Light")]
        [Tooltip("Where the light comes from, in the panel's plane: x right, y up.")]
        public Vector2 lightDirection = new Vector2(0f, 1f);
        [Tooltip("How far the highlights slide as the head moves.")]
        [Range(0f, 2f)] public float parallax = 0.8f;
        [Tooltip("The opposite edge's inner reflection, as a fraction of the lit edge.")]
        [Range(0f, 1f)] public float backLight = 0.45f;

        [Tooltip("How tight the glint is: higher keeps it nearer the corner facing the light.")]
        [Range(1f, 16f)] public float glintPower = 6f;
        [Tooltip("How far the soft shadow reaches, metres.")]
        public float shadowSize = 0.014f;
        [Tooltip("How far below the shape the shadow is dropped, metres.")]
        public float shadowDrop = 0.005f;

        [Tooltip("The rim on edges facing away from the light, as a fraction of the lit " +
                 "edge (9:41: sides about 35%).")]
        [Range(0f, 1f)] public float rimFloor = 0.15f;
        [Tooltip("How much the rim on the edge facing down catches (9:41: 65% of the top).")]
        [Range(0f, 1f)] public float rimBack = 0.45f;
        [Tooltip("How much of the room's colour the rim takes, with the room camera.")]
        [Range(0f, 1f)] public float rimTint = 0.3f;

        [Header("Hairline")]
        public Color hairlineColor = new Color(1f, 1f, 1f, 0.85f);
        [Tooltip("Metres. Kept above a pixel by the shader so it never shimmers.")]
        public float hairlineWidth = 0.0008f;

        [Header("Sheen")]
        [Tooltip("The soft diagonal highlight across the body.")]
        [Range(0f, 0.5f)] public float sheenStrength = 0.01f;
        [Tooltip("Fresnel at grazing angles.")]
        [Range(0f, 1f)] public float fresnelStrength = 0.10f;

        [Header("Edge colour")]
        [Tooltip("The faint rainbow fringe along the bottom edge (WWDC). 0 turns it off; " +
                 "off since v3, because 9:41 has none.")]
        [Range(0f, 1f)] public float chromaStrength = 0f;

        [Header("Text")]
        public Color textPrimary = DefaultTextPrimary;
        public Color textSecondary = DefaultTextSecondary;
        public Color textPrimaryLight = DefaultTextPrimaryLight;
        public Color textSecondaryLight = DefaultTextSecondaryLight;

        /// <summary>The text colours for the glass as it is now (light or dark).</summary>
        public Color TextPrimary => IsLight ? textPrimaryLight : textPrimary;
        public Color TextSecondary => IsLight ? textSecondaryLight : textSecondary;

        public Color Hit => OutcomeTint.Hit;
        public Color Missed => OutcomeTint.Missed;
        public Color Wrong => OutcomeTint.Wrong;

        /// <summary>The look of one layer: light glass when <see cref="IsLight"/>,
        /// else the dark panel body follows <see cref="Room"/>.</summary>
        public GlassLayer Layer(GlassStyle style) =>
            IsLight ? (style == GlassStyle.Row ? rowLight : style == GlassStyle.Pill ? pillLight : panelLight)
            : style == GlassStyle.Row ? (RoomGlass.On ? rowCamera : row)
            : style == GlassStyle.Pill ? (RoomGlass.On ? pillCamera : pill)
            : Room == RoomLight.Dim ? panelDim : panel;

        /// <summary>"#RRGGBB" or "#RRGGBBAA"; magenta for anything else, so a
        /// typo is obvious on the headset rather than silently black.</summary>
        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
    }
}
