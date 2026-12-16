using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Centered card dialog over a scrim, scaling up gently on open. Used for discoveries,
    /// offline earnings and confirmations. Each instance destroys itself when closed.
    /// </summary>
    public class ModalCard : MonoBehaviour, IModal
    {
        protected RectTransform Card;
        protected RectTransform Body;
        private CanvasGroup _group;
        private bool _closing;
        public event Action Closed;

        public static T Create<T>(string name, Vector2 size, bool tapScrimToClose = true) where T : ModalCard
        {
            RectTransform root = UiFactory.Rect(name, Game.Ui.OverlayRoot).Stretch();
            T modal = root.gameObject.AddComponent<T>();
            modal._group = root.gameObject.AddComponent<CanvasGroup>();
            Image scrim = UiFactory.Image("Scrim", root, null, UiTheme.Scrim, true);
            scrim.rectTransform.Stretch();
            if (tapScrimToClose)
            {
                var b = scrim.gameObject.AddComponent<UiButton>();
                b.Sound = null;
                b.Squash = false;
                b.Background = scrim;
                b.BaseColor = UiTheme.Scrim;
                b.Clicked += modal.Close;
            }
            Image panel = UiFactory.Panel("Card", root, UiTheme.Panel);
            modal.Card = (RectTransform)panel.transform.parent;
            modal.Card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            modal.Body = modal.Card;
            Game.Ui.PushModal(modal);
            modal.Animate(true);
            return modal;
        }

        private void Animate(bool open)
        {
            float from = open ? 0f : 1f, to = open ? 1f : 0f;
            Tweens.To(from, to, open ? 0.45f : 0.22f, t =>
            {
                if (this == null) return;
                _group.alpha = t;
                float s = open ? Mathf.LerpUnclamped(0.88f, 1f, Tweens.Evaluate(Ease.OutBack, t)) : Mathf.Lerp(0.95f, 1f, t);
                Card.localScale = new Vector3(s, s, 1f);
            }, open ? Ease.Linear : Ease.InCubic, open ? (Action)null : () => { if (this != null) Destroy(gameObject); }, owner: this);
        }

        public void Close()
        {
            if (_closing) return;
            _closing = true;
            _group.blocksRaycasts = false;
            Game.Ui.PopModal(this);
            Animate(false);
            Closed?.Invoke();
        }

        // ------------------------------------------------------------------ helpers

        protected TextMeshProUGUI AddText(string text, float size, FontWeight weight, Color color, float y, float height,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false)
        {
            TextMeshProUGUI t = UiFactory.Text("Text", Body, text, size, weight, color, align);
            t.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(Card.sizeDelta.x - 100f, height));
            if (wrap) { t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Overflow; }
            return t;
        }

        protected UiButton AddButton(string label, string icon, ButtonStyle style, Action click, float x, float width)
        {
            UiButton b = UiFactory.Button(label, Body, label, icon, style, click);
            ((RectTransform)b.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 40f), new Vector2(width, 88f));
            return b;
        }
    }

    public sealed class ConfirmDialog : ModalCard
    {
        public static void Show(string title, string message, string confirmLabel, bool destructive, Action confirmed)
        {
            ConfirmDialog d = Create<ConfirmDialog>("Confirm", new Vector2(820f, 420f));
            d.AddText(title, 40f, FontWeight.SemiBold, UiTheme.Text, -50f, 56f);
            d.AddText(message, 25f, FontWeight.Regular, UiTheme.TextSecondary, -120f, 120f, TextAlignmentOptions.Top, true);
            d.AddButton("Cancel", null, ButtonStyle.Secondary, d.Close, -175f, 320f);
            UiButton ok = d.AddButton(confirmLabel, null, ButtonStyle.Primary, () => { d.Close(); confirmed?.Invoke(); }, 175f, 320f);
            if (destructive)
            {
                ok.BaseColor = UiTheme.Negative;
                ok.Background.color = UiTheme.Negative;
            }
        }
    }

    public sealed class OfflinePopup : ModalCard
    {
        public static void Show(double earnings, double seconds)
        {
            OfflinePopup d = Create<OfflinePopup>("Offline", new Vector2(760f, 520f));
            Image icon = UiFactory.Icon("Icon", d.Body, "clock", 72f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(72f, 72f));
            d.AddText("WHILE YOU WERE AWAY", 22f, FontWeight.SemiBold, UiTheme.TextSecondary, -134f, 30f).characterSpacing = 10f;
            d.AddText("Your trains kept running for " + Simulation.NumberFormat.Duration((float)seconds) + ".", 25f, FontWeight.Regular, UiTheme.TextSecondary, -176f, 40f);
            d.AddText("+" + Simulation.NumberFormat.Money(earnings), 72f, FontWeight.Bold, UiTheme.Accent, -232f, 90f);
            d.AddButton("Collect", "coin", ButtonStyle.Primary, d.Close, 0f, 360f).Sound = "coin";
        }
    }
}
