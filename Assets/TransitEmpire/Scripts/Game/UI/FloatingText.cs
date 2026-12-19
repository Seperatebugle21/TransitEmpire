using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>Pooled "+€120" style labels that rise and fade.</summary>
    public sealed class FloatingText : MonoBehaviour
    {
        private RectTransform _root;
        private readonly Stack<TextMeshProUGUI> _pool = new Stack<TextMeshProUGUI>();
        private int _active;
        private const int MaxActive = 24;

        private struct Recent { public RectTransform Parent; public Vector2 Pos; public float Time; }
        private readonly List<Recent> _recent = new List<Recent>();

        public void Initialize(RectTransform root)
        {
            _root = UiFactory.Rect("Floating Text", root).Stretch();
        }

        /// <summary>Spawns at a world position on the map camera.</summary>
        public void SpawnWorld(Vector3 world, string text, Color color, bool big = false)
        {
            if (Game.Camera == null) return;
            Vector2 screen = Game.Camera.Cam.WorldToScreenPoint(world);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local)) return;
            Spawn(_root, local, text, color, big);
        }

        /// <summary>Spawns at a local position inside another canvas rect (e.g. the station scene).</summary>
        public void SpawnCanvas(RectTransform parent, Vector2 local, string text, Color color, bool big = false) =>
            Spawn(parent, local, text, color, big);

        private void Spawn(RectTransform parent, Vector2 local, string text, Color color, bool big)
        {
            if (_active >= MaxActive || (Game.Settings != null && !Game.Settings.floatingIncome)) return;
            local = AvoidOverlap(parent, local);
            TextMeshProUGUI t = _pool.Count > 0 ? _pool.Pop() : UiFactory.Text("Float", _root, "", 30f, FontWeight.Bold, color, TextAlignmentOptions.Center);
            t.rectTransform.SetParent(parent, false);
            t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), local, new Vector2(400f, 60f));
            t.text = text;
            TextScale.Size(t, big ? 40f : 30f);
            t.color = color;
            t.gameObject.SetActive(true);
            _active++;
            Material outlined = MapUtil.OutlinedMaterial(t.font);
            if (outlined != null) t.fontSharedMaterial = outlined;
            Tweens.To(0f, 1f, big ? 1.8f : 1.3f, p =>
            {
                if (t == null) return;
                t.rectTransform.anchoredPosition = local + new Vector2(0f, Tweens.Evaluate(Ease.OutCubic, p) * 90f);
                t.alpha = p < 0.15f ? p / 0.15f : 1f - Mathf.Clamp01((p - 0.6f) / 0.4f);
                float s = p < 0.15f ? Mathf.Lerp(0.6f, 1.08f, p / 0.15f) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((p - 0.15f) * 4f));
                t.rectTransform.localScale = new Vector3(s, s, 1f);
            }, Ease.Linear, () =>
            {
                _active--;
                if (t == null) return;
                t.gameObject.SetActive(false);
                t.rectTransform.SetParent(_root, false);
                _pool.Push(t);
            });
        }

        /// <summary>Stacks labels that appear close together in time and space so they never overprint.</summary>
        private Vector2 AvoidOverlap(RectTransform parent, Vector2 local)
        {
            float now = Time.unscaledTime;
            _recent.RemoveAll(r => now - r.Time > 0.9f || r.Parent == null);
            for (int guard = 0; guard < 8; guard++)
            {
                bool clash = false;
                foreach (Recent r in _recent)
                {
                    if (r.Parent != parent) continue;
                    // The older label has already risen by this much.
                    float risen = Tweens.Evaluate(Ease.OutCubic, Mathf.Clamp01((now - r.Time) / 1.3f)) * 90f;
                    Vector2 current = r.Pos + new Vector2(0f, risen);
                    if (Mathf.Abs(current.x - local.x) < 220f && Mathf.Abs(current.y - local.y) < 46f)
                    {
                        clash = true;
                        local.y = current.y - 50f;
                        local.x += (guard % 2 == 0 ? 1f : -1f) * 24f;
                        break;
                    }
                }
                if (!clash) break;
            }
            _recent.Add(new Recent { Parent = parent, Pos = local, Time = now });
            return local;
        }
    }
}
