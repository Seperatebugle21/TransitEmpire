using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// A burst of warm embers rising and drifting down across the screen: for wonders, new
    /// countries and story chapters. Each ember follows its own arc with drag and gravity, flickers
    /// and fades. Cheap (a few dozen images, no physics) and skipped when motion is reduced.
    /// </summary>
    public sealed class Celebration : MonoBehaviour
    {
        private struct Ember
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Life, Age, Spin, Flicker, Size;
        }

        private Ember[] _embers;
        private float _gravity;

        public static void Burst(RectTransform parent, int count = 70)
        {
            if (parent == null || Tweens.ReduceMotion || (Game.Settings != null && Game.Settings.reduceMotion)) return;
            var go = new GameObject("Celebration", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.Stretch();
            go.AddComponent<Celebration>().Init(rt, count);
        }

        private void Init(RectTransform root, int count)
        {
            Vector2 size = root.rect.size;
            if (size.x < 10f) size = new Vector2(UiRoot.ReferenceWidth, UiRoot.ReferenceHeight);
            _gravity = size.y * 0.55f;
            _embers = new Ember[count];
            for (int i = 0; i < count; i++)
            {
                Image img = UiFactory.Image("Ember", root, Game.Sprites.Glow, Color.white);
                img.raycastTarget = false;
                // Two fountains from the lower corners and a soft fall from the top centre.
                Vector2 start;
                Vector2 v;
                int kind = i % 3;
                if (kind == 2)
                {
                    start = new Vector2(Random.Range(-0.35f, 0.35f) * size.x, size.y * 0.55f);
                    v = new Vector2(Random.Range(-60f, 60f), Random.Range(-40f, 30f));
                }
                else
                {
                    float side = kind == 0 ? -1f : 1f;
                    start = new Vector2(side * size.x * 0.46f, -size.y * 0.5f);
                    v = new Vector2(-side * Random.Range(120f, 520f), Random.Range(size.y * 0.75f, size.y * 1.25f));
                }
                float s = Random.Range(14f, 40f);
                img.rectTransform.sizeDelta = new Vector2(s, s);
                img.rectTransform.anchoredPosition = start;
                _embers[i] = new Ember
                {
                    Rect = img.rectTransform, Image = img, Velocity = v,
                    Life = Random.Range(1.8f, 3.2f), Age = -Random.Range(0f, 0.45f),
                    Spin = Random.Range(-200f, 200f), Flicker = Random.Range(0f, 10f), Size = s,
                };
                img.color = new Color(1f, 0.8f, 0.45f, 0f);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool alive = false;
            for (int i = 0; i < _embers.Length; i++)
            {
                ref Ember e = ref _embers[i];
                e.Age += dt;
                if (e.Age < 0f) { alive = true; continue; }
                float t = e.Age / e.Life;
                if (t >= 1f) { if (e.Image.enabled) e.Image.enabled = false; continue; }
                alive = true;
                e.Velocity.y -= _gravity * dt * 0.6f;
                e.Velocity *= 1f - 0.9f * dt;
                e.Rect.anchoredPosition += e.Velocity * dt;
                e.Rect.localRotation = Quaternion.Euler(0f, 0f, e.Spin * e.Age);
                float flicker = 0.75f + 0.25f * Mathf.Sin(e.Flicker + e.Age * 18f);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, e.Age * 5f)) * (1f - t * t) * flicker;
                // Warm white when hot, cooling to amber.
                e.Image.color = Color.Lerp(new Color(1f, 0.95f, 0.8f, a), new Color(1f, 0.62f, 0.28f, a * 0.8f), t);
                float k = 1f - t * 0.5f;
                e.Rect.sizeDelta = new Vector2(e.Size * k, e.Size * k);
            }
            if (!alive) Destroy(gameObject);
        }
    }
}
