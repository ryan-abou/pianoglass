using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PianoGlass.UI
{
    /// <summary>
    /// A pill button on Liquid Glass: a real uGUI Button over a GlassPanel.
    /// Hover brightens it and a press pushes it back, whichever input drives
    /// it: OvrUiPointer on the headset (Phase 4 replaces that with a hand
    /// poke) or the mouse in the editor's Game view.
    /// </summary>
    [RequireComponent(typeof(GlassPanel), typeof(Button))]
    public class GlassButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const float HoverLift = 0.10f;
        /// <summary>How long a press stays pushed in, seconds.</summary>
        private const float PressSeconds = 0.12f;
        /// <summary>How far a press pushes the button back, canvas units (mm).</summary>
        private const float PressDepth = 1.5f;

        private static readonly List<GlassButton> Active = new List<GlassButton>();

        /// <summary>Every enabled button, for the pointer to test.</summary>
        public static IReadOnlyList<GlassButton> All => Active;

        private GlassPanel _glass;
        private Button _button;
        private Canvas _canvas;
        private CanvasGroup[] _groups;
        private Color _fill;
        private GlassStyle? _follow;
        private bool _followDarker;
        private bool _hovered;
        private float _pressedUntil = -1f;
        private Vector3 _restPosition;

        public Button Button => _button;

        /// <summary>Set for a control you drag (the colour ring): each frame
        /// a pointer holds it, the world point it is at. Pointers call
        /// <see cref="DragTo"/> while held and <see cref="EndDrag"/> on letting go.</summary>
        public System.Action<Vector3> Dragged;
        public System.Action DragEnded;
        public bool Draggable => Dragged != null;

        public void DragTo(Vector3 world) => Dragged?.Invoke(world);
        public void EndDrag() => DragEnded?.Invoke();

        /// <summary>Where a ray crosses this button's plane, even off its
        /// rect: a drag keeps going when the pointer slips past the edge.</summary>
        public bool TryPlane(Ray ray, out Vector3 point)
        {
            var rect = (RectTransform)transform;
            var plane = new Plane(rect.forward, rect.position);
            point = default;
            if (!plane.Raycast(ray, out float d) || d <= 0f) return false;
            point = ray.GetPoint(d);
            return true;
        }

        /// <summary>On a panel that is always up (the song panel): it doesn't
        /// switch the controller ray on by itself being pressable, or the ray
        /// would never go away. The ray still shows when it points at it.</summary>
        public bool AlwaysShown { get; set; }

        /// <summary>For buttons built in code: straight after AddComponent.</summary>
        public void Init(Color fill)
        {
            _glass = GetComponent<GlassPanel>();
            _button = GetComponent<Button>();
            _button.transition = Selectable.Transition.None;
            _canvas = GetComponentInParent<Canvas>(true);
            _groups = GetComponentsInParent<CanvasGroup>(true);
            _restPosition = transform.localPosition;
            SetFill(fill);
        }

        /// <summary>A fill of the row or pill layer's own (dark glass) tint
        /// follows that layer from then on, so the button turns with light
        /// and dark glass and with the room camera (2026-12-06).</summary>
        public void SetFill(Color fill)
        {
            _fill = fill;
            GlassTokens t = _glass != null ? _glass.Tokens : null;
            _follow = t == null ? (GlassStyle?)null
                : fill == t.pill.tint ? GlassStyle.Pill
                : fill == t.row.tint ? GlassStyle.Row
                : (GlassStyle?)null;
            _followDarker = false;
            Apply();
        }

        /// <summary>A button off any panel takes the panel layer's body, live;
        /// <paramref name="darker"/> (the main action) is a grey a step darker
        /// on dark glass.</summary>
        public void FollowLayer(GlassStyle style, bool darker)
        {
            _follow = style;
            _followDarker = darker;
            Apply();
        }

        private Color Rest()
        {
            GlassTokens t = _glass != null ? _glass.Tokens : null;
            if (_follow == null || t == null) return _fill;
            Color c = t.Layer(_follow.Value).tint;
            if (_followDarker && !GlassTokens.IsLight) c = new Color(0.30f, 0.32f, 0.36f, Mathf.Max(c.a, 0.80f));
            return c;
        }

        public void SetHovered(bool hovered)
        {
            if (_hovered == hovered) return;
            _hovered = hovered;
            Apply();
        }

        /// <summary>Whether a pointer can press it right now: built, shown,
        /// and not inside a closed panel.</summary>
        public bool IsPressable
        {
            get
            {
                if (_button == null || !isActiveAndEnabled || !_button.IsInteractable()) return false;
                if (_canvas == null || !_canvas.enabled) return false;
                foreach (CanvasGroup g in _groups)
                    if (g != null && (!g.blocksRaycasts || g.alpha <= 0f)) return false;
                return true;
            }
        }

        /// <summary>Where a ray crosses this button's rect, or false.</summary>
        public bool TryHit(Ray ray, out float distance)
        {
            distance = 0f;
            var rect = (RectTransform)transform;
            var plane = new Plane(rect.forward, rect.position);
            if (!plane.Raycast(ray, out distance) || distance <= 0f) return false;
            Vector3 local = rect.InverseTransformPoint(ray.GetPoint(distance));
            return rect.rect.Contains(new Vector2(local.x, local.y));
        }

        /// <summary>The pointer pressed it.</summary>
        public void Press()
        {
            // Something you drag doesn't sink in: it would move under the pointer.
            if (!Draggable) ShowPress();
            _button.onClick.Invoke();
        }

        private void ShowPress()
        {
            // Where it sits now, not where it was built: the song list moves
            // its rows after building them, and a pressed row used to spring
            // back onto another one (round 18).
            if (_pressedUntil < 0f) _restPosition = transform.localPosition;
            _pressedUntil = Time.unscaledTime + PressSeconds;
            transform.localPosition = _restPosition + new Vector3(0f, 0f, PressDepth);
        }

        private void Update()
        {
            if (_pressedUntil < 0f || Time.unscaledTime < _pressedUntil) return;
            _pressedUntil = -1f;
            transform.localPosition = _restPosition;
        }

        private void Apply()
        {
            if (_glass == null) return;
            Color c = Rest();
            // A drag control (the colour ring) has an invisible glass square
            // round it: lit on hover, it would show as a pale box.
            if (_hovered && !Draggable) c = new Color(Mathf.Lerp(c.r, 1f, 0.15f), Mathf.Lerp(c.g, 1f, 0.15f),
                                        Mathf.Lerp(c.b, 1f, 0.15f), Mathf.Clamp01(c.a + HoverLift));
            _glass.SetTint(c);
        }

        private void OnEnable()
        {
            Active.Add(this);
            GlassTokens.RoomChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            Active.Remove(this);
            GlassTokens.RoomChanged -= Apply;
            _hovered = false;
            Apply();
            if (_pressedUntil >= 0f)
            {
                _pressedUntil = -1f;
                transform.localPosition = _restPosition;
            }
        }

        // Editor mouse, through the EventSystem. The Button itself raises onClick.
        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);
        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);
        public void OnPointerClick(PointerEventData eventData) => ShowPress();
    }
}
