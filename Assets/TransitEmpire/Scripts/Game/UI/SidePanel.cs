using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// A sheet that slides in from the right edge over a dimmed scrim, with a title, a close
    /// button and a vertically scrolling content column. Base for station, network and settings.
    /// </summary>
    public abstract class SidePanel : MonoBehaviour, IModal
    {
        public const float Width = 700f;

        protected RectTransform Root, Sheet, Content;
        protected TextMeshProUGUI Title, Subtitle;
        protected ScrollRect Scroll;
        private CanvasGroup _scrim;
        private float _restX = -20f;
        public bool IsOpen { get; private set; }

        public event Action Closed;

        protected void BuildShell(string title, string icon)
        {
            RectTransform overlay = Game.Ui.OverlayRoot;
            Root = UiFactory.Rect(GetType().Name, overlay).Stretch();

            Image scrim = UiFactory.Image("Scrim", Root, null, UiTheme.Scrim, true);
            scrim.rectTransform.Stretch();
            _scrim = scrim.Group();
            var scrimButton = scrim.gameObject.AddComponent<UiButton>();
            scrimButton.Sound = null;
            scrimButton.Squash = false;
            scrimButton.Background = scrim;
            scrimButton.BaseColor = UiTheme.Scrim;
            scrimButton.Clicked += Close;

            Sheet = UiFactory.Rect("Sheet", Root);
            Sheet.anchorMin = new Vector2(1f, 0f);
            Sheet.anchorMax = new Vector2(1f, 1f);
            Sheet.pivot = new Vector2(1f, 0.5f);
            Sheet.sizeDelta = new Vector2(Width, -40f);
            Sheet.anchoredPosition = new Vector2(-20f, 0f);
            Image body = UiFactory.Panel("Body", Sheet, UiTheme.Panel);
            ((RectTransform)body.transform.parent).Stretch();

            // Safe area: keep content clear of the notch on the right in landscape.
            float rightInset = Screen.width > 0 ? (Screen.width - Screen.safeArea.xMax) / Screen.width * UiRoot.ReferenceWidth : 0f;
            _restX = -20f - Mathf.Max(0f, rightInset) * 0.8f;
            Sheet.anchoredPosition = new Vector2(_restX, 0f);

            Image ic = UiFactory.Icon("Title Icon", Sheet, icon, 44f, UiTheme.Accent);
            ic.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(44f, 44f));
            Title = UiFactory.Text("Title", Sheet, title, 40f, FontWeight.SemiBold);
            Title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -30f), new Vector2(Width - 220f, 52f));
            Subtitle = UiFactory.Caption("Subtitle", Sheet, "", 20f);
            Subtitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(102f, -82f), new Vector2(Width - 220f, 28f));
            // Long subtitles (station, continent and building) shrink a little rather than being cut off.
            TextScale.AutoSize(Subtitle, 14f, 20f);
            UiButton close = UiFactory.Button("Close", Sheet, null, "close", ButtonStyle.Icon, Close);
            ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(84f, 84f));
            close.Sound = "close";

            RectTransform viewport = UiFactory.Rect("Viewport", Sheet).Stretch(24f, 24f, 130f, 24f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            Content = UiFactory.Rect("Content", viewport);
            Content.anchorMin = new Vector2(0f, 1f);
            Content.anchorMax = new Vector2(1f, 1f);
            Content.pivot = new Vector2(0.5f, 1f);
            Content.sizeDelta = Vector2.zero;
            var layout = Content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(8, 8, 8, 40);
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var fitter = Content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Scroll = viewport.gameObject.AddComponent<ScrollRect>();
            Scroll.viewport = viewport;
            Scroll.content = Content;
            Scroll.horizontal = false;
            Scroll.movementType = ScrollRect.MovementType.Elastic;
            Scroll.scrollSensitivity = 30f;
            Scroll.decelerationRate = 0.12f;

            Root.gameObject.SetActive(false);
        }

        public virtual void Open()
        {
            if (IsOpen) { Refresh(); return; }
            IsOpen = true;
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            Game.Ui.PushModal(this);
            Refresh();
            Scroll.verticalNormalizedPosition = 1f;
            Game.Audio?.Play("open");
            Tweens.To(0f, 1f, 0.42f, t =>
            {
                _scrim.alpha = t;
                Sheet.anchoredPosition = new Vector2(Mathf.Lerp(Width + 60f, _restX, t), 0f);
            }, Ease.OutQuint, owner: this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Game.Ui.PopModal(this);
            float start = Sheet.anchoredPosition.x;
            Tweens.To(0f, 1f, 0.28f, t =>
            {
                _scrim.alpha = 1f - t;
                Sheet.anchoredPosition = new Vector2(Mathf.Lerp(start, Width + 60f, t), 0f);
            }, Ease.InCubic, () => { if (!IsOpen) Root.gameObject.SetActive(false); }, owner: this);
            Closed?.Invoke();
        }

        protected virtual void Update()
        {
            if (IsOpen) Tick();
        }

        /// <summary>Rebuilds content when opened.</summary>
        protected abstract void Refresh();

        /// <summary>Per-frame live values while open (affordability, stats).</summary>
        protected virtual void Tick() { }

        // ------------------------------------------------------------------ content helpers

        protected RectTransform Section(string caption)
        {
            TextMeshProUGUI t = UiFactory.Caption("Section", Content, caption, 20f, UiTheme.TextMuted);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 46f;
            t.alignment = TextAlignmentOptions.BottomLeft;
            return t.rectTransform;
        }

        /// <summary>A quiet line hinting at content that is still hidden (late-game items, other countries).</summary>
        protected void Teaser(string text)
        {
            Image panel = UiFactory.Panel("Teaser", Content, new Color(1f, 1f, 1f, 0.025f), false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 96f);
            Image icon = UiFactory.Icon("Icon", rt, "fog", 40f, UiTheme.TextMuted);
            icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(40f, 40f));
            TextMeshProUGUI t = UiFactory.Text("Text", rt, text, 21f, FontWeight.Regular, UiTheme.TextMuted);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontStyle = FontStyles.Italic;
            t.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(Width - 170f, 80f));
            t.alignment = TextAlignmentOptions.Left;
        }

        protected void ClearContent()
        {
            for (int i = Content.childCount - 1; i >= 0; i--) Destroy(Content.GetChild(i).gameObject);
        }

        protected static LayoutElement Height(Component c, float height)
        {
            LayoutElement le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return le;
        }
    }
}
