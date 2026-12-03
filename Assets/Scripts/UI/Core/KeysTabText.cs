namespace PianoGlass.UI
{
    /// <summary>
    /// The sentence at the top of Settings' Keys tab (overhaul, approved
    /// 2026-12-02). While a calibration step needs the player, its own
    /// instruction; once the keys are placed, a plain sentence instead of the
    /// old list of controller buttons, since every one of those is a button
    /// on this tab now.
    /// </summary>
    public static class KeysTabText
    {
        public const string Placed = "The keys are placed. If they look off, nudge them or press Calibrate.";
        public const string Confirm = "Do the keys line up with your piano? Nudge them, then press Looks right.";
        public const string MiddleC = "Right controller: touch the middle of Middle C's front edge with the tip, pull the trigger.";

        public static string For(bool calibrated, bool awaitingConfirmation, bool correcting, string calibrationPrompt)
        {
            if (correcting) return MiddleC;
            if (awaitingConfirmation) return Confirm;
            if (calibrated) return Placed;
            return string.IsNullOrEmpty(calibrationPrompt) ? "Press Calibrate to place the keys." : calibrationPrompt;
        }
    }
}
