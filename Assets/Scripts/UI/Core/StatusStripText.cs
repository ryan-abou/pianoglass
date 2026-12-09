using System.Collections.Generic;
using System.Globalization;

namespace PianoGlass.UI
{
    /// <summary>The keys as calibrated, in the numbers the strip shows.</summary>
    public struct StripKeys
    {
        public int KeyCount;
        public string Lowest, Highest;
        public float KeyWidthMm;
        public float SpanCm, ExpectedSpanCm;
        /// <summary>The key width is near a real piano's.</summary>
        public bool Plausible;
        /// <summary>Along the keys (toward higher notes), up, toward the player.</summary>
        public float NudgeRightMm, NudgeUpMm, NudgeNearerMm;
        /// <summary>Negative is turned left, as Settings' "Turn left" does.</summary>
        public float YawDegrees;
    }

    /// <summary>The game side of the strip while a song plays (overhaul
    /// pictures 01 and 02).</summary>
    public struct StripPlay
    {
        public double Accuracy;
        public int Combo, Score;
        /// <summary>Wait mode: no timing, so no hit words.</summary>
        public bool PitchOnly;
        /// <summary>The last note's rating ("perfect", "miss"...), null before the first.</summary>
        public string Rating, Note;
        public bool Pressed;
        public double ErrorMs;
    }

    /// <summary>One cell of the strip: a big value over a small label.
    /// <see cref="Word"/> is a hit word, drawn smaller than a number.</summary>
    public struct StripCell
    {
        public string Value, Label;
        public bool Word;
    }

    /// <summary>
    /// The words on the status strip (#37), which replaces the old status
    /// panel's test readout for players: setup steps and problems, the keys'
    /// numbers while setting up, and a game-style score while playing. Rich
    /// text for TextMeshPro. Pure and tested; StatusStrip decides when each
    /// part shows.
    /// </summary>
    public static class StatusStripText
    {
        public const float RealKeyWidthMm = 23.5f;

        public const string Green = "#A9C67C", Blue = "#8FC1E8", Yellow = "#E8D48A", Red = "#E5948A";

        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        public static string Colour(string text, string colour) => $"<color={colour}>{text}</color>";

        /// <summary>The keys' numbers in plain words, one line each.</summary>
        public static List<string> Keys(StripKeys k)
        {
            var lines = new List<string>
            {
                $"{k.KeyCount} keys, {k.Lowest} to {k.Highest}",
                Colour(string.Format(En, "Key width {0:0.0} mm", k.KeyWidthMm), k.Plausible ? Green : Red) +
                string.Format(En, "   (a real one is {0:0.0})", RealKeyWidthMm),
                string.Format(En, "Keyboard {0:0.0} cm wide   (a real one is {1:0.0})", k.SpanCm, k.ExpectedSpanCm),
            };
            string moved = Moved(k.NudgeRightMm, k.NudgeUpMm, k.NudgeNearerMm);
            if (moved != null) lines.Add(moved);
            string turned = Turned(k.YawDegrees);
            if (turned != null) lines.Add(turned);
            if (!k.Plausible)
                lines.Add(Colour("Those were probably not the lowest and highest keys. Press B to redo.", Red));
            return lines;
        }

        /// <summary>"Moved 2.0 mm right, 1.0 mm up", or null if not moved.</summary>
        public static string Moved(float rightMm, float upMm, float nearerMm)
        {
            var parts = new List<string>();
            Part(parts, rightMm, "right", "left");
            Part(parts, upMm, "up", "down");
            Part(parts, nearerMm, "nearer", "further");
            return parts.Count == 0 ? null : "Moved " + string.Join(", ", parts);
        }

        private static void Part(List<string> parts, float mm, string plus, string minus)
        {
            if (System.Math.Abs(mm) < 0.05f) return;
            parts.Add(string.Format(En, "{0:0.0} mm {1}", System.Math.Abs(mm), mm > 0f ? plus : minus));
        }

        /// <summary>"Turned 0.20° left", or null if not turned.</summary>
        public static string Turned(float yawDegrees)
        {
            if (System.Math.Abs(yawDegrees) < 0.005f) return null;
            return string.Format(En, "Turned {0:0.00}° {1}", System.Math.Abs(yawDegrees), yawDegrees < 0f ? "left" : "right");
        }

        /// <summary>The hit words' colours: the outcome colours of the
        /// approved picture.</summary>
        public const string WordPerfect = "#3DDC97", WordGreat = "#66ADF2", WordGood = "#E8D48A", WordMiss = "#FF6B5B";

        /// <summary>The cells to show, in order, for the switches in
        /// Settings' Play tab (accuracy and combo on at first).</summary>
        public static List<StripCell> Cells(StripPlay p, bool accuracy, bool combo, bool score, bool words)
        {
            var cells = new List<StripCell>();
            if (accuracy)
                cells.Add(new StripCell
                {
                    Value = string.Format(En, "{0:0}<size=55%>%</size>", System.Math.Round(p.Accuracy, System.MidpointRounding.AwayFromZero)),
                    Label = "accuracy",
                });
            if (combo) cells.Add(new StripCell { Value = p.Combo.ToString(En), Label = "combo" });
            if (score) cells.Add(new StripCell { Value = p.Score.ToString("N0", En), Label = "score" });
            if (words && !p.PitchOnly)
                cells.Add(p.Rating == null
                    ? new StripCell { Value = "–", Label = "last note" }
                    : new StripCell { Value = HitWord(p.Rating), Label = HitDetail(p.Note, p.Pressed, p.ErrorMs), Word = true });
            return cells;
        }

        /// <summary>"Perfect" in its colour.</summary>
        public static string HitWord(string rating)
        {
            string colour = rating switch
            {
                "perfect" => WordPerfect,
                "great" => WordGreat,
                "good" => WordGood,
                _ => WordMiss,
            };
            string word = string.IsNullOrEmpty(rating) ? "" : char.ToUpperInvariant(rating[0]) + rating.Substring(1);
            return Colour(word, colour);
        }

        /// <summary>"C4  ·  8 ms late", "C4  ·  on time", or just the note for a miss.</summary>
        public static string HitDetail(string note, bool pressed, double errorMs)
        {
            if (!pressed) return note;
            double ms = System.Math.Round(errorMs);
            if (ms == 0) return $"{note}  ·  on time";
            return string.Format(En, "{0}  ·  {1:0} ms {2}", note, System.Math.Abs(ms), ms > 0 ? "late" : "early");
        }

        /// <param name="expected">The note that was due; null if none was.</param>
        /// <param name="notesHidden">Memory fade has hidden the notes: naming
        /// the right one would give it away.</param>
        public static string Wrong(string pressed, string expected, int bar, bool notesHidden)
        {
            string what = notesHidden ? $"Wrong note {pressed}"
                        : expected == null ? $"{pressed}, nothing to play"
                        : $"{pressed} instead of {expected}";
            return Colour($"{what}, bar {bar}", Red);
        }
    }
}
