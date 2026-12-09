using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// What every glass surface reads to show the room behind it (v4,
    /// 2026-12-06): the blurred room picture, the matrix that finds a world
    /// point in it, and a switch. Shader globals, so one call reaches every
    /// panel, row, pill and glass digit. Off (0) until <see cref="Set"/> is
    /// called, and the glass then draws exactly as before the camera.
    /// </summary>
    public static class RoomGlass
    {
        private static readonly int TexId = Shader.PropertyToID("_RoomTex");
        private static readonly int MatrixId = Shader.PropertyToID("_RoomMatrix");
        private static readonly int OnId = Shader.PropertyToID("_RoomOn");
        private static readonly int GainId = Shader.PropertyToID("_RoomGain");
        private static readonly int DepthId = Shader.PropertyToID("_RoomDepth");
        private static readonly int LodId = Shader.PropertyToID("_RoomLod");

        /// <summary>How far past the glass the room is taken to be, metres:
        /// about the wall behind the piano. The blur hides the error.</summary>
        public const float DefaultDepth = 1.5f;

        public static bool On { get; private set; }

        public static void Set(Texture blurred, Matrix4x4 worldToPicture, Color gain,
                               float depth = DefaultDepth, float lod = 0f)
        {
            Shader.SetGlobalTexture(TexId, blurred);
            Shader.SetGlobalMatrix(MatrixId, worldToPicture);
            Shader.SetGlobalVector(GainId, new Vector4(gain.r, gain.g, gain.b, 1f));
            Shader.SetGlobalFloat(DepthId, depth);
            Shader.SetGlobalFloat(LodId, lod);
            Shader.SetGlobalFloat(OnId, 1f);
            if (On) return;
            On = true;
            GlassTokens.UpdateLook();   // rows and pills, and Auto, follow the camera
        }

        public static void Off()
        {
            Shader.SetGlobalFloat(OnId, 0f);
            if (!On) return;
            On = false;
            GlassTokens.UpdateLook();
        }
    }

    /// <summary>
    /// Blurs a picture into a small texture with Kawase passes
    /// (RoomBlur.shader): halve it until it is about twice the target, then
    /// blur at the target size. A 640 x 480 camera picture costs a few
    /// thousand pixels of work, next to nothing on the Quest.
    /// </summary>
    public static class RoomBlur
    {
        private static readonly int OffsetId = Shader.PropertyToID("_Offset");

        /// <summary>How big the blurred picture should be so one of its pixels
        /// covers about <paramref name="degreesPerPixel"/> of view, for a
        /// picture <paramref name="fovX"/> degrees wide. The headset and the
        /// preview then blur by the same angle.</summary>
        public static Vector2Int SizeFor(float fovX, float aspect, float degreesPerPixel = 0.7f)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(fovX / degreesPerPixel));
            int h = Mathf.Max(8, Mathf.RoundToInt(w / Mathf.Max(0.1f, aspect)));
            return new Vector2Int(w, h);
        }

        /// <summary>A target for <see cref="Run"/>: sRGB like the picture, with
        /// mips so the shader can soften it further with _RoomLod.</summary>
        public static RenderTexture MakeTarget(Vector2Int size)
        {
            var rt = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "RoomBlur",
            };
            rt.Create();
            return rt;
        }

        public static void Run(Texture source, RenderTexture target, Material blur, int passes = 3)
        {
            int w = source.width, h = source.height;
            Texture current = source;
            RenderTexture held = null;
            while (w / 2 >= target.width * 2 && h / 2 >= target.height * 2)
            {
                w /= 2;
                h /= 2;
                RenderTexture half = Temporary(w, h);
                blur.SetFloat(OffsetId, 0f);
                Graphics.Blit(current, half, blur, 0);
                if (held != null) RenderTexture.ReleaseTemporary(held);
                held = half;
                current = half;
            }

            RenderTexture a = Temporary(target.width, target.height);
            RenderTexture b = Temporary(target.width, target.height);
            blur.SetFloat(OffsetId, 0f);
            Graphics.Blit(current, a, blur, 0);
            for (int i = 1; i <= passes; i++)
            {
                blur.SetFloat(OffsetId, i);
                Graphics.Blit(a, b, blur, 0);
                (a, b) = (b, a);
            }
            Graphics.Blit(a, target);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
            if (held != null) RenderTexture.ReleaseTemporary(held);
        }

        private static RenderTexture Temporary(int w, int h)
        {
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            return rt;
        }
    }
}
