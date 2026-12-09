using TMPro;
using UnityEditor;
using UnityEngine;

namespace PianoGlass.EditorTools
{
    /// <summary>
    /// The material for glass digits (2026-12-06): the big grade, the big
    /// accuracy and the countdown, drawn like Apple's "9:41" with
    /// GlassDigits.shader. One asset (Assets/UI/GlassDigits.mat), made here
    /// from the glass font, shared by SceneSetup and the overhaul preview.
    /// </summary>
    public static class GlassDigitsMaterial
    {
        public const string AssetPath = "Assets/UI/GlassDigits.mat";
        private const string ShaderPath = "Assets/Shaders/GlassDigits.shader";

        public static Material GetOrCreate(TMP_FontAsset font)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(AssetPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (font == null || font.material == null || shader == null) return existing;

            // Rebuilt from the font every time: the atlas and SDF scale live
            // in the material, and text draws as garbage if they don't match.
            Material mat = existing != null ? existing : new Material(shader) { name = "GlassDigits" };
            // The digit look: the shader's defaults, or the asset's if tuned.
            Material keep = new Material(mat);
            mat.shader = font.material.shader;
            mat.CopyPropertiesFromMaterial(font.material);
            mat.shader = shader;
            foreach (string p in Looks)
                if (keep.HasProperty(p)) mat.SetFloat(p, keep.GetFloat(p));
            Object.DestroyImmediate(keep);
            mat.shaderKeywords = new string[0];

            if (existing != null)
            {
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                return mat;
            }
            if (!AssetDatabase.IsValidFolder("Assets/UI")) AssetDatabase.CreateFolder("Assets", "UI");
            AssetDatabase.CreateAsset(mat, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GlassDigits] created {AssetPath}");
            return mat;
        }

        /// <summary>The digit look's own settings, kept when the font part is rebuilt.</summary>
        public static readonly string[] Looks =
        {
            "_Lift", "_FakeBody", "_FakeAlpha", "_RimLight", "_RimTexels", "_RimFloor", "_RimBack",
            "_RampLight", "_RampTexels", "_Refract", "_Ink", "_Shade", "_ShadeTexels",
        };
    }
}
