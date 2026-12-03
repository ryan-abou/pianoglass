using System.Globalization;
using System.Text;
using UnityEngine;

namespace PianoGlass.Song
{
    /// <summary>The five note colours the player picks (#10), in save order.</summary>
    public enum NoteColourSlot { LeftHand, RightHand, Correct, Wrong, Missed }

    /// <summary>
    /// The player's note colours (#10, Ryan 2026-12-02: a smooth colour ring,
    /// similar colours allowed). Each colour is a hue the player drags to and
    /// one of three strengths; the app picks saturation and brightness, so
    /// every colour reads over the room. Missed uses dim strengths: a missed
    /// note should look faded. Presets are the starting points, one of them
    /// colour-blind safe (Okabe-Ito).
    ///
    /// Saved in PlayerPrefs as six hex colours (the five slots, then the
    /// all-notes colour, which follows the preset), and applied to the
    /// running app's NotePalette, which every note and key reads each frame.
    /// </summary>
    public static class NoteColours
    {
        public const string PrefKey = "notes.colours", PresetKey = "notes.preset";
        public const int SlotCount = 5;
        /// <summary>The preset name shown once a colour was changed by hand.</summary>
        public const string Custom = "Custom";

        public static readonly string[] StrengthNames = { "Soft", "Normal", "Bold" };
        private static readonly Vector2[] Bright = { new Vector2(0.38f, 0.96f), new Vector2(0.58f, 0.94f), new Vector2(0.80f, 0.92f) };
        private static readonly Vector2[] Dim = { new Vector2(0.12f, 0.50f), new Vector2(0.20f, 0.43f), new Vector2(0.32f, 0.38f) };

        public sealed class Preset
        {
            public readonly string Name;
            /// <summary>The five slots, then the all-notes colour.</summary>
            public readonly Color[] Colours;

            public Preset(string name, params string[] hex)
            {
                Name = name;
                Colours = new Color[hex.Length];
                for (int i = 0; i < hex.Length; i++) Colours[i] = Hex(hex[i]);
            }
        }

        /// <summary>Every preset keeps all six colours at least 0.31 apart
        /// (NotePalette's rule is 0.25). Classic is the app's original set.</summary>
        public static readonly Preset[] Presets =
        {
            new Preset("Classic", "E8B86D", "66ADF2", "3DDC97", "FF6B5B", "5A636E", "B49CF0"),
            new Preset("Ocean", "4FD1C5", "8C9EFF", "F4F6F8", "FF6B5B", "5A636E", "F2A6D8"),
            new Preset("Sunset", "FFB35C", "E57BC4", "3DDC97", "FF4D4D", "5A636E", "9DD9F5"),
            new Preset("Forest", "E9C46A", "7FB7A8", "F4F6F8", "FF6B5B", "5A636E", "C9A0DC"),
            new Preset("Colour-blind safe", "F0E442", "56B4E9", "F4F6F8", "D55E00", "5A636E", "CC79A7"),
        };

        /// <summary>The colour for a ring position: <paramref name="hue"/> in
        /// degrees, 0 red at the top, going round like a clock.</summary>
        public static Color FromHue(float hue, int strength, bool dim)
        {
            Vector2 sv = (dim ? Dim : Bright)[Mathf.Clamp(strength, 0, 2)];
            return Color.HSVToRGB(Mathf.Repeat(hue, 360f) / 360f, sv.x, sv.y);
        }

        /// <summary>Where a colour sits on the ring, degrees.</summary>
        public static float HueOf(Color c)
        {
            Color.RGBToHSV(c, out float h, out _, out _);
            return h * 360f;
        }

        /// <summary>The strength closest to a colour (a preset's colours sit
        /// between them): the bar shows this one.</summary>
        public static int NearestStrength(Color c, bool dim)
        {
            Color.RGBToHSV(c, out _, out float s, out float v);
            Vector2[] options = dim ? Dim : Bright;
            int best = 0;
            for (int i = 1; i < options.Length; i++)
                if (Vector2.Distance(options[i], new Vector2(s, v)) < Vector2.Distance(options[best], new Vector2(s, v)))
                    best = i;
            return best;
        }

        public static bool IsDim(NoteColourSlot slot) => slot == NoteColourSlot.Missed;

        /// <summary>Six colours as "E8B86D,66ADF2,..." for PlayerPrefs.</summary>
        public static string Save(Color[] colours)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < colours.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(ColorUtility.ToHtmlStringRGB(colours[i]));
            }
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Save"/>'s text back; false for anything
        /// that isn't exactly six colours, so a broken save falls back to
        /// the preset.</summary>
        public static bool TryLoad(string text, out Color[] colours)
        {
            colours = null;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split(',');
            if (parts.Length != SlotCount + 1) return false;
            var result = new Color[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length != 6 || !int.TryParse(parts[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                    return false;
                result[i] = Hex(parts[i]);
            }
            colours = result;
            return true;
        }

        /// <summary>The palette's six colours, in save order.</summary>
        public static Color[] Read(NotePalette p) =>
            new[] { p.leftHand, p.rightHand, p.hit, p.wrong, p.missed, p.allNotes };

        public static void Write(NotePalette p, Color[] c)
        {
            p.leftHand = c[0];
            p.rightHand = c[1];
            p.hit = c[2];
            p.wrong = c[3];
            p.missed = c[4];
            p.allNotes = c[5];
        }

        public static Color Get(NotePalette p, NoteColourSlot slot) => Read(p)[(int)slot];

        public static void Set(NotePalette p, NoteColourSlot slot, Color c)
        {
            Color[] all = Read(p);
            all[(int)slot] = c;
            Write(p, all);
        }

        // ---- PlayerPrefs ------------------------------------------------------

        /// <summary>The saved colours, if any, onto <paramref name="p"/>.</summary>
        public static void LoadInto(NotePalette p)
        {
            if (TryLoad(PlayerPrefs.GetString(PrefKey, ""), out Color[] saved)) Write(p, saved);
        }

        /// <summary>Remembers <paramref name="p"/>'s colours and which preset
        /// they are (<see cref="Custom"/> once changed by hand).</summary>
        public static void Remember(NotePalette p, string preset)
        {
            PlayerPrefs.SetString(PrefKey, Save(Read(p)));
            PlayerPrefs.SetString(PresetKey, preset);
            PlayerPrefs.Save();
        }

        public static string RememberedPreset => PlayerPrefs.GetString(PresetKey, Presets[0].Name);

        private static Color Hex(string hex)
        {
            int v = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }
    }
}
