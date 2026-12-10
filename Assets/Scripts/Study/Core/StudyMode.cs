namespace PianoGlass.Study
{
    /// <summary>
    /// What a study session (#47) allows right now, read by everything the
    /// player sees or touches. StudySession sets it every frame from the
    /// StudySequencer; with no session running everything is false and the
    /// app is the normal app. Modelled on SongTransport.NoPiano: a few static
    /// flags, so nothing has to find the session to ask.
    ///
    /// Locked controls are greyed out with <see cref="LockedNote"/>, not
    /// hidden: both versions show the same panels, and a participant can see
    /// that the tempo is fixed rather than wonder where it went.
    /// </summary>
    public static class StudyMode
    {
        /// <summary>Under the greyed-out controls.</summary>
        public const string LockedNote = "Set for this study";

        /// <summary>A session is running (started and not stopped).</summary>
        public static bool Active { get; private set; }

        /// <summary>Nothing reacts to the playing: no key lights, no hit or
        /// miss colours, no score, no results card. Display-Only, and every
        /// test run in both versions. Scoring itself still runs: it is the data.</summary>
        public static bool FeedbackOff { get; private set; }

        /// <summary>The player can't play, pause or restart: Ryan runs every
        /// step but practice, and practice once it is over.</summary>
        public static bool PlayerLocked { get; private set; }

        /// <summary>Wait mode and loops can't be changed or chosen (everywhere
        /// but Full Feedback practice).</summary>
        public static bool ToolsLocked { get; private set; }

        /// <summary>The line the player sees above the keys, or null.</summary>
        public static string Banner { get; private set; }

        /// <summary>The tempo, the song, the hand and memory fade are set for
        /// the whole session, and the keys are Ryan's to place.</summary>
        public static bool SessionLocked => Active;

        /// <summary>The metronome can be switched only while the player is free to play.</summary>
        public static bool MetronomeLocked => Active && PlayerLocked;

        /// <summary>What shows while playing (score, hit words, how keys light
        /// up) is feedback: locked whenever feedback is off.</summary>
        public static bool DisplayLocked => Active && FeedbackOff;

        public static void Set(StudySequencer s)
        {
            Active = s != null && s.Started;
            FeedbackOff = Active && s.FeedbackOff;
            PlayerLocked = Active && s.PlayerLocked;
            ToolsLocked = Active && !s.FeedbackToolsAllowed;
            Banner = Active ? s.Banner() : null;
        }

        public static void Clear() => Set(null);
    }
}
