using NUnit.Framework;
using PianoGlass.UI;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    public class RoomProjectionTests
    {
        // A 640 x 480 picture with its centre a little off the middle, like a
        // real lens: focal 400 px, principal point (330, 236).
        private static readonly Vector2 Focal = new Vector2(400f, 400f);
        private static readonly Vector2 Principal = new Vector2(330f, 236f);
        private static readonly Vector2 Size = new Vector2(640f, 480f);

        [Test]
        public void StraightAheadLandsOnThePrincipalPoint()
        {
            Matrix4x4 m = RoomProjection.FromIntrinsics(Focal, Principal, Size, Vector3.zero, Quaternion.identity);
            Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(0f, 0f, 2f), out Vector2 uv));
            Assert.AreEqual(330f / 640f, uv.x, 1e-5f);
            Assert.AreEqual(236f / 480f, uv.y, 1e-5f);
        }

        [Test]
        public void RightAndUpMoveUAndVUp()
        {
            Matrix4x4 m = RoomProjection.FromIntrinsics(Focal, Principal, Size, Vector3.zero, Quaternion.identity);
            // 0.5 m right and 0.25 m up, 2 m away: 100 px right, 50 px up.
            Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(0.5f, 0.25f, 2f), out Vector2 uv));
            Assert.AreEqual(430f / 640f, uv.x, 1e-5f);
            Assert.AreEqual(286f / 480f, uv.y, 1e-5f);
        }

        [Test]
        public void BehindTheCameraIsRejected()
        {
            Matrix4x4 m = RoomProjection.FromIntrinsics(Focal, Principal, Size, Vector3.zero, Quaternion.identity);
            Assert.IsFalse(RoomProjection.TryProject(m, new Vector3(0f, 0f, -1f), out _));
        }

        [Test]
        public void TheCamerasPoseIsUsed()
        {
            // The camera 1 m to the right, turned 90 degrees left (looking down -x):
            // a point 2 m to its front is at world (-1, 0, 0).
            Quaternion turnedLeft = Quaternion.Euler(0f, -90f, 0f);
            Matrix4x4 m = RoomProjection.FromIntrinsics(Focal, Principal, Size, new Vector3(1f, 0f, 0f), turnedLeft);
            Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(-1f, 0f, 0f), out Vector2 uv));
            Assert.AreEqual(330f / 640f, uv.x, 1e-5f);
            Assert.AreEqual(236f / 480f, uv.y, 1e-5f);
        }

        [Test]
        public void AUnityCameraMapsItsScreenCentreToTheMiddleOfThePicture()
        {
            var go = new GameObject("cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                cam.aspect = 16f / 9f;
                go.transform.position = new Vector3(0f, 0f, -1f);
                Matrix4x4 m = RoomProjection.FromCamera(cam.projectionMatrix, cam.worldToCameraMatrix);
                Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(0f, 0f, 2f), out Vector2 uv));
                Assert.AreEqual(0.5f, uv.x, 1e-4f);
                Assert.AreEqual(0.5f, uv.y, 1e-4f);
                // Up on screen is up in the picture.
                Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(0f, 0.3f, 2f), out Vector2 up));
                Assert.Greater(up.y, 0.5f);
                Assert.IsTrue(RoomProjection.TryProject(m, new Vector3(0.3f, 0f, 2f), out Vector2 right));
                Assert.Greater(right.x, 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
