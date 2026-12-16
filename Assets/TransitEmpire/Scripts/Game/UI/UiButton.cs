using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Touch-friendly button: presses down with a quick squash, releases with a gentle overshoot,
    /// plays the tap sound, and only fires if the finger is released over the button.
    /// </summary>
    public sealed class UiButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler
    {
        public event Action Clicked;
        public Image Background;
        public Image IconImage;
        public TextMeshProUGUI Label;
        public Color BaseColor;
        public string Sound = "tap";
        /// <summary>Press animation; off for full-screen scrims.</summary>
        public bool Squash = true;

        private bool _interactable = true;
        private bool _pressed;

        public bool Interactable
        {
            get => _interactable;
            set
            {
                if (_interactable == value) return;
                _interactable = value;
                if (Background != null) Background.color = value ? BaseColor : Color.Lerp(BaseColor, UiTheme.Panel, 0.55f);
                float a = value ? 1f : 0.45f;
                if (Label != null) Label.alpha = a;
                if (IconImage != null) { Color c = IconImage.color; c.a = a; IconImage.color = c; }
            }
        }

        public void SetLabel(string text)
        {
            if (Label != null && Label.text != text) Label.text = text;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Squash) return;
            _pressed = true;
            Animate(transform.localScale.x, 0.94f, 0.08f, Ease.OutCubic);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            Animate(transform.localScale.x, 1f, 0.28f, Ease.OutBack);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_pressed) return;
            _pressed = false;
            Animate(transform.localScale.x, 1f, 0.2f, Ease.OutCubic);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.dragging) return;
            if (!_interactable)
            {
                Game.Audio?.Play("error");
                Shake();
                return;
            }
            if (!string.IsNullOrEmpty(Sound)) Game.Audio?.Play(Sound);
            Clicked?.Invoke();
        }

        public void Shake()
        {
            Vector2 origin = ((RectTransform)transform).anchoredPosition;
            Tweens.To(0f, 1f, 0.35f, t =>
            {
                if (this == null) return;
                float offset = Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * 10f;
                ((RectTransform)transform).anchoredPosition = origin + new Vector2(offset, 0f);
            }, Ease.Linear, () => { if (this != null) ((RectTransform)transform).anchoredPosition = origin; }, owner: Background);
        }

        private void Animate(float from, float to, float duration, Ease ease)
        {
            Tweens.To(from, to, duration, s => { if (this != null) transform.localScale = new Vector3(s, s, 1f); }, ease, owner: this);
        }
    }
}
