using UnityEngine;
using PianoGlass.Piano;

namespace PianoGlass.UI
{
    /// <summary>
    /// Where a panel that comes up by itself goes (the first-time setup, the
    /// piano popup): centred over the keys, where the song list sits, so it
    /// never lands on top of a panel off to one side. Before the keys are
    /// placed there is nothing to centre on, so it goes in front of the head.
    /// Round 18: the setup came up wherever the player was facing, on top of
    /// another panel; Ryan wants these in the centre.
    /// </summary>
    public static class PanelSpots
    {
        /// <summary>Metres: the song list's own numbers (CanvasCalibrationFollower).</summary>
        private const float HeightAboveKeys = 0.65f, BehindKeys = 0.05f;
        private const float InFront = 0.85f, Drop = 0.10f;

        /// <summary>Puts <paramref name="canvas"/> centred over the keys, upright and facing the player.</summary>
        public static void Centre(Transform canvas, KeyboardCalibration calibration)
        {
            PianoKeyLayout layout = calibration != null && calibration.IsPlacementValid ? calibration.Layout : null;
            if (layout != null && layout.TryGetKey(layout.LowestNote, out PianoKey low) &&
                layout.TryGetKey(layout.HighestNote, out PianoKey high))
            {
                Vector3 centre = (low.Center + high.Center) * 0.5f -
                                 layout.Forward * (layout.WhiteKeyDepth * 0.5f + BehindKeys) +
                                 layout.Up * HeightAboveKeys;
                // A canvas is read from behind its +Z: +Z points away from the player.
                canvas.SetPositionAndRotation(centre, Quaternion.LookRotation(-layout.Forward, layout.Up));
                return;
            }

            Camera head = Camera.main;
            if (head == null) return;
            Vector3 forward = head.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 pos = head.transform.position + forward * InFront + Vector3.down * Drop;
            canvas.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
