namespace PianoGlass.UI
{
    /// <summary>The first-time setup's steps (#43), in order.</summary>
    public enum SetupStep { Room, Piano, Keys, Song, Done }

    /// <summary>What the Keys step shows.</summary>
    public enum KeysStepState
    {
        /// <summary>Start places them: the panel steps aside for calibration.</summary>
        Ask,
        /// <summary>Calibration is running; the panel is out of the way.</summary>
        Placing,
        /// <summary>They were placed before (an earlier launch): Next, or Place again.</summary>
        Placed,
    }

    /// <summary>
    /// The first-time setup (#43 Tutorial for new players; overhaul pictures
    /// 11 and 13): one question a screen, step dots, Back. The room's light
    /// (which glass), how you will play (with your piano or without), placing
    /// the keys (the usual calibration; the panel steps aside meanwhile), and
    /// a first song with a few tips. Shown once; "setup.done" remembers it.
    /// Pure and tested; FirstRunSetup runs it.
    /// </summary>
    public sealed class SetupFlow
    {
        public const string DoneKey = "setup.done";
        /// <summary>The dots across the top: every step but Done.</summary>
        public const int Steps = 4;

        public SetupStep Step { get; private set; }
        public KeysStepState Keys { get; private set; }

        public SetupFlow(bool done) => Step = done ? SetupStep.Done : SetupStep.Room;

        public bool Active => Step != SetupStep.Done;

        /// <summary>The panel is up: everything but Done, and the Keys step
        /// while calibration is running.</summary>
        public bool Showing => Active && !(Step == SetupStep.Keys && Keys == KeysStepState.Placing);

        public bool HasBack => Step == SetupStep.Piano || Step == SetupStep.Keys || Step == SetupStep.Song;

        /// <summary>Step 0 has no Back; Keys comes back to Ask or Placed.</summary>
        public void Back(bool keysPlaced)
        {
            if (!HasBack) return;
            Step = Step - 1;
            if (Step == SetupStep.Keys) Keys = keysPlaced ? KeysStepState.Placed : KeysStepState.Ask;
        }

        /// <summary>The room light or the piano picked: on to the next step.</summary>
        public void Picked(bool keysPlaced)
        {
            if (Step != SetupStep.Room && Step != SetupStep.Piano) return;
            Step = Step + 1;
            if (Step == SetupStep.Keys) Keys = keysPlaced ? KeysStepState.Placed : KeysStepState.Ask;
        }

        /// <summary>Start or Place again: the panel steps aside for calibration.</summary>
        public void PlaceKeys()
        {
            if (Step == SetupStep.Keys) Keys = KeysStepState.Placing;
        }

        /// <summary>Next on a Placed Keys step, or Pick a song at the end.</summary>
        public void Next()
        {
            if (Step == SetupStep.Keys && Keys == KeysStepState.Placed) Step = SetupStep.Song;
            else if (Step == SetupStep.Song) Step = SetupStep.Done;
        }

        /// <summary>Each frame on the Keys step: <paramref name="placed"/> is
        /// the keys on show and confirmed. Calibrating moves on by itself
        /// once they are; a placement that turns up while asking (an anchor
        /// found late) shows as Placed.</summary>
        public void Tick(bool placed)
        {
            if (Step != SetupStep.Keys) return;
            if (Keys == KeysStepState.Placing && placed) Step = SetupStep.Song;
            else if (Keys == KeysStepState.Ask && placed) Keys = KeysStepState.Placed;
            else if (Keys == KeysStepState.Placed && !placed) Keys = KeysStepState.Ask;
        }

        /// <summary>From the start again (Settings, development builds).</summary>
        public void Restart()
        {
            Step = SetupStep.Room;
            Keys = KeysStepState.Ask;
        }
    }
}
