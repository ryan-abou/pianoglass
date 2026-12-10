using System;
using System.Collections.Generic;
using PianoGlass.Song;

namespace PianoGlass.Study
{
    /// <summary>
    /// The study's passage: the first bars of a song as a song of its own, so
    /// a run is "bars 1-8 once" and ends at the start of bar 9. Everything that
    /// reads a song (the highway, scoring, the results card's bars, loops)
    /// then sees only the passage, with nothing new to learn about it.
    ///
    /// A note is in the passage if it starts before the next bar does. One
    /// that would sound on past that line is cut short at it. The tempo map is
    /// the song's own, so bars and beats stay where they were.
    /// </summary>
    public static class StudyPassage
    {
        public static SongData Trim(SongData song, int lastBar)
        {
            if (song == null) throw new ArgumentNullException(nameof(song));
            if (lastBar < 1) throw new ArgumentOutOfRangeException(nameof(lastBar), lastBar, "at least bar 1");

            double end = song.BarStartTime(lastBar + 1);
            var notes = new List<SongNote>();
            foreach (SongNote n in song.Notes)
            {
                if (n.StartTime >= end - 1e-9) continue;
                double duration = Math.Min(n.Duration, end - n.StartTime);
                notes.Add(new SongNote(n.Pitch, n.StartTime, duration, n.Hand));
            }
            return new SongData(TitleFor(song.Title, lastBar), notes, song.TempoMap, song.Hands);
        }

        /// <summary>"Ode to Joy (bars 1-8)": attempt files and the song panel
        /// keep the passage apart from the whole song.</summary>
        public static string TitleFor(string title, int lastBar) => $"{title} (bars 1-{lastBar})";
    }
}
