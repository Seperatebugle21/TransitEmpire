using System;
using System.Collections.Generic;
using UnityEngine;

namespace TransitEmpire.Game
{
    public enum Ease { Linear, OutCubic, InOutCubic, OutBack, OutQuint, InCubic, OutSine, InOutSine }

    /// <summary>
    /// Minimal tween engine: one MonoBehaviour updates a pooled list of float tweens. Used for all
    /// UI motion and camera moves so animation timing and easing stay consistent across the game.
    /// Uses unscaled time so pause menus still animate.
    /// </summary>
    public sealed class Tweens : MonoBehaviour
    {
        private sealed class Tween
        {
            public float From, To, Duration, Elapsed, Delay;
            public Action<float> Setter;
            public Action OnComplete;
            public Ease Ease;
            public object Owner;
            public bool Alive;
        }

        private static Tweens _instance;
        private readonly List<Tween> _active = new List<Tween>(64);
        private readonly Stack<Tween> _pool = new Stack<Tween>(64);

        /// <summary>When true (accessibility), durations are shortened drastically.</summary>
        public static bool ReduceMotion;

        public static void Ensure(GameObject host)
        {
            if (_instance == null) _instance = host.AddComponent<Tweens>();
        }

        public static void To(float from, float to, float duration, Action<float> setter, Ease ease = Ease.OutCubic,
            Action onComplete = null, float delay = 0f, object owner = null)
        {
            if (_instance == null)
            {
                setter(to);
                onComplete?.Invoke();
                return;
            }
            if (owner != null) Kill(owner);
            Tween t = _instance._pool.Count > 0 ? _instance._pool.Pop() : new Tween();
            t.From = from;
            t.To = to;
            t.Duration = ReduceMotion ? Mathf.Min(duration, 0.08f) : Mathf.Max(0.0001f, duration);
            t.Elapsed = 0f;
            t.Delay = ReduceMotion ? 0f : delay;
            t.Setter = setter;
            t.OnComplete = onComplete;
            t.Ease = ease;
            t.Owner = owner;
            t.Alive = true;
            _instance._active.Add(t);
            if (t.Delay <= 0f) setter(from);
        }

        /// <summary>Stops all tweens registered with this owner (without completing them).</summary>
        public static void Kill(object owner)
        {
            if (_instance == null || owner == null) return;
            foreach (Tween t in _instance._active)
                if (t.Alive && ReferenceEquals(t.Owner, owner)) t.Alive = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _active.Count; i++)
            {
                Tween t = _active[i];
                if (!t.Alive) continue;
                if (t.Delay > 0f)
                {
                    t.Delay -= dt;
                    if (t.Delay > 0f) continue;
                    t.Setter(t.From);
                }
                t.Elapsed += dt;
                float p = Mathf.Clamp01(t.Elapsed / t.Duration);
                t.Setter(Mathf.LerpUnclamped(t.From, t.To, Evaluate(t.Ease, p)));
                if (p >= 1f)
                {
                    t.Alive = false;
                    t.OnComplete?.Invoke();
                }
            }
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Alive) continue;
                Tween dead = _active[i];
                dead.Setter = null;
                dead.OnComplete = null;
                dead.Owner = null;
                _pool.Push(dead);
                _active.RemoveAt(i);
            }
        }

        public static float Evaluate(Ease ease, float t)
        {
            switch (ease)
            {
                case Ease.OutCubic: { float f = 1f - t; return 1f - f * f * f; }
                case Ease.InCubic: return t * t * t;
                case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
                case Ease.OutBack: { const float c1 = 1.4f, c3 = c1 + 1f; float f = t - 1f; return 1f + c3 * f * f * f + c1 * f * f; }
                case Ease.OutQuint: { float f = 1f - t; return 1f - f * f * f * f * f; }
                case Ease.OutSine: return Mathf.Sin(t * Mathf.PI * 0.5f);
                case Ease.InOutSine: return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
                default: return t;
            }
        }
    }
}
