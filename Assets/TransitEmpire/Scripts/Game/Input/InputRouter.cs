using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using ETouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

namespace TransitEmpire.Game
{
    /// <summary>
    /// Unifies touch (primary, iPhone) and mouse/keyboard (Windows) into world-map gestures:
    /// tap, drag with release velocity, pinch zoom and wheel zoom. A gesture that begins on top of
    /// UI never reaches the map, which avoids the classic "dragging a panel scrolls the map" bug.
    /// Uses the Input System when enabled and falls back to the legacy Input Manager otherwise.
    /// </summary>
    public sealed class InputRouter : MonoBehaviour
    {
        public event Action<Vector2> Tapped;
        public event Action<Vector2> Dragged;
        public event Action<Vector2> DragReleased;
        public event Action<Vector2, float> Zoomed;
        public event Action BackPressed;

        /// <summary>When false (transitions, modal dialogs) all world gestures are ignored.</summary>
        public bool MapInputEnabled = true;

        private readonly List<RaycastResult> _hits = new List<RaycastResult>(8);
        private float _tapThreshold;
        private bool _gestureOnUi;
        private bool _dragging;
        private Vector2 _startPos, _lastPos, _velocity;
        private float _startTime;
        private int _lastPointerCount;
        private float _lastPinchDistance;
        private Vector2 _lastPinchCenter;

        private void Awake()
        {
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
            _tapThreshold = Mathf.Max(10f, dpi * 0.07f);
#if ENABLE_INPUT_SYSTEM
            EnhancedTouchSupport.Enable();
#endif
        }

        private void Update()
        {
            int count = GatherPointers(out Vector2 p0, out Vector2 p1, out float wheel, out bool back);
            if (back) BackPressed?.Invoke();

            if (count == 0)
            {
                if (_lastPointerCount == 1 && !_gestureOnUi && MapInputEnabled)
                {
                    if (_dragging) DragReleased?.Invoke(_velocity);
                    else if (Time.unscaledTime - _startTime < 0.4f) Tapped?.Invoke(_lastPos);
                }
                _lastPointerCount = 0;
                _dragging = false;
                _gestureOnUi = false;
                if (Mathf.Abs(wheel) > 0.01f && MapInputEnabled && !IsOverUi(MousePosition()))
                    Zoomed?.Invoke(MousePosition(), Mathf.Pow(1.0015f, wheel));
                return;
            }

            if (_lastPointerCount == 0)
            {
                _gestureOnUi = IsOverUi(p0);
                _startPos = _lastPos = p0;
                _startTime = Time.unscaledTime;
                _velocity = Vector2.zero;
            }

            if (_gestureOnUi || !MapInputEnabled)
            {
                _lastPointerCount = count;
                return;
            }

            if (count >= 2)
            {
                Vector2 center = (p0 + p1) * 0.5f;
                float distance = Vector2.Distance(p0, p1);
                if (_lastPointerCount < 2)
                {
                    _lastPinchDistance = distance;
                    _lastPinchCenter = center;
                }
                else
                {
                    if (_lastPinchDistance > 1f && distance > 1f) Zoomed?.Invoke(center, distance / _lastPinchDistance);
                    Dragged?.Invoke(center - _lastPinchCenter);
                    _lastPinchDistance = distance;
                    _lastPinchCenter = center;
                }
                _dragging = true;
                _velocity = Vector2.zero;
                _lastPos = center;
            }
            else
            {
                if (_lastPointerCount >= 2)
                {
                    // Lifting one finger of a pinch: continue as a drag from here without a jump.
                    _lastPos = p0;
                }
                Vector2 delta = p0 - _lastPos;
                if (!_dragging && Vector2.Distance(p0, _startPos) > _tapThreshold) _dragging = true;
                if (_dragging && delta.sqrMagnitude > 0f)
                {
                    Dragged?.Invoke(delta);
                    float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
                    _velocity = Vector2.Lerp(_velocity, delta / dt, 0.35f);
                }
                _lastPos = p0;
            }
            _lastPointerCount = count;
        }

        private bool IsOverUi(Vector2 screen)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screen };
            _hits.Clear();
            es.RaycastAll(data, _hits);
            return _hits.Count > 0;
        }

#if ENABLE_INPUT_SYSTEM
        private int GatherPointers(out Vector2 p0, out Vector2 p1, out float wheel, out bool back)
        {
            p0 = p1 = Vector2.zero;
            wheel = 0f;
            back = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            int count = 0;
            var touches = ETouch.activeTouches;
            for (int i = 0; i < touches.Count && count < 2; i++)
            {
                ETouch t = touches[i];
                if (t.phase == ETouchPhase.Ended || t.phase == ETouchPhase.Canceled) continue;
                if (count == 0) p0 = t.screenPosition; else p1 = t.screenPosition;
                count++;
            }
            if (count > 0) return count;
            Mouse mouse = Mouse.current;
            if (mouse == null) return 0;
            wheel = mouse.scroll.ReadValue().y;
            if (mouse.leftButton.isPressed)
            {
                p0 = mouse.position.ReadValue();
                return 1;
            }
            return 0;
        }

        private static Vector2 MousePosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        private int GatherPointers(out Vector2 p0, out Vector2 p1, out float wheel, out bool back)
        {
            p0 = p1 = Vector2.zero;
            back = UnityEngine.Input.GetKeyDown(KeyCode.Escape);
            wheel = UnityEngine.Input.mouseScrollDelta.y * 120f;
            int count = 0;
            for (int i = 0; i < UnityEngine.Input.touchCount && count < 2; i++)
            {
                UnityEngine.Touch t = UnityEngine.Input.GetTouch(i);
                if (t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled) continue;
                if (count == 0) p0 = t.position; else p1 = t.position;
                count++;
            }
            if (count > 0) return count;
            if (UnityEngine.Input.GetMouseButton(0))
            {
                p0 = UnityEngine.Input.mousePosition;
                return 1;
            }
            return 0;
        }

        private static Vector2 MousePosition() => UnityEngine.Input.mousePosition;
#endif
    }
}
