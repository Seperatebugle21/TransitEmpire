using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    public enum FontWeight { Regular, Medium, SemiBold, Bold }

    public enum ButtonStyle { Primary, Secondary, Ghost, Icon }

    /// <summary>
    /// Code-first UI construction helpers. The whole interface is built from code so it needs no
    /// prefabs or scene wiring, stays diffable in git and adapts to any aspect ratio.
    /// All sizes are in reference pixels of a 1920x1080 landscape canvas.
    /// </summary>
    public static class UiFactory
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchors at a single normalised point with a pivot, position and size.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool raycast = false)
        {
            RectTransform rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>A rounded ink panel with a soft shadow and a hairline edge.</summary>
        public static Image Panel(string name, Transform parent, Color? color = null, bool shadow = true, bool raycast = true)
        {
            SpriteFactory s = Game.Sprites;
            RectTransform rt = Rect(name, parent);
            if (shadow)
            {
                Image sh = Image("Shadow", rt, s.Shadow, new Color(0f, 0f, 0f, 0.55f));
                sh.rectTransform.Stretch(-36, -36, -30, -42);
            }
            Image body = Image("Body", rt, s.Rounded, color ?? UiTheme.Panel, raycast);
            body.rectTransform.Stretch();
            body.pixelsPerUnitMultiplier = 1f;
            Image edge = Image("Edge", body.rectTransform, s.Outline, UiTheme.Hairline);
            edge.rectTransform.Stretch();
            Image sheen = Image("Sheen", body.rectTransform, s.Sheen, new Color(1f, 1f, 1f, 0.035f));
            sheen.rectTransform.Stretch();
            return body;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, FontWeight weight = FontWeight.Regular,
            Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            RectTransform rt = Rect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = UiTheme.Font(weight);
            if (font != null) tmp.font = font;
            tmp.text = text;
            TextScale.Size(tmp, size);
            tmp.color = color ?? UiTheme.Text;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        /// <summary>Small uppercase, letter-spaced caption used for section headers and labels.</summary>
        public static TextMeshProUGUI Caption(string name, Transform parent, string text, float size = 20f, Color? color = null,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            TextMeshProUGUI t = Text(name, parent, text.ToUpperInvariant(), size, FontWeight.SemiBold, color ?? UiTheme.TextSecondary, align);
            if (UiTheme.Condensed != null) t.font = UiTheme.Condensed;
            t.characterSpacing = 8f;
            return t;
        }

        public static Image Icon(string name, Transform parent, string iconId, float size, Color color)
        {
            Image img = Image(name, parent, Game.Sprites.Icon(iconId), color);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.preserveAspect = true;
            return img;
        }

        public static UiButton Button(string name, Transform parent, string label, string icon, ButtonStyle style, Action onClick)
        {
            SpriteFactory s = Game.Sprites;
            RectTransform rt = Rect(name, parent);
            var button = rt.gameObject.AddComponent<UiButton>();

            Color fill, text, edge;
            switch (style)
            {
                case ButtonStyle.Primary:
                    fill = UiTheme.Accent; text = UiTheme.Ink; edge = new Color(1f, 0.93f, 0.78f, 0.55f); break;
                case ButtonStyle.Secondary:
                    fill = UiTheme.PanelRaised; text = UiTheme.Text; edge = UiTheme.Hairline; break;
                case ButtonStyle.Icon:
                    fill = new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 0.85f); text = UiTheme.Text; edge = UiTheme.Hairline; break;
                default:
                    fill = new Color(1f, 1f, 1f, 0.001f); text = UiTheme.TextSecondary; edge = new Color(0, 0, 0, 0); break;
            }

            bool round = style == ButtonStyle.Icon;
            Image bg = Image("Background", rt, round ? s.Pill : s.Rounded, fill, true);
            bg.rectTransform.Stretch();
            Image outline = Image("Edge", rt, round ? s.PillOutline : s.Outline, edge);
            outline.rectTransform.Stretch();
            button.Background = bg;
            button.BaseColor = fill;

            if (!string.IsNullOrEmpty(icon))
            {
                Image ic = Icon("Icon", rt, icon, style == ButtonStyle.Icon ? 46f : 38f, text);
                if (label == null) ic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, ic.rectTransform.sizeDelta);
                else ic.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), ic.rectTransform.sizeDelta);
                button.IconImage = ic;
            }
            // null = icon-only button; an empty string still gets a label that is filled in later.
            if (label != null)
            {
                TextMeshProUGUI t = Text("Label", rt, label, 30f, FontWeight.SemiBold, text, TextAlignmentOptions.Center);
                t.rectTransform.Stretch(string.IsNullOrEmpty(icon) ? 20f : 70f, 20f, 0f, 0f);
                button.Label = t;
            }
            button.Clicked += onClick;
            return button;
        }

        /// <summary>A thin horizontal progress bar; returns the fill image (use fillAmount).</summary>
        public static Image ProgressBar(string name, Transform parent, Color fillColor, out Image track)
        {
            SpriteFactory s = Game.Sprites;
            RectTransform rt = Rect(name, parent);
            track = Image("Track", rt, s.Pill, new Color(1f, 1f, 1f, 0.08f));
            track.rectTransform.Stretch();
            Image fill = Image("Fill", rt, s.Pill, fillColor);
            fill.rectTransform.Stretch();
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            return fill;
        }

        public static Image Divider(string name, Transform parent)
        {
            Image line = Image(name, parent, Game.Sprites.LineFade, UiTheme.Hairline);
            return line;
        }

        public static CanvasGroup Group(this Component c)
        {
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            return g != null ? g : c.gameObject.AddComponent<CanvasGroup>();
        }
    }
}
