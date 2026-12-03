using System;
using System.Globalization;

namespace PianoGlass.Scoring
{
    /// <summary>One cell of a row of numbers: a value over a label.</summary>
    public struct ResultCell
    {
        public string Value, Label;
        public ResultCell(string value, string label) { Value = value; Label = label; }
    }

    /// <summary>
    /// The words on the results card and its More info panel (overhaul
    /// pictures 03 and 04, approved 2026-12-02). Pure, so the tests can
    /// reach it; ResultsCardView only places them.
    /// </summary>
    public static class ResultsCardText
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        /// <summary>Always the same three cells in the same places. Wait mode
        /// can't miss a note, so missed shows a dash.</summary>
        public static ResultCell[] Stats(ResultsSummary s) => new[]
        {
            new ResultCell(s.WrongNotes.ToString(En), "wrong notes"),
            new ResultCell(s.IsWaitMode ? "–" : s.Miss.ToString(En), "missed notes"),
            new ResultCell(s.BestStreak.ToString(En), "best combo"),
        };

        /// <summary>Under the big %: each hand on a both-hands attempt, in its
        /// note colour ("left 82%   ·   right 91%"), else just "accuracy".</summary>
        public static string HeroLine(ResultsSummary s, string leftHex, string rightHex)
        {
            if (s.Hands == null) return "accuracy";
            return $"<color=#{leftHex}>left</color> {s.LeftHandText}   ·   <color=#{rightHex}>right</color> {s.RightHandText}";
        }

        /// <summary>More info's note counts. Wait mode only knows right and wrong.</summary>
        public static ResultCell[] Notes(ResultsSummary s) => s.IsWaitMode
            ? new[] { new ResultCell(s.Correct.ToString(En), "Correct"), new ResultCell(s.WrongNotes.ToString(En), "Wrong") }
            : new[]
            {
                new ResultCell(s.Perfect.ToString(En), "Perfect"), new ResultCell(s.Great.ToString(En), "Great"),
                new ResultCell(s.Good.ToString(En), "Good"), new ResultCell(s.Miss.ToString(En), "Miss"),
            };

        public static string NoteTotal(int notes) => notes == 1 ? "1 note" : $"{notes} notes";

        /// <summary>Under a bar pill. Past 10 pills there is no room for the % sign.</summary>
        public static string BarPercent(double accuracy, int pills) =>
            pills > 10 ? ResultRank.DisplayPercent(accuracy).ToString(En) : $"{ResultRank.DisplayPercent(accuracy)}%";

        /// <summary>"avg <b>37 ms late</b>": the number bold, the label not.</summary>
        public static string Average(ResultsSummary s)
        {
            string text = s.AverageTimingText ?? "";
            return text.StartsWith("avg ", StringComparison.Ordinal) ? $"avg <b>{text.Substring(4)}</b>" : text;
        }
    }
}
