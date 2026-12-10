using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using PianoGlass.Piano;
using UnityEngine;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>
    /// Phase 5 end to end against the editor fake: A confirms (Ready +
    /// lastVerifiedUtc), right grip starts / cancels a Middle C fix, and the
    /// Middle C touch -- offset recovered as a rigid anchor-local shift,
    /// vertical capped at 10 mm, over 150 mm refused with nothing written.
    ///
    /// The calibration is deliberately wrong by a known offset (the
    /// controller-tip error a two-touch capture inherits), and the touch is
    /// on the real Middle C. A recenter happens first in most tests, so the
    /// anchor's frame is rotated away from world and a world/local mix-up
    /// cannot pass.
    /// </summary>
    public class VerifyAndMiddleCTests
    {
        // The real 88-key keyboard: 0.5 m in front of a player at the origin, facing -z.
        private const int Lowest = 21, Highest = 108;
        private const float Depth = 0.145f;
        private static readonly Vector3 Low = new Vector3(-0.59925f, 0.75f, 0.5f);
        private static readonly Vector3 High = new Vector3(0.59925f, 0.75f, 0.5f);
        private static readonly Vector3 Toward = Vector3.back;

        private static readonly Pose Recenter = new Pose(new Vector3(0.4f, 0f, -1.2f), Quaternion.Euler(0f, 120f, 0f));
        private static readonly DateTime Now = new DateTime(2026, 10, 21, 12, 0, 0, DateTimeKind.Utc);

        private string _dir;
        private string _path;
        private EditorPianoAnchorService _fake;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "PianoGlassTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, PianoProfileSerializer.DefaultFileName);
            _fake = new EditorPianoAnchorService();
        }

        [TearDown]
        public void TearDown()
        {
            try { Directory.Delete(_dir, recursive: true); } catch (Exception) { }
        }

        // ------------------------------------------------------------------

        private AnchoredCalibrationSession NewSession() =>
            new AnchoredCalibrationSession(_fake, new PianoProfileSerializer(_path), 10, 3, () => Now);

        private static void Run(Task t)
        {
            Assert.IsTrue(t.IsCompleted, "the editor fake should complete synchronously");
            t.GetAwaiter().GetResult();
        }

        /// <summary>Calibrated with both touches off by <paramref name="error"/>
        /// from the real keys, then the room recentered. In Verifying.</summary>
        private AnchoredCalibrationSession CalibratedWithError(Vector3 error, int lowest = Lowest, int highest = Highest,
                                                               Vector3? low = null, Vector3? high = null)
        {
            AnchoredCalibrationSession s = NewSession();
            Run(s.StartAsync());
            Run(s.OnCapturedAsync((low ?? Low) + error, (high ?? High) + error, Toward, lowest, highest, Depth));
            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            _fake.SimulateRecenter(Recenter);
            return s;
        }

        /// <summary>Where the real Middle C's front edge is in today's world.</summary>
        private static Vector3 RealMiddleC() =>
            World(PianoKeyLayout.WithFacing(Low, High, Lowest, Highest, Toward, Depth).FrontEdgeCenter(60));

        private static Vector3 World(Vector3 physical) => Recenter.position + Recenter.rotation * physical;

        private PianoProfileStore OnDisk() => new PianoProfileSerializer(_path).Load().Store;

        private static void Near(Vector3 expected, Vector3 actual, float tol, string what) =>
            Assert.Less((expected - actual).magnitude, tol, $"{what}: expected {expected}, got {actual}");

        private static AnchoredCalibrationSession StartCorrecting(AnchoredCalibrationSession s)
        {
            Run(s.ToggleCorrectionAsync());
            Assert.AreEqual(FlowState.Correcting, s.Flow.State);
            return s;
        }

        // ------------------------------------------------------------------
        // A: looks right
        // ------------------------------------------------------------------

        [Test]
        public void AConfirmsToReadyAndWritesLastVerified()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            Assert.AreEqual("", OnDisk().ActiveProfile.lastVerifiedUtc, "a fresh calibration is unverified");
            Assert.IsTrue(s.AwaitingConfirmation);

            Assert.IsTrue(s.Confirm());

            Assert.AreEqual(FlowState.Ready, s.Flow.State);
            Assert.AreEqual(AnchorPanelStatus.Ready, s.Status);
            Assert.IsFalse(s.AwaitingConfirmation, "the next A is the transport's");
            Assert.AreEqual("2026-10-21T12:00:00Z", OnDisk().ActiveProfile.lastVerifiedUtc);
            Assert.IsFalse(s.Confirm(), "a second A does nothing here");
        }

        [Test]
        public void AAfterARelaunchLocalizeAlsoConfirms()
        {
            CalibratedWithError(Vector3.zero);
            _fake.EndSession();

            AnchoredCalibrationSession s = NewSession();
            Run(s.StartAsync());
            Assert.AreEqual(AnchorPanelStatus.Verifying, s.Status);
            Assert.IsTrue(s.Confirm());
            Assert.AreEqual("2026-10-21T12:00:00Z", OnDisk().ActiveProfile.lastVerifiedUtc);
        }

        [Test]
        public void AIsNotConsumedWhileNothingIsDrawn()
        {
            AnchoredCalibrationSession s = NewSession();
            Run(s.StartAsync());
            Assert.AreEqual(FlowState.FullCalibration, s.Flow.State);
            Assert.IsFalse(s.AwaitingConfirmation);
            Assert.IsFalse(s.Confirm());
            Assert.IsFalse(File.Exists(_path));
        }

        // ------------------------------------------------------------------
        // Right grip
        // ------------------------------------------------------------------

        [Test]
        public void GripStartsAMiddleCFixAndAgainCancelsIt()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            string before = File.ReadAllText(_path);

            StartCorrecting(s);
            Assert.AreEqual(AnchorPanelStatus.Correcting, s.Status);
            Assert.IsTrue(s.IsOverlayVisible, "the keys stay on show to aim at");
            Assert.IsFalse(s.AwaitingConfirmation, "A does not confirm mid-correction");

            Run(s.ToggleCorrectionAsync());
            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Assert.AreEqual(before, File.ReadAllText(_path), "cancel writes nothing");
        }

        [Test]
        public void ACancelledFixFromReadyStaysReady()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            s.Confirm();
            StartCorrecting(s);
            Run(s.ToggleCorrectionAsync());
            Assert.AreEqual(FlowState.Ready, s.Flow.State);
        }

        [Test]
        public void GripDoesNothingWithoutMiddleCOnTheKeyboard()
        {
            // C5 to C8: 22 white keys, no Middle C.
            float spacing = PianoKeyLayout.StandardWhiteKeySpacing;
            float span = (PianoKeyLayout.CountWhiteKeys(72, 108) - 1) * spacing;
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero, 72, 108,
                new Vector3(-span / 2f, 0.75f, 0.5f), new Vector3(span / 2f, 0.75f, 0.5f));

            Run(s.ToggleCorrectionAsync());
            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            StringAssert.Contains("Middle C", s.LastProblem);
        }

        // ------------------------------------------------------------------
        // The Middle C touch
        // ------------------------------------------------------------------

        [Test]
        public void TheStudyCheckMeasuresMiddleCAndMovesNothing()
        {
            Vector3 error = new Vector3(-0.006f, 0f, -0.004f);
            AnchoredCalibrationSession s = CalibratedWithError(error);
            Vector3 before = s.BuildLayout().FrontEdgeCenter(60);

            Vector3? mm = s.MeasureMiddleCMm(RealMiddleC());

            Assert.IsTrue(mm.HasValue);
            Near(new Vector3(6f, 0f, -4f), mm.Value, 0.01f, "the same numbers a Middle C fix sees");
            Near(before, s.BuildLayout().FrontEdgeCenter(60), 1e-6f, "the keys did not move");
            Assert.AreEqual("none", OnDisk().ActiveProfile.lastCorrection, "nothing saved as a fix");
        }

        [Test]
        public void MiddleCFixRecoversTheOffsetAndPersistsIt()
        {
            // The touches landed 6 mm left, 4 mm toward the player of the real keys.
            Vector3 error = new Vector3(-0.006f, 0f, -0.004f);
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(error));
            float spacingBefore = s.BuildLayout().WhiteKeySpacing;
            Vector3 rightBefore = s.BuildLayout().Right;

            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            // Measured in the keyboard frame: x along the keys, y up, z toward the player.
            Near(new Vector3(6f, 0f, -4f), s.LastVerifyErrorMm, 0.01f, "verify error, keyboard mm");
            Assert.AreEqual(FlowState.Verifying, s.Flow.State, "corrected -> check again");
            Assert.IsNull(s.LastProblem);
            StringAssert.Contains("Middle C fix", s.CorrectionNote);

            PianoKeyLayout fixedLayout = s.BuildLayout();
            Near(RealMiddleC(), fixedLayout.FrontEdgeCenter(60), 1e-4f, "Middle C on the real key");
            Near(World(Low), fixedLayout.LowFrontEdge, 1e-4f, "A0 moved with it: rigid");
            Assert.AreEqual(spacingBefore, fixedLayout.WhiteKeySpacing, 1e-6f, "width unchanged");
            Near(rightBefore, fixedLayout.Right, 1e-5f, "yaw unchanged");

            PianoProfile p = OnDisk().ActiveProfile;
            Assert.AreEqual("middle-c", p.lastCorrection);
            // The anchor was created facing world +z before the recenter, so
            // its local frame is that world frame: the shift is -error.
            Near(new Vector3(6f, 0f, 4f), p.lastCorrectionMm, 0.01f, "recorded shift, anchor-local mm");
            Near(s.LocalGeometry.LowFront, p.lowFrontLocal, 1e-6f, "the corrected geometry is what was saved");
        }

        [Test]
        public void MiddleCFixSurvivesARelaunchAndARecenter()
        {
            Vector3 error = new Vector3(0.008f, 0f, 0.005f);
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(error));
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            _fake.EndSession();
            var second = new Pose(new Vector3(-2f, 0f, 0.7f), Quaternion.Euler(0f, -75f, 0f));
            _fake.SimulateRecenter(second);

            AnchoredCalibrationSession relaunched = NewSession();
            Run(relaunched.StartAsync());

            Vector3 realC4 = PianoKeyLayout.WithFacing(Low, High, Lowest, Highest, Toward, Depth).FrontEdgeCenter(60);
            Near(second.position + second.rotation * realC4, relaunched.BuildLayout().FrontEdgeCenter(60), 1e-4f,
                 "corrected Middle C after relaunch + recenter");
        }

        [Test]
        public void MiddleCFixLandsOnTheTouchWithANudgeApplied()
        {
            AnchoredCalibrationSession s = CalibratedWithError(new Vector3(0.003f, 0f, 0f));
            s.Nudge(new Vector3(0.012f, 0f, -0.006f));
            StartCorrecting(s);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            Near(RealMiddleC(), s.BuildLayout().FrontEdgeCenter(60), 1e-4f, "what is drawn is what was touched");
        }

        [Test]
        public void ATouchOnKeysAlreadyRightLeavesThemAlone()
        {
            // The keys are right, and the touch reads as it does: a little low.
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(Vector3.zero));
            Vector3 before = s.BuildLayout().FrontEdgeCenter(60);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC() + new Vector3(0f, -0.0068f, 0f)));

            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Near(before, s.BuildLayout().FrontEdgeCenter(60), 1e-5f, "not moved");
            StringAssert.Contains("left alone", s.CorrectionNote);
            Assert.AreEqual("none", OnDisk().ActiveProfile.lastCorrection);
        }

        [Test]
        public void MiddleCFixCapsTheVerticalPartAtTenMillimetres()
        {
            // Calibrated 25 mm too low and 5 mm to the left.
            Vector3 error = new Vector3(-0.005f, -0.025f, 0f);
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(error));

            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Assert.AreEqual(25f, s.LastVerifyErrorMm.y, 0.01f, "measured in full");
            StringAssert.Contains("capped", s.CorrectionNote);

            Vector3 drawn = s.BuildLayout().FrontEdgeCenter(60);
            Vector3 real = RealMiddleC();
            Assert.AreEqual(real.y - 0.015f, drawn.y, 1e-4f, "only 10 of the 25 mm applied");
            Assert.AreEqual(0f, new Vector2(real.x - drawn.x, real.z - drawn.z).magnitude, 1e-4f, "horizontal in full");

            Assert.AreEqual(10f, OnDisk().ActiveProfile.lastCorrectionMm.y, 0.01f, "anchor-local y is world up");
        }

        [Test]
        public void MiddleCFixJustUnderFiftyMillimetresIsApplied()
        {
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(-0.049f, 0f, 0f)));
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));
            Assert.AreEqual("middle-c", OnDisk().ActiveProfile.lastCorrection);
            Near(RealMiddleC(), s.BuildLayout().FrontEdgeCenter(60), 1e-4f, "applied");
        }

        private void MarkTipMeasured()
        {
            var serializer = new PianoProfileSerializer(_path);
            PianoProfileStore store = serializer.Load().Store;
            store.hasTipOffset = true;
            Assert.IsTrue(serializer.Save(store, out string error), error);
        }

        [Test]
        public void WithAMeasuredTipAFreshCalibrationClearsTheNudge()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            s.Nudge(new Vector3(-0.016f, 0.005f, 0.006f));
            s.Confirm();

            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(Low, High, Toward, Lowest, Highest, Depth));

            Assert.AreEqual(Vector3.zero, s.NudgeMm);
            Assert.AreEqual(Vector3.zero, new PianoProfileSerializer(_path).Load().Store.tipNudgeKeyboardMm);
            Near(PianoKeyLayout.WithFacing(Low, High, Lowest, Highest, Toward, Depth).FrontEdgeCenter(60),
                 s.BuildLayout().FrontEdgeCenter(60), 1e-3f, "the keys are where they were touched");
        }

        private AnchoredCalibrationSession Recalibrated(AnchoredCalibrationSession s)
        {
            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(Low, High, Toward, Lowest, Highest, Depth));
            return s;
        }

        [Test]
        public void TheNudgeBeforeConfirmingACalibrationStartsTheNextOne()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            Recalibrated(s);
            s.Nudge(new Vector3(-0.008f, 0f, -0.005f));
            s.Confirm();

            Recalibrated(s);

            // The sideways 8 mm is where along the edge the tip went that time:
            // only the 5 mm toward the player carries over (round 9, 2026-11-21).
            Near(new Vector3(0f, 0f, -5f), s.NudgeMm, 1e-3f, "starts from the bias");
            Near(new Vector3(0f, 0f, -5f), new PianoProfileSerializer(_path).Load().Store.calibrationBiasMm, 1e-3f, "saved");
        }

        [Test]
        public void AFreshCalibrationsOwnNudgeIsAveragedIntoTheBias()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            Recalibrated(s);
            s.Nudge(new Vector3(0f, 0f, -0.008f));
            s.Confirm();
            Recalibrated(s);
            s.Nudge(new Vector3(0f, 0f, 0.002f));
            s.Confirm();

            // -8, then -6: the average of the two.
            PianoProfileStore store = new PianoProfileSerializer(_path).Load().Store;
            Near(new Vector3(0f, 0f, -7f), store.calibrationBiasMm, 1e-3f, "averaged");
            Assert.AreEqual(2, store.calibrationBiasSamples);
        }

        [Test]
        public void RoundNinesControllerBiasLosesItsSidewaysPart()
        {
            // The saved bias from round 4 had +10.2 mm sideways, and round 9's
            // controller calibration started that far off (2026-11-21).
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            PianoProfileStore store = new PianoProfileSerializer(_path).Load().Store;
            store.calibrationBiasMm = new Vector3(10.2f, 14.3f, 13.7f);
            Assert.IsTrue(new PianoProfileSerializer(_path).Save(store, out string error), error);

            Recalibrated(s);
            Near(new Vector3(0f, 14.3f, 13.7f), s.NudgeMm, 1e-3f, "no sideways at the start");

            // Round 9 needed (+0.9, +14.3, +11.1): averaged with the old one,
            // which counts as one calibration.
            s.Nudge((new Vector3(0.9f, 14.3f, 11.1f) - s.NudgeMm) * 0.001f);
            s.Confirm();
            store = new PianoProfileSerializer(_path).Load().Store;
            Near(new Vector3(0f, 14.3f, 12.4f), store.calibrationBiasMm, 1e-3f, "averaged, no sideways");
            Assert.AreEqual(2, store.calibrationBiasSamples);
        }

        [Test]
        public void ANudgeAfterConfirmingIsNotABias()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            Recalibrated(s);
            s.Confirm();
            s.Nudge(new Vector3(-0.014f, 0f, 0.004f)); // following a drifted anchor
            s.Persist();

            Recalibrated(s);

            Assert.AreEqual(Vector3.zero, s.NudgeMm);
        }

        /// <summary>Every touch lands <paramref name="touchMm"/> (keyboard
        /// frame) from where the player sees the key. Calibrated after the
        /// recenter with that error, nudged back by eye and confirmed, so the
        /// calibration bias is -touchMm (sideways left out for the controller)
        /// and the keys on show are right.
        /// Returns the touch error in world metres.</summary>
        private Vector3 CalibratedWithTouchBias(out AnchoredCalibrationSession s, Vector3 touchMm, bool byHand = false)
        {
            s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            s.TouchesByHand = byHand;
            PianoKeyLayout real = PianoKeyLayout.WithFacing(World(Low), World(High), Lowest, Highest,
                                                            Recenter.rotation * Toward, Depth);
            Vector3 touch = AnchoredKeyboard.NudgeToWorld(touchMm, real.Right, real.Up, real.Forward);

            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(World(Low) + touch, World(High) + touch, Recenter.rotation * Toward,
                                  Lowest, Highest, Depth));
            // To where the keys look right, from wherever this calibration started.
            s.Nudge((-touchMm - s.NudgeMm) * 0.001f);
            s.Confirm();

            Near(byHand ? -touchMm : AnchoredCalibrationSession.WithoutSideways(-touchMm),
                 byHand ? OnDisk().handCalibrationBiasMm : OnDisk().calibrationBiasMm, 1e-3f, "bias learned");
            Near(RealMiddleC(), s.BuildLayout().FrontEdgeCenter(60), 1e-4f, "the keys look right");
            return touch;
        }

        [Test]
        public void AMiddleCTouchTakesTheCalibrationBiasOff()
        {
            // Quest 3, 2026-11-13: touches land 14 mm further from the player
            // than the eye sees the keys, and the bias holds +14 mm toward them.
            Vector3 touch = CalibratedWithTouchBias(out AnchoredCalibrationSession s, new Vector3(0f, 0f, -14f));
            Vector3 before = s.BuildLayout().FrontEdgeCenter(60);
            StartCorrecting(s);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC() + touch));

            Near(Vector3.zero, s.LastVerifyErrorMm, 0.01f, "no error once the bias is off");
            Near(before, s.BuildLayout().FrontEdgeCenter(60), 1e-5f, "keys not pulled back by the bias");
            StringAssert.Contains("left alone", s.CorrectionNote);
        }

        [Test]
        public void AMiddleCFixWithABiasStillCorrectsRealDrift()
        {
            Vector3 touch = CalibratedWithTouchBias(out AnchoredCalibrationSession s, new Vector3(0f, 0f, -14f));
            // The anchor drifted: drawn 8 mm right and 6 mm away, 10 mm in all,
            // well past AlreadyRightMetres (6 mm).
            s.Nudge(new Vector3(0.008f, 0f, -0.006f));
            s.Persist();
            StartCorrecting(s);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC() + touch));

            Near(new Vector3(-8f, 0f, 6f), s.LastVerifyErrorMm, 0.01f, "only the drift is measured");
            Near(RealMiddleC(), s.BuildLayout().FrontEdgeCenter(60), 1e-4f, "Middle C back on the real key");
        }

        [Test]
        public void AHandCalibrationLearnsItsOwnBias()
        {
            // A fingertip lands 20 mm away from the player's view of the key: its
            // bias is kept apart from the controller tip's, which stays zero.
            CalibratedWithTouchBias(out AnchoredCalibrationSession s, new Vector3(0f, 0f, -20f), byHand: true);
            Near(new Vector3(0f, 0f, 20f), OnDisk().handCalibrationBiasMm, 1e-3f, "hand bias");
            Near(Vector3.zero, OnDisk().calibrationBiasMm, 1e-3f, "controller bias untouched");

            s.TouchesByHand = false;
            Recalibrated(s);
            Assert.AreEqual(Vector3.zero, s.NudgeMm, "a controller calibration starts from the controller's bias");
        }

        [Test]
        public void AMiddleCPressByHandTakesTheHandBiasOff()
        {
            Vector3 touch = CalibratedWithTouchBias(out AnchoredCalibrationSession s, new Vector3(4f, 0f, -20f), byHand: true);
            Vector3 before = s.BuildLayout().FrontEdgeCenter(60);
            StartCorrecting(s);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC() + touch));

            Near(Vector3.zero, s.LastVerifyErrorMm, 0.01f, "the hand bias, not the controller's, is taken off");
            Near(before, s.BuildLayout().FrontEdgeCenter(60), 1e-5f, "keys left alone");
        }

        [Test]
        public void HandBiasesAreAveragedOverCalibrations()
        {
            // 2026-11-15: two hand calibrations in a row needed nudges 10 mm
            // apart; the bias is their average, not just the newest one.
            CalibratedWithTouchBias(out AnchoredCalibrationSession s, new Vector3(0f, 0f, -20f), byHand: true);
            Assert.AreEqual(1, OnDisk().handBiasSamples);

            PianoKeyLayout real = PianoKeyLayout.WithFacing(World(Low), World(High), Lowest, Highest,
                                                            Recenter.rotation * Toward, Depth);
            var needs = new Vector3(0f, 0f, 10f);
            Vector3 touch = AnchoredKeyboard.NudgeToWorld(-needs, real.Right, real.Up, real.Forward);
            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(World(Low) + touch, World(High) + touch, Recenter.rotation * Toward,
                                  Lowest, Highest, Depth));
            Near(new Vector3(0f, 0f, 20f), s.NudgeMm, 1e-3f, "starts from the bias so far");
            s.Nudge((needs - s.NudgeMm) * 0.001f);
            s.Confirm();

            Near(new Vector3(0f, 0f, 15f), OnDisk().handCalibrationBiasMm, 1e-3f, "the average of 20 and 10");
            Assert.AreEqual(2, OnDisk().handBiasSamples);
        }

        [Test]
        public void OldHandCalibrationsFadeOut()
        {
            Vector3 b = Vector3.zero;
            int n = 0;
            for (int i = 0; i < 10; i++) b = AnchoredCalibrationSession.AverageBias(b, n++, new Vector3(0f, 0f, 20f));
            for (int i = 0; i < 10; i++) b = AnchoredCalibrationSession.AverageBias(b, n++, new Vector3(0f, 0f, 10f));
            Assert.AreEqual(10f, b.z, 1f, "after many at 10, close to 10, not stuck near 15");
            Assert.AreEqual(new Vector3(1f, 2f, 3f),
                            AnchoredCalibrationSession.AverageBias(new Vector3(9f, 9f, 9f), 0, new Vector3(1f, 2f, 3f)),
                            "the first one replaces what was there");
        }

        [Test]
        public void AFirstHandCalibrationStartsFromTheDefaultHandBias()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            s.TouchesByHand = true;
            Recalibrated(s);
            Near(AnchoredCalibrationSession.DefaultHandBiasMm, s.NudgeMm, 1e-3f, "starts from the default");
        }

        [Test]
        public void AHandNudgeOf30MmIsKept()
        {
            // 2026-11-14: (+1.7, -21.2, +22.1) mm after a hand calibration was thrown away at 25.
            CalibratedWithTouchBias(out _, new Vector3(-1.7f, 21.2f, -22.1f), byHand: true);
            Near(new Vector3(1.7f, -21.2f, 22.1f), OnDisk().handCalibrationBiasMm, 1e-3f, "kept");
        }

        [Test]
        public void AMiddleCFixBeforeLooksRightIsLearnedWithTheNudge()
        {
            // 2026-11-15: a fix moved the keys, a nudge moved them back, and
            // only the nudge was kept: the bias was 10 mm off sideways.
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            var touchMm = new Vector3(8f, 0f, -12f);
            PianoKeyLayout real = PianoKeyLayout.WithFacing(World(Low), World(High), Lowest, Highest,
                                                            Recenter.rotation * Toward, Depth);
            Vector3 touch = AnchoredKeyboard.NudgeToWorld(touchMm, real.Right, real.Up, real.Forward);
            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(World(Low) + touch, World(High) + touch, Recenter.rotation * Toward,
                                  Lowest, Highest, Depth));

            StartCorrecting(s);
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));
            s.Confirm();

            Near(AnchoredCalibrationSession.WithoutSideways(-touchMm), OnDisk().calibrationBiasMm, 0.05f,
                 "the fix is part of the steady offset, sideways left out");
        }

        [Test]
        public void AHugeNudgeIsNotKeptAsABias()
        {
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero);
            MarkTipMeasured();
            Recalibrated(s);
            s.Nudge(new Vector3(-0.030f, 0f, 0f));
            s.Confirm();

            Recalibrated(s);

            Assert.AreEqual(Vector3.zero, s.NudgeMm);
        }

        // ------------------------------------------------------------------
        // Back from time away: the keys get looked at again
        // ------------------------------------------------------------------

        private DateTime _time = Now;

        private AnchoredCalibrationSession ReadySession()
        {
            var s = new AnchoredCalibrationSession(_fake, new PianoProfileSerializer(_path), 10, 3, () => _time);
            Run(s.StartAsync());
            Run(s.OnCapturedAsync(Low, High, Toward, Lowest, Highest, Depth));
            s.Confirm();
            Assert.AreEqual(FlowState.Ready, s.Flow.State);
            s.UpdateTracking();
            return s;
        }

        [Test]
        public void AFrameGapOfSecondsMeansCheckTheKeysAgain()
        {
            AnchoredCalibrationSession s = ReadySession();
            _time = _time.AddSeconds(AnchoredCalibrationSession.AwaySeconds + 1);
            s.UpdateTracking();
            Assert.AreEqual(FlowState.Verifying, s.Flow.State);

            s.Confirm();
            s.UpdateTracking();
            Assert.AreEqual(FlowState.Ready, s.Flow.State, "once");
        }

        [Test]
        public void AnOrdinaryStallDoesNotInterrupt()
        {
            AnchoredCalibrationSession s = ReadySession();
            _time = _time.AddSeconds(AnchoredCalibrationSession.AwaySeconds - 1);
            s.UpdateTracking();
            Assert.AreEqual(FlowState.Ready, s.Flow.State);
        }

        [Test]
        public void AnAnchorEightyFiveMillimetresOffIsFixedWithOneTouch()
        {
            // What the headset did on 2026-11-05, after a day away.
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(-0.078f, 0f, -0.024f)));
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));
            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Assert.IsFalse(s.Flow.RecalibrateOffered);
            Near(RealMiddleC(), s.BuildLayout().FrontEdgeCenter(60), 1e-3f, "keys back on the piano");
        }

        [Test]
        public void MiddleCFixOverTheLimitIsRefusedAndWritesNothing()
        {
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(-0.11f, 0f, -0.11f)));
            string before = File.ReadAllText(_path);
            Vector3 drawnBefore = s.BuildLayout().FrontEdgeCenter(60);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC())); // ~155.6 mm away

            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Assert.IsTrue(s.Flow.RecalibrateOffered);
            StringAssert.Contains("piano may have moved -- press B to recalibrate", s.LastProblem);
            Assert.IsNull(s.CorrectionNote);
            Assert.AreEqual(before, File.ReadAllText(_path), "profile untouched");
            Near(drawnBefore, s.BuildLayout().FrontEdgeCenter(60), 1e-6f, "placement untouched");
            Assert.Greater(s.LastVerifyErrorMm.magnitude, 150f, "still measured, for the log");

            Run(s.RecalibrateAsync());
            Assert.AreEqual(AnchorPanelStatus.Recalibrating, s.Status);
        }

        // ------------------------------------------------------------------
        // A refused Middle C warning goes stale once the placement moves
        // ------------------------------------------------------------------

        private AnchoredCalibrationSession Refused()
        {
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(-0.11f, 0f, -0.11f)));
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));
            StringAssert.Contains("mm off", s.LastProblem);
            return s;
        }

        [Test]
        public void NudgeClearsARefusedMiddleCWarning()
        {
            AnchoredCalibrationSession s = Refused();
            s.Nudge(new Vector3(0.001f, 0f, 0f));
            Assert.IsNull(s.LastProblem, "the N mm was measured against the old placement");
        }

        [Test]
        public void YawAdjustClearsARefusedMiddleCWarning()
        {
            AnchoredCalibrationSession s = Refused();
            s.AdjustYaw(0.5f);
            Assert.IsNull(s.LastProblem);
        }

        [Test]
        public void ClearingTheNudgeClearsARefusedMiddleCWarning()
        {
            AnchoredCalibrationSession s = Refused();
            s.ClearNudge();
            Assert.IsNull(s.LastProblem);
        }

        [Test]
        public void NudgeKeepsAProblemThatIsNotAboutPlacement()
        {
            // C5 to C8, as above: "not on this keyboard" does not depend on
            // where the keys are drawn, so a nudge must not hide it.
            float spacing = PianoKeyLayout.StandardWhiteKeySpacing;
            float span = (PianoKeyLayout.CountWhiteKeys(72, 108) - 1) * spacing;
            AnchoredCalibrationSession s = CalibratedWithError(Vector3.zero, 72, 108,
                new Vector3(-span / 2f, 0.75f, 0.5f), new Vector3(span / 2f, 0.75f, 0.5f));
            Run(s.ToggleCorrectionAsync());
            StringAssert.Contains("not on this keyboard", s.LastProblem);

            s.Nudge(new Vector3(0.001f, 0f, 0f));
            StringAssert.Contains("not on this keyboard", s.LastProblem);
        }

        [Test]
        public void ATouchOutsideACorrectionIsIgnored()
        {
            AnchoredCalibrationSession s = CalibratedWithError(new Vector3(0.01f, 0f, 0f));
            string before = File.ReadAllText(_path);
            Vector3 drawnBefore = s.BuildLayout().FrontEdgeCenter(60);

            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            Assert.AreEqual(FlowState.Verifying, s.Flow.State);
            Assert.AreEqual(before, File.ReadAllText(_path));
            Near(drawnBefore, s.BuildLayout().FrontEdgeCenter(60), 1e-6f, "unchanged");
        }

        [Test]
        public void RecalibratingMidCorrectionDropsTheTouch()
        {
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(0.01f, 0f, 0f)));
            string before = File.ReadAllText(_path);

            Run(s.RecalibrateAsync());
            Assert.IsFalse(s.IsOverlayVisible);
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));

            Assert.AreEqual(before, File.ReadAllText(_path), "no correction against a missing anchor");
        }

        [Test]
        public void ANewCalibrationClearsTheRecordedCorrection()
        {
            AnchoredCalibrationSession s = StartCorrecting(CalibratedWithError(new Vector3(0.012f, 0f, 0f)));
            Run(s.OnMiddleCTouchedAsync(RealMiddleC()));
            Assert.AreEqual("middle-c", OnDisk().ActiveProfile.lastCorrection);

            Run(s.RecalibrateAsync());
            Run(s.OnCapturedAsync(World(Low), World(High), Recenter.rotation * Toward, Lowest, Highest, Depth));

            Assert.AreEqual("none", OnDisk().ActiveProfile.lastCorrection);
            Assert.IsNull(s.CorrectionNote);
        }
    }
}
