using NUnit.Framework;
using PianoGlass.Song;
using PianoGlass.Study;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The study's steps (#47): what each press does, and what the
    /// player may touch at each step.</summary>
    public class StudySequencerTests
    {
        private const double Practice = StudyPlan.PracticeSeconds;

        private static StudySequencer Started(int code = 1, PracticeHand hands = PracticeHand.Right)
        {
            var s = new StudySequencer(code, hands);
            Assert.AreEqual(StudyCommand.PrepareBlock, s.Start());
            return s;
        }

        /// <summary>Plays one test run to the end, as ScoreKeeper would report it.</summary>
        private static void Finish(StudySequencer s)
        {
            (StudyRunType type, _) = s.Tag();
            s.RunEnded(type, completed: true);
        }

        /// <summary>From the Middle C check to the end of practice, at t = 0.</summary>
        private static StudySequencer AtPractice(int code = 1)
        {
            StudySequencer s = Started(code);
            Assert.AreEqual(StudyCommand.StartRun, s.Next(0));
            Finish(s);
            Assert.AreEqual(StudyCommand.OpenPractice, s.Next(0));
            return s;
        }

        [Test]
        public void AStoppedSessionCanStartAgainAtBlockTwo()
        {
            var s = new StudySequencer(3, PracticeHand.Right);
            Assert.AreEqual(StudyCommand.PrepareBlock, s.Start(firstBlock: 1));
            Assert.AreEqual(1, s.Block);
            Assert.AreEqual(StudyStep.Check, s.Step);
            Assert.AreEqual(StudyPlan.BlocksFor(3)[1].Song, s.Current.Song, "block 2's song, not block 1's again");
            Assert.IsFalse(s.CanSwitchHands, "the hands were settled in block 1");
            Assert.AreEqual(StudyCommand.Refused, new StudySequencer(3, PracticeHand.Right).Start(2));
        }

        [Test]
        public void AWholeSessionIsTwoBlocksOfOneBaselinePracticeAndTwoFinals()
        {
            StudySequencer s = Started(2);
            double t = 0;
            for (int block = 0; block < 2; block++)
            {
                Assert.AreEqual(StudyStep.Check, s.Step);
                Assert.AreEqual(block, s.Block);
                int baselines = 0, finals = 0;

                Assert.AreEqual(StudyCommand.StartRun, s.Next(t));
                Assert.AreEqual((StudyRunType.Baseline, 1), s.Tag());
                baselines++;
                Finish(s);

                Assert.AreEqual(StudyCommand.OpenPractice, s.Next(t));
                Assert.AreEqual(StudyCommand.StopClock, s.Tick(t + Practice, runUnderWay: false));

                Assert.AreEqual(StudyCommand.StartRun, s.Next(t));
                Assert.AreEqual((StudyRunType.Final, 1), s.Tag());
                finals++;
                Finish(s);
                Assert.AreEqual(StudyCommand.StartRun, s.Next(t));
                Assert.AreEqual((StudyRunType.Final, 2), s.Tag());
                finals++;
                Finish(s);

                Assert.AreEqual(StudyCommand.StopClock, s.Next(t));
                Assert.AreEqual(StudyStep.BlockDone, s.Step);
                Assert.AreEqual(1, baselines);
                Assert.AreEqual(StudyPlan.FinalRuns, finals);

                StudyCommand next = s.Next(t);
                Assert.AreEqual(block == 0 ? StudyCommand.PrepareBlock : StudyCommand.None, next);
                t += 1000;
            }
            Assert.AreEqual(StudyStep.Done, s.Step);
            Assert.AreEqual(StudyCommand.Refused, s.Next(t));
        }

        [Test]
        public void NextWaitsForATestRunToFinish()
        {
            StudySequencer s = Started();
            s.Next(0);
            Assert.AreEqual(StudyCommand.Refused, s.Next(1), "baseline still playing");
            s.RunEnded(StudyRunType.Baseline, completed: false);
            Assert.AreEqual(StudyCommand.Refused, s.Next(2), "an abandoned run is not a finished one");
            Finish(s);
            Assert.AreEqual(StudyCommand.OpenPractice, s.Next(3));
        }

        [Test]
        public void RedoStartsTheSameRunAgainAndCountsTheTry()
        {
            StudySequencer s = Started();
            s.Next(0);
            Finish(s);
            Assert.IsTrue(s.RunDone);
            Assert.AreEqual(StudyCommand.StartRun, s.Redo());
            Assert.IsFalse(s.RunDone);
            Assert.AreEqual(2, s.Tries);
            Assert.AreEqual((StudyRunType.Baseline, 1), s.Tag(), "still the one baseline");
        }

        [Test]
        public void RedoInTheCheckStartsTheTouchesAgain()
        {
            StudySequencer s = Started();
            Assert.IsTrue(s.Touch());
            Assert.IsTrue(s.Touch());
            Assert.AreEqual(StudyCommand.None, s.Redo());
            Assert.AreEqual(0, s.Touches);
            Assert.AreEqual(2, s.TouchSet);
            s.Next(0);
            Assert.IsFalse(s.Touch(), "touches only count in the check");
        }

        [Test]
        public void PracticeRefusesAShortNextUntilTheTimeIsUp()
        {
            StudySequencer s = AtPractice();
            Assert.AreEqual(StudyCommand.Refused, s.Next(Practice - 1));
            Assert.IsFalse(s.PlayerLocked);
        }

        [Test]
        public void ALongHoldEndsPracticeEarly()
        {
            StudySequencer s = AtPractice();
            Assert.AreEqual(StudyCommand.StopClock, s.Next(30, longHold: true));
            Assert.IsTrue(s.PracticeOver);
            Assert.IsTrue(s.EndedEarly);
            Assert.AreEqual(StudyCommand.StartRun, s.Next(31));
            Assert.AreEqual(StudyStep.Final1, s.Step);
        }

        [Test]
        public void WhenTimeRunsOutMidRunThatRunFinishesAndCounts()
        {
            StudySequencer s = AtPractice();
            Assert.AreEqual((StudyRunType.Practice, 1), s.Tag());
            Assert.AreEqual(StudyCommand.None, s.Tick(Practice + 0.1, runUnderWay: true));
            Assert.IsTrue(s.TimeUp);
            Assert.IsFalse(s.PracticeOver, "the run in progress goes on");
            Assert.IsFalse(s.PlayerLocked);
            Assert.AreEqual("Time's up: finish this run", s.Banner());

            Assert.AreEqual(StudyCommand.StopClock, s.RunEnded(StudyRunType.Practice, completed: true));
            Assert.IsTrue(s.PracticeOver);
            Assert.AreEqual(1, s.PracticeRuns, "it counts");
            Assert.IsTrue(s.PlayerLocked);
            Assert.AreEqual((StudyRunType.None, 0), s.Tag(), "nothing after it is practice");
        }

        [Test]
        public void WhenTimeRunsOutBetweenRunsPracticeEndsAtOnce()
        {
            StudySequencer s = AtPractice();
            s.RunEnded(StudyRunType.Practice, completed: true);
            s.RunEnded(StudyRunType.Practice, completed: false);
            Assert.AreEqual(2, s.PracticeRuns);
            Assert.AreEqual(StudyCommand.None, s.Tick(Practice - 0.1, runUnderWay: false));
            Assert.AreEqual(StudyCommand.StopClock, s.Tick(Practice, runUnderWay: false));
            Assert.AreEqual("Practice time is up", s.Banner());
        }

        [Test]
        public void APracticeRunStillEndingAfterTheFinalStartsDoesNotFinishTheFinal()
        {
            StudySequencer s = AtPractice();
            s.Tick(Practice, runUnderWay: false);
            s.Next(Practice + 1);
            Assert.AreEqual(StudyStep.Final1, s.Step);
            s.RunEnded(StudyRunType.Practice, completed: true);
            Assert.IsFalse(s.RunDone);
            Assert.AreEqual(0, s.PracticeRuns, "counted only during practice");
        }

        [Test]
        public void BothHandsAfterTheFirstBaselineRunsItAgainAndHolds()
        {
            StudySequencer s = Started(3, PracticeHand.Right);
            s.Next(0);
            Finish(s);
            Assert.IsTrue(s.CanSwitchHands);
            Assert.AreEqual(StudyCommand.StartRun, s.SwitchToBothHands());
            Assert.AreEqual(PracticeHand.Both, s.Hands);
            Assert.IsTrue(s.SwitchedHands);
            Assert.IsFalse(s.RunDone, "the baseline again, with both hands");
            Assert.AreEqual((StudyRunType.Baseline, 1), s.Tag());
            Assert.AreEqual(StudyCommand.Refused, s.SwitchToBothHands(), "only once");
            Finish(s);
            s.Next(0);
            Assert.IsFalse(s.CanSwitchHands, "not in practice");
        }

        [Test]
        public void HandsCanOnlySwitchInBlockOne()
        {
            StudySequencer s = Started();
            s.Next(0); Finish(s); s.Next(0); s.Tick(Practice, false);
            s.Next(0); Finish(s); s.Next(0); Finish(s); s.Next(0); s.Next(0);
            Assert.AreEqual(1, s.Block);
            s.Next(0);
            Assert.AreEqual(StudyStep.Baseline, s.Step);
            Assert.IsFalse(s.CanSwitchHands);
        }

        [Test]
        public void TestRunsHaveNoFeedbackAndAreLockedInBothVersions()
        {
            foreach (int code in new[] { 1, 2 })
            {
                StudySequencer s = Started(code);
                s.Next(0);
                Assert.IsTrue(s.FeedbackOff, $"P{code} baseline");
                Assert.IsTrue(s.PlayerLocked, $"P{code} baseline");
                Assert.IsFalse(s.FeedbackToolsAllowed, $"P{code} baseline");
            }
        }

        [Test]
        public void FullFeedbackPracticeHasEverythingDisplayOnlyHasNoFeedback()
        {
            StudySequencer full = AtPractice(1);   // P1 block 1: Full
            Assert.AreEqual(StudyCondition.Full, full.Current.Condition);
            Assert.IsFalse(full.FeedbackOff);
            Assert.IsTrue(full.FeedbackToolsAllowed, "wait mode and loops");
            Assert.IsFalse(full.PlayerLocked);

            StudySequencer display = AtPractice(2); // P2 block 1: Display
            Assert.AreEqual(StudyCondition.Display, display.Current.Condition);
            Assert.IsTrue(display.FeedbackOff);
            Assert.IsFalse(display.FeedbackToolsAllowed);
            Assert.IsFalse(display.PlayerLocked, "they still start and stop their own runs");
        }

        [Test]
        public void NothingIsLockedBeforeTheSessionStarts()
        {
            var s = new StudySequencer(1, PracticeHand.Right);
            Assert.IsFalse(s.FeedbackOff);
            Assert.IsFalse(s.PlayerLocked);
            Assert.IsNull(s.Banner());
        }

        [Test]
        public void TheStatusSaysWhereTheSessionIs()
        {
            StudySequencer s = AtPractice(3);
            Assert.AreEqual("P3 · Block 1 · Full Feedback, Minuet in G · Practice 9:00 left", s.Status(60));
        }
    }
}
