using System;
using UnityEngine;
using PianoGlass.Piano;

namespace PianoGlass.Study
{
    /// <summary>
    /// Ryan's study controls on the left controller (#47), in every build,
    /// release included. Participants play with their hands and never hold a
    /// controller, so nobody else can press these.
    ///
    ///   left grip + X, held ½ s        next step (start the next run)
    ///   left grip + X, held 3 s        end practice early (only in practice)
    ///   left grip + Y, held ½ s        redo this step
    ///   left grip + stick click, ½ s   open or close the study panel
    ///
    /// Each press buzzes once when it works, twice when it can't be done now.
    /// The half second is there because picking a controller up while the
    /// headset tracks hands switches it over to the controllers first, and a
    /// grip brushed on the way must not count.
    ///
    /// While a session runs and the left grip is held, the left controller's
    /// other jobs (X key display, Y restart, the trigger's recalibrate, the
    /// stick's nudge and its passthrough click, the menu button) step aside:
    /// see <see cref="GripHeld"/>. The development checklist's grip combos
    /// are off during a session.
    /// </summary>
    public sealed class StudyControls
    {
        public const float HoldSeconds = 0.5f, LongHoldSeconds = 3f;
        private const float GripThreshold = 0.5f;

        public event Action NextPressed, RedoPressed, PanelPressed;
        /// <summary>X still held at 3 s after a refused Next.</summary>
        public event Action NextHeldLong;

        private float _xSince = -1f, _ySince = -1f, _stickSince = -1f;
        private bool _xFired, _xLongFired, _yFired, _stickFired;
        private float _buzzUntil;
        private int _buzzesLeft;
        private float _buzzGapUntil;

        /// <summary>A session runs and the left grip is held: the left
        /// controller's buttons are the study's right now. Everything else
        /// that reads them checks this first.</summary>
        public static bool GripHeld =>
            StudyMode.Active && !ControllerInput.Ignored &&
            OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.LTouch) >= GripThreshold;

        /// <summary>The left grip is held, session or not: the study panel
        /// opens with it and the stick, so the stick's passthrough click waits.</summary>
        public static bool LeftGripDown => GripHeldAlways;

        /// <summary>The panel opens with this even before a session starts.</summary>
        private static bool GripHeldAlways =>
            !ControllerInput.Ignored &&
            OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, OVRInput.Controller.LTouch) >= GripThreshold;

        /// <summary>Called every frame by StudySession.</summary>
        public void Update(bool sessionRunning, bool longHoldWanted)
        {
            float now = Time.unscaledTime;
            UpdateBuzz(now);
            bool grip = GripHeldAlways;

            bool x = grip && OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LTouch);
            bool y = grip && OVRInput.Get(OVRInput.Button.Two, OVRInput.Controller.LTouch);
            bool stick = grip && OVRInput.Get(OVRInput.Button.PrimaryThumbstick, OVRInput.Controller.LTouch);

            if (Held(x, ref _xSince, ref _xFired, now, HoldSeconds) && sessionRunning) NextPressed?.Invoke();
            if (!x) _xLongFired = false;
            else if (sessionRunning && longHoldWanted && !_xLongFired && _xSince >= 0f && now - _xSince >= LongHoldSeconds)
            {
                _xLongFired = true;
                NextHeldLong?.Invoke();
            }
            if (Held(y, ref _ySince, ref _yFired, now, HoldSeconds) && sessionRunning) RedoPressed?.Invoke();
            if (Held(stick, ref _stickSince, ref _stickFired, now, HoldSeconds)) PanelPressed?.Invoke();
        }

        /// <summary>True once, when <paramref name="down"/> has been held long enough.</summary>
        private static bool Held(bool down, ref float since, ref bool fired, float now, float seconds)
        {
            if (!down)
            {
                since = -1f;
                fired = false;
                return false;
            }
            if (since < 0f) since = now;
            if (fired || now - since < seconds) return false;
            fired = true;
            return true;
        }

        // ---- Buzzes ------------------------------------------------------

        /// <summary>One short buzz: done.</summary>
        public void Ok() => Buzz(1);

        /// <summary>Two short buzzes: not now.</summary>
        public void No() => Buzz(2);

        private void Buzz(int count)
        {
            _buzzesLeft = count;
            _buzzGapUntil = 0f;
            _buzzUntil = 0f;
        }

        private void UpdateBuzz(float now)
        {
            const float on = 0.12f, gap = 0.1f;
            if (_buzzUntil > 0f && now >= _buzzUntil)
            {
                OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
                _buzzUntil = 0f;
                _buzzGapUntil = now + gap;
            }
            if (_buzzesLeft > 0 && _buzzUntil <= 0f && now >= _buzzGapUntil)
            {
                OVRInput.SetControllerVibration(0.5f, 0.8f, OVRInput.Controller.LTouch);
                _buzzUntil = now + on;
                _buzzesLeft--;
            }
        }

        /// <summary>A Middle C touch was measured: a buzz on the right controller.</summary>
        public static void TouchBuzz()
        {
            OVRInput.SetControllerVibration(0.5f, 0.6f, OVRInput.Controller.RTouch);
        }

        public static void StopTouchBuzz() => OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
    }
}
