using System.Collections.Generic;
using NUnit.Framework;
using PianoGlass.Scoring;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>In a study session the results card never offers what the
    /// study has set (#47): the tempo, the hand and the song. Loops and
    /// "Play in time" are part of Full Feedback, so they stay.</summary>
    public class StudySuggestionTests
    {
        private static List<BarGroup> Bars(double accuracy = 98.0)
        {
            var bars = new List<BarStats>();
            for (int i = 1; i <= 8; i++) bars.Add(new BarStats { bar = i, accuracy = accuracy, notes = 4 });
            return BarGrouping.Build(bars);
        }

        private static Suggestion Locked(double accuracy, int tempo, string hand = AttemptHands.Right, List<BarGroup> groups = null,
                                         string mode = null, HandResult[] hands = null) =>
            SuggestionPicker.Pick(accuracy, tempo, hand, groups ?? Bars(), false, true, mode, hands, studyLocked: true);

        [Test]
        public void NoFasterTempo()
        {
            Assert.AreEqual(SuggestionRule.FasterTempo,
                            SuggestionPicker.Pick(91, 75, AttemptHands.Right, Bars(), false, true).Rule, "unlocked, for contrast");
            Suggestion s = Locked(91, 75);
            Assert.AreNotEqual(SuggestionAction.TryTempo, s.Action);
            Assert.AreEqual(SuggestionRule.NextRank, s.Rule);
        }

        [Test]
        public void NoOtherHandAndNoNextSong()
        {
            Suggestion s = Locked(100, 75);
            Assert.AreEqual(SuggestionRule.Mastered, s.Rule);
            Assert.AreEqual(SuggestionAction.None, s.Action);
            Assert.IsNull(s.ButtonText);
        }

        [Test]
        public void NoWeakHandAlone()
        {
            var hands = new[]
            {
                new HandResult { Hand = AttemptHands.Left, Notes = 10, Missed = 5, Wrong = 2, Accuracy = 30 },
                new HandResult { Hand = AttemptHands.Right, Notes = 30, Missed = 0, Wrong = 0, Accuracy = 100 },
            };
            Assert.AreEqual(SuggestionRule.WeakHand,
                            SuggestionPicker.Pick(80, 75, "both", Bars(), false, true, null, hands).Rule, "unlocked, for contrast");
            Assert.AreNotEqual(SuggestionAction.SwitchHand, Locked(80, 75, "both", hands: hands).Action);
        }

        [Test]
        public void LoopsAndPlayingInTimeStay()
        {
            var bars = new List<BarStats>();
            for (int i = 1; i <= 8; i++) bars.Add(new BarStats { bar = i, accuracy = i == 3 ? 50 : 98, notes = 4 });
            List<BarGroup> weak = BarGrouping.Build(bars);
            Assert.AreEqual(SuggestionAction.LoopBars, Locked(80, 75, groups: weak).Action);
            Assert.AreEqual(SuggestionAction.PlayInTime, Locked(95, 75, mode: AttemptRecord.Wait).Action);
        }
    }
}
