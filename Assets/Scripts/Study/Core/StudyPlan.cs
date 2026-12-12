using System;
using System.Collections.Generic;
using PianoGlass.Song;

namespace PianoGlass.Study
{
    /// <summary>The two versions of the app a participant tries (#47).</summary>
    public enum StudyCondition
    {
        /// <summary>The real app: keys light up, colours, score, the results
        /// card, wait mode and loops. Only the tempo and the passage are locked.</summary>
        Full,
        /// <summary>The notes just fall. Nothing reacts to what is played.</summary>
        Display,
    }

    /// <summary>The two passages, bars 1-8 of each.</summary>
    public enum StudySong { Ode, Minuet }

    /// <summary>One block of a session: a version of the app and a song.</summary>
    public readonly struct StudyBlock
    {
        public readonly StudyCondition Condition;
        public readonly StudySong Song;

        public StudyBlock(StudyCondition condition, StudySong song)
        {
            Condition = condition;
            Song = song;
        }

        public override string ToString() => $"{StudyPlan.Label(Condition)}, {StudyPlan.Title(Song)}";
    }

    /// <summary>
    /// The usability study's fixed rules (decided with Ryan 2026-12-01; the
    /// plan and the reasons are in docs/study.md). Pure and tested.
    ///
    /// The order alternates both the version and the song, so neither
    /// version always goes second (block 2 always gains from warming up):
    /// P1 Full-Ode / Display-Minuet, P2 Display-Ode / Full-Minuet,
    /// P3 Full-Minuet / Display-Ode, P4 Display-Minuet / Full-Ode, and from
    /// P5 on the same four rows again, so P1-P8 run each order twice.
    /// P9 is Ryan's dry run, in P1's order.
    /// </summary>
    public static class StudyPlan
    {
        /// <summary>75% of each song's own tempo: both files are 120 BPM, so
        /// 90 BPM. It replaces the approved 60 BPM (a small change, which
        /// Dr. Martin said needs no approval).</summary>
        public const int TempoPercent = 75;
        public const int FirstBar = 1, LastBar = 8;
        /// <summary>10 minutes of practice. The run going when it runs out
        /// finishes, and counts.</summary>
        public const double PracticeSeconds = 600.0;
        public const int FinalRuns = 2;
        /// <summary>Middle C touches at the start of each block.</summary>
        public const int CheckTouches = 3;
        public const int MinCode = 1, MaxCode = 9;
        public const int Blocks = 2;

        public const string OdeFile = "OdeToJoy.mid", MinuetFile = "MinuetInG.mid";

        private static readonly StudyBlock[][] Rows =
        {
            new[] { new StudyBlock(StudyCondition.Full, StudySong.Ode), new StudyBlock(StudyCondition.Display, StudySong.Minuet) },
            new[] { new StudyBlock(StudyCondition.Display, StudySong.Ode), new StudyBlock(StudyCondition.Full, StudySong.Minuet) },
            new[] { new StudyBlock(StudyCondition.Full, StudySong.Minuet), new StudyBlock(StudyCondition.Display, StudySong.Ode) },
            new[] { new StudyBlock(StudyCondition.Display, StudySong.Minuet), new StudyBlock(StudyCondition.Full, StudySong.Ode) },
        };

        /// <summary>The two blocks for participant <paramref name="code"/> (1-9), in order.</summary>
        public static IReadOnlyList<StudyBlock> BlocksFor(int code)
        {
            if (code < MinCode || code > MaxCode) throw new ArgumentOutOfRangeException(nameof(code), code, "P1 to P9");
            return Rows[(code - 1) % Rows.Length];
        }

        /// <summary>"P3". Codes only: a name is never typed into the app.</summary>
        public static string Code(int code) => "P" + code;

        public static string FileFor(StudySong song) => song == StudySong.Ode ? OdeFile : MinuetFile;

        public static string Title(StudySong song) => song == StudySong.Ode ? "Ode to Joy" : "Minuet in G";

        /// <summary>What the data files call a version.</summary>
        public static string Name(StudyCondition c) => c == StudyCondition.Full ? "full" : "display";

        public static string Label(StudyCondition c) => c == StudyCondition.Full ? "Full Feedback" : "Display-Only";

        /// <summary>What the data files call the hands: "right" or "both".</summary>
        public static string HandsName(PracticeHand hands) => hands == PracticeHand.Right ? "right" : "both";

        /// <summary>Right hand or both: the only two the study uses.</summary>
        public static PracticeHand Hands(bool both) => both ? PracticeHand.Both : PracticeHand.Right;
    }
}
