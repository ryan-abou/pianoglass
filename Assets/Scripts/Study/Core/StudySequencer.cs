using System;
using System.Collections.Generic;
using PianoGlass.Song;

namespace PianoGlass.Study
{
    /// <summary>Where a session is. Each block goes Check, Baseline,
    /// Practice, Final1, Final2, BlockDone; then the next block, then Done.</summary>
    public enum StudyStep { NotStarted, Check, Baseline, Practice, Final1, Final2, BlockDone, Done }

    /// <summary>What a run was for, as the data files say it.</summary>
    public enum StudyRunType { None, Baseline, Placement, Practice, Final }

    /// <summary>What the Unity side has to do after a press or an event.</summary>
    public enum StudyCommand
    {
        None,
        /// <summary>Not now: buzz twice so Ryan knows the press did nothing.</summary>
        Refused,
        /// <summary>A new block: load its passage, reset the settings, Middle C check.</summary>
        PrepareBlock,
        /// <summary>A test run from the top: 75%, no wait mode, no loop, no feedback.</summary>
        StartRun,
        /// <summary>Practice begins: the passage stopped at the top, the player's to start.</summary>
        OpenPractice,
        /// <summary>Stop the song where it is (practice is over, or the block is done).</summary>
        StopClock,
    }

    /// <summary>
    /// The usability study's steps (#47), driven by Ryan's left-controller
    /// presses and by runs ending. Pure: time comes in as seconds from any
    /// clock that only goes forward, so it is tested without a headset.
    ///
    /// A test run (baseline, finals) starts only when Ryan presses Next, and
    /// the next step waits until it has finished. Redo starts the same run
    /// again. Practice is 10 minutes from when Ryan opens it; when the time
    /// runs out the run in progress (paused part-way included) finishes and
    /// counts, then the song stops. Right after block 1's baseline, Ryan may
    /// move a player to both hands: the baseline is run again with both, and
    /// the right-hand one is kept as "placement". The choice holds for the
    /// rest of the session.
    /// </summary>
    public sealed class StudySequencer
    {
        private readonly IReadOnlyList<StudyBlock> _blocks;

        public int Code { get; }
        public string CodeText => StudyPlan.Code(Code);
        public PracticeHand Hands { get; private set; }
        /// <summary>0 or 1.</summary>
        public int Block { get; private set; }
        public StudyStep Step { get; private set; } = StudyStep.NotStarted;
        public StudyBlock Current => _blocks[Block];

        /// <summary>A test step's run has been started and has not finished.</summary>
        public bool RunRunning { get; private set; }
        /// <summary>A test step's run finished (completed).</summary>
        public bool RunDone { get; private set; }
        /// <summary>How many times this test step's run has been started (redos add one).</summary>
        public int Tries { get; private set; }

        public double PracticeStartedAt { get; private set; } = double.NaN;
        /// <summary>The 10 minutes are up; a run may still be finishing.</summary>
        public bool TimeUp { get; private set; }
        /// <summary>Practice has ended: nothing more can be played until the finals.</summary>
        public bool PracticeOver { get; private set; }
        /// <summary>Ryan ended practice before the time was up (a long hold).</summary>
        public bool EndedEarly { get; private set; }
        /// <summary>Practice attempts that have ended so far this block.</summary>
        public int PracticeRuns { get; private set; }

        /// <summary>Middle C touches so far this block.</summary>
        public int Touches { get; private set; }
        /// <summary>Which set of touches this is (a redo starts another).</summary>
        public int TouchSet { get; private set; } = 1;

        /// <summary>The right-hand baseline became a placement run (hands switched).</summary>
        public bool SwitchedHands { get; private set; }

        public StudySequencer(int code, PracticeHand hands)
        {
            _blocks = StudyPlan.BlocksFor(code);
            Code = code;
            Hands = hands == PracticeHand.Both ? PracticeHand.Both : PracticeHand.Right;
        }

        public bool Started => Step != StudyStep.NotStarted;
        public bool IsTestStep => Step == StudyStep.Baseline || Step == StudyStep.Final1 || Step == StudyStep.Final2;

        // ---- What the app allows right now ----------------------------------

        /// <summary>Nothing reacts to the playing: Display-Only always, and
        /// every step but practice in both versions (the baseline and finals
        /// are measured the same way in both).</summary>
        public bool FeedbackOff => Started && (Current.Condition == StudyCondition.Display || Step != StudyStep.Practice);

        /// <summary>The player can't start, stop or restart anything: Ryan runs
        /// every step but practice, and practice once it is over.</summary>
        public bool PlayerLocked => Started && (Step != StudyStep.Practice || PracticeOver);

        /// <summary>Wait mode and loops: Full Feedback practice only.</summary>
        public bool FeedbackToolsAllowed =>
            Started && Step == StudyStep.Practice && !PracticeOver && Current.Condition == StudyCondition.Full;

        public double PracticeElapsed(double now) =>
            Step == StudyStep.Practice && !double.IsNaN(PracticeStartedAt) ? now - PracticeStartedAt : 0.0;

        // ---- Ryan's presses -------------------------------------------------

        /// <summary>The session begins with a block's Middle C check: block 1,
        /// or block 2 (<paramref name="firstBlock"/> = 1) when a session was
        /// stopped part-way through block 2 and started again.</summary>
        public StudyCommand Start(int firstBlock = 0)
        {
            if (Started || firstBlock < 0 || firstBlock >= StudyPlan.Blocks) return StudyCommand.Refused;
            Block = firstBlock;
            EnterCheck();
            return StudyCommand.PrepareBlock;
        }

        /// <summary>Next step. <paramref name="longHold"/> (3 s) ends practice
        /// early, for a stop or a dry run; a short press can't.</summary>
        public StudyCommand Next(double now, bool longHold = false)
        {
            switch (Step)
            {
                case StudyStep.NotStarted:
                    return Start();
                case StudyStep.Check:
                    Step = StudyStep.Baseline;
                    return BeginRun(first: true);
                case StudyStep.Baseline:
                    if (!RunDone) return StudyCommand.Refused;
                    Step = StudyStep.Practice;
                    PracticeStartedAt = now;
                    TimeUp = PracticeOver = EndedEarly = false;
                    PracticeRuns = 0;
                    return StudyCommand.OpenPractice;
                case StudyStep.Practice:
                    if (PracticeOver)
                    {
                        Step = StudyStep.Final1;
                        return BeginRun(first: true);
                    }
                    if (!longHold) return StudyCommand.Refused;
                    TimeUp = PracticeOver = EndedEarly = true;
                    return StudyCommand.StopClock;
                case StudyStep.Final1:
                    if (!RunDone) return StudyCommand.Refused;
                    Step = StudyStep.Final2;
                    return BeginRun(first: true);
                case StudyStep.Final2:
                    if (!RunDone) return StudyCommand.Refused;
                    Step = StudyStep.BlockDone;
                    return StudyCommand.StopClock;
                case StudyStep.BlockDone:
                    if (Block + 1 >= StudyPlan.Blocks)
                    {
                        Step = StudyStep.Done;
                        return StudyCommand.None;
                    }
                    Block++;
                    EnterCheck();
                    return StudyCommand.PrepareBlock;
                default:
                    return StudyCommand.Refused;
            }
        }

        /// <summary>Do this step again: the Middle C touches, or a test run.</summary>
        public StudyCommand Redo()
        {
            if (Step == StudyStep.Check)
            {
                Touches = 0;
                TouchSet++;
                return StudyCommand.None;
            }
            if (!IsTestStep) return StudyCommand.Refused;
            return BeginRun(first: false);
        }

        /// <summary>Block 1's baseline was too easy: both hands from now on,
        /// and the baseline again. Only once, and only there.</summary>
        public StudyCommand SwitchToBothHands()
        {
            if (!CanSwitchHands) return StudyCommand.Refused;
            Hands = PracticeHand.Both;
            SwitchedHands = true;
            return BeginRun(first: true);
        }

        public bool CanSwitchHands => Block == 0 && Step == StudyStep.Baseline && Hands == PracticeHand.Right;

        /// <summary>A Middle C touch was measured. False outside the check.</summary>
        public bool Touch()
        {
            if (Step != StudyStep.Check) return false;
            Touches++;
            return true;
        }

        // ---- Events ---------------------------------------------------------

        /// <summary>What an attempt starting now is for. Read when it starts:
        /// an attempt only ends after the step may have moved on.</summary>
        public (StudyRunType type, int runNo) Tag()
        {
            switch (Step)
            {
                case StudyStep.Baseline: return (StudyRunType.Baseline, 1);
                case StudyStep.Final1: return (StudyRunType.Final, 1);
                case StudyStep.Final2: return (StudyRunType.Final, 2);
                case StudyStep.Practice: return PracticeOver ? (StudyRunType.None, 0) : (StudyRunType.Practice, PracticeRuns + 1);
                default: return (StudyRunType.None, 0);
            }
        }

        /// <summary>An attempt ended. <paramref name="type"/> is its Tag() from
        /// when it started.</summary>
        public StudyCommand RunEnded(StudyRunType type, bool completed)
        {
            if (type == StudyRunType.Practice && Step == StudyStep.Practice)
            {
                PracticeRuns++;
                if (TimeUp && !PracticeOver)
                {
                    PracticeOver = true;
                    return StudyCommand.StopClock;
                }
                return StudyCommand.None;
            }
            if (IsTestStep && RunRunning && completed && type != StudyRunType.Practice && type != StudyRunType.None)
            {
                RunRunning = false;
                RunDone = true;
            }
            return StudyCommand.None;
        }

        /// <summary>Every frame. <paramref name="runUnderWay"/>: a song is
        /// playing, counting in, or paused part-way.</summary>
        public StudyCommand Tick(double now, bool runUnderWay)
        {
            if (Step != StudyStep.Practice || PracticeOver) return StudyCommand.None;
            if (!TimeUp && PracticeElapsed(now) >= StudyPlan.PracticeSeconds) TimeUp = true;
            if (TimeUp && !runUnderWay)
            {
                PracticeOver = true;
                return StudyCommand.StopClock;
            }
            return StudyCommand.None;
        }

        // ---- Words ----------------------------------------------------------

        /// <summary>The line the player sees above the keys, or null. Short and
        /// the same for everyone: it never says how they did.</summary>
        public string Banner()
        {
            switch (Step)
            {
                case StudyStep.Check: return "Checking that the keys line up";
                case StudyStep.Baseline:
                case StudyStep.Final1:
                case StudyStep.Final2:
                    return RunDone ? "Run done" : null;
                case StudyStep.Practice:
                    if (PracticeOver) return "Practice time is up";
                    if (TimeUp) return "Time's up: finish this run";
                    return null;
                case StudyStep.BlockDone: return "This part is done";
                case StudyStep.Done: return "All done. Thank you!";
                default: return null;
            }
        }

        /// <summary>Where the session is, for Ryan: "P3 · Block 1 · Full Feedback,
        /// Ode to Joy · Practice 4:12".</summary>
        public string Status(double now)
        {
            if (!Started) return $"{CodeText} · not started";
            string where = $"{CodeText} · Block {Block + 1} · {Current}";
            return $"{where} · {StepText(now)}";
        }

        public string StepText(double now)
        {
            switch (Step)
            {
                case StudyStep.Check: return $"Middle C check {Touches} of {StudyPlan.CheckTouches}";
                case StudyStep.Baseline: return RunText("Baseline");
                case StudyStep.Final1: return RunText("Final run 1");
                case StudyStep.Final2: return RunText("Final run 2");
                case StudyStep.Practice:
                    if (PracticeOver) return EndedEarly ? "Practice ended early" : "Practice over";
                    double left = Math.Max(0.0, StudyPlan.PracticeSeconds - PracticeElapsed(now));
                    return TimeUp ? "Practice: time up, run finishing" : $"Practice {(int)(left / 60)}:{(int)(left % 60):00} left";
                case StudyStep.BlockDone: return "Block done";
                case StudyStep.Done: return "Session done";
                default: return "";
            }
        }

        private string RunText(string name) =>
            $"{name}{(Tries > 1 ? $" (try {Tries})" : "")}: {(RunDone ? "done" : RunRunning ? "playing" : "ready")}";

        private void EnterCheck()
        {
            Step = StudyStep.Check;
            Touches = 0;
            TouchSet = 1;
            RunRunning = RunDone = false;
            Tries = 0;
            PracticeStartedAt = double.NaN;
            TimeUp = PracticeOver = EndedEarly = false;
            PracticeRuns = 0;
        }

        private StudyCommand BeginRun(bool first)
        {
            Tries = first ? 1 : Tries + 1;
            RunRunning = true;
            RunDone = false;
            return StudyCommand.StartRun;
        }
    }
}
