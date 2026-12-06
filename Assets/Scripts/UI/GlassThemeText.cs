using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// Light and dark glass for text (2026-12-06). Text is coloured when it
    /// is made, so when the look flips (Settings, or Auto as the room light
    /// changes) this walks every text once: white primary and secondary text
    /// becomes the light glass's dark text and back, and the soft dark shadow
    /// under white text comes off dark text. Accent colours (gold, mint, the
    /// hand colours) are left alone. Glass digits follow on their own through
    /// the _GlassLight shader global.
    /// </summary>
    public static class GlassThemeText
    {
        private static readonly int GlassLightId = Shader.PropertyToID("_GlassLight");
        private static Material _darkText;
        private static GlassTokens _tokens;
        private static bool _wasLight;

        /// <summary>The white text's material and the tokens, from whichever
        /// GlassBuilder is made first.</summary>
        public static void Remember(Material darkText, GlassTokens tokens)
        {
            if (_tokens == null && tokens != null) _tokens = tokens;
            if (_darkText != null || darkText == null) return;
            _darkText = darkText;
            // Started in light glass before any builder existed: the scene's
            // own text still wears the dark shadow.
            if (_wasLight && Application.isPlaying) Walk(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            _wasLight = false;
            GlassTokens.RoomChanged -= OnChanged;
            GlassTokens.RoomChanged += OnChanged;
            OnChanged();
        }

        private static void OnChanged()
        {
            bool light = GlassTokens.IsLight;
            Shader.SetGlobalFloat(GlassLightId, light ? 1f : 0f);
            if (light == _wasLight) return;
            _wasLight = light;
            Walk(light);
        }

        private static void Walk(bool light)
        {
            Color darkP = _tokens != null ? _tokens.textPrimary : GlassTokens.DefaultTextPrimary;
            Color darkS = _tokens != null ? _tokens.textSecondary : GlassTokens.DefaultTextSecondary;
            Color lightP = _tokens != null ? _tokens.textPrimaryLight : GlassTokens.DefaultTextPrimaryLight;
            Color lightS = _tokens != null ? _tokens.textSecondaryLight : GlassTokens.DefaultTextSecondaryLight;
            (Color fromP, Color fromS, Color toP, Color toS) = light ? (darkP, darkS, lightP, lightS) : (lightP, lightS, darkP, darkS);

            int changed = 0;
            foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Color c = t.color;
                if (Near(c, fromP)) { t.color = WithAlpha(toP, c.a); changed++; }
                else if (Near(c, fromS)) { t.color = WithAlpha(toS, c.a); changed++; }

                if (t.font == null) continue;
                if (light && _darkText != null && t.fontSharedMaterial == _darkText)
                    t.fontSharedMaterial = t.font.material;
                else if (!light && _darkText != null && t.fontSharedMaterial == t.font.material && Luma(t.color) > 0.5f)
                    t.fontSharedMaterial = _darkText;
            }
            Debug.Log($"[Glass] {(light ? "light" : "dark")} glass: {changed} texts recoloured");
        }

        public static bool Near(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
    }
}
