using System;
using UnityEngine;

namespace PianoGlass.UI
{
    /// <summary>What the status strip shows while a song plays (overhaul,
    /// notes.md 2026-12-02): live accuracy and combo on by default, score and
    /// hit words off. Settings' Play tab turns each on or off.</summary>
    public enum PlayStat { Accuracy, Combo, Score, HitWords }

    public static class PlayDisplay
    {
        public static readonly string[] Names = { "Accuracy", "Combo", "Score", "Hit words" };
        private static readonly string[] Keys = { "show.accuracy", "show.combo", "show.score", "show.words" };

        /// <summary>A switch changed: the strip redraws.</summary>
        public static event Action Changed;

        public static bool DefaultOn(PlayStat stat) => stat == PlayStat.Accuracy || stat == PlayStat.Combo;

        public static bool IsOn(PlayStat stat) =>
            PlayerPrefs.GetInt(Keys[(int)stat], DefaultOn(stat) ? 1 : 0) == 1;

        public static void Set(PlayStat stat, bool on)
        {
            if (IsOn(stat) == on) return;
            PlayerPrefs.SetInt(Keys[(int)stat], on ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
