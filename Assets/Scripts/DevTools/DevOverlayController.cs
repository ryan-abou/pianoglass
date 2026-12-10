#if DEVELOPMENT_BUILD || UNITY_EDITOR
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.UI;

namespace PianoGlass.DevTools
{
    /// <summary>
    /// Development builds only (compiled out of release): the controls for the
    /// in-headset test checklist and for recording mode.
    ///
    ///   hold left grip, then X   checklist panel on / off (opens in front of you)
    ///   hold left grip, then Y   recording mode on / off
    ///
    /// The grip has to be held for <see cref="HoldSeconds"/> first, and while
    /// it is held X and Y do not do their usual jobs (DevOverlays). Nothing
    /// else reads the left grip, and with the controllers set down on the
    /// piano a squeeze plus a face button on the same hand does not happen
    /// by accident.
    ///
    /// Recording mode is for milestone videos: it switches off -- not fades --
    /// every debug overlay: the status panel (MIDI bridge, calibration
    /// readout) and this
    /// checklist. What is left is what a player sees of the product: the
    /// highway, the key overlay, the results card, the song picker. It is
    /// remembered across launches, so a relaunch mid-recording stays clean.
    /// Unity's "Development Build" watermark does not reach the headset view
    /// (none in the Quest 3 captures of 2026-11-13), so there is nothing to
    /// hide for it.
    ///
    /// The checklist panel opens at launch the way it was last left (Ryan,
    /// 2026-11-14), once the keys are placed and any launch recenter is done;
    /// recording mode still keeps it hidden. Adds itself after the scene loads; no scene change.
    /// </summary>
    public sealed class DevOverlayController : MonoBehaviour
    {
        /// <summary>The left grip is held this long before X or Y count. A press
        /// that comes sooner is remembered and acted on then (2026-11-14: grip
        /// and X squeezed together needed a second press).</summary>
        public const float HoldSeconds = 0.3f;
        private const string RecordingKey = "dev.recordingMode";
        /// <summary>Whether the checklist was open when last toggled: it comes
        /// back that way after a relaunch (Ryan, 2026-11-14).</summary>
        private const string ChecklistKey = "dev.checklistShown";

        private GameObject _statusPanel;
        private DevChecklistPanel _checklist;
        private float _gripSince = -1f;
        private bool _pendingX, _pendingY;
        private bool _recording;
        /// <summary>The checklist was open when recording mode started: it
        /// comes back, where it was, when recording mode ends.</summary>
        private bool _checklistBeforeRecording;
        /// <summary>Asked for, or open, before a launch recenter (#17): it opens
        /// in front of you once you recenter, not a piano width off before.</summary>
        private bool _checklistAfterRecenter;
        private bool _waitingWas;
        /// <summary>It was open last time: open it once the keys are placed
        /// and any launch recenter is done.</summary>
        private bool _restoreAtLaunch;
        private float _placedSince = -1f;
        private KeyboardCalibration _calibration;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AddInDevelopmentBuilds()
        {
            if (!Debug.isDebugBuild) return;
            var go = new GameObject(nameof(DevOverlayController));
            DontDestroyOnLoad(go);
            go.AddComponent<DevOverlayController>();
        }

        private void Awake()
        {
            _instance = this;

            // Found once, while still active: switched off, it can't be found again.
            var calibrationPanel = FindAnyObjectByType<CalibrationPanel>();
            Canvas canvas = calibrationPanel != null ? calibrationPanel.GetComponentInParent<Canvas>() : null;
            _statusPanel = canvas != null ? canvas.gameObject : null;
            if (_statusPanel == null) Debug.LogWarning("[DevOverlays] no status panel found; recording mode hides only the checklist");

            // Before the first frame is drawn, so a recording relaunch shows no panel at all.
            _recording = PlayerPrefs.GetInt(RecordingKey, 0) == 1;
            _restoreAtLaunch = PlayerPrefs.GetInt(ChecklistKey, 0) == 1;
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            Apply();
            Debug.Log($"[DevOverlays] ready: left grip + X = checklist, left grip + Y = recording mode " +
                      $"(recording mode {(_recording ? "ON" : "off")})");
        }

        private void Update()
        {
            // The test info panel steps aside while the first-time setup is
            // up: they shared the middle in round 18.
            bool status = !_recording && !FirstRunSetup.Showing;
            if (_statusPanel != null && _statusPanel.activeSelf != status) _statusPanel.SetActive(status);
            FollowRecenter();
            RestoreAtLaunch();
            // A study session (#47): left grip + X and Y are the study's.
            if (!DevOverlays.ModifierHeld || PianoGlass.Study.StudyMode.Active)
            {
                // Let go before the hold was up: forget the press.
                _gripSince = -1f;
                _pendingX = _pendingY = false;
                return;
            }
            if (_gripSince < 0f) _gripSince = Time.unscaledTime;
            if (OVRInput.GetDown(OVRInput.Button.One, OVRInput.Controller.LTouch)) _pendingX = true;
            if (OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.LTouch)) _pendingY = true;
            if (Time.unscaledTime - _gripSince < HoldSeconds) return;

            if (_pendingX) { _pendingX = false; ToggleChecklist(); }
            if (_pendingY) { _pendingY = false; ToggleRecording(); }
        }

        private void RestoreAtLaunch()
        {
            if (!_restoreAtLaunch) return;
            bool placed = _calibration == null || _calibration.IsPlacementValid;
            if (!placed || LaunchResync.WaitingForRecenter)
            {
                _placedSince = -1f;
                return;
            }
            // Half a second settled, so a launch recenter prompt has had its chance to ask first.
            if (_placedSince < 0f) _placedSince = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - _placedSince < 0.5f) return;

            _restoreAtLaunch = false;
            if (_recording || !EnsureChecklist() || _checklist.IsShown) return;
            _checklist.Show(Camera.main != null ? Camera.main.transform : null);
            Debug.Log("[DevOverlays] checklist open again, as it was last time");
        }

        private bool EnsureChecklist()
        {
            if (_checklist != null) return true;
            _checklist = DevChecklistPanel.Create(FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include));
            if (_checklist == null)
                Debug.LogWarning("[DevOverlays] no song picker to borrow the glass from; no checklist panel");
            return _checklist != null;
        }

        private static void RememberChecklist(bool shown)
        {
            PlayerPrefs.SetInt(ChecklistKey, shown ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void FollowRecenter()
        {
            bool waiting = LaunchResync.WaitingForRecenter;
            if (waiting == _waitingWas) return;
            _waitingWas = waiting;
            if (waiting)
            {
                if (_checklist != null && _checklist.IsShown)
                {
                    _checklistAfterRecenter = true;
                    _checklist.Hide();
                }
            }
            else if (_checklistAfterRecenter)
            {
                _checklistAfterRecenter = false;
                if (!_recording && _checklist != null)
                    _checklist.Show(Camera.main != null ? Camera.main.transform : null);
            }
        }

        private static DevOverlayController _instance;

        /// <summary>The settings panel's buttons (#5): the same toggles as left
        /// grip + X and left grip + Y, without controllers.</summary>
        public static void ToggleChecklistFromMenu() { if (_instance != null) _instance.ToggleChecklist(); }
        public static void ToggleRecordingFromMenu() { if (_instance != null) _instance.ToggleRecording(); }
        public static bool RecordingOn => _instance != null && _instance._recording;

        private void ToggleChecklist()
        {
            if (_recording)
            {
                Debug.Log("[DevOverlays] recording mode is on: the checklist stays hidden (left grip + Y ends it)");
                return;
            }

            _restoreAtLaunch = false;
            if (LaunchResync.WaitingForRecenter)
            {
                _checklistAfterRecenter = !_checklistAfterRecenter;
                RememberChecklist(_checklistAfterRecenter);
                Debug.Log(_checklistAfterRecenter ? "[DevOverlays] checklist opens once you recenter"
                                                  : "[DevOverlays] checklist won't open after the recenter");
                EnsureChecklist();
                return;
            }

            if (!EnsureChecklist()) return;
            if (_checklist.IsShown) _checklist.Hide();
            else _checklist.Show(Camera.main != null ? Camera.main.transform : null);
            RememberChecklist(_checklist.IsShown);
        }

        private void ToggleRecording()
        {
            _recording = !_recording;
            PlayerPrefs.SetInt(RecordingKey, _recording ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
            Debug.Log($"[DevOverlays] recording mode {(_recording ? "ON: debug overlays switched off" : "off")}");
        }

        private void Apply()
        {
            if (_statusPanel != null) _statusPanel.SetActive(!_recording);
            if (_checklist == null) return;
            if (_recording)
            {
                _checklistBeforeRecording = _checklist.IsShown;
                _checklist.Hide();
            }
            else if (_checklistBeforeRecording)
            {
                _checklistBeforeRecording = false;
                _checklist.Show(null);
            }
        }
    }
}
#endif
