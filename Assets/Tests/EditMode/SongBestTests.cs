using NUnit.Framework;
using PianoGlass.Scoring;

namespace PianoGlass.Tests.EditMode
{
    /// <summary>The song list's "best" column (overhaul, 2026-12-02).</summary>
    public class SongBestTests
    {
        private const string Twinkle = "Twinkle, Twinkle, Little Star", Ode = "Ode to Joy";

        private static AttemptRecord Rec(string song, double accuracy, string outcome = AttemptRecord.Completed,
                                         string mode = AttemptRecord.Continuous, int loopFrom = AttemptRecord.NoLoop,
                                         int loopTo = AttemptRecord.NoLoop, double tempo = 1.0) =>
            new AttemptRecord
            {
                song = song, accuracy = accuracy, outcome = outcome, mode = mode, tempo = tempo,
                loopFromBar = loopFrom, loopToBar = loopTo, startedUtc = "2026-12-02T10:00:00Z",
            };

        [Test]
        public void TheHighestFinishedAttemptPerSong()
        {
            var best = AttemptHistory.BestBySong(new[]
            {
                Rec(Twinkle, 81), Rec(Twinkle, 92), Rec(Twinkle, 88), Rec(Ode, 78),
            });
            Assert.AreEqual(92.0, best[Twinkle], 1e-9);
            Assert.AreEqual(78.0, best[Ode], 1e-9);
        }

        [Test]
        public void LoopsWaitModeAndRestartsDoNotCount()
        {
            var best = AttemptHistory.BestBySong(new[]
            {
                Rec(Twinkle, 70),
                Rec(Twinkle, 100, loopFrom: 9, loopTo: 12),
                Rec(Twinkle, 99, mode: AttemptRecord.Wait),
                Rec(Twinkle, 98, outcome: AttemptRecord.Abandoned),
            });
            Assert.AreEqual(70.0, best[Twinkle], 1e-9);
        }

        [Test]
        public void OnlyFullSpeedOrFasterCounts()
        {
            var best = AttemptHistory.BestBySong(new[]
            {
                Rec(Twinkle, 80),
                Rec(Twinkle, 99, tempo: 0.5),
                Rec(Twinkle, 97, tempo: 0.95),
                Rec(Twinkle, 85, tempo: 1.1),
                Rec(Ode, 100, tempo: 0.75),
            });
            Assert.AreEqual(85.0, best[Twinkle], 1e-9, "faster than full speed counts, slower doesn't");
            Assert.IsFalse(best.ContainsKey(Ode), "only slowed-down runs: a dash");
        }

        [Test]
        public void ANeverFinishedSongShowsADash()
        {
            var best = AttemptHistory.BestBySong(new[] { Rec(Twinkle, 91.5) });
            Assert.AreEqual("92%", AttemptHistory.BestText(best, Twinkle), "rounded half up");
            Assert.AreEqual("–", AttemptHistory.BestText(best, Ode));
            Assert.AreEqual("–", AttemptHistory.BestText(null, Twinkle));
            Assert.AreEqual(0, AttemptHistory.BestBySong(null).Count);
        }
    }
}
