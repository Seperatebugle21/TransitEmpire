using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Title card shown while the world is generated and painted. Built from plain uGUI with a
    /// fallback-safe font so it works even before the custom fonts are ready.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private static readonly string[] Tips =
        {
            "Passengers pay only when they arrive. Long journeys pay more.",
            "Each new city joins your network by a line to its nearest station.",
            "Busy hubs need extra platforms, or trains will queue outside.",
            "Coastal cities can reach new continents by ferry.",
            "VIP travellers glow gold. Lounges attract more of them.",
            "Your trains keep earning for a while when you are away.",
        };

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _fill;
        private TextMeshProUGUI _status;
        private float _shown;

        public void Build(RectTransform parent)
        {
            _root = UiFactory.Rect("Loading Screen", parent).Stretch();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            Image bg = UiFactory.Image("Background", _root, null, Procedural.Palette.Abyss.ToColor(), true);
            bg.rectTransform.Stretch();

            TextMeshProUGUI title = UiFactory.Text("Title", _root, "TRANSIT EMPIRE", 96f, FontWeight.Bold, UiTheme.Moonlight, TextAlignmentOptions.Center);
            title.characterSpacing = 28f;
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1600f, 130f));
            TextMeshProUGUI sub = UiFactory.Text("Subtitle", _root, "a quiet railway at the edge of the map", 28f, FontWeight.Regular, UiTheme.TextSecondary, TextAlignmentOptions.Center);
            sub.fontStyle = FontStyles.Italic;
            sub.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(1200f, 40f));

            _fill = UiFactory.ProgressBar("Progress", _root, UiTheme.Accent, out Image _);
            ((RectTransform)_fill.transform.parent).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(520f, 6f));
            _status = UiFactory.Caption("Status", _root, "Preparing", 20f, UiTheme.TextMuted, TextAlignmentOptions.Center);
            _status.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(900f, 30f));

            TextMeshProUGUI tip = UiFactory.Text("Tip", _root, Tips[Random.Range(0, Tips.Length)], 24f, FontWeight.Regular, UiTheme.TextSecondary, TextAlignmentOptions.Center);
            tip.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1400f, 40f));
        }

        public void SetProgress(float value, string status)
        {
            _fill.fillAmount = Mathf.Max(_fill.fillAmount, Mathf.Clamp01(value));
            if (status != null) _status.text = status.ToUpperInvariant();
        }

        /// <summary>Replaces the status line with a readable error (kept on screen).</summary>
        public void ShowError(string message)
        {
            _status.text = message;
            _status.textWrappingMode = TextWrappingModes.Normal;
            _status.characterSpacing = 0f;
            _status.color = UiTheme.Negative;
            TextScale.Size(_status, 22f);
            _status.rectTransform.sizeDelta = new Vector2(1500f, 220f);
            _status.rectTransform.anchoredPosition = new Vector2(0f, -230f);
        }

        public void Show()
        {
            _root.gameObject.SetActive(true);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _fill.fillAmount = 0f;
            _shown = Time.unscaledTime;
        }

        public void Hide()
        {
            _group.blocksRaycasts = false;
            // Hold briefly so a fast load still reads as a deliberate title card.
            float delay = Mathf.Max(0f, 0.6f - (Time.unscaledTime - _shown));
            Tweens.To(1f, 0f, 0.8f, a => _group.alpha = a, Ease.InOutSine, () => _root.gameObject.SetActive(false), delay);
        }
    }
}
