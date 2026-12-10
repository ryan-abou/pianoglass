using System.Collections.Generic;
using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Study;

namespace PianoGlass.UI
{
    /// <summary>
    /// The study panel (#47), Ryan's: left grip + stick click opens and
    /// closes it, in any build. Before a session it picks the participant
    /// code and hands and starts; during one it shows where the session is
    /// and has the same Next and Redo as the grip combos, the both-hands
    /// switch, and Stop (pressed twice). The glass is StudyView.
    ///
    /// It comes up centred over the keys (PanelSpots), and closes itself when
    /// a session starts so it never covers the notes: the grip combos run
    /// the session, and the panel can be opened again to check on it.
    /// Built in code, like FirstRunSetup; no scene change.
    /// </summary>
    public sealed class StudyPanel : MonoBehaviour
    {
        private StudySession _session;
        private KeyboardCalibration _calibration;
        private RectTransform _canvas;
        private StudyView _view;
        private bool _open;
        private string _shown;

        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add()
        {
            IsOpen = false;
            new GameObject(nameof(StudyPanel)).AddComponent<StudyPanel>();
        }

        private void Start()
        {
            _session = StudySession.Instance;
            _calibration = FindAnyObjectByType<KeyboardCalibration>();
            var picker = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_session == null || picker == null)
            {
                Debug.LogWarning("[Study] no panel: no session or song picker");
                enabled = false;
                return;
            }
            Build(new GlassBuilder(picker));
            _session.PanelToggled += () => SetOpen(!_open);
        }

        private void OnDestroy() => IsOpen = false;

        private void Build(GlassBuilder g)
        {
            _canvas = g.Panel(transform, "StudyCanvas", new Vector2(StudyView.W, StudyView.H));
            _canvas.GetComponent<Canvas>().sortingOrder = 35; // over the setup (30), under the piano popup (40)
            GrabbablePanel.Add(_canvas.gameObject, null, _calibration);
            _view = new StudyView(g, _canvas);
            _view.CodeStepped += by => { _session.StepCode(by); Redraw(); };
            _view.HandsChosen += both => { _session.SetBoth(both); Redraw(); };
            _view.StartBlockChosen += block => { _session.SetStartBlock(block); Redraw(); };
            _view.StartPressed += () =>
            {
                if (_session.Begin()) SetOpen(false);
                Redraw();
            };
            _view.ClosePressed += () => SetOpen(false);
            _view.NextPressed += () => { _session.Next(); Redraw(); };
            _view.RedoPressed += () => { _session.Redo(); Redraw(); };
            _view.BothHandsPressed += () => { _session.SwitchToBothHands(); Redraw(); };
            _view.StopPressed += () =>
            {
                bool done = _session.Running && _session.Sequencer.Step == StudyStep.Done;
                _session.StopPressed();
                if (done || !_session.Running) SetOpen(false);
                Redraw();
            };
            _canvas.gameObject.SetActive(false);
        }

        private void SetOpen(bool open)
        {
            _open = IsOpen = open;
            if (open) PanelSpots.Centre(_canvas, _calibration);
            _canvas.gameObject.SetActive(open);
            Redraw();
            Debug.Log($"[Study] panel {(open ? "open" : "closed")}");
        }

        private void Redraw() => _shown = null;

        private void Update()
        {
            if (!_open) return;
            string key = Fill(out bool setup, out StudyRunningState running, out string[] order);
            if (key == _shown) return;
            _shown = key;
            if (setup) _view.ShowSetup(StudyPlan.Code(_session.Code), _session.Both, _session.StartBlock, order[0], order[1]);
            else _view.ShowRunning(running);
        }

        /// <summary>What to show, and a key that changes when any of it does.</summary>
        private string Fill(out bool setup, out StudyRunningState s, out string[] order)
        {
            s = default;
            order = null;
            setup = !_session.Running;
            if (setup)
            {
                IReadOnlyList<StudyBlock> blocks = StudyPlan.BlocksFor(_session.Code);
                order = new[] { blocks[0].ToString(), blocks[1].ToString() };
                if (_session.StartProblem != null) order[1] += $"\n<color=#FF8A80>{_session.StartProblem}</color>";
                return $"setup|{_session.Code}|{_session.Both}|{_session.StartBlock}|{order[1]}";
            }

            StudySequencer q = _session.Sequencer;
            double now = Time.realtimeSinceStartupAsDouble;
            string step = q.StepText(now);
            if (q.Step == StudyStep.Check && _session.LastTouchMm is Vector3 mm)
                step += $"  ·  last {mm.magnitude:0} mm{(Mathf.Abs(mm.x) <= StudyCsv.OneKeyMm ? "" : ", more than a key off")}";
            else if (q.IsTestStep && q.Tries > 1) step += $"  ·  try {q.Tries}";
            else if (q.Step == StudyStep.Practice) step += $"  ·  {q.PracticeRuns} runs";
            s = new StudyRunningState
            {
                Title = $"{q.CodeText}  ·  Block {q.Block + 1} of {StudyPlan.Blocks}",
                Where = $"{q.Current.ToString().Replace(", ", "  ·  ")}  ·  {StudyPlan.HandsName(q.Hands)} hand{(q.Hands == PianoGlass.Song.PracticeHand.Right ? "" : "s")}",
                Step = step,
                Data = $"Data: files/study/{q.CodeText}-*.csv",
                CanSwitchHands = q.CanSwitchHands,
                StopArmed = _session.StopArmed,
                Done = q.Step == StudyStep.Done,
            };
            return $"run|{s.Title}|{s.Where}|{s.Step}|{s.CanSwitchHands}|{s.StopArmed}|{s.Done}";
        }
    }
}
