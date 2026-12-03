namespace PianoGlass.UI
{
    /// <summary>
    /// The song panel's line under the song title (overhaul picture 09):
    /// what the song is doing, then where it is, "Playing · bar 5 of 16".
    /// A loop or the memory fade (moved here from the old status panel, #37)
    /// takes the place of the bar, since it says more about where you are.
    /// </summary>
    public static class SongPanelText
    {
        public const string Dot = "  ·  ";

        /// <summary>One word for the song's state.</summary>
        public static string State(bool resuming, bool running, bool finished) =>
            resuming ? "Resuming" : running ? "Playing" : finished ? "Finished" : "Stopped";

        /// <summary>"bar 5 of 16"; the count-in before bar 1 reads as bar 1,
        /// and past the end as the last bar. Null with no bars.</summary>
        public static string Bar(int bar, int bars)
        {
            if (bars <= 0) return null;
            if (bar < 1) bar = 1;
            if (bar > bars) bar = bars;
            return $"bar {bar} of {bars}";
        }

        /// <summary>The whole line: the state, then the practice line if there
        /// is one, else the bar.</summary>
        public static string Status(string state, string practice, int bar, int bars)
        {
            string where = !string.IsNullOrEmpty(practice) ? practice : Bar(bar, bars);
            return where != null ? state + Dot + where : state;
        }
    }
}
