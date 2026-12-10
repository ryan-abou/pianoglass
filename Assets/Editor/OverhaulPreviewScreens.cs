using System;
using System.Collections.Generic;
using System.IO;
using PianoGlass.Song;
using PianoGlass.Scoring;
using PianoGlass.UI;
using UnityEditor;
using UnityEngine;

namespace PianoGlass.EditorTools
{
    /// <summary>
    /// The overhaul's screens as preview pictures, laid out from the
    /// decisions in Docs/Visual References/picked/notes.md (2026-12-02).
    /// Mock-ups: the numbers are made up and nothing here is wired to the
    /// game. What is real is the glass, the font and the compositing.
    ///
    ///   -executeMethod PianoGlass.EditorTools.OverhaulPreview.RenderScreens
    ///     -previewBackdrops "room.png;white.png" -previewOut folder [-previewVariant dense]
    /// </summary>
    public static partial class OverhaulPreview
    {
        private static readonly Color Sand = GlassTokens.Hex("#E8B86D"), Blue = GlassTokens.Hex("#66ADF2"),
                                      Lavender = GlassTokens.Hex("#B49CF0"), Mint = GlassTokens.Hex("#3DDC97"),
                                      Coral = GlassTokens.Hex("#FF6B5B"), Slate = GlassTokens.Hex("#8A96A3");
        private static readonly Color Lit = new Color(0.92f, 0.94f, 0.97f, 0.28f);
        /// <summary>A picked row or tile: big areas take a fainter lift than pills,
        /// or the grey text on them washes out.</summary>
        private static readonly Color LitSoft = new Color(0.80f, 0.84f, 0.90f, 0.13f);

        private static readonly (string Name, Vector3 Camera, Action<Kit> Draw)[] Screens =
        {
            ("00-nine41-match", new Vector3(0f, 0f, -0.6f), Nine41Match),
            ("01-status-strip", new Vector3(0f, 0f, -0.55f), k => StatusStrip(k, false)),
            ("02-status-strip-all-on", new Vector3(0f, 0f, -0.55f), k => StatusStrip(k, true)),
            ("01-status-strip-app", new Vector3(0f, 0f, -0.55f), k => AppStrip(k, 0)),
            ("02-status-strip-all-on-app", new Vector3(0f, 0f, -0.55f), k => AppStrip(k, 1)),
            ("02b-status-strip-wrong-note-app", new Vector3(0f, 0f, -0.55f), k => AppStrip(k, 2)),
            ("02c-status-strip-setup-app", new Vector3(0f, 0f, -0.75f), k => AppStrip(k, 3)),
            ("03-results-card", new Vector3(0f, 0f, -0.95f), k => Results(k, true)),
            ("04-results-more-info", new Vector3(0.0f, 0f, -1.25f), ResultsWithDetails),
            ("03-results-card-app", new Vector3(0f, 0f, -0.95f), k => AppResults(k, ResultsSamples.BothHandsLeftWeak, false, 0f)),
            ("03b-results-card-8-bars-app", new Vector3(0f, 0f, -0.95f), k => AppResults(k, ResultsSamples.EightBars, false, 0f)),
            ("03c-results-card-mastered-app", new Vector3(0f, 0f, -0.95f), k => AppResults(k, ResultsSamples.PerfectMastered, false, 0f)),
            ("04-results-more-info-app", new Vector3(0f, 0f, -1.25f), k => AppResults(k, ResultsSamples.EightBars, true, -0.19f)),
            ("04b-results-more-info-97-bars-app", new Vector3(0f, 0f, -1.25f), k => AppResults(k, ResultsSamples.NinetySevenBars, true, -0.19f)),
            ("05-song-picker", new Vector3(0f, 0f, -0.95f), SongList),
            ("05-song-picker-app", new Vector3(0f, 0f, -0.95f), k => AppSongPicker(k, false)),
            ("06-which-hand", new Vector3(0f, 0f, -0.95f), WhichHand),
            ("06-which-hand-app", new Vector3(0f, 0f, -0.95f), k => AppSongPicker(k, true)),
            ("07-settings-play", new Vector3(0f, 0f, -1.0f), k => Settings(k, 0)),
            ("07b-settings-keys", new Vector3(0f, 0f, -1.0f), k => Settings(k, 1)),
            ("08-settings-look", new Vector3(0f, 0f, -1.0f), k => Settings(k, 2)),
            ("08a-settings-look-presets", new Vector3(0f, 0f, -1.0f), k => Settings(k, 2, true)),
            ("08b-settings-look-each-colour", new Vector3(0f, 0f, -1.0f), k => Settings(k, 2, false)),
            ("08c-settings-look-colour-rows", new Vector3(0f, -0.03f, -1.2f), LookColourRows),
            ("08d-colour-dots", new Vector3(0f, 0f, -1.0f), k => ColourPage(k, false)),
            ("08e-colour-ring", new Vector3(0f, 0f, -1.0f), k => ColourPage(k, true)),
            ("07-settings-play-app", new Vector3(0f, 0f, -1.0f), k => AppSettings(k, SettingsPage.Play)),
            ("07b-settings-keys-app", new Vector3(0f, 0f, -1.0f), k => AppSettings(k, SettingsPage.Keys)),
            ("08c-settings-look-app", new Vector3(0f, -0.03f, -1.2f), k => AppSettings(k, SettingsPage.Look)),
            ("08e-colour-ring-app", new Vector3(0f, 0f, -1.0f), k => AppSettings(k, SettingsPage.Colour)),
            ("08f-presets-app", new Vector3(0f, 0f, -1.0f), k => AppSettings(k, SettingsPage.Presets)),
            ("09-song-panel", new Vector3(0f, 0f, -0.8f), SongPanel),
            ("09-song-panel-app", new Vector3(0f, 0f, -0.8f), k => AppSongPanel(k, false)),
            ("09-song-panel-playing-app", new Vector3(0f, 0f, -0.8f), k => AppSongPanel(k, true)),
            ("10-popup-unplugged", new Vector3(0f, 0f, -0.95f), Popup),
            ("11-setup-step", new Vector3(0f, 0f, -0.95f), SetupStep),
            ("13-setup-room-light", new Vector3(0f, 0f, -0.95f), SetupRoom),
            ("13-setup-room-light-app", new Vector3(0f, 0f, -0.95f), k => AppSetup(k, SetupPage.Room)),
            ("11-setup-step-app", new Vector3(0f, 0f, -0.95f), k => AppSetup(k, SetupPage.Piano)),
            ("14-setup-keys-app", new Vector3(0f, 0f, -0.95f), k => AppSetup(k, SetupPage.KeysAsk)),
            ("14b-setup-keys-placed-app", new Vector3(0f, 0f, -0.95f), k => AppSetup(k, SetupPage.KeysPlaced)),
            ("15-setup-first-song-app", new Vector3(0f, 0f, -0.95f), k => AppSetup(k, SetupPage.Song)),
            ("12-resume-countdown", new Vector3(0f, 0f, -0.55f), Countdown),
            ("10-popup-unplugged-app", new Vector3(0f, 0f, -0.95f), k => AppPopup(k, PianoPopup.Unplugged)),
            ("10b-popup-connect-app", new Vector3(0f, 0f, -0.95f), k => AppPopup(k, PianoPopup.Connect)),
            ("10c-popup-reconnected-app", new Vector3(0f, 0f, -0.95f), k => AppPopup(k, PianoPopup.Reconnected)),
            ("12-resume-countdown-app", new Vector3(0f, 0f, -0.55f), k => AppCountdown(k, 2, 0, 0)),
            ("12b-resume-countdown-dots-app", new Vector3(0f, 0f, -0.55f), k => AppCountdown(k, 0, 5, 2)),
            ("16-study-setup-app", new Vector3(0f, 0f, -0.95f), k => AppStudy(k, 0)),
            ("16b-study-baseline-app", new Vector3(0f, 0f, -0.95f), k => AppStudy(k, 1)),
            ("16c-study-practice-app", new Vector3(0f, 0f, -0.95f), k => AppStudy(k, 2)),
            ("16d-study-strip-banner-app", new Vector3(0f, 0f, -0.55f), k => AppStrip(k, 4)),
        };

        [MenuItem("PianoGlass/Preview/Overhaul Screens")]
        public static void RenderScreens() => Run(output =>
        {
            string variant = GlassPreview.Arg("-previewVariant") ?? "dense";
            string only = GlassPreview.Arg("-previewOnly");
            Kit.WideHalo = variant.EndsWith("+halo");
            foreach (string backdrop in Backdrops())
                foreach (var screen in Screens)
                {
                    if (!string.IsNullOrEmpty(only) && !System.Array.Exists(only.Split(';'), o => screen.Name.Contains(o))) continue;
                    Prepare(variant, backdrop);
                    var k = new Kit(Variant(variant), screen.Camera);
                    screen.Draw(k);
                    k.Capture(backdrop, Path.Combine(output, $"{screen.Name}-{Slug(backdrop)}.png"));
                }
        });

        /// <summary>Our glass digits spelling "9:41", with nothing else, to set
        /// beside Apple's picture: the closest like-for-like check there is.</summary>
        private static void Nine41Match(Kit k)
        {
            Transform root = k.Root(Vector3.zero);
            var text = k.Text(root, "9:41", 150f, Color.white, Vector2.zero, Anchor.Centre, 600f);
            if (k.DigitMaterial == null) return;
            // Apple's own values, measured from the picture: a digit on its
            // own, not on a card, so nothing else for it to stand out from.
            var apple = new Material(k.DigitMaterial) { hideFlags = HideFlags.HideAndDontSave };
            apple.SetFloat("_Lift", 0.015f);
            apple.SetFloat("_RampLight", 0.07f);
            text.fontSharedMaterial = apple;
        }

        // ------------------------------------------------------------------
        // While playing
        // ------------------------------------------------------------------

        /// <summary>The strip above the keys: live accuracy and combo by
        /// default (no ring). <paramref name="allOn"/> adds the two that are
        /// settings, off by default: score and the hit word.</summary>
        private static void StatusStrip(Kit k, bool allOn)
        {
            Transform root = k.Root(new Vector3(0f, -0.03f, 0f));
            string[] values = allOn
                ? new[] { "94<size=55%>%</size>", "23", "12,480", "<color=#3DDC97>Perfect</color>" }
                : new[] { "94<size=55%>%</size>", "23" };
            string[] labels = allOn
                ? new[] { "accuracy", "combo", "score", "C4  ·  8 ms late" }
                : new[] { "accuracy", "combo" };
            float cell = 104f, w = cell * values.Length + 16f;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, 62f), 2f);
            for (int i = 0; i < values.Length; i++)
            {
                float cx = -w * 0.5f + 8f + cell * (i + 0.5f);
                bool word = allOn && i == 3;
                // Every value sits on one baseline, whatever its size.
                k.Text(root, $"<b>{values[i]}</b>", word ? 20f : 28f, k.Primary,
                       new Vector2(cx, k.OnBaseline(-2f, word ? 20f : 28f)), Anchor.Centre, cell);
                k.Text(root, labels[i], 11.5f, k.Secondary, new Vector2(cx, -17f), Anchor.Centre, cell);
                if (i > 0)
                    k.Glass(root, GlassStyle.Pill, new Vector2(cx - cell * 0.5f, 0f), new Vector2(1f, 34f), 1f,
                            new Color(1f, 1f, 1f, 0.22f), true);
            }
        }

        /// <summary>The app's real strip (StatusStripView): 0 as in picture 01,
        /// 1 as in 02, 2 with a wrong note under the cells, 3 a setup step.</summary>
        private static void AppStrip(Kit k, int state)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, -0.06f, 0f), new Vector2(200f, 62f));
            canvas.pivot = new Vector2(0.5f, 0f);
            var view = new StatusStripView(k.Builder, canvas);
            var play = new StripPlay { Accuracy = 94, Combo = 23, Score = 12480, Rating = "perfect", Note = "C4", Pressed = true, ErrorMs = 8 };
            bool all = state == 1;
            var cells = state >= 3 ? null : StatusStripText.Cells(play, true, true, all, all);
            string message = state == 2 ? StatusStripText.Wrong("D4", "D#4", 9, false)
                           : state == 4 ? "<b>Run done</b>"
                           : state == 3 ? "<b>Right controller: touch the middle of A0's front edge (lowest key) with the tip, pull the trigger. No controller? Press and hold it</b>"
                           : null;
            view.Show(cells, message);
        }

        /// <summary>The app's real first-time setup (SetupView), one step.</summary>
        private static void AppSetup(Kit k, SetupPage page)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.02f, 0f), new Vector2(SetupView.W, SetupView.H));
            var view = new SetupView(k.Builder, canvas);
            view.SetRoom(GlassTokens.Room == RoomLight.Dim);
            view.SetConnected(false);
            view.Show(page);
        }

        /// <summary>The app's real study panel (StudyView, #47): 0 before a
        /// session, 1 a baseline run, 2 practice with the time running.</summary>
        private static void AppStudy(Kit k, int state)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.02f, 0f), new Vector2(StudyView.W, StudyView.H));
            var view = new StudyView(k.Builder, canvas);
            if (state == 0)
            {
                view.ShowSetup("P3", false, 0, "Full Feedback, Minuet in G", "Display-Only, Ode to Joy");
                return;
            }
            view.ShowRunning(new StudyRunningState
            {
                Title = "P3  ·  Block 1 of 2",
                Where = state == 1 ? "Display-Only  ·  Ode to Joy  ·  right hand" : "Full Feedback  ·  Minuet in G  ·  both hands",
                Step = state == 1 ? "Baseline  ·  try 2" : "Practice 7:42 left  ·  4 runs",
                Data = "Data: files/study/P3-*.csv",
                CanSwitchHands = state == 1,
                StopArmed = false,
            });
        }

        /// <summary>The app's real piano popup (PianoPopupView), with the
        /// words PianoConnectionFlow gives each state.</summary>
        private static void AppPopup(Kit k, PianoPopup state)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.02f, 0f), new Vector2(PianoPopupView.W, PianoPopupView.MinH));
            var view = new PianoPopupView(k.Builder, canvas);
            view.Show(PianoConnectionFlow.TitleFor(state), PianoConnectionFlow.DetailFor(state),
                      PianoConnectionFlow.ButtonLabelFor(state), state == PianoPopup.Reconnected);
        }

        /// <summary>The app's real countdown (CountdownView): a digit, or a
        /// row of beats with some filled.</summary>
        private static void AppCountdown(Kit k, int number, int dots, int filled)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, -0.02f, 0f), new Vector2(CountdownView.Circle, CountdownView.Circle));
            UnityEngine.Object.DestroyImmediate(canvas.GetComponent<GlassPanel>());
            new CountdownView(k.Builder, canvas).Show(number, dots, filled);
        }

        /// <summary>The 3-2-1 before a paused song carries on. The digit and
        /// its dots are one group, centred in the circle.</summary>
        private static void Countdown(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, -0.02f, 0f));
            k.Glass(root, GlassStyle.Pill, Vector2.zero, new Vector2(96f, 96f), 2f, order: 0);
            k.Text(root, "<b>2</b>", 52f, k.Primary, new Vector2(0f, 8f), Anchor.Centre, 96f);
            for (int i = 0; i < 3; i++)
                k.Glass(root, GlassStyle.Pill, new Vector2(-14f + i * 14f, -24f), new Vector2(7f, 7f), 1f,
                        i < 1 ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0.30f), true, order: 3);
            k.Text(root, "Get ready", 14f, k.Secondary, new Vector2(0f, -66f), Anchor.Centre, 160f);
        }

        // ------------------------------------------------------------------
        // Results
        // ------------------------------------------------------------------

        private const float CardW = 460f, CardH = 330f;

        /// <summary>The main card, top to bottom as decided: title and the
        /// attempt line with the New best chip; grade tile and big accuracy
        /// with each hand as plain numbers; wrong · missed · best combo; the
        /// suggestion with its Loop button; Retry, Songs, More info.
        /// Spacing: 24 mm padding, 14 mm between blocks; the buttons below
        /// are exactly as wide as the card.</summary>
        private static void Results(Kit k, bool petals, float x = 0f)
        {
            Transform root = k.Root(new Vector3(x, 0.03f, 0f));
            if (petals) Petals(k, root);
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(CardW, CardH), 2f);
            const float pad = 24f, left = -CardW * 0.5f + pad, inner = CardW - pad * 2f, right = CardW * 0.5f - pad;
            const float top = CardH * 0.5f, gap = 14f;

            k.Text(root, "<b>Twinkle, Twinkle, Little Star</b>", 21f, k.Primary, new Vector2(left, top - 22f), Anchor.TopLeft, 320f);
            k.Text(root, "Both hands  ·  Tempo 85%  ·  Attempt 4", 13.5f, k.Secondary, new Vector2(left, top - 50f), Anchor.TopLeft, 320f);
            // The chip is centred on the title's line.
            float chipY = top - 22f - 21f * 0.8f;
            k.Glass(root, GlassStyle.Pill, new Vector2(right - 50f, chipY), new Vector2(100f, 30f), 1f,
                    new Color(0.98f, 0.86f, 0.55f, 0.30f));
            k.Text(root, "<b>★ New best</b>", 14f, k.Primary, new Vector2(right - 50f, chipY), Anchor.Centre, 100f);

            // Hero: the tile, and the number block centred on it.
            const float tile = 84f;
            float heroY = top - 84f - tile * 0.5f;
            k.Glass(root, GlassStyle.Row, new Vector2(left + tile * 0.5f, heroY), new Vector2(tile, tile), 1.4f);
            k.Text(root, "<b>A</b>", 50f, k.Primary, new Vector2(left + tile * 0.5f, heroY), Anchor.Centre, tile);
            k.Text(root, "<b>92%</b>", 64f, k.Primary, new Vector2(left + tile + 18f, heroY + 12f), Anchor.Left, 220f);
            k.Text(root, "<color=#E8B86D>left</color> 82%   ·   <color=#66ADF2>right</color> 91%", 15f, k.Secondary,
                   new Vector2(left + tile + 21f, heroY - 27f), Anchor.Left, 260f);

            const float statH = 58f, sugH = 50f;
            float rowY = heroY - tile * 0.5f - gap - statH * 0.5f;
            k.Glass(root, GlassStyle.Row, new Vector2(0f, rowY), new Vector2(inner, statH), 1.4f);
            string[] v = { "2", "4", "21" }, l = { "wrong notes", "missed notes", "best combo" };
            for (int i = 0; i < 3; i++)
            {
                float cx = left + inner / 3f * (i + 0.5f);
                k.Text(root, $"<b>{v[i]}</b>", 21f, k.Primary, new Vector2(cx, rowY + 9f), Anchor.Centre, 130f);
                k.Text(root, l[i], 12f, k.Secondary, new Vector2(cx, rowY - 13f), Anchor.Centre, 130f);
                if (i > 0)
                    k.Glass(root, GlassStyle.Pill, new Vector2(cx - inner / 6f, rowY), new Vector2(1f, 34f), 1f,
                            new Color(1f, 1f, 1f, 0.22f), true, order: 3);
            }

            float sugY = rowY - statH * 0.5f - gap - sugH * 0.5f;
            k.Glass(root, GlassStyle.Row, new Vector2(0f, sugY), new Vector2(inner, sugH), 1.4f);
            k.Text(root, "Bars 9–12 tripped you up most", 15f, k.Primary, new Vector2(left + 14f, sugY), Anchor.Left, 260f);
            // The button is inset from the row's end as much as from its top.
            const float loopH = 34f, loopW = 120f, inset = (sugH - loopH) * 0.5f;
            k.Button(root, new Vector2(right - inset - loopW * 0.5f, sugY), new Vector2(loopW, loopH), "Loop bars 9–12", true, 13.5f, 3);

            float bw = (CardW - 2f * 10f) / 3f, by = -top - gap - 23f;
            k.Button(root, new Vector2(-(bw + 10f), by), new Vector2(bw, 46f), "Retry", true, free: true);
            k.Button(root, new Vector2(0f, by), new Vector2(bw, 46f), "Songs", free: true);
            k.Button(root, new Vector2(bw + 10f, by), new Vector2(bw, 46f), "More info", free: true);
        }

        /// <summary>The app's real results card (ResultsCardView), filled from
        /// one of the samples, with More info open or shut.</summary>
        private static void AppResults(Kit k, string sample, bool open, float x)
        {
            RectTransform canvas = k.Canvas(new Vector3(x, 0.03f, 0f), new Vector2(ResultsCardView.W, ResultsCardView.H));
            var view = new ResultsCardView(k.Builder, canvas);
            ResultsSummary s = ResultsSamples.Summary(sample, true);
            view.Fill(s, "E8B86D", "66ADF2");
            view.SetSuggestion(s.Suggestion);
            view.SetRings(i => false); // only bars the player taps get a ring (round 18)
            view.Details.SetInstant(open);
            view.SetMoreInfo(open);
            view.TickPetals(10f);
        }

        /// <summary>Picture 22's feel with a few shapes, not hundreds: soft
        /// see-through petals around a New best card.</summary>
        private static void Petals(Kit k, Transform root)
        {
            (float x, float y, float w, float h, float a, Color c, float d)[] petals =
            {
                (-310f, 140f, 74f, 46f, 30f, Sand, 70f), (-345f, -40f, 58f, 36f, -20f, Blue, 110f),
                (-285f, -175f, 80f, 50f, 55f, Lavender, 50f), (315f, 165f, 66f, 42f, -35f, Mint, 90f),
                (350f, 10f, 84f, 52f, 15f, Sand, 60f), (300f, -160f, 60f, 38f, -60f, Blue, 100f),
                (-90f, 225f, 50f, 32f, 70f, Lavender, 130f), (170f, 230f, 62f, 40f, -10f, Blue, 80f),
            };
            foreach (var p in petals)
            {
                Color c = p.c;
                c.a = 0.30f;
                k.Glass(root, GlassStyle.Pill, new Vector2(p.x, p.y), new Vector2(p.w, p.h), p.d, c,
                        order: p.d > 0f ? -1 : 9, angle: p.a);
            }
        }

        /// <summary>The card with More info open beside it: bar pills with
        /// their % (tap to loop), the note counts, the timing spread with its
        /// average, and recent attempts. Its top lines up with the card's and
        /// its bottom with the buttons under the card.</summary>
        private static void ResultsWithDetails(Kit k)
        {
            Results(k, false, -0.21f);
            const float h = CardH + 14f + 46f, w = 360f, pad = 22f, left = -w * 0.5f + pad, inner = w - pad * 2f;
            Transform root = k.Root(new Vector3(0.235f, 0.03f + (CardH * 0.5f - h * 0.5f) * Mm, 0f));
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float top = h * 0.5f;
            k.Text(root, "<b>More info</b>", 20f, k.Primary, new Vector2(left, top - 22f), Anchor.TopLeft, 200f);
            k.Text(root, "48 notes", 13f, k.Secondary, new Vector2(-left, top - 22f - 14f), Anchor.Right, 120f);

            float y = top - 66f;
            k.Text(root, "Bars  ·  tap to loop them", 12.5f, k.Secondary, new Vector2(left, y), Anchor.Left, 300f);
            float[] bars = { 98, 95, 62, 90, 96, 93, 80, 98 };
            float pitch = inner / bars.Length;
            for (int i = 0; i < bars.Length; i++)
            {
                float cx = left + pitch * (i + 0.5f);
                Color c = Ramp(bars[i]);
                c.a = 0.80f;
                if (i == 2)
                    k.Glass(root, GlassStyle.Pill, new Vector2(cx, y - 28f), new Vector2(pitch - 2f, 32f), 1.2f,
                            new Color(1f, 1f, 1f, 0.35f), order: 3);
                k.Glass(root, GlassStyle.Pill, new Vector2(cx, y - 28f), new Vector2(pitch - 8f, 24f), 1f, c, order: 4);
                k.Text(root, $"<b>{i + 1}</b>", 12f, new Color(0.08f, 0.09f, 0.11f), new Vector2(cx, y - 28f), Anchor.Centre, pitch, noShadow: true);
                k.Text(root, $"{bars[i]:0}%", 11f, i == 2 ? k.Primary : k.Secondary, new Vector2(cx, y - 52f), Anchor.Centre, pitch);
            }

            y -= 96f;
            k.Glass(root, GlassStyle.Row, new Vector2(0f, y), new Vector2(inner, 56f), 1.4f);
            string[] names = { "Perfect", "Great", "Good", "Miss" };
            string[] counts = { "36", "8", "2", "2" };
            for (int i = 0; i < 4; i++)
            {
                float cx = left + inner / 4f * (i + 0.5f);
                k.Text(root, $"<b>{counts[i]}</b>", 19f, k.Primary, new Vector2(cx, y + 9f), Anchor.Centre, 80f);
                k.Text(root, names[i], 12f, k.Secondary, new Vector2(cx, y - 13f), Anchor.Centre, 80f);
                if (i > 0)
                    k.Glass(root, GlassStyle.Pill, new Vector2(cx - inner / 8f, y), new Vector2(1f, 34f), 1f,
                            new Color(1f, 1f, 1f, 0.22f), true, order: 3);
            }

            // Both charts start and end exactly at the content edges.
            y -= 52f;
            k.Text(root, "Timing", 12.5f, k.Secondary, new Vector2(left, y), Anchor.Left, 150f);
            k.Text(root, "avg <b>37 ms late</b>", 13f, k.Primary, new Vector2(-left, y), Anchor.Right, 180f);
            float[] spread = { 0, 1, 1, 2, 3, 4, 7, 10, 11, 5, 2 };
            const float barGap = 6f;
            float bw = (inner + barGap) / spread.Length, baseY = y - 70f;
            for (int i = 0; i < spread.Length; i++)
            {
                float hh = Mathf.Max(3f, spread[i] / 11f * 50f);
                k.Glass(root, GlassStyle.Row, new Vector2(left + bw * i + (bw - barGap) * 0.5f, baseY + hh * 0.5f),
                        new Vector2(bw - barGap, hh), 1f,
                        new Color(0.92f, 0.94f, 0.97f, i == 5 ? 0.75f : 0.42f), true, order: 3, radiusMm: 2f);
            }
            k.Text(root, "early", 11f, k.Secondary, new Vector2(left, baseY - 10f), Anchor.Left, 60f);
            k.Text(root, "on time", 11f, k.Secondary, new Vector2(left + bw * 5f + (bw - barGap) * 0.5f, baseY - 10f), Anchor.Centre, 60f);
            k.Text(root, "late", 11f, k.Secondary, new Vector2(-left, baseY - 10f), Anchor.Right, 60f);

            y = baseY - 34f;
            k.Text(root, "Recent attempts", 12.5f, k.Secondary, new Vector2(left, y), Anchor.Left, 200f);
            float[] recent = { 62, 66, 71, 78, 80, 86, 92 };
            const float recentGap = 14f;
            float rp = (inner + recentGap) / recent.Length, rBase = -top + pad;
            for (int i = 0; i < recent.Length; i++)
            {
                float hh = (recent[i] - 50f) / 50f * 34f;
                float cx = left + rp * i + (rp - recentGap) * 0.5f;
                k.Glass(root, GlassStyle.Row, new Vector2(cx, rBase + hh * 0.5f), new Vector2(rp - recentGap, hh), 1f,
                        new Color(0.92f, 0.94f, 0.97f, i == recent.Length - 1 ? 0.80f : 0.38f), true, order: 3, radiusMm: 3f);
                k.Text(root, $"{recent[i]:0}", 10.5f, i == recent.Length - 1 ? k.Primary : k.Secondary,
                       new Vector2(cx, rBase + hh + 8f), Anchor.Centre, rp);
            }
        }

        // ------------------------------------------------------------------
        // Songs
        // ------------------------------------------------------------------

        private static void SongList(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = 520f, h = 380f, left = -w * 0.5f + 22f, inner = w - 44f;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            k.Text(root, "<b>Songs</b>", 26f, k.Primary, new Vector2(left, h * 0.5f - 18f), Anchor.TopLeft, 200f);
            k.Button(root, new Vector2(-left - 40f, h * 0.5f - 34f), new Vector2(80f, 34f), "Close", false, 14.5f);

            (string title, string detail, string best, bool yours)[] songs =
            {
                ("Twinkle, Twinkle, Little Star", "Traditional  ·  1:05  ·  easy", "92%", false),
                ("Ode to Joy", "Beethoven  ·  1:20  ·  easy", "78%", false),
                ("Minuet in G", "Petzold  ·  1:45  ·  medium", "–", false),
                ("Canon in D", "From your Songs folder  ·  3:10", "–", true),
            };
            float y = h * 0.5f - 96f;
            for (int i = 0; i < songs.Length; i++, y -= 66f)
            {
                k.Glass(root, GlassStyle.Row, new Vector2(0f, y), new Vector2(inner, 58f), 1.4f, i == 0 ? LitSoft : (Color?)null);
                var title = k.Text(root, $"<b>{songs[i].title}</b>", 18f, k.Primary, new Vector2(left + 16f, y + 11f), Anchor.Left, 340f);
                k.Text(root, songs[i].detail, 13f, k.Secondary, new Vector2(left + 16f, y - 12f), Anchor.Left, 340f);
                if (songs[i].yours)
                {
                    float tw = title.GetPreferredValues(title.text).x;
                    float cx = left + 16f + tw + 12f + 40f;
                    k.Glass(root, GlassStyle.Pill, new Vector2(cx, y + 11f), new Vector2(80f, 22f), 1f, new Color(0.70f, 0.61f, 0.94f, 0.40f), order: 3);
                    k.Text(root, "Your song", 11.5f, k.Primary, new Vector2(cx, y + 11f), Anchor.Centre, 80f);
                }
                k.Text(root, $"<b>{songs[i].best}</b>", 18f, k.Primary, new Vector2(-left - 16f, y + 9f), Anchor.Right, 80f);
                k.Text(root, "best", 11.5f, k.Secondary, new Vector2(-left - 16f, y - 12f), Anchor.Right, 80f);
            }
            k.Text(root, "4 songs", 13f, k.Secondary, new Vector2(0f, -h * 0.5f + 26f), Anchor.Centre, 200f);
        }

        /// <summary>The app's real song list (SongPickerView), with the
        /// approved picture's sample songs: what the headset will show.</summary>
        private static void AppSongPicker(Kit k, bool hands)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.02f, 0f), new Vector2(SongPickerView.ListW, 300f));
            var view = new SongPickerView(k.Builder, canvas);
            var items = new List<SongListItem>
            {
                new SongListItem { Title = "Twinkle, Twinkle, Little Star", Detail = "Traditional  ·  1:05  ·  easy", Best = "92%", IsCurrent = true },
                new SongListItem { Title = "Ode to Joy", Detail = "Beethoven  ·  1:20  ·  easy", Best = "78%" },
                new SongListItem { Title = "Minuet in G", Detail = "Petzold  ·  1:45  ·  medium", Best = "–" },
                new SongListItem { Title = "Canon in D", Detail = "From your Songs folder  ·  3:10", Best = "–", Yours = true },
            };
            view.ShowList(items, items.Count, 0, 1, items.Count);
            if (hands) view.ShowHandStep("Twinkle, Twinkle, Little Star", PracticeHand.Right, Sand, Blue);
        }

        /// <summary>The hand step after a song, in picture 20's style: one
        /// question, big picture choices, step dots, Back. Same size and
        /// padding as the setup steps; the tiles span the content width and
        /// Back lines up with their left edge.</summary>
        private static void WhichHand(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = StepW, h = StepH, left = -w * 0.5f + StepPad, inner = w - StepPad * 2f;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            StepDots(k, root, new Vector2(0f, h * 0.5f - 28f), 2, 1);
            k.Text(root, "<b>Which hand?</b>", 26f, k.Primary, new Vector2(0f, h * 0.5f - 66f), Anchor.Centre, 400f);
            k.Text(root, "Twinkle, Twinkle, Little Star", 15f, k.Secondary, new Vector2(0f, h * 0.5f - 96f), Anchor.Centre, 400f);

            string[] labels = { "Left hand", "Right hand", "Both hands" };
            const float gap = 16f, tileH = 170f;
            float tileW = (inner - gap * 2f) / 3f, tileY = TileCentre(h);
            for (int i = 0; i < 3; i++)
            {
                float cx = left + tileW * 0.5f + i * (tileW + gap);
                k.Glass(root, GlassStyle.Row, new Vector2(cx, tileY), new Vector2(tileW, tileH), 1.4f, i == 1 ? LitSoft : (Color?)null);
                // Picture and label as one group, centred in the tile.
                MiniKeys(k, root, new Vector2(cx, tileY + 16f), 112f, i != 1 ? Sand : (Color?)null, i != 0 ? Blue : (Color?)null);
                k.Text(root, $"<b>{labels[i]}</b>", 17f, k.Primary, new Vector2(cx, tileY - 44f), Anchor.Centre, tileW);
            }
            BackButton(k, root, w, h);
        }

        // ------------------------------------------------------------------
        // Settings (picture 01's small card, picture 03's tab bar)
        // ------------------------------------------------------------------

        /// <summary>Settings, with one spacing rule everywhere: 20 mm padding,
        /// a section label 14 mm above its control, 26 mm from one control to
        /// the next label. Each tab is as tall as its content, and the panel
        /// keeps its top edge, so the tabs never move under your finger.</summary>
        /// <summary>#10's presets: left hand, right hand, correct, wrong,
        /// missed. Every pair at least 0.31 apart (the app's rule is 0.25).
        /// The last one is the Okabe-Ito colour-blind palette.</summary>
        private static readonly (string Name, string[] Hex)[] Presets =
        {
            ("Classic", new[] { "#E8B86D", "#66ADF2", "#3DDC97", "#FF6B5B", "#5A636E" }),
            ("Ocean", new[] { "#4FD1C5", "#8C9EFF", "#F4F6F8", "#FF6B5B", "#5A636E" }),
            ("Sunset", new[] { "#FFB35C", "#E57BC4", "#3DDC97", "#FF4D4D", "#5A636E" }),
            ("Forest", new[] { "#E9C46A", "#7FB7A8", "#F4F6F8", "#FF6B5B", "#5A636E" }),
            ("Colour-blind safe", new[] { "#F0E442", "#56B4E9", "#F4F6F8", "#D55E00", "#5A636E" }),
        };

        /// <summary>Settings, with one spacing rule everywhere: 20 mm padding,
        /// a section label 14 mm above its control, 26 mm from one control to
        /// the next label. Each tab is as tall as its content, and the panel
        /// keeps its top edge, so the tabs never move under your finger.
        /// Look comes as the approved picture (presets null), #10's presets
        /// (true) or one colour per row with clashes faded (false).</summary>
        private static void Settings(Kit k, int tab, bool? presets = null)
        {
            const float w = 340f, pad = 20f, left = -w * 0.5f + pad, inner = w - pad * 2f, right = w * 0.5f - pad;
            const float labelGap = 14f, sectionGap = 26f, rowH = 44f, section = sectionGap + labelGap;
            // Heights from the top: header 98 (title, Done, tabs), then the tab's sections.
            float h = 98f + pad + (tab switch
            {
                0 => section + rowH * 4f + section + 40f + section + 26f,
                1 => section + 40f + 10f + 40f + 8f + 40f + section + 40f * 3f + 8f * 2f + section + 40f,
                _ => presets == null
                    ? (section + 40f) * 2f + section + rowH * 5f
                    : section + 40f + section + rowH * 5f + (presets == true ? 22f : 0f) + section + 40f,
            });
            const float topEdge = 0.27f;   // metres: the same for every tab
            Transform root = k.Root(new Vector3(0f, topEdge - h * 0.5f * Mm, 0f));
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float top = h * 0.5f;
            k.Text(root, "<b>Settings</b>", 21f, k.Primary, new Vector2(left, top - 18f), Anchor.TopLeft, 200f);
            k.Button(root, new Vector2(right - 36f, top - 32f), new Vector2(72f, 32f), "Done", true, 14f);
            k.PillBar(root, new Vector2(0f, top - 78f), new Vector2(inner, 40f), new[] { "Play", "Keys", "Look" }, tab);

            float y = top - 98f;   // the bottom of the last control
            void Label(string text)
            {
                y -= sectionGap;
                k.Text(root, text, 12.5f, k.Secondary, new Vector2(left + 2f, y), Anchor.Left, 260f);
                y -= labelGap;
            }
            // A grouped list: dividers start where the text starts and run to the edge.
            void Group(int rows, Action<int, float> row, int lit = -1)
            {
                float gTop = y, gh = rowH * rows;
                k.Glass(root, GlassStyle.Row, new Vector2(0f, gTop - gh * 0.5f), new Vector2(inner, gh), 1.4f);
                for (int i = 0; i < rows; i++)
                {
                    if (i == lit)
                        k.Glass(root, GlassStyle.Pill, new Vector2(0f, gTop - rowH * (i + 0.5f)), new Vector2(inner - 8f, rowH - 8f),
                                1.2f, LitSoft, order: 2);
                    row(i, gTop - rowH * (i + 0.5f));
                    if (i > 0)
                        k.Glass(root, GlassStyle.Pill, new Vector2((left + 14f + right) * 0.5f, gTop - rowH * i),
                                new Vector2(right - (left + 14f), 0.8f), 1f, new Color(1f, 1f, 1f, 0.18f), true, order: 3);
                }
                y -= gh;
            }
            void Bar(string[] labels, int picked, float font = 14f)
            {
                k.PillBar(root, new Vector2(0f, y - 20f), new Vector2(inner, 40f), labels, picked, font);
                y -= 40f;
            }
            // Buttons side by side, as wide as the card together, 10 mm apart.
            void Buttons(float rowHeight, float font, params (string label, bool lit)[] buttons)
            {
                float bw = (inner - 10f * (buttons.Length - 1)) / buttons.Length;
                for (int i = 0; i < buttons.Length; i++)
                    if (buttons[i].label != null)
                        k.Button(root, new Vector2(left + bw * 0.5f + i * (bw + 10f), y - rowHeight * 0.5f),
                                 new Vector2(bw, rowHeight), buttons[i].label, buttons[i].lit, font);
                y -= rowHeight;
            }

            if (tab == 0)
            {
                Label("While playing, show");
                (string name, bool on)[] rows = { ("Accuracy", true), ("Combo", true), ("Score", false), ("Hit words", false) };
                // The switch is inset from the right as far as the text is from the left.
                Group(rows.Length, (i, ry) =>
                {
                    k.Text(root, rows[i].name, 15f, k.Primary, new Vector2(left + 14f, ry), Anchor.Left, 200f);
                    k.Toggle(root, new Vector2(right - 14f - 23f, ry), rows[i].on);
                });
                // The four display modes the app has had since F11.
                Label("Keys light up");
                Bar(new[] { "All", "Faint", "Next notes", "Edges" }, 0, 13f);
                Label("Metronome volume");
                k.Slider(root, new Vector2(0f, y - 13f), inner, 5, 3);
            }
            else if (tab == 1)
            {
                // What the old panel had, grouped: where the keys stand, the
                // two ways to fix them, then the nudge pad laid out like the
                // piano seen from the bench (Further is away from you).
                Label("Calibration");
                k.Text(root, "The keys are placed. If they look off, nudge them or press Calibrate.", 13.5f, k.Primary,
                       new Vector2(left + 2f, y + 2f), Anchor.TopLeft, inner - 4f, 40f);
                y -= 40f + 10f;
                Buttons(40f, 14.5f, ("Calibrate", true), ("Looks right", false));
                y -= 8f;
                Buttons(40f, 14.5f, ("Middle C fix", false), ("Clear nudge", false));

                Label("Move the keys  ·  2 mm a press");
                Buttons(40f, 14f, ("Turn left", false), ("Further", false), ("Turn right", false));
                y -= 8f;
                Buttons(40f, 14f, ("Left", false), (null, false), ("Right", false));
                y -= 8f;
                Buttons(40f, 14f, ("Down", false), ("Nearer", false), ("Up", false));

                Label("Testing  ·  development builds only");
                Buttons(40f, 13.5f, ("Passthrough", false), ("Checklist", false), ("Recording", false));
            }
            else if (presets == null)
            {
                // Dim or Bright (decided 2026-12-02); "Auto" joins after P5.
                Label("Menu glass");
                Bar(new[] { "Bright room", "Dim room" }, GlassTokens.Room == RoomLight.Dim ? 1 : 0);
                Label("Theme");
                Bar(new[] { "Calm", "Bright", "Strong" }, 0);
                Label("Note colours");
                (string name, Color[] options, int picked)[] rows =
                {
                    ("Left hand", new[] { Sand, Coral, Lavender, Mint, Blue }, 0),
                    ("Right hand", new[] { Blue, Lavender, Mint, Sand, Coral }, 0),
                    ("Correct", new[] { Mint, Blue, GlassTokens.Hex("#F4F6F8"), Sand, Lavender }, 0),
                    ("Wrong", new[] { Coral, GlassTokens.Hex("#FF9F43"), Lavender, Sand, Blue }, 0),
                    ("Missed", new[] { Slate, GlassTokens.Hex("#4A4F57"), Lavender, Coral, Blue }, 0),
                };
                const float sw = 22f, sp = 33f;
                Group(rows.Length, (i, ry) =>
                {
                    k.Text(root, rows[i].name, 14.5f, k.Primary, new Vector2(left + 14f, ry), Anchor.Left, 120f);
                    float last = right - 14f - sw * 0.5f;
                    for (int j = 0; j < rows[i].options.Length; j++)
                        k.Swatch(root, new Vector2(last - (rows[i].options.Length - 1 - j) * sp, ry), sw,
                                 rows[i].options[j], j == rows[i].picked);
                });
            }
            else
            {
                Label("Menu glass");
                Bar(new[] { "Bright room", "Dim room" }, GlassTokens.Room == RoomLight.Dim ? 1 : 0);
                Label("Note colours");
                const float sw = 18f, sp = 25f;
                if (presets == true)
                {
                    // A: pick a whole set; every set is checked to keep its colours apart.
                    Group(Presets.Length, (i, ry) =>
                    {
                        k.Text(root, i == 0 ? "<b>Classic</b>" : Presets[i].Name, 14.5f, k.Primary,
                               new Vector2(left + 14f, ry), Anchor.Left, 160f);
                        float last = right - 14f - sw * 0.5f;
                        for (int j = 0; j < 5; j++)
                            k.Swatch(root, new Vector2(last - (4 - j) * sp, ry), sw, GlassTokens.Hex(Presets[i].Hex[j]), false);
                    }, lit: 0);
                    y -= 8f;
                    // The dots' order, under the list.
                    k.Text(root, "Left  ·  Right  ·  Correct  ·  Wrong  ·  Missed", 11.5f, k.Secondary,
                           new Vector2(right - 14f + 4f, y - 7f), Anchor.Right, 260f);
                    y -= 14f;
                }
                else
                {
                    // B: one colour per row, as approved; a colour another row
                    // already uses (or too close to it) fades and can't be picked.
                    (string name, Color[] options, int picked)[] rows =
                    {
                        ("Left hand", new[] { Sand, Coral, Lavender, Mint, Blue }, 0),
                        ("Right hand", new[] { Blue, Lavender, Mint, Sand, Coral }, 0),
                        ("Correct", new[] { Mint, Blue, GlassTokens.Hex("#F4F6F8"), Sand, Lavender }, 0),
                        ("Wrong", new[] { Coral, GlassTokens.Hex("#FF9F43"), Lavender, Sand, Blue }, 0),
                        ("Missed", new[] { Slate, GlassTokens.Hex("#4A4F57"), Lavender, Coral, Blue }, 0),
                    };
                    Group(rows.Length, (i, ry) =>
                    {
                        k.Text(root, rows[i].name, 14.5f, k.Primary, new Vector2(left + 14f, ry), Anchor.Left, 120f);
                        float last = right - 14f - 22f * 0.5f;
                        for (int j = 0; j < rows[i].options.Length; j++)
                        {
                            Color c = rows[i].options[j];
                            bool taken = false;
                            for (int r = 0; r < rows.Length; r++)
                                if (r != i && j != rows[i].picked &&
                                    PianoGlass.Song.NotePalette.Distance(c, rows[r].options[rows[r].picked]) < 0.25f)
                                    taken = true;
                            k.Swatch(root, new Vector2(last - (rows[i].options.Length - 1 - j) * 33f, ry), 22f, c,
                                     j == rows[i].picked, taken);
                        }
                    });
                }
                // Moved here from the old panel: where the panels sit is part of the look.
                Label("Panels");
                Buttons(40f, 14.5f, ("Put panels back", false));
            }
        }

        // ------------------------------------------------------------------
        // Colour picking (Ryan, 2026-12-02: more freedom than presets,
        // similar colours allowed)
        // ------------------------------------------------------------------

        /// <summary>How strong a picked hue is drawn: the app chooses the
        /// saturation and brightness, so every colour reads over the room.</summary>
        private static readonly (string Name, float S, float V)[] Strengths =
            { ("Soft", 0.38f, 0.96f), ("Normal", 0.58f, 0.94f), ("Bold", 0.80f, 0.92f) };

        private static Color Hue(float degrees, int strength = 1) =>
            Color.HSVToRGB(Mathf.Repeat(degrees, 360f) / 360f, Strengths[strength].S, Strengths[strength].V);

        /// <summary>The Look tab with one row per colour: its colour, then a
        /// chevron to its picker. Presets stay as a starting point.</summary>
        private static void LookColourRows(Kit k)
        {
            const float w = 340f, pad = 20f, left = -w * 0.5f + pad, inner = w - pad * 2f, right = w * 0.5f - pad;
            const float labelGap = 14f, sectionGap = 26f, rowH = 44f, section = sectionGap + labelGap;
            float h = 98f + pad + section + 40f + section + rowH * 5f + 10f + rowH + section + 40f;
            Transform root = k.Root(new Vector3(0f, 0.27f - h * 0.5f * Mm, 0f));
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float top = h * 0.5f;
            k.Text(root, "<b>Settings</b>", 21f, k.Primary, new Vector2(left, top - 18f), Anchor.TopLeft, 200f);
            k.Button(root, new Vector2(right - 36f, top - 32f), new Vector2(72f, 32f), "Done", true, 14f);
            k.PillBar(root, new Vector2(0f, top - 78f), new Vector2(inner, 40f), new[] { "Play", "Keys", "Look" }, 2);
            float y = top - 98f;
            void Label(string text)
            {
                y -= sectionGap;
                k.Text(root, text, 12.5f, k.Secondary, new Vector2(left + 2f, y), Anchor.Left, 260f);
                y -= labelGap;
            }
            void Group((string name, Color? colour, string value)[] rows)
            {
                float gh = rowH * rows.Length;
                k.Glass(root, GlassStyle.Row, new Vector2(0f, y - gh * 0.5f), new Vector2(inner, gh), 1.4f);
                for (int i = 0; i < rows.Length; i++)
                {
                    float ry = y - rowH * (i + 0.5f);
                    k.Text(root, rows[i].name, 15f, k.Primary, new Vector2(left + 14f, ry), Anchor.Left, 180f);
                    k.Text(root, "›", 20f, k.Secondary, new Vector2(right - 14f, ry + 1f), Anchor.Right, 20f);
                    if (rows[i].colour.HasValue)
                        k.Swatch(root, new Vector2(right - 14f - 18f - 11f, ry), 22f, rows[i].colour.Value, false);
                    if (rows[i].value != null)
                        k.Text(root, rows[i].value, 14f, k.Secondary, new Vector2(right - 14f - 18f, ry), Anchor.Right, 120f);
                    if (i > 0)
                        k.Glass(root, GlassStyle.Pill, new Vector2((left + 14f + right) * 0.5f, y - rowH * i),
                                new Vector2(right - (left + 14f), 0.8f), 1f, new Color(1f, 1f, 1f, 0.18f), true, order: 3);
                }
                y -= gh;
            }
            Label("Menu glass");
            k.PillBar(root, new Vector2(0f, y - 20f), new Vector2(inner, 40f), new[] { "Auto", "Light", "Dark" },
                      (int)GlassTokens.Look, 14f);
            y -= 40f;
            Label("Note colours");
            Group(new (string, Color?, string)[]
            {
                ("Left hand", Sand, null), ("Right hand", Blue, null), ("Correct", Mint, null),
                ("Wrong", Coral, null), ("Missed", GlassTokens.Hex("#5A636E"), null),
            });
            y -= 10f;
            Group(new (string, Color?, string)[] { ("Start from a preset", null, "Classic") });
            Label("Panels");
            k.Button(root, new Vector2(0f, y - 20f), new Vector2(inner, 40f), "Put panels back", false, 14.5f);
        }

        /// <summary>The picker for one colour (Left hand here), opened from
        /// its row: a hue ring, the chosen colour as a falling note in the
        /// middle, and three strengths. <paramref name="smooth"/>: idea 3,
        /// one smooth ring with a knob you drag; otherwise idea 2, 24 dots.
        /// Nothing is blocked: small dots outside the ring show where your
        /// other colours are, so a look-alike is a choice, not an accident.</summary>
        private static void ColourPage(Kit k, bool smooth)
        {
            const float w = 340f, pad = 20f, left = -w * 0.5f + pad, inner = w - pad * 2f, right = w * 0.5f - pad;
            const float ringR = 92f, dot = 20f, ringArea = 262f;
            const float labelGap = 14f, sectionGap = 26f;
            float h = 62f + ringArea + sectionGap + labelGap + 40f + pad;
            Transform root = k.Root(new Vector3(0f, 0.27f - h * 0.5f * Mm, 0f));
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float top = h * 0.5f, headY = top - 32f;

            // Header: back to Look on the left, the colour's name, Done.
            k.Button(root, new Vector2(left + 38f, headY), new Vector2(76f, 32f), "‹  Look", false, 14f);
            k.Text(root, "<b>Left hand</b>", 19f, k.Primary, new Vector2(0f, headY), Anchor.Centre, 160f);
            k.Button(root, new Vector2(right - 36f, headY), new Vector2(72f, 32f), "Done", true, 14f);

            const float picked = 40f;   // degrees: sand's hue, near enough
            const int strength = 1;
            // Centred in its area: the same space above the ring as below it.
            Vector2 c = new Vector2(0f, top - 62f - ringArea * 0.5f);
            Vector2 On(float degrees, float r)
            {
                // 0 degrees at the top, going clockwise like a clock.
                float a = (90f - degrees) * Mathf.Deg2Rad;
                return c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }

            if (smooth)
            {
                // One band: 144 thin plain wedges edge to edge (the app
                // would draw it with one small shader instead).
                const int n = 144;
                float seg = 2f * Mathf.PI * ringR / n + 0.6f;
                for (int i = 0; i < n; i++)
                {
                    float deg = i * 360f / n;
                    k.Glass(root, GlassStyle.Pill, On(deg, ringR), new Vector2(seg, 22f), 0.8f, Hue(deg, strength), true,
                            order: 3, angle: -deg, radiusMm: 0f);
                }
                // The knob: a white ring holding the colour, on the band.
                k.Glass(root, GlassStyle.Pill, On(picked, ringR), new Vector2(36f, 36f), 0.6f,
                        new Color(0.97f, 0.98f, 1f, 0.95f), order: 5);
                k.Glass(root, GlassStyle.Pill, On(picked, ringR), new Vector2(26f, 26f), 0.4f, Hue(picked, strength), true, order: 6);
            }
            else
            {
                for (int i = 0; i < 24; i++)
                {
                    float deg = i * 15f;
                    k.Swatch(root, On(deg, ringR), dot, Hue(deg, strength), Mathf.Approximately(deg, 45f));
                }
            }

            // Where your other colours are: a small dot just outside the ring.
            (float hue, Color colour)[] others = { (210f, Blue), (154f, Mint), (6f, Coral) };
            foreach (var o in others)
                k.Glass(root, GlassStyle.Pill, On(o.hue, ringR + 24f), new Vector2(9f, 9f), 0.6f, o.colour, true, order: 4);

            // The middle: the colour as it falls on the highway.
            Color now = smooth ? Hue(picked, strength) : Hue(45f, strength);
            k.Glass(root, GlassStyle.Pill, c + new Vector2(0f, 12f), new Vector2(30f, 64f), 0.6f, now, true, order: 4, radiusMm: 7f);
            k.Text(root, smooth ? "Drag around the ring" : "Tap a colour", 12f, k.Secondary, c + new Vector2(0f, -40f),
                   Anchor.Centre, 140f);

            float y = c.y - ringArea * 0.5f + 12f;
            y -= sectionGap;
            k.Text(root, "Strength", 12.5f, k.Secondary, new Vector2(left + 2f, y), Anchor.Left, 200f);
            y -= labelGap;
            k.PillBar(root, new Vector2(0f, y - 20f), new Vector2(inner, 40f), new[] { "Soft", "Normal", "Bold" }, strength, 14f);
        }

        /// <summary>The app's real Settings (SettingsView), one page, filled
        /// as in the approved pictures; its top edge where theirs is.</summary>
        private static void AppSettings(Kit k, SettingsPage page)
        {
            float h = SettingsView.PageHeight(page, true);
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.27f - h * 0.5f * Mm, 0f), new Vector2(SettingsView.W, h));
            var view = new SettingsView(k.Builder, canvas, true);
            Color[] classic = PianoGlass.Song.NoteColours.Presets[0].Colours;
            view.Show(page);
            view.FillPlay(new[] { true, true, false, false }, 0, 3);
            view.FillKeys(new KeysTabState { Text = KeysTabText.Placed, MiddleUsable = true, CanNudge = true });
            view.FillLook((int)GlassTokens.Look, classic, "Classic");
            view.FillPresets(0);
            Color picked = PianoGlass.Song.NoteColours.FromHue(40f, 1, false);
            view.FillColour(PianoGlass.Song.NoteColourSlot.LeftHand, 40f, 1, picked, classic);
        }

        // ------------------------------------------------------------------
        // The song panel, with picture 04's grab bar
        // ------------------------------------------------------------------

        /// <summary>The app's real song panel (SongPanelView): stopped, or
        /// playing, where all but Pause and Restart lock.</summary>
        private static void AppSongPanel(Kit k, bool playing)
        {
            RectTransform canvas = k.Canvas(new Vector3(0f, 0.02f, 0f), SongPanelView.Size);
            var view = new SongPanelView(k.Builder, canvas);
            view.Show(new SongPanelState
            {
                Title = "Twinkle, Twinkle, Little Star", Tempo = "Tempo <b>85%</b>",
                Status = playing ? "Playing  ·  bar 5 of 16" : "Stopped  ·  bar 5 of 16",
                Running = playing, Locked = playing, Metronome = true, CanSlower = true, CanFaster = true,
            });
        }

        /// <summary>20 mm padding and 10 mm between every row; the panel is
        /// exactly as tall as its content.</summary>
        private static void SongPanel(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = 300f, pad = 20f, gap = 10f, left = -w * 0.5f + pad, inner = w - pad * 2f;
            // Title block 74, then Pause 50, Restart/Songs 42, tempo 44, chips 38, Settings 40.
            float[] rows = { 50f, 42f, 44f, 38f, 40f };
            float h = 74f + pad;
            foreach (float r in rows) h += r + gap;
            h -= gap;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float top = h * 0.5f;
            k.Text(root, "<b>Twinkle, Twinkle</b>", 18f, k.Primary, new Vector2(left, top - 18f), Anchor.TopLeft, 230f);
            k.Text(root, "Playing  ·  bar 5 of 16", 13f, k.Secondary, new Vector2(left, top - 44f), Anchor.TopLeft, 230f);

            float y = top - 74f;
            float Next(float rh) { float c = y - rh * 0.5f; y -= rh + gap; return c; }

            k.Button(root, new Vector2(0f, Next(50f)), new Vector2(inner, 50f), "Pause", true, 19f);
            float ry = Next(42f), half = (inner - gap) * 0.5f;
            k.Button(root, new Vector2(left + half * 0.5f, ry), new Vector2(half, 42f), "Restart", false, 15.5f);
            k.Button(root, new Vector2(-left - half * 0.5f, ry), new Vector2(half, 42f), "Songs", false, 15.5f);

            float ty = Next(44f);
            k.Glass(root, GlassStyle.Pill, new Vector2(0f, ty), new Vector2(inner, 44f), 1.4f, order: 2);
            k.Glass(root, GlassStyle.Pill, new Vector2(left + 22f, ty), new Vector2(36f, 36f), 1f, Lit, order: 3);
            k.Glass(root, GlassStyle.Pill, new Vector2(-left - 22f, ty), new Vector2(36f, 36f), 1f, Lit, order: 3);
            k.Text(root, "<b>–</b>", 20f, k.Primary, new Vector2(left + 22f, ty), Anchor.Centre, 36f);
            k.Text(root, "<b>+</b>", 20f, k.Primary, new Vector2(-left - 22f, ty), Anchor.Centre, 36f);
            k.Text(root, "Tempo <b>85%</b>", 15.5f, k.Primary, new Vector2(0f, ty), Anchor.Centre, 140f);

            float cy = Next(38f);
            string[] chips = { "Metronome", "Wait mode", "Fade" };
            bool[] on = { true, false, false };
            float cw = (inner - gap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
                k.Button(root, new Vector2(left + cw * 0.5f + i * (cw + gap), cy), new Vector2(cw, 38f), chips[i], on[i], 12f);

            k.Button(root, new Vector2(0f, Next(40f)), new Vector2(inner, 40f), "Settings", false, 15f);

            // The grab bar: hold it to move the panel.
            k.Glass(root, GlassStyle.Panel, new Vector2(0f, -top - 20f), new Vector2(90f, 10f), 1f,
                    new Color(0.80f, 0.83f, 0.88f, 0.85f), order: 0, radiusMm: 5f);
        }

        // ------------------------------------------------------------------
        // Popups and setup
        // ------------------------------------------------------------------

        /// <summary>Picture 27's shape: one big picture, one headline, one
        /// button. An alert layout: the picture on the left, centred top to
        /// bottom; the headline, text and button in one column on the right,
        /// sharing a left edge. 24 mm padding all round.</summary>
        private static void Popup(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = 520f, h = 190f, pad = 24f, icon = 132f;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            float ix = -w * 0.5f + pad + icon * 0.5f;
            k.Glass(root, GlassStyle.Pill, new Vector2(ix, 0f), new Vector2(icon, icon), 1.4f, order: 1);
            MiniKeys(k, root, new Vector2(ix, 8f), 92f, null, null, 0.55f);
            k.Glass(root, GlassStyle.Pill, new Vector2(ix, -34f), new Vector2(46f, 22f), 1f,
                    new Color(1f, 0.42f, 0.36f, 0.85f), order: 7);
            k.Text(root, "<b>USB</b>", 11f, k.Primary, new Vector2(ix, -34f), Anchor.Centre, 46f);

            float tx = ix + icon * 0.5f + 24f, top = h * 0.5f - pad;
            k.Text(root, "<b>Your piano was unplugged</b>", 21f, k.Primary, new Vector2(tx, top + 2f), Anchor.TopLeft, 310f);
            k.Text(root, "The song is paused. Plug it back in to keep your score.", 15f, k.Secondary,
                   new Vector2(tx, top - 32f), Anchor.TopLeft, 300f, 60f);
            k.Button(root, new Vector2(tx + 130f, -h * 0.5f + pad + 23f), new Vector2(260f, 46f), "Continue without piano", true, 16f);
        }

        /// <summary>#43 as the first-time setup, picture 20's style: step
        /// dots, one question, big picture choices, Back.</summary>
        private static void SetupStep(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = StepW, h = StepH;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            StepHeader(k, root, h, 1, "How will you play?");

            (string title, string sub)[] choices = { ("With my piano", "Plug its USB cable into the headset"), ("Without a piano", "Follow along, no score") };
            float tileY = TileCentre(h);
            for (int i = 0; i < 2; i++)
            {
                float cx = SetupTileX(w, i);
                k.Glass(root, GlassStyle.Row, new Vector2(cx, tileY), new Vector2(SetupTileW(w), SetupTileH), 1.4f, i == 0 ? LitSoft : (Color?)null);
                MiniKeys(k, root, new Vector2(cx, tileY + 25f), 140f, i == 0 ? Blue : (Color?)null, null, i == 0 ? 1f : 0.45f);
                SetupTileText(k, root, cx, tileY, w, choices[i].title, choices[i].sub);
            }
            BackButton(k, root, w, h);
        }

        /// <summary>Setup step 1: the room light, which picks the glass every
        /// later panel uses. Each tile shows a little menu on that kind of
        /// wall. Laid out exactly like the other setup steps.</summary>
        private static void SetupRoom(Kit k)
        {
            Transform root = k.Root(new Vector3(0f, 0.02f, 0f));
            const float w = StepW, h = StepH;
            k.Glass(root, GlassStyle.Panel, Vector2.zero, new Vector2(w, h), 2f);
            StepHeader(k, root, h, 0, "Is your room bright or dim?");

            bool dimPicked = GlassTokens.Room == RoomLight.Dim;
            (string title, string sub)[] choices =
            {
                ("Bright", "Daylight or ceiling lights on"),
                ("Dim", "A lamp, or evening light"),
            };
            float tileY = TileCentre(h);
            for (int i = 0; i < 2; i++)
            {
                bool dim = i == 1, picked = dim == dimPicked;
                float cx = SetupTileX(w, i);
                k.Glass(root, GlassStyle.Row, new Vector2(cx, tileY), new Vector2(SetupTileW(w), SetupTileH), 1.4f, picked ? LitSoft : (Color?)null);

                // The little wall (as tall as the keyboard picture on the other
                // steps), and what shows through the little menu on it.
                var wall = new Vector2(cx, tileY + 25f);
                k.Glass(root, GlassStyle.Row, wall, new Vector2(150f, 84f), 0.9f,
                        dim ? new Color(0.07f, 0.075f, 0.09f, 0.95f) : new Color(0.93f, 0.90f, 0.84f, 0.97f),
                        true, order: 4, radiusMm: 8f);
                if (dim) MiniKeys(k, root, wall, 112f, null, null, 0.3f);
                Color card = dim ? new Color(0.46f, 0.48f, 0.52f, 0.36f) : new Color(0.12f, 0.13f, 0.15f, 0.76f);
                k.Glass(root, GlassStyle.Row, wall, new Vector2(88f, 52f), 0.5f, card, order: 7, radiusMm: 7f);
                for (int line = 0; line < 2; line++)
                    k.Glass(root, GlassStyle.Pill, wall + new Vector2(line == 0 ? -8f : -16f, 7f - line * 14f),
                            new Vector2(line == 0 ? 56f : 40f, 7f), 0.3f, new Color(0.96f, 0.97f, 0.98f, line == 0 ? 0.95f : 0.7f),
                            true, order: 8);
                SetupTileText(k, root, cx, tileY, w, choices[i].title, choices[i].sub);
            }
            // Where Back sits on the other steps (the first step has none).
            k.Text(root, "You can change this in Settings.", 12.5f, k.Secondary, new Vector2(0f, -h * 0.5f + StepPad + 20f), Anchor.Centre, 300f);
        }

        // ------------------------------------------------------------------
        // Step screens share one frame: size, padding, header, tiles, Back
        // ------------------------------------------------------------------

        private const float StepW = 560f, StepH = 420f, StepPad = 22f, SetupTileH = 190f;

        /// <summary>"Setup", the step dots and the question.</summary>
        private static void StepHeader(Kit k, Transform root, float h, int step, string question)
        {
            k.Text(root, "Setup", 13f, k.Secondary, new Vector2(0f, h * 0.5f - 24f), Anchor.Centre, 200f);
            StepDots(k, root, new Vector2(0f, h * 0.5f - 48f), 4, step);
            k.Text(root, $"<b>{question}</b>", 26f, k.Primary, new Vector2(0f, h * 0.5f - 92f), Anchor.Centre, 480f);
        }

        /// <summary>Tiles sit centred between the question (or subtitle) and
        /// the Back row, so the space above and below them is the same.</summary>
        private static float TileCentre(float h)
        {
            float above = h * 0.5f - 108f;                  // just under the question
            float below = -h * 0.5f + StepPad + 40f;         // the top of the Back row
            return (above + below) * 0.5f;
        }

        private static float SetupTileW(float w) => (w - StepPad * 2f - 16f) * 0.5f;
        private static float SetupTileX(float w, int i) =>
            -w * 0.5f + StepPad + SetupTileW(w) * 0.5f + i * (SetupTileW(w) + 16f);

        /// <summary>A setup tile's title and line, under its 84 mm picture;
        /// picture, title and line are one group centred in the tile.</summary>
        private static void SetupTileText(Kit k, Transform root, float cx, float tileY, float w, string title, string sub)
        {
            k.Text(root, $"<b>{title}</b>", 17f, k.Primary, new Vector2(cx, tileY - 40f), Anchor.Centre, SetupTileW(w) - 20f);
            k.Text(root, sub, 12.5f, k.Secondary, new Vector2(cx, tileY - 62f), Anchor.Centre, SetupTileW(w) - 20f);
        }

        /// <summary>Back: 22 mm from the left and bottom edges, in line with the tiles.</summary>
        private static void BackButton(Kit k, Transform root, float w, float h) =>
            k.Button(root, new Vector2(-w * 0.5f + StepPad + 50f, -h * 0.5f + StepPad + 20f), new Vector2(100f, 40f), "Back", false, 15f);

        // ------------------------------------------------------------------
        // Small parts
        // ------------------------------------------------------------------

        /// <summary>Step dots: the current step a numbered circle, the rest dots.</summary>
        private static void StepDots(Kit k, Transform root, Vector2 centre, int count, int current)
        {
            float pitch = 26f, x0 = centre.x - pitch * (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var c = new Vector2(x0 + i * pitch, centre.y);
                if (i == current)
                {
                    k.Glass(root, GlassStyle.Pill, c, new Vector2(22f, 22f), 1f, new Color(0.97f, 0.98f, 1f, 0.92f), order: 3);
                    k.Text(root, $"<b>{i + 1}</b>", 12.5f, new Color(0.10f, 0.11f, 0.13f), c, Anchor.Centre, 22f, noShadow: true);
                }
                else
                    k.Glass(root, GlassStyle.Pill, c, new Vector2(9f, 9f), 1f, new Color(1f, 1f, 1f, i < current ? 0.8f : 0.32f), true, order: 3);
            }
        }

        /// <summary>A little keyboard (7 white keys, 5 black), the left and
        /// right halves optionally lit in the hand colours.</summary>
        private static void MiniKeys(Kit k, Transform root, Vector2 c, float width, Color? leftTint, Color? rightTint,
                                     float dim = 1f)
        {
            float kw = width / 7f, kh = width * 0.6f;
            for (int i = 0; i < 7; i++)
            {
                Color? tint = i < 3 ? leftTint : i > 3 ? rightTint : null;
                Color col = tint ?? new Color(0.95f, 0.96f, 0.98f, 1f);
                col.a = 0.88f * dim;
                k.Glass(root, GlassStyle.Row, new Vector2(c.x - width * 0.5f + kw * (i + 0.5f), c.y), new Vector2(kw - 2f, kh), 0.8f,
                        col, true, order: 5, radiusMm: 2.5f);
            }
            foreach (int i in new[] { 0, 1, 3, 4, 5 })
                k.Glass(root, GlassStyle.Row, new Vector2(c.x - width * 0.5f + kw * (i + 1), c.y + kh * 0.19f),
                        new Vector2(kw * 0.58f, kh * 0.62f), 0.6f, new Color(0.07f, 0.08f, 0.10f, 0.92f * Mathf.Max(dim, 0.6f)),
                        true, order: 6, radiusMm: 1.8f);
        }

        /// <summary>The bar ramp the results card uses: coral 0%, amber 70%, mint 100%.</summary>
        private static Color Ramp(float accuracy)
        {
            Color amber = GlassTokens.Hex("#F2C24F");
            return accuracy <= 70f ? Color.Lerp(Coral, amber, accuracy / 70f) : Color.Lerp(amber, Mint, (accuracy - 70f) / 30f);
        }
    }
}
