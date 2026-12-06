namespace PianoGlass.UI
{
    /// <summary>
    /// Auto glass (2026-12-06): decides from the room camera's brightness
    /// readings whether the room is bright (light glass, dark text) or dim
    /// (clear glass, white text). Two thresholds with a gap and a hold time,
    /// so a lamp passing through view, or a room right at the edge, doesn't
    /// flip every menu back and forth.
    /// </summary>
    public sealed class GlassLookSwitch
    {
        /// <summary>Brightness 0-1 as stored in the picture (a white wall
        /// reads about 0.9, the dim test room 0.05).</summary>
        public const float BrightAbove = 0.55f, DimBelow = 0.40f;
        /// <summary>How long the room must stay past a threshold, seconds.</summary>
        public const float HoldSeconds = 1.5f;

        public bool Bright { get; private set; }
        private float _held;

        public GlassLookSwitch(bool startBright = false) => Bright = startBright;

        /// <summary>One reading, <paramref name="dt"/> seconds after the last.
        /// True when the verdict changed.</summary>
        public bool Feed(float brightness, float dt)
        {
            bool wantsChange = Bright ? brightness < DimBelow : brightness > BrightAbove;
            if (!wantsChange)
            {
                _held = 0f;
                return false;
            }
            _held += dt;
            if (_held < HoldSeconds) return false;
            Bright = !Bright;
            _held = 0f;
            return true;
        }
    }
}
