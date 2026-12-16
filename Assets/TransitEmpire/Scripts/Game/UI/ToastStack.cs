using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>Event notifications that slide down from the top, stack, and leave on their own.</summary>
    public sealed class ToastStack : MonoBehaviour
    {
        private RectTransform _root;
        private readonly List<RectTransform> _toasts = new List<RectTransform>();
        private const float Height = 104f, Gap = 14f;

        public void Initialize(RectTransform safe)
        {
            _root = UiFactory.Rect("Toasts", safe);
            _root.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(780f, 400f));
        }

        public void Show(string icon, string title, string body, Color accent, float seconds = 4.5f)
        {
            Image panel = UiFactory.Panel("Toast", _root);
            RectTransform rt = (RectTransform)panel.transform.parent;
            rt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 60f), new Vector2(760f, Height));
            CanvasGroup group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;

            Image stripe = UiFactory.Image("Accent", rt, Game.Sprites.Pill, accent);
            stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(6f, Height - 36f));
            Image ic = UiFactory.Icon("Icon", rt, icon, 52f, accent);
            ic.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(70f, 0f), new Vector2(52f, 52f));
            TextMeshProUGUI t = UiFactory.Text("Title", rt, title, 30f, FontWeight.SemiBold, UiTheme.Text);
            t.rectTransform.Stretch(116f, 24f, 16f, Height * 0.5f);
            TextMeshProUGUI b = UiFactory.Text("Body", rt, body, 23f, FontWeight.Regular, UiTheme.TextSecondary);
            b.rectTransform.Stretch(116f, 24f, Height * 0.5f - 2f, 12f);

            _toasts.Insert(0, rt);
            while (_toasts.Count > 3)
            {
                RectTransform old = _toasts[_toasts.Count - 1];
                _toasts.RemoveAt(_toasts.Count - 1);
                Destroy(old.gameObject);
            }
            Layout();
            Tweens.To(0f, 1f, 0.35f, a => { if (group != null) group.alpha = a; }, Ease.OutCubic);
            Tweens.To(0f, 1f, 0.4f, a => { if (group != null) group.alpha = 1f - a; }, Ease.InCubic, () =>
            {
                if (rt == null) return;
                _toasts.Remove(rt);
                Destroy(rt.gameObject);
                Layout();
            }, seconds);
        }

        private void Layout()
        {
            for (int i = 0; i < _toasts.Count; i++)
            {
                RectTransform rt = _toasts[i];
                float from = rt.anchoredPosition.y, to = -i * (Height + Gap);
                Tweens.To(from, to, 0.35f, y => { if (rt != null) rt.anchoredPosition = new Vector2(0f, y); }, Ease.OutBack, owner: rt);
            }
        }
    }
}
