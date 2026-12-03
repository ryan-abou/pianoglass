using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PianoGlass.UI
{
    /// <summary>
    /// A mouse click in the Game view presses the glass button under it, so
    /// the menus can be used at the desk. OvrUiPointer needs a real controller.
    /// Uses OnGUI for the same reason MidiEditorSimulator does: it works
    /// whichever input system the project is set to.
    ///
    /// Editor only: it compiles to nothing in device builds.
    /// </summary>
    public class EditorUiPointer : MonoBehaviour
    {
#if UNITY_EDITOR
        /// <summary>A drag control the mouse button is holding (the colour ring).</summary>
        private GlassButton _dragging;

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.button != 0) return;
            Camera camera = Camera.main;
            if (camera == null) return;
            // OnGUI counts down from the top of the screen.
            Ray ray = camera.ScreenPointToRay(new Vector3(e.mousePosition.x, Screen.height - e.mousePosition.y, 0f));

            if (_dragging != null && (e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
            {
                if (_dragging.TryPlane(ray, out Vector3 point)) _dragging.DragTo(point);
                if (e.type == EventType.MouseUp)
                {
                    _dragging.EndDrag();
                    _dragging = null;
                }
                return;
            }
            if (e.type != EventType.MouseDown) return;

            GlassButton hit = null;
            float nearest = float.PositiveInfinity;
            foreach (GlassButton button in GlassButton.All)
            {
                if (!button.IsPressable || HandledByEventSystem(button)) continue;
                if (button.TryHit(ray, out float distance) && distance < nearest)
                {
                    nearest = distance;
                    hit = button;
                }
            }

            if (hit == null) return;
            hit.Press();
            if (!hit.Draggable) return;
            _dragging = hit;
            if (hit.TryPlane(ray, out Vector3 at)) hit.DragTo(at);
        }

        /// <summary>The results card has a raycaster, so a working event
        /// system already gives its buttons the click.</summary>
        private static bool HandledByEventSystem(GlassButton button) =>
            EventSystem.current != null && EventSystem.current.currentInputModule != null &&
            button.GetComponentInParent<GraphicRaycaster>() != null;
#endif
    }
}
