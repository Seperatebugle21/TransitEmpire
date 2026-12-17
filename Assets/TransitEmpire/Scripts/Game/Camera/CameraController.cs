using System;
using System.Collections.Generic;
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
        /// <summary>0 at "street level" of the classic map (55 km) … 1 at a whole-country view. Fixed
        /// reference sizes keep every zoom-dependent effect tuned however deep or far the camera can go.</summary>
        public float ZoomT => Mathf.InverseLerp(Mathf.Log(ClassicNear), Mathf.Log(ClassicFar), Mathf.Log(Size));
        /// <summary>0 at the classic closest zoom … 1 at the new deepest zoom (individual streets and rails).</summary>
        public float DeepZoomT => Mathf.InverseLerp(Mathf.Log(ClassicNear), Mathf.Log(Mathf.Min(MinSize, ClassicNear * 0.99f)), Mathf.Log(Size));
        public const float ClassicNear = 55f, ClassicFar = 2480f;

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

        public void ConfigureWorld(float width, float height) => ConfigureRegions(new[] { new Rect(0, 0, width, height) });

        // Opened countries: the camera centre may roam inside them only (the rest lies in mist).
        private Rect[] _areas = { new Rect(0, 0, 6400, 4000) };
        private bool[] _openLeft = { false }, _openRight = { false }, _openDown = { false }, _openUp = { false };

        /// <summary>
        /// Limits the camera to a set of axis-aligned areas (the opened countries). Edges shared with
        /// another open area get no margin, so the camera glides freely from one country to the next.
        /// </summary>
        public void ConfigureRegions(IList<Rect> areas)
        {
            if (areas == null || areas.Count == 0) return;
            int n = areas.Count;
            _areas = new Rect[n];
            _openLeft = new bool[n]; _openRight = new bool[n]; _openDown = new bool[n]; _openUp = new bool[n];
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                _areas[i] = areas[i];
                xMin = Mathf.Min(xMin, areas[i].xMin); yMin = Mathf.Min(yMin, areas[i].yMin);
                xMax = Mathf.Max(xMax, areas[i].xMax); yMax = Mathf.Max(yMax, areas[i].yMax);
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    Rect a = _areas[i], b = _areas[j];
                    bool overlapY = b.yMin < a.yMax - 1f && b.yMax > a.yMin + 1f;
                    bool overlapX = b.xMin < a.xMax - 1f && b.xMax > a.xMin + 1f;
                    if (overlapY && Mathf.Abs(b.xMax - a.xMin) < 1f) _openLeft[i] = true;
                    if (overlapY && Mathf.Abs(b.xMin - a.xMax) < 1f) _openRight[i] = true;
                    if (overlapX && Mathf.Abs(b.yMax - a.yMin) < 1f) _openDown[i] = true;
                    if (overlapX && Mathf.Abs(b.yMin - a.yMax) < 1f) _openUp[i] = true;
                }
            Bounds = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            float aspect = Cam != null ? Mathf.Max(0.5f, Cam.aspect) : 2f;
            MaxSize = Mathf.Max(_areas[0].height, Mathf.Max(Bounds.height, Bounds.width / aspect * 0.8f)) * 0.62f;
            if (Cam != null)
            {
                if (Cam.orthographicSize > MaxSize) Cam.orthographicSize = MaxSize;
                transform.position = ClampToBounds(transform.position, Cam.orthographicSize);
            }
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
            Vector3 best = p;
            float bestD = float.MaxValue;
            for (int i = 0; i < _areas.Length; i++)
            {
                Rect a = _areas[i];
                float mx = Mathf.Min(halfW * 0.6f, a.width * 0.5f), my = Mathf.Min(halfH * 0.6f, a.height * 0.5f);
                float x0 = a.xMin + (_openLeft[i] ? 0f : mx), x1 = a.xMax - (_openRight[i] ? 0f : mx);
                float y0 = a.yMin + (_openDown[i] ? 0f : my), y1 = a.yMax - (_openUp[i] ? 0f : my);
                if (x0 > x1) x0 = x1 = (a.xMin + a.xMax) * 0.5f;
                if (y0 > y1) y0 = y1 = (a.yMin + a.yMax) * 0.5f;
                var q = new Vector3(Mathf.Clamp(p.x, x0, x1), Mathf.Clamp(p.y, y0, y1), p.z);
                float d = (q - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = q; }
            }
            return best;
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
