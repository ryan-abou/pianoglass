using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>
    /// The matrix the glass uses to find the room behind it (2026-12-06):
    /// it takes a world point to (u*w, v*w, 0, w), so u = x/w and v = y/w
    /// are where that point is in the room camera's picture, 0 to 1 from the
    /// bottom left. RoomGlass.hlsl divides; w &lt;= 0 means behind the camera.
    ///
    /// Built from where the camera was when it took the picture, not where the
    /// head is now: that is what keeps the room still in the glass while the
    /// head turns (the old worry, "camera lag swims", 2026-12-02).
    /// </summary>
    public static class RoomProjection
    {
        /// <summary>From the room camera's lens (focal length and centre, in
        /// pixels of a picture <paramref name="resolution"/> big) and its pose
        /// in the world, looking down its +z with +y up.</summary>
        public static Matrix4x4 FromIntrinsics(Vector2 focal, Vector2 principal, Vector2 resolution,
                                               Vector3 position, Quaternion rotation)
        {
            Matrix4x4 worldToCamera = Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            var lens = new Matrix4x4();
            lens.SetRow(0, new Vector4(focal.x / resolution.x, 0f, principal.x / resolution.x, 0f));
            lens.SetRow(1, new Vector4(0f, focal.y / resolution.y, principal.y / resolution.y, 0f));
            lens.SetRow(2, Vector4.zero);
            lens.SetRow(3, new Vector4(0f, 0f, 1f, 0f));
            return lens * worldToCamera;
        }

        /// <summary>The lens, in parts of the picture (focal and centre for a
        /// 1 x 1 picture), from three rays the camera's own code gives: through
        /// the picture's middle, the middle of its right edge and the middle of
        /// its top edge, turned into the camera's own frame (+z ahead). Meta's
        /// rays already allow for any crop of the sensor. False if a ray does
        /// not point ahead.</summary>
        public static bool LensFromRays(Vector3 centre, Vector3 right, Vector3 top,
                                        out Vector2 focal, out Vector2 principal)
        {
            focal = principal = default;
            if (centre.z <= 1e-4f || right.z <= 1e-4f || top.z <= 1e-4f) return false;
            float a0 = centre.x / centre.z, a1 = right.x / right.z;
            float b0 = centre.y / centre.z, b1 = top.y / top.z;
            if (Mathf.Abs(a1 - a0) < 1e-5f || Mathf.Abs(b1 - b0) < 1e-5f) return false;
            float fu = 0.5f / (a1 - a0), fv = 0.5f / (b1 - b0);
            focal = new Vector2(fu, fv);
            principal = new Vector2(0.5f - fu * a0, 0.5f - fv * b0);
            return true;
        }

        /// <summary>How wide the picture is, degrees, for a lens from
        /// <see cref="LensFromRays"/>.</summary>
        public static float FieldOfViewX(Vector2 focal) => 2f * Mathf.Atan(0.5f / Mathf.Max(1e-4f, focal.x)) * Mathf.Rad2Deg;

        /// <summary>From an ordinary Unity camera's matrices: the preview tool,
        /// where the "room picture" is the backdrop photo filling the screen.</summary>
        public static Matrix4x4 FromCamera(Matrix4x4 projection, Matrix4x4 worldToCamera)
        {
            var toUv = new Matrix4x4();
            toUv.SetRow(0, new Vector4(0.5f, 0f, 0f, 0.5f));
            toUv.SetRow(1, new Vector4(0f, 0.5f, 0f, 0.5f));
            toUv.SetRow(2, Vector4.zero);
            toUv.SetRow(3, new Vector4(0f, 0f, 0f, 1f));
            return toUv * projection * worldToCamera;
        }

        /// <summary>Where <paramref name="world"/> lands in the picture, as the
        /// shader works it out. False when it is behind the camera.</summary>
        public static bool TryProject(Matrix4x4 m, Vector3 world, out Vector2 uv)
        {
            Vector4 c = m * new Vector4(world.x, world.y, world.z, 1f);
            if (c.w <= 1e-4f)
            {
                uv = default;
                return false;
            }
            uv = new Vector2(c.x / c.w, c.y / c.w);
            return true;
        }
    }
}
