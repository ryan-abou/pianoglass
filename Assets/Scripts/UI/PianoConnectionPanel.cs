using UnityEngine;
using PianoGlass.Midi;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Transport;

namespace PianoGlass.UI
{
    /// <summary>
    /// The piano popup (#44): asks for the MIDI keyboard, or lets the player
    /// go on without one. PianoConnectionFlow decides; this feeds it the
    /// keyboard state every frame, pauses the song on an unplug, tells the
    /// transport about no-piano mode, and shows the popup on Liquid Glass
    /// with its one button (controller ray or a poke). The glass is
    /// PianoPopupView (overhaul picture 10).
    ///
    /// It appears in front of the player when it comes up and stays there:
    /// it does not follow the head. The Connect popup waits until the keys
    /// are placed and any launch recenter is done, so it never covers the
    /// setup steps; the Unplugged one comes up at once, since a song was
    /// playing. The editor counts as connected (MidiEditorSimulator).
    /// Builds itself after the scene loads; no scene change. Logs as "[Piano]".
    /// </summary>
    public sealed class PianoConnectionPanel : MonoBehaviour
    {
        private const float Distance = 0.75f, Drop = 0.12f;

        private readonly PianoConnectionFlow _flow = new PianoConnectionFlow();
        private SongTransport _transport;
        private KeyboardCalibration _calibration;

        private RectTransform _canvas;
        private PianoPopupView _view;
        private static PianoConnectionPanel _instance;

        /// <summary>A piano popup is up: the status strip, which shares the
        /// view straight ahead, waits so the two never stack (round 14).</summary>
        public static bool Showing { get; private set; }

        /// <summary>The first-time setup's "Without a piano" (#43).</summary>
        public static void PlayWithoutPiano()
        {
            if (_instance == null) return;
            _instance._flow.ChooseNoPiano();
            _instance._transport.SetNoPiano(_instance._flow.NoPiano);
            Debug.Log($"[Piano] no piano chosen in setup{(_instance._flow.NoPiano ? ": no-piano mode" : ", but one is plugged in")}");
        }
        private PianoPopup _shown = PianoPopup.None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            Showing = false;
            _instance = new GameObject(nameof(PianoConnectionPanel)).AddComponent<PianoConnectionPanel>();
        }

        private void Start()
        {
            _transport = FindAnyObjectByType<SongTransport>();
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            var picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_transport == null || _calibration == null || picker == null)
            {
                Debug.LogWarning("[Piano] off: no transport, calibration or song picker in the scene");
                enabled = false;
                return;
            }
            Build(new GlassBuilder(picker));
        }

        private void Build(GlassBuilder g)
        {
            _canvas = g.Panel(transform, "PianoPopupCanvas", new Vector2(PianoPopupView.W, PianoPopupView.MinH));
            _canvas.GetComponent<Canvas>().sortingOrder = 40; // over the other glass
            _view = new PianoPopupView(g, _canvas);
            _view.Pressed += OnPressed;
            _view.Button.AlwaysShown = true;
        }

        private void Update()
        {
            bool connected = Application.isEditor ||
                             (MidiInput.Instance != null && MidiInput.Instance.IsConnected);
            PianoPopup before = _flow.Popup;
            PianoFlowAction action = _flow.Tick(Time.realtimeSinceStartupAsDouble, connected, _transport.SongUnderWay);
            if (action == PianoFlowAction.PauseSong)
            {
                _transport.Pause();
                Debug.Log("[Piano] keyboard unplugged mid-song: paused");
            }
            if (_flow.Popup != before) Debug.Log($"[Piano] popup {before} -> {_flow.Popup}");

            _transport.SetNoPiano(_flow.NoPiano);
            SongTransport.PlayBlocked = _flow.Popup != PianoPopup.None || FirstRunSetup.Showing;

            bool keysReady = _calibration.IsPlacementValid && !_calibration.NeedsPlayer && !LaunchResync.WaitingForRecenter;
            // The Connect popup also waits for the first-time setup, which
            // asks the same thing; after it, it is the safety net.
            PianoPopup show = _flow.Popup == PianoPopup.Connect && (!keysReady || FirstRunSetup.Active) ? PianoPopup.None : _flow.Popup;
            if (show == _shown) return;

            if (show != PianoPopup.None && _shown == PianoPopup.None) PlaceInFront();
            _shown = show;
            Showing = show != PianoPopup.None;
            _canvas.gameObject.SetActive(show != PianoPopup.None);
            if (show == PianoPopup.None) return;
            _view.Show(_flow.Title, _flow.Detail, _flow.ButtonLabel, show == PianoPopup.Reconnected);
        }

        private void OnPressed()
        {
            PianoPopup was = _flow.Popup;
            PianoFlowAction action = _flow.Press();
            Debug.Log($"[Piano] '{(was == PianoPopup.Reconnected ? PianoConnectionFlow.ResumeLabel : PianoConnectionFlow.ContinueShortLabel)}' pressed" +
                      (_flow.NoPiano ? ": no-piano mode" : ""));
            _transport.SetNoPiano(_flow.NoPiano);
            SongTransport.PlayBlocked = _flow.Popup != PianoPopup.None;
            if (action == PianoFlowAction.ResumeSong) _transport.ResumeAfterPopup();
        }

        /// <summary>Once, when it comes up: in front, a little below the eyes, upright.</summary>
        private void PlaceInFront()
        {
            Camera head = Camera.main;
            if (head == null) return;
            Vector3 forward = head.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 pos = head.transform.position + forward * Distance + Vector3.down * Drop;
            // A canvas is read from behind its +Z: +Z points away from the player.
            _canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
