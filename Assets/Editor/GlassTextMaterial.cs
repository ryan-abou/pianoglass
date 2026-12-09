using TMPro;
using UnityEditor;
using UnityEngine;

namespace PianoGlass.EditorTools
{
    /// <summary>
    /// The text material every glass surface uses: the glass font's own SDF
    /// material plus a soft dark underlay. Liquid Glass shows the room
    /// through it, and over a bright window light text alone loses its edge
    /// -- the design calls for "white text with a subtle shadow". One asset
    /// (Assets/UI/GlassText.mat), made here, shared by SceneSetup and the
    /// glass preview so both show the same thing. TMP gives the fallback
    /// atlas (♯, ▲, ▼) a matching underlay itself.
    /// </summary>
    public static class GlassTextMaterial
    {
        public const string AssetPath = "Assets/UI/GlassText.mat";

        public static Material GetOrCreate(TMP_FontAsset font)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(AssetPath);
            if (font == null || font.material == null) return existing;

            // Always rebuilt from the font: its atlas and SDF scale live in
            // the material, and text draws as garbage if they do not match.
            Material mat = existing != null ? existing : new Material(font.material) { name = "GlassText" };
            if (existing != null)
            {
                mat.shader = font.material.shader;
                mat.CopyPropertiesFromMaterial(font.material);
            }
            // Darker and wider since the overhaul (2026-12-02), straight down
            // rather than off to the side: white text on the clearer glass
            // still reads over a white wall (the approved round 2 previews).
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.90f));
            mat.SetFloat("_UnderlayOffsetX", 0f);
            mat.SetFloat("_UnderlayOffsetY", -0.25f);
            mat.SetFloat("_UnderlayDilate", 0.6f);
            mat.SetFloat("_UnderlaySoftness", 1f);

            if (existing != null)
            {
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                return mat;
            }

            if (!AssetDatabase.IsValidFolder("Assets/UI")) AssetDatabase.CreateFolder("Assets", "UI");
            AssetDatabase.CreateAsset(mat, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GlassText] created {AssetPath}");
            return mat;
        }
    }
}
