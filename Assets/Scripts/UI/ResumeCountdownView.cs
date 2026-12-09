using UnityEngine;
using PianoGlass.Piano;
using PianoGlass.Song;
using PianoGlass.Transport;

namespace PianoGlass.UI
{
    /// <summary>
    /// Shows the resume count (#44) in a glass circle (round 13: not the long
    /// banner; the overhaul's CountdownView, picture 12), gliding after the
    /// head the same way as the launch recenter prompt, so it is in view
    /// wherever the player looks. SongTransport runs the count; this only
    /// draws it.
    ///
    /// Round 15 (Ryan's design): a metronome count-in longer than 3 beats
    /// starts with a row of dots, and one fills in, with a small pulse, on
    /// each click; the last three beats are 3, 2, 1. Each thing shows for
    /// exactly its beat, and the 1 goes the frame the song plays. Without the
    /// metronome it is 3, 2, 1, a second each. Builds itself after the scene
    /// loads.
    /// </summary>
    public sealed class ResumeCountdownView : MonoBehaviour
    {
        /// <summary>A dot that just filled grows this much, and settles back over this long.</summary>
        private const float PulseGrow = 0.45f, PulseSeconds = 0.18f;

        private SongTransport _transport;
        private SongPicker _style;
        private RecenterPromptView _host;
        private CountdownView _view;
        private int _shownBeat = -1, _shownDots = -1, _pulsing = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Add() => new GameObject(nameof(ResumeCountdownView)).AddComponent<ResumeCountdownView>();

        private void Start()
        {
            _transport = FindAnyObjectByType<SongTransport>();
            _style = FindAnyObjectByType<SongPicker>(FindObjectsInactive.Include);
            if (_transport == null || _style == null) enabled = false;
        }

        private void LateUpdate()
        {
            ResumeCountdown c = _transport.Countdown;
            double now = Time.realtimeSinceStartupAsDouble;
            int beat = c.BeatIndex(now);
            if (beat < 0)
            {
                if (_host != null && _host.Shown) _host.Hide();
                _shownBeat = _shownDots = -1;
                return;
            }

            if (_host == null)
            {
                // Drawn as in picture 12, 0.55 m away; it floats further off,
                // so it is scaled up to look the same size.
                float scale = RecenterPromptView.Distance / CountdownView.DistanceDrawn;
                _host = RecenterPromptView.Create(_style, "", new Vector2(CountdownView.Circle, CountdownView.Circle), true, scale);
                if (_host == null) return;
                _view = new CountdownView(new GlassBuilder(_style), (RectTransform)_host.transform);
            }

            if (beat != _shownBeat || c.Dots != _shownDots)
            {
                _shownBeat = beat;
                _shownDots = c.Dots;
                int n = c.Number(now);
                int filled = n > 0 ? 0 : c.FilledDots(now);
                _view.Show(n, c.Dots, filled);
                // The dot that just filled: one of the row, or the digit's own.
                _pulsing = n > 0 ? ResumeCountdown.From - n - 1 : filled - 1;
                if (!_host.Shown) _host.Show();
            }

            // The dot that just filled pulses with its click.
            if (_pulsing >= 0)
            {
                float s = (float)c.SinceBeat(now);
                _view.Pulse(_pulsing, s < PulseSeconds ? 1f + PulseGrow * (1f - s / PulseSeconds) : 1f);
            }
        }

        private void OnDestroy()
        {
            if (_host != null) Destroy(_host.gameObject);
        }
    }
}
