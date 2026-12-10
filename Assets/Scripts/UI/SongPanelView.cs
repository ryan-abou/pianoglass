using System;
using TMPro;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>What the song panel shows, filled by SongPanel each time it changes.</summary>
    public struct SongPanelState
    {
        public string Title, Status, Tempo;
        /// <summary>Pause instead of Play: the song runs or counts down.</summary>
        public bool Running;
        /// <summary>Tempo, songs, the three chips and settings lock while a song runs.</summary>
        public bool Locked;
        public bool Metronome, Wait, Fade;
        /// <summary>Wait mode and fade go by what was played: off with no piano (#44).</summary>
        public bool NoPiano;
        public bool CanSlower, CanFaster;
        /// <summary>A study session (#47): Play and Restart are Ryan's for now.</summary>
        public bool StudyPlayLocked;
        /// <summary>A study session: the song, tempo, fade and settings are set.</summary>
        public bool StudySet;
        /// <summary>A study session: wait mode can't be switched now.</summary>
        public bool StudyWaitLocked;
        /// <summary>A study session: the metronome can't be switched now.</summary>
        public bool StudyMetronomeLocked;
    }

    /// <summary>
    /// The song panel's glass (approved picture 09, round 2b, 2026-12-02):
    /// the song and where it is, a big Play/Pause, Restart and Songs, the
    /// tempo bar, three chips (metronome, wait mode, fade) and Settings, with
    /// a grab bar under it. Only builds and fills; SongPanel places it and
    /// says what a press does, and the overhaul preview builds this same view.
    /// Canvas millimetres from the centre.
    /// </summary>
    public sealed class SongPanelView
    {
        public const float W = 300f, Pad = 20f, Gap = 10f, TitleBlock = 74f;
        private const float Inner = W - Pad * 2f, Left = -W * 0.5f + Pad;
        private const float PlayH = 50f, PairH = 42f, TempoH = 44f, ChipH = 38f, SettingsH = 40f;

        /// <summary>The title block, then each row and the gaps between them, then padding.</summary>
        public const float H = TitleBlock + PlayH + PairH + TempoH + ChipH + SettingsH + Gap * 4f + Pad;
        public static Vector2 Size => new Vector2(W, H);

        private static readonly Color GrabBar = new Color(0.80f, 0.83f, 0.88f, 0.85f);

        private readonly GlassBuilder _g;
        private readonly TextMeshProUGUI _title, _status, _playLabel, _tempo;
        private readonly GlassButton _play, _restart, _songs, _slower, _faster, _metro, _wait, _fade, _settings;

        public event Action PlayPressed, RestartPressed, SongsPressed, MetronomePressed, WaitPressed, FadePressed,
                            SettingsPressed;
        public event Action<int> TempoPressed;

        /// <summary>Every button, for the always-shown flag (pokes while a song plays).</summary>
        public GlassButton[] Buttons => new[] { _play, _restart, _songs, _slower, _faster, _metro, _wait, _fade, _settings };

        public SongPanelView(GlassBuilder g, Transform root)
        {
            _g = g;
            float top = H * 0.5f;
            _title = g.Label(root, "", 18f, g.Primary, new Vector2(Left, top - 18f), GlassAnchor.TopLeft, Inner);
            // Long titles shrink a little before they lose their end to "…".
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 15f;
            _title.fontSizeMax = 18f;
            _status = g.Label(root, "", 13f, g.Secondary, new Vector2(Left, top - 44f), GlassAnchor.TopLeft, Inner);

            float y = top - TitleBlock;
            float Next(float rh) { float c = y - rh * 0.5f; y -= rh + Gap; return c; }

            _play = g.Button(root, new Vector2(0f, Next(PlayH)), new Vector2(Inner, PlayH), "Play",
                             () => PlayPressed?.Invoke(), out _playLabel, prominent: true, fontSize: 19f);
            float ry = Next(PairH), half = (Inner - Gap) * 0.5f;
            _restart = g.Button(root, new Vector2(Left + half * 0.5f, ry), new Vector2(half, PairH), "Restart",
                                () => RestartPressed?.Invoke(), out _, fontSize: 15.5f);
            _songs = g.Button(root, new Vector2(-Left - half * 0.5f, ry), new Vector2(half, PairH), "Songs",
                              () => SongsPressed?.Invoke(), out _, fontSize: 15.5f);

            // Tempo: one bar, a round − and + inside each end.
            float ty = Next(TempoH);
            g.Glass(root, GlassStyle.Pill, new Vector2(0f, ty), new Vector2(Inner, TempoH), 1.4f, order: 2, name: "TempoBar");
            _slower = g.Button(root, new Vector2(Left + 22f, ty), new Vector2(36f, 36f), "–", () => TempoPressed?.Invoke(-1),
                               out _, prominent: true, fontSize: 20f, order: 3);
            _faster = g.Button(root, new Vector2(-Left - 22f, ty), new Vector2(36f, 36f), "+", () => TempoPressed?.Invoke(+1),
                               out _, prominent: true, fontSize: 20f, order: 3);
            _slower.name = "Slower";
            _faster.name = "Faster";
            _tempo = g.Label(root, "", 15.5f, g.Primary, new Vector2(0f, ty), GlassAnchor.Centre, 140f);

            float cy = Next(ChipH), cw = (Inner - Gap * 2f) / 3f;
            float Chip(int i) => Left + cw * 0.5f + i * (cw + Gap);
            _metro = g.Button(root, new Vector2(Chip(0), cy), new Vector2(cw, ChipH), "Metronome",
                              () => MetronomePressed?.Invoke(), out _, fontSize: 12f);
            _wait = g.Button(root, new Vector2(Chip(1), cy), new Vector2(cw, ChipH), "Wait mode",
                             () => WaitPressed?.Invoke(), out _, fontSize: 12f);
            _fade = g.Button(root, new Vector2(Chip(2), cy), new Vector2(cw, ChipH), "Fade",
                             () => FadePressed?.Invoke(), out _, fontSize: 12f);

            _settings = g.Button(root, new Vector2(0f, Next(SettingsH)), new Vector2(Inner, SettingsH), "Settings",
                                 () => SettingsPressed?.Invoke(), out _, fontSize: 15f);

            // The grab bar: the one place a pinch or the controller picks the
            // panel up (PanelGrabber, round 18). GrabbablePanel uses this one
            // and draws the same bar under every other panel.
            g.Glass(root, GlassStyle.Panel, new Vector2(0f, -top - 20f), new Vector2(90f, 10f), 1f, GrabBar,
                    order: 0, radiusMm: 5f, name: "GrabBar");
        }

        public void Show(SongPanelState s)
        {
            _title.text = $"<b>{s.Title}</b>";
            _status.text = s.Status;
            _tempo.text = s.Tempo;
            // "Play" in bold on the lit button, as Button() writes it.
            _playLabel.text = s.Running ? "<b>Pause</b>" : "<b>Play</b>";

            // The big button stays lit; the others are pill glass, lit when on.
            _g.SetPill(_play, !s.StudyPlayLocked, true);
            _g.SetPill(_restart, !s.StudyPlayLocked);
            _g.SetPill(_songs, !s.Locked && !s.StudySet);
            SetRound(_slower, !s.Locked && !s.StudySet && s.CanSlower);
            SetRound(_faster, !s.Locked && !s.StudySet && s.CanFaster);
            _g.SetPill(_metro, !s.Locked && !s.StudyMetronomeLocked, s.Metronome);
            _g.SetPill(_wait, !s.Locked && !s.NoPiano && !s.StudyWaitLocked, s.Wait);
            _g.SetPill(_fade, !s.Locked && !s.NoPiano && !s.StudySet, s.Fade);
            _g.SetPill(_settings, !s.Locked && !s.StudySet);
        }

        /// <summary>The tempo's − and +: lit while they can be pressed.</summary>
        private static void SetRound(GlassButton b, bool usable)
        {
            b.Button.interactable = usable;
            b.SetFill(usable ? GlassBuilder.LitFill : GlassBuilder.GreyedFill);
            GlassBuilder.SetLabel(b, usable, true);
        }
    }
}
