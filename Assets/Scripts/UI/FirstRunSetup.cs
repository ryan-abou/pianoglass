using UnityEngine;
using PianoGlass.Midi;
using PianoGlass.Piano;

namespace PianoGlass.UI
{
    /// <summary>
    /// The first-time setup (#43 Tutorial for new players): the room's
    /// light, how you will play, placing the keys and a first song, one step
    /// a screen (SetupFlow decides, SetupView draws). Shown on the first
    /// launch only; "setup.done" remembers it, and development builds can run
    /// it again from Settings.
    ///
    /// While a step is on show, calibration holds its captures (a trigger
    /// pulled off a tile must not count as touching a key), and the status
    /// strip, the song list and the Connect popup wait. "Start" on the keys
    /// step hands over to the usual calibration with its prompts; once the
    /// keys are placed and confirmed the setup comes back for the last step.
    /// It appears in front of the player and stays put. Builds itself after
    /// the scene loads; no scene change. Logs as "[Setup]".
    /// </summary>
    public sealed class FirstRunSetup : MonoBehaviour
    {
        private const float Distance = 0.85f, Drop = 0.10f;

        /// <summary>A setup step is on show: the panels that share the space wait.</summary>
        public static bool Showing { get; private set; }
        /// <summary>The setup is not finished yet (it may be out of the way while placing the keys).</summary>
        public static bool Active { get; private set; }

        private static FirstRunSetup _instance;

        private SetupFlow _flow;
        private KeyboardCalibration _calibration;
        private SongPicker _picker;
        private RectTransform _canvas;
        private SetupView _view;
        private bool _shown;
        private bool? _connected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            Showing = Active = false;
            KeyboardCalibration.Hold = false;
            _instance = new GameObject(nameof(FirstRunSetup)).AddComponent<FirstRunSetup>();
        }

        private void Start()
        {
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            _picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_calibration == null || _picker == null)
            {
                Debug.LogWarning("[Setup] off: no calibration or song picker in the scene");
                enabled = false;
                return;
            }
            _flow = new SetupFlow(PlayerPrefs.GetInt(SetupFlow.DoneKey, 0) == 1);
            Build(new GlassBuilder(_picker));
            Debug.Log(_flow.Active ? "[Setup] first launch: setup starts" : "[Setup] done before");
        }

        private void OnDestroy()
        {
            Showing = Active = false;
            KeyboardCalibration.Hold = false;
        }

        private void Build(GlassBuilder g)
        {
            _canvas = g.Panel(transform, "SetupCanvas", new Vector2(SetupView.W, SetupView.H));
            _canvas.GetComponent<Canvas>().sortingOrder = 30; // under the piano popup (40)
            _view = new SetupView(g, _canvas);
            _view.SetRoom(GlassTokens.Room == RoomLight.Dim);
            _view.RoomPicked += dim =>
            {
                GlassTokens.ChooseRoom(dim ? RoomLight.Dim : RoomLight.Bright);
                _view.SetRoom(dim);
                Debug.Log($"[Setup] room: {(dim ? "dim" : "bright")}");
                _flow.Picked(Placed);
            };
            _view.PianoPicked += with =>
            {
                if (!with) PianoConnectionPanel.PlayWithoutPiano();
                Debug.Log($"[Setup] {(with ? "with the piano" : "without a piano")}");
                _flow.Picked(Placed);
            };
            _view.BackPressed += () => _flow.Back(Placed);
            _view.StartPressed += PlaceKeys;
            _view.NextPressed += () => _flow.Next();
            _view.SongPressed += Finish;
            _canvas.gameObject.SetActive(false);
        }

        /// <summary>The keys on show and confirmed: nothing more to do with them.</summary>
        private bool Placed => _calibration.IsCalibrated && _calibration.IsPlacementValid && !_calibration.NeedsPlayer;

        private void PlaceKeys()
        {
            _flow.PlaceKeys();
            KeyboardCalibration.Stage stage = _calibration.CurrentStage;
            // Already waiting for the first touch (a fresh install): leave it.
            if (stage != KeyboardCalibration.Stage.AwaitingLowest && stage != KeyboardCalibration.Stage.AwaitingHighest)
                _calibration.Recalibrate();
            Debug.Log("[Setup] placing the keys");
        }

        private void Finish()
        {
            _flow.Next();
            PlayerPrefs.SetInt(SetupFlow.DoneKey, 1);
            PlayerPrefs.Save();
            Debug.Log("[Setup] done");
            _picker.Open();
        }

        /// <summary>From the start again (Settings, development builds).</summary>
        public static void RunAgain()
        {
            if (_instance == null || _instance._flow == null) return;
            PlayerPrefs.DeleteKey(SetupFlow.DoneKey);
            _instance._flow.Restart();
            _instance._shown = false;
            Debug.Log("[Setup] run again");
        }

        private void Update()
        {
            bool placed = Placed;
            _flow.Tick(placed);
            Active = _flow.Active;
            Showing = _flow.Showing && !LaunchResync.WaitingForRecenter;
            KeyboardCalibration.Hold = _flow.Showing;

            if (_canvas.gameObject.activeSelf != Showing) _canvas.gameObject.SetActive(Showing);
            if (!Showing)
            {
                _shown = false;
                return;
            }
            if (!_shown)
            {
                PlaceInFront();
                _shown = true;
            }

            SetupPage page = _flow.Step switch
            {
                SetupStep.Room => SetupPage.Room,
                SetupStep.Piano => SetupPage.Piano,
                SetupStep.Keys => _flow.Keys == KeysStepState.Placed ? SetupPage.KeysPlaced : SetupPage.KeysAsk,
                _ => SetupPage.Song,
            };
            if (page != _view.Page)
            {
                _view.Show(page);
                Debug.Log($"[Setup] step: {page}");
            }

            bool connected = Application.isEditor || (MidiInput.Instance != null && MidiInput.Instance.IsConnected);
            if (connected != _connected)
            {
                _connected = connected;
                _view.SetConnected(connected);
            }
        }

        /// <summary>When it comes up: in front, a little below the eyes, upright.</summary>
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

#if UNITY_EDITOR
        /// <summary>For the song check: the step on show.</summary>
        public static SetupPage? PageForCheck => _instance != null && Showing ? _instance._view.Page : (SetupPage?)null;
#endif
    }
}
