using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace PianoGlass.EditorTools
{
    /// <summary>
    /// For the overhaul previews only: Outfit rebuilt in memory with much
    /// more room around each letter (padding 22 instead of 8), so the text's
    /// dark underlay can spread into a wide soft glow. That glow is a local
    /// shade behind the words, which would let the glass itself stay clear
    /// over a white wall. Nothing is saved; the shipped font is untouched.
    /// </summary>
    internal static class HaloFont
    {
        private const string Folder = "Assets/UI/Fonts/";
        private const int SamplingSize = 72, Padding = 22, AtlasSize = 2048;
        private static TMP_FontAsset _regular;
        private static Material _material;

        public static bool Get(TMP_FontAsset shipped, out TMP_FontAsset font, out Material material)
        {
            if (_regular == null || _material == null)
            {
                TMP_FontAsset regular = Build("Outfit-Regular.ttf"), bold = Build("Outfit-Bold.ttf");
                if (regular == null || bold == null)
                {
                    font = null;
                    material = null;
                    return false;
                }
                regular.fontWeightTable[7].regularTypeface = bold;
                if (shipped != null && shipped.fallbackFontAssetTable != null)
                {
                    regular.fallbackFontAssetTable = new List<TMP_FontAsset>(shipped.fallbackFontAssetTable);
                    bold.fallbackFontAssetTable = new List<TMP_FontAsset>(shipped.fallbackFontAssetTable);
                }

                _material = new Material(regular.material) { name = "HaloText", hideFlags = HideFlags.HideAndDontSave };
                _material.EnableKeyword("UNDERLAY_ON");
                _material.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
                _material.SetFloat("_UnderlayOffsetX", 0f);
                _material.SetFloat("_UnderlayOffsetY", -0.15f);
                _material.SetFloat("_UnderlayDilate", 0.55f);
                _material.SetFloat("_UnderlaySoftness", 1f);
                _regular = regular;
            }
            font = _regular;
            material = _material;
            return true;
        }

        private static TMP_FontAsset Build(string ttf)
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(Folder + ttf);
            if (source == null) return null;
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, SamplingSize, Padding, GlyphRenderMode.SDFAA,
                                                               AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
            if (font == null) return null;
            var chars = new char[95];
            for (int i = 0; i < chars.Length; i++) chars[i] = (char)(32 + i);
            font.TryAddCharacters(new string(chars) + "·–—°×±’“”…", out _);
            // A new preview scene unloads unused assets: keep these alive.
            font.hideFlags = HideFlags.HideAndDontSave;
            font.material.hideFlags = HideFlags.HideAndDontSave;
            foreach (Texture2D t in font.atlasTextures)
                if (t != null) t.hideFlags = HideFlags.HideAndDontSave;
            return font;
        }
    }
}
