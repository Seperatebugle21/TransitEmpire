using System;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Orthographic map camera: drag to pan with release inertia, pinch/wheel to zoom around the
    /// fingers, soft bounds that keep the world on screen, and scripted focus moves that tween
    /// position and zoom together (zoom interpolated in log space so it feels uniform).
    /// 1 world unit = 1 km; orthographicSize is half the visible height in km.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraController : MonoBehaviour
    {
        public Camera Cam { get; private set; }

        public float MinSize = 18f;
        public float MaxSize = 2400f;
        public Rect Bounds = new Rect(0, 0, 6400, 4000);

        /// <summary>Raised whenever the view changes (used to update LOD and labels lazily).</summary>
        public event Action Moved;

        private Vector2 _velocity;
        private bool _focusing;
        private bool _inputEnabled = true;

        public float Size => Cam.orthographicSize;
        public Vector2 Position => transform.position;

        /// <summary>0 when fully zoomed in, 1 when fully zoomed out (log scale).</summary>
        public float ZoomT => Mathf.InverseLerp(Mathf.Log(MinSize), Mathf.Log(MaxSize), Mathf.Log(Size));

        private void Awake()
        {
            Cam = GetComponent<Camera>();
            Cam.orthographic = true;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 500f;
        }

        public void Bind(InputRouter input)
        {
            input.Dragged += OnDragged;
            input.DragReleased += OnReleased;
            input.Zoomed += OnZoomed;
        }

        public void Unbind(InputRouter input)
        {
            input.Dragged -= OnDragged;
            input.DragReleased -= OnReleased;
            input.Zoomed -= OnZoomed;
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled) _velocity = Vector2.zero;
        }

        public void ConfigureWorld(float width, float height)
        {
            Bounds = new Rect(0, 0, width, height);
            MaxSize = height * 0.62f;
        }

        private float UnitsPerPixel => Cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);

        private void OnDragged(Vector2 screenDelta)
        {
            if (!_inputEnabled || _focusing) return;
            _velocity = Vector2.zero;
            Translate(-screenDelta * UnitsPerPixel);
        }

        private void OnReleased(Vector2 screenVelocity)
        {
            if (!_inputEnabled || _focusing) return;
            _velocity = -screenVelocity * UnitsPerPixel;
            float max = Cam.orthographicSize * 6f;
            if (_velocity.magnitude > max) _velocity = _velocity.normalized * max;
        }

        private void OnZoomed(Vector2 screenCenter, float factor)
        {
            if (!_inputEnabled || _focusing || factor <= 0f) return;
            Vector3 before = Cam.ScreenToWorldPoint(screenCenter);
            Cam.orthographicSize = Mathf.Clamp(Cam.orthographicSize / factor, MinSize, MaxSize);
            Vector3 after = Cam.ScreenToWorldPoint(screenCenter);
            Translate(before - after);
        }

        private void Translate(Vector2 delta)
        {
            Vector3 p = transform.position;
            p.x += delta.x;
            p.y += delta.y;
            transform.position = ClampToBounds(p, Cam.orthographicSize);
            Moved?.Invoke();
        }

        private void LateUpdate()
        {
            if (_focusing) return;
            if (_velocity.sqrMagnitude > 0.0001f)
            {
                Translate(_velocity * Time.unscaledDeltaTime);
                _velocity *= Mathf.Exp(-4.5f * Time.unscaledDeltaTime);
                if (_velocity.magnitude < Cam.orthographicSize * 0.01f) _velocity = Vector2.zero;
            }
        }

        private Vector3 ClampToBounds(Vector3 p, float size)
        {
            // Allow the centre to reach the world edge minus a margin, so edges stay framed but
            // the player can still bring coastal cities to the middle of the screen.
            float aspect = Cam.aspect;
            float halfW = size * aspect, halfH = size;
            float marginX = Mathf.Min(halfW * 0.6f, Bounds.width * 0.5f);
            float marginY = Mathf.Min(halfH * 0.6f, Bounds.height * 0.5f);
            p.x = Mathf.Clamp(p.x, Bounds.xMin + marginX, Bounds.xMax - marginX);
            p.y = Mathf.Clamp(p.y, Bounds.yMin + marginY, Bounds.yMax - marginY);
            return p;
        }

        /// <summary>Snaps the camera without animation.</summary>
        public void SetView(Vector2 position, float size)
        {
            _velocity = Vector2.zero;
            Cam.orthographicSize = Mathf.Clamp(size, MinSize, MaxSize);
            Vector3 p = new Vector3(position.x, position.y, transform.position.z);
            transform.position = ClampToBounds(p, Cam.orthographicSize);
            Moved?.Invoke();
        }

        /// <summary>Smoothly moves to a position and zoom. Input is ignored while focusing.</summary>
        public void FocusOn(Vector2 position, float size, float duration = 0.9f, Ease ease = Ease.InOutCubic, Action done = null)
        {
            _velocity = Vector2.zero;
            size = Mathf.Clamp(size, MinSize, MaxSize);
            Vector3 startPos = transform.position;
            float startLog = Mathf.Log(Cam.orthographicSize), endLog = Mathf.Log(size);
            Vector3 endPos = ClampToBounds(new Vector3(position.x, position.y, startPos.z), size);
            _focusing = true;
            Tweens.To(0f, 1f, duration, t =>
            {
                Cam.orthographicSize = Mathf.Exp(Mathf.Lerp(startLog, endLog, t));
                transform.position = Vector3.LerpUnclamped(startPos, endPos, t);
                Moved?.Invoke();
            }, ease, () =>
            {
                _focusing = false;
                done?.Invoke();
            }, owner: this);
        }

        public Vector2 ScreenToWorld(Vector2 screen) => Cam.ScreenToWorldPoint(screen);
        public Vector2 WorldToScreen(Vector2 world) => Cam.WorldToScreenPoint(world);

        /// <summary>Visible world rectangle (with optional padding in km).</summary>
        public Rect VisibleRect(float padding = 0f)
        {
            float h = Cam.orthographicSize, w = h * Cam.aspect;
            Vector3 p = transform.position;
            return new Rect(p.x - w - padding, p.y - h - padding, 2f * (w + padding), 2f * (h + padding));
        }
    }
}
