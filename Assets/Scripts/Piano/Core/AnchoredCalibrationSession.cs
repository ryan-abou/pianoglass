using System;
using System.Threading.Tasks;
using UnityEngine;

namespace PianoGlass.Piano
{
    /// <summary>What the panel's "anchor:" line says. One value per thing
    /// the player can do something about.</summary>
    public enum AnchorPanelStatus
    {
        /// <summary>Reading piano_profiles.json.</summary>
        Starting,
        /// <summary>No usable profile yet: first-time setup, touch two keys.</summary>
        Calibrating,
        /// <summary>B pressed with a saved piano: touch two keys. The saved
        /// piano stays on disk until the new one is saved.</summary>
        Recalibrating,
        /// <summary>The saved anchor's load came back empty: it is gone.</summary>
        NotFound,
        /// <summary>Points captured; creating and saving the new anchor.</summary>
        Saving,
        Localizing,
        /// <summary>A localize attempt failed or timed out; trying again.</summary>
        Retrying,
        /// <summary>Gave up retrying on its own; trigger retries, B recalibrates.</summary>
        LocalizeFailed,
        /// <summary>Overlays drawn; waiting for A (looks right), right grip
        /// (Middle C fix) or B (recalibrate).</summary>
        Verifying,
        /// <summary>Middle C fix: waiting for the touch.</summary>
        Correcting,
        /// <summary>Confirmed by the player; overlays drawn.</summary>
        Ready,
        /// <summary>Anchor localized but the runtime has lost it. Nothing drawn.</summary>
        Untracked,
    }

    public static class AnchorStatusText
    {
        public static AnchorPanelStatus Classify(FlowState state, int localizeFailures, bool recalibrateOffered,
                                                 bool savingNewAnchor, bool anchorNotFound, bool hasProfile = false)
        {
            switch (state)
            {
                case FlowState.Launch:
                    return AnchorPanelStatus.Starting;
                case FlowState.Localizing:
                    if (recalibrateOffered) return AnchorPanelStatus.LocalizeFailed;
                    return localizeFailures > 0 ? AnchorPanelStatus.Retrying : AnchorPanelStatus.Localizing;
                case FlowState.FullCalibration:
                    if (savingNewAnchor) return AnchorPanelStatus.Saving;
                    if (anchorNotFound) return AnchorPanelStatus.NotFound;
                    return hasProfile ? AnchorPanelStatus.Recalibrating : AnchorPanelStatus.Calibrating;
                case FlowState.Suspended:
                    return AnchorPanelStatus.Untracked;
                case FlowState.Verifying:
                    return AnchorPanelStatus.Verifying;
                case FlowState.Correcting:
                    return AnchorPanelStatus.Correcting;
                default:
                    return AnchorPanelStatus.Ready;
            }
        }

        /// <summary>The Verifying prompt, exactly as the panel shows it.</summary>
        public const string VerifyBanner = "A: looks right · right grip: Middle C fix · B: recalibrate";

        /// <summary>The panel line, without the "anchor:" label.
        /// <paramref name="awaitingHighest"/>: the lowest key is already
        /// touched (only changes the Recalibrating line).</summary>
        public static string Line(AnchorPanelStatus s, int localizeFailures, int maxAttempts,
                                  bool awaitingHighest = false) => s switch
        {
            AnchorPanelStatus.Starting       => "starting",
            AnchorPanelStatus.Calibrating    => "no saved piano yet -- calibrate (touch two keys)",
            AnchorPanelStatus.Recalibrating  => awaitingHighest
                                                    ? "recalibrating -- now the highest key"
                                                    : "recalibrating -- touch the lowest key",
            AnchorPanelStatus.NotFound       => "not found -- saved piano is gone; calibrate again",
            AnchorPanelStatus.Saving         => "saving the piano's position...",
            AnchorPanelStatus.Localizing     => "localizing -- look at the piano",
            AnchorPanelStatus.Retrying       => $"retrying -- attempt {localizeFailures + 1} of {maxAttempts}",
            AnchorPanelStatus.LocalizeFailed => $"not localized after {maxAttempts} tries -- trigger = retry, B = recalibrate",
            AnchorPanelStatus.Verifying      => "verifying -- do the keys line up?",
            AnchorPanelStatus.Correcting     => "Middle C fix -- touch the front edge of Middle C, pull the trigger",
            AnchorPanelStatus.Ready          => "ready",
            AnchorPanelStatus.Untracked      => "untracked -- keys hidden until the piano is found again",
            _                                => s.ToString(),
        };
    }

    /// <summary>
    /// Anchored calibration, end to end, with no MonoBehaviour and no Meta
    /// types: CalibrationFlow decides, this carries out its commands against
    /// an IPianoAnchorService and piano_profiles.json, and holds the bound
    /// anchor plus the keyboard expressed in its frame. CalibrationFlowController
    /// is the thin Unity shell around it; the EditMode tests drive it with
    /// EditorPianoAnchorService.
    ///
    /// The rules it exists to keep, on top of CalibrationFlow's own:
    ///   * Nothing is created on launch. An anchor is created only after a
    ///     two-touch capture.
    ///   * The old anchor is erased only after the profile naming the new
    ///     one has been written. If that write fails, the old one stays.
    ///   * A failed, slow or empty load never erases anything and never
    ///     rewrites the profile.
    ///   * Only anchor-local geometry is stored. The world pose is read from
    ///     the live anchor every time it is needed.
    /// </summary>
    public sealed class AnchoredCalibrationSession
    {
        public CalibrationFlow Flow { get; }
        public int MaxLocalizeAttempts { get; }

        /// <summary>The anchor the keyboard is currently placed from, or null
        /// (launch, localizing, mid-recalibration).</summary>
        public IPianoAnchorHandle Anchor { get; private set; }

        /// <summary>Keyboard in Anchor's frame, any yaw fine-adjust already
        /// applied. Meaningless while Anchor is null.</summary>
        public KeyboardGeometry LocalGeometry { get; private set; }
        public int LowestNote { get; private set; }
        public int HighestNote { get; private set; }
        public float WhiteKeyDepth { get; private set; }

        /// <summary>The piano's white key depth as configured in the scene.
        /// When set, it wins over the depth saved in the profile: the depth is
        /// a property of the piano, and profiles saved before the keys were
        /// measured hold the old 145 mm guess. Null keeps the saved value.</summary>
        public float? ConfiguredWhiteKeyDepth { get; set; }

        /// <summary>Millimetres along (right, up, toward player). The store
        /// root's tipNudgeKeyboardMm: survives recalibration.</summary>
        public Vector3 NudgeMm { get; private set; }

        /// <summary>Yaw fine-adjust since the geometry was last loaded or
        /// captured, for display and the ±10° clamp. The geometry itself
        /// already includes it.</summary>
        public float SessionYawDegrees { get; private set; }

        /// <summary>The last launch load came back empty. Cleared once a
        /// replacement anchor is saved.</summary>
        public bool AnchorWasNotFound { get; private set; }

        /// <summary>Last thing that went wrong, in words for the panel; null
        /// once something succeeds.</summary>
        public string LastProblem
        {
            get => _lastProblem;
            private set { _lastProblem = value; _problemIsMiddleCMeasurement = false; }
        }
        private string _lastProblem;

        /// <summary>The anchor UUID piano_profiles.json currently names.</summary>
        public string SavedAnchorUuid { get; private set; }

        /// <summary>What the last Middle C fix measured and applied, in words
        /// for the panel; null until one is applied on the current anchor.</summary>
        public string CorrectionNote { get; private set; }

        /// <summary>The last Middle C touch's raw offset from where the key
        /// should be, millimetres along (right, up, toward player) -- before
        /// the vertical cap. Zero until one is measured.</summary>
        public Vector3 LastVerifyErrorMm { get; private set; }

        public AnchorPanelStatus Status => AnchorStatusText.Classify(
            Flow.State, Flow.LocalizeFailures, Flow.RecalibrateOffered, Flow.SavingNewAnchor, AnchorWasNotFound,
            Flow.HasProfile);

        /// <summary>Verifying, with the keys actually on show: A confirms.</summary>
        public bool AwaitingConfirmation => Flow.State == FlowState.Verifying && IsOverlayVisible;

        public string StatusLine => AnchorStatusText.Line(Status, Flow.LocalizeFailures, MaxLocalizeAttempts);

        /// <summary>The flow says draw, and the anchor is there and tracked.</summary>
        public bool IsOverlayVisible =>
            Flow.IsOverlayVisible && Anchor != null && Anchor.IsAlive && Anchor.IsTracked;

        /// <summary>BeginCapture: put the keyboard into two-touch capture.</summary>
        public event Action CaptureRequested;

        /// <summary>Anchor, geometry or nudge changed: rebuild the layout.</summary>
        public event Action PlacementChanged;

        /// <summary>Every handled flow event, before its commands run. For
        /// observers (the in-headset device checklist); decides nothing.</summary>
        public event Action<FlowEvent, FlowTransition> Transitioned;

        /// <summary>lastCorrection of the profile read at launch; null if none.</summary>
        public string LaunchLastCorrection { get; private set; }

        private readonly IPianoAnchorService _service;
        private readonly PianoProfileSerializer _serializer;
        private readonly double _localizeTimeoutSeconds;
        /// <summary>See UpdateTracking.</summary>
        public const double AwaySeconds = 3.0;

        private readonly Func<DateTime> _utcNow;
        private DateTime _lastTrackingUpdate;
        private DateTime _suspendedAt;
        private bool _wasAway;
        private readonly Func<string> _newId;

        private PianoProfile _savedProfile;
        private Capture? _pending;
        private bool _writeIsNewCalibration;
        /// <summary>A fresh calibration has not been confirmed yet, so the
        /// nudge now is its bias.</summary>
        private bool _learningBias;
        /// <summary>The bias being learned is the hand one (see TouchesByHand).</summary>
        private bool _learningBiasByHand;
        /// <summary>Middle C fixes applied since that fresh calibration,
        /// keyboard mm: they moved the keys just as a nudge does, so they are
        /// learned with it (2026-11-15: a fix moved the keys 10 mm, the nudge
        /// moved them back, and only the nudge was kept as the bias).</summary>
        private Vector3 _fixesSinceFreshMm;

        /// <summary>The touches handed over next come from a fingertip pressing
        /// a key, not the controller tip (#5): they land somewhere else on the
        /// key, so they have their own calibration bias. Set by whoever captures.</summary>
        public bool TouchesByHand { get; set; }
        /// <summary>A bigger nudge than this is not a steady offset from the
        /// touches; something else was wrong, and it is not kept.</summary>
        public const float MaxBiasMm = 25f;
        /// <summary>The same for touches by hand, which land further off: a
        /// fingertip presses on top of the key, not at its front edge where
        /// the controller tip goes, and hand tracking puts it above the key.
        /// 30.6 mm on the Quest 3 was thrown away at 25 (2026-11-14).</summary>
        public const float MaxHandBiasMm = 45f;
        /// <summary>Where a hand touch lands from where the player sees the
        /// key, until one has been learned: down 21 mm and toward the player
        /// 22 mm, the nudge after the first hand calibration on the Quest 3
        /// (2026-11-14). The first hand calibration's own nudge replaces it.</summary>
        public static readonly Vector3 DefaultHandBiasMm = new Vector3(0f, -21f, 22f);

        /// <summary>Each bias is the average of this many of the latest
        /// calibrations. Each one's nudge is part steady offset and part
        /// that calibration's own error (two hand ones in a row: 9 mm apart
        /// sideways and 10 mm up and down, 2026-11-15), so keeping only the
        /// newest one chased the error. The controller's did the same until
        /// round 9 (2026-11-21).</summary>
        public const int BiasAverageOf = 4;

        /// <summary>A bias after one more calibration that needed
        /// <paramref name="learned"/>: a running average, the newest counting
        /// 1 / (samples + 1), but never less than 1 / <see cref="BiasAverageOf"/>,
        /// so old ones fade out.</summary>
        public static Vector3 AverageBias(Vector3 old, int samples, Vector3 learned) =>
            samples <= 0 ? learned : Vector3.Lerp(old, learned, 1f / Mathf.Min(samples + 1, BiasAverageOf));

        /// <summary>The controller bias without its sideways part. Every one
        /// saved on the Quest 3 so far was 11.8 to 14.4 mm toward the player,
        /// but -4.7 to +10.2 mm sideways: sideways is only where along the key's
        /// edge the tip went that time, so carrying it over added round 4's
        /// +10 mm to round 9 (2026-11-21).</summary>
        public static Vector3 WithoutSideways(Vector3 mm) => new Vector3(0f, mm.y, mm.z);

        /// <summary>Where a controller calibration starts and what a controller
        /// Middle C touch takes off: the learned bias, sideways left out.</summary>
        public static Vector3 ControllerBiasMm(PianoProfileStore store) => WithoutSideways(store.calibrationBiasMm);

        /// <summary>How many calibrations the controller bias is the average
        /// of. A file from before averaging has a bias but no count: that bias
        /// counts as one.</summary>
        public static int ControllerBiasSamples(PianoProfileStore store) =>
            store.calibrationBiasSamples > 0 ? store.calibrationBiasSamples
                : store.calibrationBiasMm != Vector3.zero ? 1 : 0;

        /// <summary>The learned hand bias, or <see cref="DefaultHandBiasMm"/>
        /// while none has been (an exact zero is never learned).</summary>
        public static Vector3 HandBiasMm(PianoProfileStore store) =>
            store.handCalibrationBiasMm == Vector3.zero ? DefaultHandBiasMm : store.handCalibrationBiasMm;
        /// <summary>Set by an accepted Middle C touch for the WriteProfile
        /// that follows: the applied shift, anchor-local mm.</summary>
        private Vector3? _writeCorrectionMm;
        private bool _savedAnchorGone;
        /// <summary>LastProblem is a refused Middle C touch's "N mm off":
        /// a measurement against the placement at the time, so any nudge or
        /// yaw change makes it stale.</summary>
        private bool _problemIsMiddleCMeasurement;
        private int _loadGeneration;

        private readonly struct Capture
        {
            public readonly KeyboardGeometry World;
            public readonly int Lowest, Highest;
            public readonly float Depth;

            public Capture(KeyboardGeometry world, int lowest, int highest, float depth)
            {
                World = world; Lowest = lowest; Highest = highest; Depth = depth;
            }
        }

        public AnchoredCalibrationSession(IPianoAnchorService service, PianoProfileSerializer serializer,
                                          double localizeTimeoutSeconds = 10,
                                          int maxLocalizeAttempts = CalibrationFlow.DefaultMaxLocalizeAttempts,
                                          Func<DateTime> utcNow = null, Func<string> newId = null)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _localizeTimeoutSeconds = localizeTimeoutSeconds;
            MaxLocalizeAttempts = maxLocalizeAttempts < 1 ? 1 : maxLocalizeAttempts;
            Flow = new CalibrationFlow(MaxLocalizeAttempts);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _newId = newId ?? (() => Guid.NewGuid().ToString("D"));
        }

        // ------------------------------------------------------------------
        // Inputs
        // ------------------------------------------------------------------

        /// <summary>Launch: read the profile and either localize it or ask
        /// for a calibration. Never creates an anchor.</summary>
        public Task StartAsync()
        {
            ProfileLoadResult loaded = _serializer.Load();
            if (loaded.Status == ProfileLoadStatus.Invalid)
                Log($"profile file invalid ({loaded.Reason}); moved to {loaded.RenamedTo ?? "(could not move)"}");

            NudgeMm = loaded.Store != null ? loaded.Store.tipNudgeKeyboardMm : Vector3.zero;

            ProfileCheck check = PianoProfileEdits.CheckForLaunch(loaded);
            if (!check.Valid)
            {
                Log($"launch: no usable profile ({check.Reason}) -- first-time setup");
                return Fire(FlowEvent.ProfileMissingOrInvalid);
            }

            _savedProfile = check.Profile;
            SavedAnchorUuid = check.Profile.PrimaryAnchorUuid;
            LaunchLastCorrection = check.Profile.lastCorrection;
            Log($"launch: profile '{check.Profile.profileId}' anchor={SavedAnchorUuid} " +
                $"notes {check.Profile.lowestNote}-{check.Profile.highestNote} nudge={Mm(NudgeMm)}");
            return Fire(FlowEvent.ProfileValid);
        }

        /// <summary>Both keys touched. World-space front edges and the
        /// toward-player direction, exactly as captured -- no nudge, no yaw.</summary>
        public Task OnCapturedAsync(Vector3 lowFront, Vector3 highFront, Vector3 towardPlayer,
                                    int lowestNote, int highestNote, float whiteKeyDepth)
        {
            if (Flow.State != FlowState.FullCalibration || Flow.SavingNewAnchor)
            {
                Log($"capture ignored in {Flow.State}");
                return Task.CompletedTask;
            }
            _pending = new Capture(new KeyboardGeometry(lowFront, highFront, AnchoredKeyboard.Horizontal(towardPlayer).normalized),
                                   lowestNote, highestNote, whiteKeyDepth);
            return Fire(FlowEvent.CaptureCompleted);
        }

        /// <summary>B. Never touches the profile or the old anchor on the way in.</summary>
        public Task RecalibrateAsync()
        {
            // A load still in flight belongs to the attempt being abandoned.
            _loadGeneration++;
            return Fire(FlowEvent.RecalibrateRequested);
        }

        /// <summary>Trigger after localization has given up on its own.</summary>
        public Task RetryAsync() =>
            Flow.State == FlowState.Localizing && Flow.RecalibrateOffered
                ? Fire(FlowEvent.RetryRequested)
                : Task.CompletedTask;

        // ------------------------------------------------------------------
        // Verifying (A, right grip, Middle C touch)
        // ------------------------------------------------------------------

        /// <summary>A while Verifying: Ready, and lastVerifiedUtc written.
        /// False (and nothing happens) in any other state, so the press can
        /// go to the transport instead.</summary>
        public bool Confirm()
        {
            if (!AwaitingConfirmation) return false;
            _ = Fire(FlowEvent.ConfirmPressed);
            return true;
        }

        /// <summary>Right grip: start a Middle C fix from Verifying or Ready,
        /// or cancel the one in progress.</summary>
        public Task ToggleCorrectionAsync()
        {
            if (Flow.State == FlowState.Correcting) return Fire(FlowEvent.CorrectionCancelled);
            if (!IsOverlayVisible) return Task.CompletedTask;

            PianoKeyLayout layout = BuildLayout();
            if (layout == null || !layout.Contains(AnchoredKeyboard.MiddleC))
            {
                LastProblem = "Middle C is not on this keyboard -- no Middle C fix.";
                Log($"Middle C fix unavailable: note 60 outside {LowestNote}-{HighestNote}");
                return Task.CompletedTask;
            }
            return Fire(FlowEvent.CorrectionStarted);
        }

        /// <summary>
        /// The trigger while Correcting: <paramref name="tipWorld"/> is where
        /// the controller tip touched Middle C's front edge. Takes the
        /// calibration bias off the touch, measures it against the front edge
        /// the layout on show says Middle C has (nudge included), and applies
        /// the offset as a rigid shift of the
        /// anchor-local geometry -- vertical capped, anything over
        /// AnchoredKeyboard.MovedMetres refused with nothing written.
        /// </summary>
        /// <summary>
        /// Measure only, for the study's check (#47): how far this touch is
        /// from Middle C's front edge in keyboard millimetres (x right, y up,
        /// z toward the player), with the same calibration bias taken off as
        /// a Middle C fix takes off. Moves nothing and saves nothing. Null
        /// while the keys have no anchor.
        /// </summary>
        public Vector3? MeasureMiddleCMm(Vector3 tipWorld)
        {
            PianoKeyLayout layout = BuildLayout();
            if (layout == null) return null;
            Vector3 expected = layout.FrontEdgeCenter(AnchoredKeyboard.MiddleC);
            Vector3 biasMm = TouchBiasMm();
            Vector3 seen = tipWorld + AnchoredKeyboard.NudgeToWorld(biasMm, layout.Right, layout.Up, layout.Forward);
            Vector3 mm = AnchoredKeyboard.NudgeToKeyboardMm(seen - expected, layout.Right, layout.Up, layout.Forward);
            Log($"Middle C check (measure only): {Mm(mm)}, total {mm.magnitude:0.0} mm");
            return mm;
        }

        public Task OnMiddleCTouchedAsync(Vector3 tipWorld)
        {
            if (Flow.State != FlowState.Correcting || Anchor == null)
            {
                Log($"Middle C touch ignored in {Flow.State}");
                return Task.CompletedTask;
            }

            PianoKeyLayout layout = BuildLayout();
            Vector3 expected = layout.FrontEdgeCenter(AnchoredKeyboard.MiddleC);

            // A touch lands the calibration bias away from where the player
            // sees the key: the same steady offset a fresh calibration starts
            // from. Without taking it off, every fix pulled the keys back by
            // the bias and the player nudged them straight back (#15, about
            // 14 mm on the Quest 3, 2026-11-13).
            Vector3 biasMm = TouchBiasMm();
            Vector3 seen = tipWorld + AnchoredKeyboard.NudgeToWorld(biasMm, layout.Right, layout.Up, layout.Forward);
            OnePointCorrection c = AnchoredKeyboard.CorrectOnePoint(expected, seen);

            Vector3 rawMm = AnchoredKeyboard.NudgeToKeyboardMm(seen - expected, layout.Right, layout.Up, layout.Forward);
            LastVerifyErrorMm = rawMm;
            string error = $"verify error x/y/z mm = {rawMm.x:+0.0;-0.0;0} / {rawMm.y:+0.0;-0.0;0} / {rawMm.z:+0.0;-0.0;0} " +
                           $"(total {rawMm.magnitude:0.0} mm" +
                           (biasMm != Vector3.zero ? $", calibration bias {Mm(biasMm)} taken off the touch)" : ")");

            if (!c.Accepted)
            {
                Log($"{error} -- rejected, over {AnchoredKeyboard.MovedMetres * 1000f:0} mm");
                LastProblem = c.Reason;
                _problemIsMiddleCMeasurement = true;
                return Fire(FlowEvent.CorrectionRejectedMoved);
            }

            if (c.AlreadyRight)
            {
                Log($"{error} -- within what a touch can measure: keys left alone");
                LastProblem = null;
                CorrectionNote = $"Middle C checked: {new Vector2(rawMm.x, rawMm.z).magnitude:0} mm off, keys left alone";
                return Fire(FlowEvent.CorrectionApplied);
            }

            // The anchor is yaw-only, so its local y is world up and the
            // capped vertical stays capped.
            Vector3 local = AnchoredKeyboard.DirectionToLocal(Anchor.Pose, c.Delta);
            LocalGeometry = AnchoredKeyboard.Translate(LocalGeometry, local);
            _writeCorrectionMm = local * 1000f;

            Vector3 appliedMm = AnchoredKeyboard.NudgeToKeyboardMm(c.Delta, layout.Right, layout.Up, layout.Forward);
            if (_learningBias) _fixesSinceFreshMm += appliedMm;
            bool capped = Mathf.Abs(rawMm.y - appliedMm.y) > 0.05f;
            bool heightIgnored = capped && appliedMm.y == 0f;
            Log($"{error} -- applied {Mm(appliedMm)}" +
                (heightIgnored ? " (too little height to act on)" : capped ? $" (vertical capped from {rawMm.y:+0.0;-0.0} mm)" : ""));

            LastProblem = null;
            CorrectionNote = $"Middle C fix: x {appliedMm.x:+0.0;-0.0;0} · y {appliedMm.y:+0.0;-0.0;0} · " +
                             $"z {appliedMm.z:+0.0;-0.0;0} mm" + (capped && !heightIgnored ? $"   (y capped; measured {rawMm.y:+0.0;-0.0})" : "");
            PlacementChanged?.Invoke();
            return Fire(FlowEvent.CorrectionApplied);
        }

        /// <summary>
        /// Call every frame. State-based rather than edge-based: whatever the
        /// flow thinks, if it is drawing and the anchor is not tracked it
        /// suspends, and if it is suspended and the anchor is back it
        /// resumes. No missed edge can leave keys drawn on a lost anchor.
        ///
        /// A gap between calls of AwaySeconds or more means the app was not
        /// running, which is what taking the headset off does. The anchor can
        /// come back somewhere else after that (14-25 mm, 2026-11-05), so Ready
        /// goes back to Verifying and the player looks at the keys again.
        /// </summary>
        public void UpdateTracking()
        {
            DateTime now = _utcNow();
            if (_lastTrackingUpdate != default && (now - _lastTrackingUpdate).TotalSeconds >= AwaySeconds) _wasAway = true;
            _lastTrackingUpdate = now;

            bool tracked = Anchor != null && Anchor.IsAlive && Anchor.IsTracked;
            if (Flow.State == FlowState.Suspended)
            {
                if (tracked)
                {
                    if ((now - _suspendedAt).TotalSeconds >= AwaySeconds) _wasAway = true;
                    _ = Fire(FlowEvent.TrackingRegained);
                }
            }
            else if (Flow.IsOverlayVisible && !tracked)
            {
                _suspendedAt = now;
                _ = Fire(FlowEvent.TrackingLost);
            }
            else if (_wasAway)
            {
                _wasAway = false;
                if (Flow.State == FlowState.Ready)
                {
                    Log("back after time away: check the keys again");
                    _ = Fire(FlowEvent.PlayerReturned);
                }
            }
        }

        // ------------------------------------------------------------------
        // Fine adjust (sticks)
        // ------------------------------------------------------------------

        /// <summary>Metres along (right, up, toward player), as
        /// KeyboardCalibration.Nudge has always taken them.</summary>
        public void Nudge(Vector3 deltaKeyboardMetres)
        {
            NudgeMm += deltaKeyboardMetres * 1000f;
            ClearStaleMeasurement();
            PlacementChanged?.Invoke();
        }

        public void AdjustYaw(float deltaDegrees)
        {
            if (Anchor == null) return;
            float target = Mathf.Clamp(SessionYawDegrees + deltaDegrees, -10f, 10f);
            float step = target - SessionYawDegrees;
            if (Mathf.Approximately(step, 0f)) return;

            // The anchor is yaw-only, so its local up is world up and
            // RotateYaw works in its frame unchanged.
            LocalGeometry = AnchoredKeyboard.RotateYaw(LocalGeometry, step);
            SessionYawDegrees = target;
            ClearStaleMeasurement();
            PlacementChanged?.Invoke();
        }

        public void ClearNudge()
        {
            NudgeMm = Vector3.zero;
            ClearStaleMeasurement();
            PlacementChanged?.Invoke();
            Persist();
        }

        /// <summary>The keys moved since the last refused Middle C touch, so
        /// its "N mm off" no longer describes what is drawn. Cleared rather
        /// than recomputed: the touch was one moment's measurement, and
        /// re-scoring it against a nudged placement would read as if the
        /// nudge had fixed the piano. A fresh right-grip touch measures again.
        /// Other problems (e.g. no Middle C on this keyboard) stay.</summary>
        private void ClearStaleMeasurement()
        {
            if (!_problemIsMiddleCMeasurement) return;
            Log("nudge/yaw changed: cleared the refused Middle C warning");
            LastProblem = null;
            _problemIsMiddleCMeasurement = false;
        }

        /// <summary>
        /// Write the nudge, and the yaw-adjusted geometry if the profile on
        /// disk names the anchor in use. Called when the sticks come to rest.
        /// </summary>
        public bool Persist()
        {
            PianoProfileStore store = LoadForWrite(out string error);
            if (store == null) { Log("adjustment not saved: " + error); return false; }

            store.tipNudgeKeyboardMm = NudgeMm;
            bool geometry = Anchor != null && Anchor.Id == SavedAnchorUuid &&
                            PianoProfileEdits.ApplyGeometry(store, Anchor.Id, LocalGeometry);

            if (!_serializer.Save(store, out error)) { Log("adjustment not saved: " + error); return false; }
            Log($"saved nudge {Mm(NudgeMm)}" + (geometry ? $", yaw {SessionYawDegrees:+0.00;-0.00;0} deg baked into geometry" : ""));
            return true;
        }

        public PianoKeyLayout BuildLayout() =>
            Anchor == null
                ? null
                : AnchoredKeyboard.BuildLayout(Anchor.Pose, LocalGeometry, LowestNote, HighestNote, WhiteKeyDepth, NudgeMm);

        // ------------------------------------------------------------------
        // Flow
        // ------------------------------------------------------------------

        private async Task Fire(FlowEvent e)
        {
            FlowTransition t = Flow.Handle(e);
            if (!t.Handled)
            {
                Log($"{e} ignored in {t.From}");
                return;
            }
            Log($"{e}: {t}");
            Transitioned?.Invoke(e, t);

            // Read before WriteProfile replaces it.
            string oldUuid = SavedAnchorUuid;
            bool profileWritten = false;

            foreach (FlowCommand c in t.Commands)
            {
                switch (c)
                {
                    case FlowCommand.LoadAndLocalizeAnchor:
                        await LoadAndLocalize();
                        break;

                    case FlowCommand.BeginCapture:
                        Detach();
                        CaptureRequested?.Invoke();
                        break;

                    case FlowCommand.CreateAndSaveAnchor:
                        await CreateAndSave();
                        break;

                    case FlowCommand.WriteProfile:
                        profileWritten = WriteProfile();
                        break;

                    case FlowCommand.EraseOldAnchor:
                        await EraseOld(oldUuid, profileWritten);
                        break;

                    case FlowCommand.MarkVerified:
                        WriteVerified();
                        break;

                    case FlowCommand.OfferRecalibrate:
                        Log(t.From == FlowState.Correcting
                            ? "Middle C fix refused: piano may have moved -- B recalibrates"
                            : "localization gave up retrying on its own: trigger retries, B recalibrates");
                        break;
                }
            }
        }

        private async Task LoadAndLocalize()
        {
            int generation = ++_loadGeneration;
            string uuid = SavedAnchorUuid;
            Log($"load requested uuid={uuid} attempt {Flow.LocalizeFailures + 1}/{MaxLocalizeAttempts}");

            AnchorResult r = await _service.LoadAsync(uuid, _localizeTimeoutSeconds);
            Log($"load {r}");

            if (generation != _loadGeneration || Flow.State != FlowState.Localizing)
            {
                // Recalibration began meanwhile. A handle that did bind stays
                // bound and unused; EraseByUuid still finds it later.
                Log($"load result for {uuid} arrived after the flow moved on; ignored");
                return;
            }

            switch (r.Status)
            {
                case AnchorStatus.Success:
                    LastProblem = null;
                    Attach(r.Handle, _savedProfile.LocalGeometry, _savedProfile.lowestNote,
                           _savedProfile.highestNote, ConfiguredWhiteKeyDepth ?? _savedProfile.whiteKeyDepth);
                    await Fire(FlowEvent.LocalizeSucceeded);
                    break;

                case AnchorStatus.NotFound:
                    AnchorWasNotFound = true;
                    _savedAnchorGone = true;
                    LastProblem = "The saved anchor is gone (spatial data cleared?). Calibrate again.";
                    await Fire(FlowEvent.AnchorNotFound);
                    break;

                case AnchorStatus.Timeout:
                    LastProblem = "Localizing timed out.";
                    await Fire(FlowEvent.LocalizeTimedOut);
                    break;

                default:
                    LastProblem = $"Localizing failed: {r.Detail}";
                    await Fire(FlowEvent.LocalizeFailed);
                    break;
            }
        }

        private async Task CreateAndSave()
        {
            if (_pending == null)
            {
                await Fire(FlowEvent.NewAnchorSaveFailed);
                return;
            }
            Capture cap = _pending.Value;
            _pending = null;

            // Refuse before creating anything: a profile that fails this on
            // the next launch would just leak its anchor.
            string implausible = AnchoredKeyboard.CheckPlausible(cap.World, cap.Lowest, cap.Highest);
            if (implausible != null)
            {
                LastProblem = $"Not saved: {implausible}. Were those the lowest and highest keys? Touch them again.";
                Log("capture rejected: " + implausible);
                await Fire(FlowEvent.NewAnchorSaveFailed);
                return;
            }

            Pose frame = AnchoredKeyboard.Frame(cap.World.LowFront, cap.World.HighFront, cap.World.TowardPlayer);
            AnchorResult created = await _service.CreateAsync(frame.position, frame.rotation);
            Log($"create {created}");
            if (!created.Ok)
            {
                LastProblem = $"Could not create the anchor ({created.Status}). Touch the keys again.";
                await Fire(FlowEvent.NewAnchorSaveFailed);
                return;
            }

            // Relative to the pose the runtime actually gave the anchor, not
            // the one asked for.
            Pose actual = created.Handle.Pose;
            KeyboardGeometry local = AnchoredKeyboard.ToLocal(actual, cap.World.LowFront, cap.World.HighFront, cap.World.TowardPlayer);

            AnchorResult saved = await _service.SaveAsync(created.Handle);
            Log($"save {saved}");
            if (!saved.Ok)
            {
                // Unsaved, so nothing persists; it dies with the session.
                LastProblem = $"Could not save the anchor ({saved.Status}). Touch the keys again.";
                await Fire(FlowEvent.NewAnchorSaveFailed);
                return;
            }

            LastProblem = null;
            AnchorWasNotFound = false;
            Attach(created.Handle, local, cap.Lowest, cap.Highest, cap.Depth);
            _writeIsNewCalibration = true;
            await Fire(FlowEvent.NewAnchorSaved);
        }

        private bool WriteProfile()
        {
            bool newCalibration = _writeIsNewCalibration;
            _writeIsNewCalibration = false;
            Vector3? correctionMm = _writeCorrectionMm;
            _writeCorrectionMm = null;

            PianoProfileStore store = LoadForWrite(out string error);
            if (store == null)
            {
                LastProblem = "Piano position NOT saved: " + error;
                Log("profile not written: " + error);
                return false;
            }

            if (newCalibration)
            {
                // A nudge made later may hold where the anchor had drifted to,
                // which does not apply to keys that were just touched (16 mm
                // off, 2026-11-05). The steady offset from the touches does:
                // start from that, and let this calibration's own nudge replace it.
                // Touches by hand have their own steady offset, kept apart from
                // the controller tip's (#5).
                if (TouchesByHand || store.hasTipOffset)
                {
                    _learningBias = true;
                    _learningBiasByHand = TouchesByHand;
                    _fixesSinceFreshMm = Vector3.zero;
                    Vector3 bias = TouchesByHand ? HandBiasMm(store) : ControllerBiasMm(store);
                    if (NudgeMm != bias)
                    {
                        Log($"fresh calibration{(TouchesByHand ? " by hand" : "")}: nudge {Mm(NudgeMm)} -> calibration bias {Mm(bias)}");
                        NudgeMm = bias;
                        PlacementChanged?.Invoke();
                    }
                }

                string utc = _utcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
                PianoProfileEdits.ApplyCalibration(store, Anchor.Id, LocalGeometry, LowestNote, HighestNote,
                                                   WhiteKeyDepth, NudgeMm, utc, _newId());
            }
            else if (Anchor != null)
            {
                bool applied = correctionMm.HasValue
                    ? PianoProfileEdits.ApplyCorrection(store, Anchor.Id, LocalGeometry, "middle-c", correctionMm.Value)
                    : PianoProfileEdits.ApplyGeometry(store, Anchor.Id, LocalGeometry);
                if (!applied && correctionMm.HasValue)
                {
                    // Geometry local to one anchor is meaningless for another.
                    LastProblem = "Middle C fix shown but NOT saved: the saved piano names a different anchor.";
                    Log("correction not written: the profile on disk names a different anchor");
                }
                store.tipNudgeKeyboardMm = NudgeMm;
            }

            if (!_serializer.Save(store, out error))
            {
                LastProblem = "Piano position NOT saved: " + error;
                Log("profile not written: " + error);
                return false;
            }

            SavedAnchorUuid = store.ActiveProfile?.PrimaryAnchorUuid;
            _savedProfile = store.ActiveProfile;
            Log($"profile written: anchor={SavedAnchorUuid}" +
                (correctionMm.HasValue ? $" correction=middle-c {Mm(correctionMm.Value)} anchor-local" : "") +
                $" -> {_serializer.Path}");
            return true;
        }

        private async Task EraseOld(string oldUuid, bool profileWritten)
        {
            if (!profileWritten)
            {
                Log($"old anchor {oldUuid ?? "-"} kept: the new profile was not written");
                return;
            }
            if (string.IsNullOrEmpty(oldUuid) || oldUuid == SavedAnchorUuid)
            {
                Log("no old anchor to erase");
                return;
            }
            if (_savedAnchorGone)
            {
                // The launch load said it no longer exists.
                _savedAnchorGone = false;
                Log($"old anchor {oldUuid} was already gone; nothing to erase");
                return;
            }

            AnchorResult r = await _service.EraseByUuidAsync(oldUuid);
            // A failed erase leaks one anchor in device storage; nothing
            // reads it again, so it is logged and left.
            Log($"erase old {r}");
        }

        private void WriteVerified()
        {
            PianoProfileStore store = LoadForWrite(out string error);
            if (store == null) { Log("verified not recorded: " + error); return; }
            string utc = _utcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            PianoProfileEdits.MarkVerified(store, utc);
            if (_learningBias)
            {
                _learningBias = false;
                string which = _learningBiasByHand ? "hand calibration bias" : "calibration bias";
                Vector3 learned = NudgeMm + _fixesSinceFreshMm;
                string from = _fixesSinceFreshMm == Vector3.zero ? ""
                    : $" (nudge {Mm(NudgeMm)} + Middle C fixes {Mm(_fixesSinceFreshMm)})";
                if (learned.magnitude <= (_learningBiasByHand ? MaxHandBiasMm : MaxBiasMm))
                {
                    if (_learningBiasByHand)
                    {
                        int n = Mathf.Max(0, store.handBiasSamples);
                        Vector3 average = AverageBias(HandBiasMm(store), n, learned);
                        store.handCalibrationBiasMm = average;
                        store.handBiasSamples = n + 1;
                        Log($"{which} now {Mm(average)}: this one needed {Mm(learned)}{from}, " +
                            $"averaged over {Mathf.Min(n + 1, BiasAverageOf)}");
                    }
                    else
                    {
                        int n = ControllerBiasSamples(store);
                        Vector3 average = AverageBias(ControllerBiasMm(store), n, WithoutSideways(learned));
                        store.calibrationBiasMm = average;
                        store.calibrationBiasSamples = n + 1;
                        Log($"{which} now {Mm(average)}: this one needed {Mm(learned)}{from}, " +
                            $"sideways left out, averaged over {Mathf.Min(n + 1, BiasAverageOf)}");
                    }
                }
                else Log($"shift {Mm(learned)}{from} is too big to be a steady offset: {which} stays " +
                         $"{Mm(_learningBiasByHand ? HandBiasMm(store) : ControllerBiasMm(store))}");
            }
            if (!_serializer.Save(store, out error)) { Log("verified not recorded: " + error); return; }
            Log($"verified by the player: lastVerifiedUtc={utc}");
        }

        // ------------------------------------------------------------------

        private void Attach(IPianoAnchorHandle handle, KeyboardGeometry local, int lowest, int highest, float depth)
        {
            Anchor = handle;
            LocalGeometry = local;
            LowestNote = lowest;
            HighestNote = highest;
            WhiteKeyDepth = depth;
            SessionYawDegrees = 0f;
            CorrectionNote = null;
            Log($"bound anchor {handle.Id} tracked={handle.IsTracked}");
            PlacementChanged?.Invoke();
        }

        private void Detach()
        {
            if (Anchor == null) return;
            Log($"released anchor {Anchor.Id} (not erased)");
            Anchor = null;
            PlacementChanged?.Invoke();
        }

        /// <summary>How far a touch lands from where the player sees the key:
        /// the calibration bias, used only once the tip is measured, exactly
        /// as a fresh calibration uses it. Zero otherwise.</summary>
        private Vector3 TouchBiasMm()
        {
            PianoProfileStore store = _serializer.Load().Store;
            if (store == null) return Vector3.zero;
            if (TouchesByHand) return HandBiasMm(store);
            return store.hasTipOffset ? ControllerBiasMm(store) : Vector3.zero;
        }

        /// <summary>The store as it is on disk right now, for a
        /// read-modify-write. Null (with a reason) only when the file belongs
        /// to a newer build.</summary>
        private PianoProfileStore LoadForWrite(out string error)
        {
            error = null;
            ProfileLoadResult r = _serializer.Load();
            if (r.Status == ProfileLoadStatus.FutureVersion)
            {
                error = r.Reason;
                return null;
            }
            return r.Store ?? new PianoProfileStore();
        }

        private static string Mm(Vector3 v) => $"({v.x:+0.0;-0.0;0}, {v.y:+0.0;-0.0;0}, {v.z:+0.0;-0.0;0}) mm";

        private static void Log(string message) => Debug.Log("[AnchorFlow] " + message);
    }
}
