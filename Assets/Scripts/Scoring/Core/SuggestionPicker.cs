using System.Collections.Generic;

namespace PianoGlass.Scoring
{
    public enum SuggestionRule { WeakBars, PlayInTime, FasterTempo, NextRank, AwayFromPerfect, OtherHand, Mastered, WeakHand }
    public enum SuggestionAction { None, LoopBars, TryTempo, SwitchHand, NextSong, PlayInTime }

    /// <summary>The one message of the suggestion row and its optional button.</summary>
    public sealed class Suggestion
    {
        public SuggestionRule Rule;
        public string Message;
        public SuggestionAction Action = SuggestionAction.None;
        /// <summary>Null when there is no button.</summary>
        public string ButtonText;
        public int FromBar = -1, ToBar = -1;
        public int TargetTempoPercent = -1;
        public string TargetHand;
    }

    /// <summary>
    /// Always exactly one suggestion: the first rule that applies. Rules read
    /// exact accuracy; only the wording uses the rounded-down display value.
    /// "100% tempo" means 100 or faster, since tempo goes up to 200%: a
    /// perfect run at 120% has nothing faster left to suggest.
    /// </summary>
    public static class SuggestionPicker
    {
        public const int FullTempoPercent = 100;
        public const double WeakBarBelow = 75.0;
        public const double FasterTempoFrom = 90.0;
        public const int TempoStepPercent = 5;

        /// <param name="otherHandPerfect">The other hand has 100% at 100%
        /// tempo on this song. Ignored for a both-hands attempt, which has no
        /// other hand: its perfect run goes straight to "mastered".</param>
        /// <param name="hasNextSong">There is a next song to offer. False
        /// until a song list exists: "mastered" then has no button.</param>
        /// <param name="mode">"wait" has no timing or tempo to improve, so a
        /// good run points at playing it in time instead.</param>
        /// <param name="hands">A both-hands attempt's split (HandSplit), or
        /// null. A clearly weaker hand comes first, before any bar: when one
        /// hand trips all through the song, playing it alone helps more than
        /// looping one bar with both (#6).</param>
        /// <param name="studyLocked">A study session (#47): the tempo, the hand
        /// and the song are set for the study, so nothing that changes them is
        /// offered. Loops and playing in time still are.</param>
        public static Suggestion Pick(double accuracy, int tempoPercent, string hand,
                                      IReadOnlyList<BarGroup> groups, bool otherHandPerfect, bool hasNextSong,
                                      string mode = null, HandResult[] hands = null, bool studyLocked = false)
        {
            HandResult weakHand = studyLocked ? null : HandSplit.Weaker(hands);
            if (weakHand != null)
            {
                int all = hands[0].Mistakes + hands[1].Mistakes;
                string name = AttemptHands.Label(weakHand.Hand);
                return new Suggestion
                {
                    Rule = SuggestionRule.WeakHand,
                    // Short: it shares the row with the button.
                    Message = weakHand.Mistakes == all
                        ? $"{name}: all {all} mistakes"
                        : $"{name}: {weakHand.Mistakes} of {all} mistakes",
                    Action = SuggestionAction.SwitchHand,
                    ButtonText = $"{name} alone",
                    TargetHand = weakHand.Hand,
                };
            }

            // a. A weak bar. The weakest group, the one the strip outlines.
            BarGroup weakest = null;
            if (groups != null)
                foreach (BarGroup g in groups)
                    if (g.IsWeakest) weakest = g;
            if (weakest != null && weakest.WorstAccuracy < WeakBarBelow)
            {
                // One bar in the pill: that bar, and a neighbour only if it was
                // weak too. The message still names the bar that needs the work.
                (int from, int to) = weakest.Size == 1
                    ? BarGrouping.AroundWeakBar(groups, weakest.FirstBar)
                    : BarGrouping.LoopRange(weakest);
                bool single = from == to;
                return new Suggestion
                {
                    Rule = SuggestionRule.WeakBars,
                    Message = weakest.Size == 1
                        ? $"Bar {weakest.FirstBar} needs work"
                        : $"Bars {from}–{to} need work",
                    Action = SuggestionAction.LoopBars,
                    ButtonText = single ? $"Loop bar {from}" : $"Loop bars {from}–{to}",
                    FromBar = from,
                    ToBar = to,
                };
            }

            // Wait mode, the notes learned: the next step is playing in time.
            if (mode == AttemptRecord.Wait && accuracy >= FasterTempoFrom)
                return new Suggestion
                {
                    Rule = SuggestionRule.PlayInTime,
                    // Was "Hold A0, press D1": the piano shortcuts are gone (#41).
                    Message = "Ready to play in time?",
                    Action = SuggestionAction.PlayInTime,
                    ButtonText = "Play in time",
                };

            // b. Ready to go faster.
            if (!studyLocked && accuracy >= FasterTempoFrom && tempoPercent < FullTempoPercent)
            {
                int target = System.Math.Min(tempoPercent + TempoStepPercent, FullTempoPercent);
                return new Suggestion
                {
                    Rule = SuggestionRule.FasterTempo,
                    Message = "Ready for a faster tempo?",
                    Action = SuggestionAction.TryTempo,
                    ButtonText = $"Try {target}% tempo",
                    TargetTempoPercent = target,
                };
            }

            // c. The next rank, or how close to perfect.
            string rank = ResultRank.For(accuracy);
            if (ResultRank.TryNext(rank, out string next, out double threshold))
                return new Suggestion
                {
                    Rule = SuggestionRule.NextRank,
                    Message = $"Next rank: {next} at {threshold:0}%",
                };
            if (accuracy < 100.0)
                return new Suggestion
                {
                    Rule = SuggestionRule.AwayFromPerfect,
                    Message = $"{100 - ResultRank.DisplayPercent(accuracy)}% away from perfect",
                };

            // d. Perfect at full speed, with another hand still to do.
            string other = studyLocked ? null : AttemptHands.Other(hand);
            if (other != null && !otherHandPerfect)
                return new Suggestion
                {
                    Rule = SuggestionRule.OtherHand,
                    Message = $"Perfect! Now try your {other} hand",
                    Action = SuggestionAction.SwitchHand,
                    ButtonText = $"Switch to {other} hand",
                    TargetHand = other,
                };

            // e. Nothing left on this song.
            return new Suggestion
            {
                Rule = SuggestionRule.Mastered,
                Message = "You've mastered this song ★",
                Action = hasNextSong && !studyLocked ? SuggestionAction.NextSong : SuggestionAction.None,
                ButtonText = hasNextSong && !studyLocked ? "Next song" : null,
            };
        }
    }

    /// <summary>The attempt file's hand values.</summary>
    public static class AttemptHands
    {
        public const string Left = "left", Right = "right";

        /// <summary>What an attempt file calls the hand practiced.</summary>
        public static string For(PianoGlass.Song.PracticeHand hand) =>
            hand == PianoGlass.Song.PracticeHand.Left ? Left
            : hand == PianoGlass.Song.PracticeHand.Right ? Right
            : AttemptRecord.BothHands;

        /// <summary>The other way round: back from a file's hand value.</summary>
        public static PianoGlass.Song.PracticeHand ToPractice(string hand) =>
            hand == Left ? PianoGlass.Song.PracticeHand.Left
            : hand == Right ? PianoGlass.Song.PracticeHand.Right
            : PianoGlass.Song.PracticeHand.All;

        /// <summary>"left" and "right" swap; null for "both" or anything else.</summary>
        public static string Other(string hand) => hand == Left ? Right : hand == Right ? Left : null;

        public static string Label(string hand) =>
            hand == Left ? "Left hand" : hand == Right ? "Right hand" : "Both hands";
    }
}
