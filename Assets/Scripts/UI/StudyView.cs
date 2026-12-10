using System;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>What the study panel shows while a session runs.</summary>
    public struct StudyRunningState
    {
        /// <summary>"P3 · Block 1 of 2".</summary>
        public string Title;
        /// <summary>"Full Feedback · Ode to Joy · right hand".</summary>
        public string Where;
        /// <summary>"Practice 7:42 left".</summary>
        public string Step;
        /// <summary>Where the data goes.</summary>
        public string Data;
        public bool CanSwitchHands;
        /// <summary>Stop was pressed once: the next press stops.</summary>
        public bool StopArmed;
        public bool Done;
    }

    /// <summary>
    /// The study panel's glass (#47): Ryan's, not the participant's, but in
    /// the same frame as the first-time setup so it looks like the app.
    /// Before a session: the participant code (P1-P9, − and +), right hand or
    /// both, the order that code gets, and Start. During one: where the
    /// session is, Next and Redo (the same as left grip + X and Y), both
    /// hands for the baseline, and Stop (pressed twice).
    ///
    /// Only builds and fills; StudyPanel runs it, and the overhaul preview
    /// builds this same view. Canvas millimetres from the centre.
    /// </summary>
    public sealed class StudyView
    {
        public const float W = 520f, H = 450f, Pad = 22f;
        private const float Top = H * 0.5f, Left = -W * 0.5f + Pad, Inner = W - Pad * 2f, Right = W * 0.5f - Pad;
        private static readonly float RowY = -Top + Pad + 20f;

        public event Action<int> CodeStepped;
        public event Action<bool> HandsChosen;
        public event Action<int> StartBlockChosen;
        public event Action StartPressed, ClosePressed, NextPressed, RedoPressed, BothHandsPressed, StopPressed;

        private readonly GlassBuilder _g;
        private readonly GameObject _setup, _running;
        private TextMeshProUGUI _code, _block1, _block2;
        private GlassBuilder.Segments _hands, _startAt;
        private TextMeshProUGUI _title, _where, _step, _data, _stopLabel;
        private GlassButton _bothHands, _stop, _next, _redo;

        public bool ShowingSetup => _setup.activeSelf;

        public StudyView(GlassBuilder g, RectTransform canvas)
        {
            _g = g;
            canvas.sizeDelta = new Vector2(W, H);
            _setup = Page(canvas, "Setup");
            _running = Page(canvas, "Running");
            BuildSetup(_setup.transform);
            BuildRunning(_running.transform);
            _running.SetActive(false);
        }

        private void Header(Transform root, string question)
        {
            _g.Label(root, "Study  ·  for the researcher", 13f, _g.Secondary, new Vector2(0f, Top - 24f), GlassAnchor.Centre, 300f);
            _g.Label(root, $"<b>{question}</b>", 24f, _g.Primary, new Vector2(0f, Top - 60f), GlassAnchor.Centre, Inner);
        }

        // ---- Before a session -------------------------------------------

        private void BuildSetup(Transform root)
        {
            Header(root, "Set up a session");
            float y = Top - 116f;

            _g.Label(root, "Participant", 16f, _g.Primary, new Vector2(Left + 4f, y), GlassAnchor.Left, 200f);
            _g.Button(root, new Vector2(Right - 150f, y), new Vector2(44f, 40f), "–", () => CodeStepped?.Invoke(-1), out _,
                      prominent: true, fontSize: 20f).name = "CodeDown";
            _code = _g.Label(root, "", 22f, _g.Primary, new Vector2(Right - 85f, y), GlassAnchor.Centre, 80f);
            _g.Button(root, new Vector2(Right - 22f, y), new Vector2(44f, 40f), "+", () => CodeStepped?.Invoke(+1), out _,
                      prominent: true, fontSize: 20f).name = "CodeUp";

            y -= 56f;
            _g.Label(root, "Hands", 16f, _g.Primary, new Vector2(Left + 4f, y), GlassAnchor.Left, 200f);
            _hands = _g.PillBar(root, new Vector2(Right - 130f, y), new Vector2(260f, 40f), new[] { "Right hand", "Both hands" }, 0,
                                i => HandsChosen?.Invoke(i == 1), 14f);

            y -= 56f;
            _g.Label(root, "Start at", 16f, _g.Primary, new Vector2(Left + 4f, y), GlassAnchor.Left, 200f);
            _startAt = _g.PillBar(root, new Vector2(Right - 130f, y), new Vector2(260f, 40f), new[] { "Block 1", "Block 2" }, 0,
                                  i => StartBlockChosen?.Invoke(i), 14f);

            y -= 50f;
            _g.Hairline(root, new Vector2(0f, y + 14f), new Vector2(Inner, 0.8f), GlassBuilder.ListDivider);
            _block1 = _g.Label(root, "", 14.5f, _g.Primary, new Vector2(Left + 4f, y - 4f), GlassAnchor.Left, Inner - 8f);
            _block2 = _g.Label(root, "", 14.5f, _g.Primary, new Vector2(Left + 4f, y - 30f), GlassAnchor.Left, Inner - 8f);
            _g.Label(root, "Block 2 is only for starting again after a stop in block 2.\n" +
                           "Starting closes this panel: left grip + stick click opens it again.",
                     12.5f, _g.Secondary, new Vector2(0f, y - 76f), GlassAnchor.Centre, Inner, 44f);

            _g.Button(root, new Vector2(Left + 50f, RowY), new Vector2(100f, 40f), "Close", () => ClosePressed?.Invoke(), out _,
                      fontSize: 15f).name = "Close";
            _g.Button(root, new Vector2(Right - 85f, RowY), new Vector2(170f, 40f), "Start session", () => StartPressed?.Invoke(), out _,
                      prominent: true, fontSize: 15f).name = "Start session";
        }

        public void ShowSetup(string code, bool both, int startBlock, string block1, string block2)
        {
            _setup.SetActive(true);
            _running.SetActive(false);
            _code.text = $"<b>{code}</b>";
            _hands.Set(both ? 1 : 0);
            _startAt.Set(startBlock);
            _block1.text = $"<b>Block 1</b>   {block1}";
            _block2.text = $"<b>Block 2</b>   {block2}";
        }

        // ---- During a session -------------------------------------------

        private void BuildRunning(Transform root)
        {
            _g.Label(root, "Study  ·  for the researcher", 13f, _g.Secondary, new Vector2(0f, Top - 24f), GlassAnchor.Centre, 300f);
            _title = _g.Label(root, "", 24f, _g.Primary, new Vector2(0f, Top - 60f), GlassAnchor.Centre, Inner);
            _where = _g.Label(root, "", 15f, _g.Secondary, new Vector2(0f, Top - 92f), GlassAnchor.Centre, Inner);
            _step = _g.Label(root, "", 20f, _g.Primary, new Vector2(0f, Top - 126f), GlassAnchor.Centre, Inner);

            float y = Top - 182f, half = (Inner - 10f) * 0.5f;
            _next = _g.Button(root, new Vector2(Left + half * 0.5f, y), new Vector2(half, 42f), "Next step", () => NextPressed?.Invoke(),
                              out _, prominent: true, fontSize: 15f);
            _redo = _g.Button(root, new Vector2(Right - half * 0.5f, y), new Vector2(half, 42f), "Redo step", () => RedoPressed?.Invoke(),
                              out _, fontSize: 15f);
            y -= 52f;
            _bothHands = _g.Button(root, new Vector2(0f, y), new Vector2(Inner, 42f), "Both hands: redo the baseline",
                                   () => BothHandsPressed?.Invoke(), out _, fontSize: 15f);
            y -= 40f;
            _g.Label(root, "Left grip + X: next   ·   grip + Y: redo   ·   X held 3 s: end practice early", 12f, _g.Secondary,
                     new Vector2(0f, y), GlassAnchor.Centre, Inner);
            _data = _g.Label(root, "", 12f, _g.Secondary, new Vector2(0f, y - 20f), GlassAnchor.Centre, Inner);

            _g.Button(root, new Vector2(Left + 50f, RowY), new Vector2(100f, 40f), "Close", () => ClosePressed?.Invoke(), out _,
                      fontSize: 15f).name = "Close";
            _stop = _g.Button(root, new Vector2(Right - 85f, RowY), new Vector2(170f, 40f), "Stop study", () => StopPressed?.Invoke(),
                              out _stopLabel, fontSize: 15f);
        }

        public void ShowRunning(StudyRunningState s)
        {
            _setup.SetActive(false);
            _running.SetActive(true);
            _title.text = $"<b>{s.Title}</b>";
            _where.text = s.Where;
            _step.text = s.Step;
            _data.text = s.Data;
            _g.SetPill(_next, !s.Done, false);
            _g.SetPill(_redo, !s.Done);
            _g.SetPill(_bothHands, s.CanSwitchHands);
            _g.SetPill(_stop, true, s.StopArmed);
            _stopLabel.text = s.Done ? "End session" : s.StopArmed ? "<b>Press again to stop</b>" : "Stop study";
        }

        private static GameObject Page(Transform canvas, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return go;
        }
    }
}
