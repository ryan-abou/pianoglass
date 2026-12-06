using System.Collections;
using Meta.XR;
using UnityEngine;
using UnityEngine.Rendering;

namespace PianoGlass.UI
{
    /// <summary>
    /// Camera glass on the Quest 3 (2026-12-06): takes the room camera's
    /// picture (Meta's PassthroughCameraAccess), blurs it small on the GPU
    /// and hands it to every glass surface through <see cref="RoomGlass"/>,
    /// with the matrix that finds a world point in it. The matrix uses where
    /// the camera was when it took the picture, so the blurred room stays put
    /// in the glass when the head turns.
    ///
    /// It also tells Auto glass whether the room is bright, from one averaged
    /// pixel of the blurred picture, through <see cref="GlassLookSwitch"/>.
    ///
    /// Privacy: the picture never leaves the GPU apart from that one averaged
    /// pixel. Nothing is saved, logged or sent; the log says only on or off,
    /// the permission answer and "bright" or "dim".
    /// </summary>
    public sealed class RoomCamera : MonoBehaviour
    {
        public const string CameraPermission = "horizonos.permission.HEADSET_CAMERA";

        [Tooltip("RoomBlur.shader: the Kawase blur (a material, since Shader.Find is stripped).")]
        [SerializeField] private Material blurMaterial;
        [Tooltip("Colour match between the camera picture and the headset's passthrough.")]
        [SerializeField] private Color gain = Color.white;
        [Tooltip("How far past the glass the room is taken to be, metres.")]
        [SerializeField] private float depth = RoomGlass.DefaultDepth;
        [SerializeField] private Vector2Int resolution = new Vector2Int(640, 480);
        [Tooltip("30 is plenty under a heavy blur, and half the work of 60.")]
        [SerializeField] private int maxFramerate = 30;
        [Tooltip("The camera texture is filled on the render thread, so a blur in the frame it " +
                 "changes reads the picture before: pair it with the pose before. Turn off " +
                 "if the room in the glass lags behind a head turn.")]
        [SerializeField] private bool poseOneBehind = true;

        /// <summary>No picture for this long (headset off, app paused): the
        /// glass goes back to its no-camera look.</summary>
        private const float StaleSeconds = 1f;
        private const float ReadEverySeconds = 0.5f;

        private PassthroughCameraAccess _access;
        private RenderTexture _blurred;
        private Pose _lastPose;
        private bool _havePose, _haveLens, _reading, _haveVerdict;
        private Vector2 _focal, _principal;
        private float _lastFrame, _readAt, _lastRead;
        private GlassLookSwitch _switch = new GlassLookSwitch();

        /// <summary>Granted, started and drawing into the glass.</summary>
        public static bool Running => RoomGlass.On;

        private IEnumerator Start()
        {
            if (Application.isEditor) yield break;   // no room camera in the editor or the simulator
            if (blurMaterial == null)
            {
                Debug.LogWarning("[RoomCamera] no blur material: camera glass off");
                yield break;
            }
            if (!PassthroughCameraAccess.IsSupported)
            {
                Debug.Log("[RoomCamera] not supported on this headset: camera glass off");
                yield break;
            }

#if UNITY_ANDROID
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(CameraPermission))
            {
                bool answered = false, granted = false;
                var callbacks = new UnityEngine.Android.PermissionCallbacks();
                callbacks.PermissionGranted += _ => { answered = true; granted = true; };
                callbacks.PermissionDenied += _ => answered = true;
                UnityEngine.Android.Permission.RequestUserPermission(CameraPermission, callbacks);
                while (!answered) yield return null;
                Debug.Log($"[RoomCamera] camera permission {(granted ? "allowed" : "denied")}");
                if (!granted) yield break;
            }
#endif

            var go = new GameObject("PassthroughCamera");
            go.SetActive(false);   // its settings only take before it starts
            go.transform.SetParent(transform, false);
            _access = go.AddComponent<PassthroughCameraAccess>();
            _access.CameraPosition = PassthroughCameraAccess.CameraPositionType.Left;
            _access.RequestedResolution = resolution;
            _access.MaxFramerate = maxFramerate;
            go.SetActive(true);
            Debug.Log("[RoomCamera] starting the room camera");
        }

        private void LateUpdate()
        {
            if (_access == null) return;
            if (!_access.IsPlaying || !_access.IsUpdatedThisFrame)
            {
                if (RoomGlass.On && Time.unscaledTime - _lastFrame > StaleSeconds)
                {
                    RoomGlass.Off();
                    Debug.Log("[RoomCamera] no pictures: camera glass off for now");
                }
                return;
            }

            Pose pose = _access.GetCameraPose();
            if (!_haveLens && !FindLens(pose)) return;
            Pose use = poseOneBehind && _havePose ? _lastPose : pose;
            bool first = !_havePose;
            _lastPose = pose;
            _havePose = true;
            if (poseOneBehind && first) return;

            Texture picture = _access.GetTexture();
            if (picture == null) return;
            if (_blurred == null)
            {
                Vector2Int size = RoomBlur.SizeFor(RoomProjection.FieldOfViewX(_focal),
                                                   picture.width / (float)Mathf.Max(1, picture.height));
                _blurred = RoomBlur.MakeTarget(size);
                Debug.Log($"[RoomCamera] camera glass on: {picture.width}x{picture.height} blurred to {size.x}x{size.y}, " +
                          $"{RoomProjection.FieldOfViewX(_focal):0} degrees wide");
            }
            RoomBlur.Run(picture, _blurred, blurMaterial);
            RoomGlass.Set(_blurred, RoomProjection.FromIntrinsics(_focal, _principal, Vector2.one, use.position, use.rotation),
                          gain, depth);
            _lastFrame = Time.unscaledTime;
            ReadBrightness();
        }

        /// <summary>The lens from three of Meta's own rays (they allow for any
        /// crop), once: it never changes while the camera runs.</summary>
        private bool FindLens(Pose pose)
        {
            Quaternion toCamera = Quaternion.Inverse(pose.rotation);
            Vector3 Dir(float u, float v) => toCamera * _access.ViewportPointToRay(new Vector2(u, v), pose).direction;
            _haveLens = RoomProjection.LensFromRays(Dir(0.5f, 0.5f), Dir(1f, 0.5f), Dir(0.5f, 1f), out _focal, out _principal);
            if (!_haveLens) Debug.LogWarning("[RoomCamera] the camera's rays don't point ahead: no camera glass");
            return _haveLens;
        }

        /// <summary>Twice a second, the average of the blurred picture (its
        /// smallest mip, one pixel) for Auto glass.</summary>
        private void ReadBrightness()
        {
            if (_reading || Time.unscaledTime < _readAt || !SystemInfo.supportsAsyncGPUReadback) return;
            _reading = true;
            _readAt = Time.unscaledTime + ReadEverySeconds;
            AsyncGPUReadback.Request(_blurred, _blurred.mipmapCount - 1, TextureFormat.RGBA32, OnRead);
        }

        private void OnRead(AsyncGPUReadbackRequest request)
        {
            _reading = false;
            if (request.hasError || this == null) return;
            Color32 c = request.GetData<Color32>()[0];
            float brightness = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
            float now = Time.unscaledTime;
            if (!_haveVerdict)
            {
                // The first reading decides at once; after that, only a room
                // that stays changed for a moment flips the glass.
                _haveVerdict = true;
                _switch = new GlassLookSwitch(brightness > (GlassLookSwitch.BrightAbove + GlassLookSwitch.DimBelow) * 0.5f);
                GlassTokens.SetRoomBright(_switch.Bright);
                Debug.Log($"[RoomCamera] room looks {(_switch.Bright ? "bright" : "dim")}");
            }
            else if (_switch.Feed(brightness, now - _lastRead))
            {
                GlassTokens.SetRoomBright(_switch.Bright);
                Debug.Log($"[RoomCamera] room looks {(_switch.Bright ? "bright" : "dim")} now");
            }
            _lastRead = now;
        }

        private void OnDestroy()
        {
            RoomGlass.Off();
            if (_blurred != null) _blurred.Release();
        }
    }
}
