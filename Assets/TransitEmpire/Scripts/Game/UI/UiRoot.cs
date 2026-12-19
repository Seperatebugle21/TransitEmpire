using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace TransitEmpire.Game
{
    /// <summary>
    /// Builds the canvases (scene, HUD, overlay, loading), the EventSystem and every screen, and
    /// manages the modal stack so the back gesture/Escape always closes the top-most layer.
    /// </summary>
    public sealed class UiRoot : MonoBehaviour
    {
        public const float ReferenceWidth = 1920f, ReferenceHeight = 1080f;

        public RectTransform SceneRoot { get; private set; }
        public RectTransform HudRoot { get; private set; }
        public RectTransform OverlayRoot { get; private set; }
        public RectTransform OverlaySafe { get; private set; }
        public RectTransform TopRoot { get; private set; }
        /// <summary>Full-screen story scenes: above panels and the tutorial, below the loading screen.</summary>
        public RectTransform StoryRoot { get; private set; }

        public Hud Hud { get; private set; }
        public FloatingText Floating { get; private set; }
        public ToastStack Toasts { get; private set; }
        public LoadingScreen Loading { get; private set; }
        public TutorialController Tutorial { get; private set; }

        private readonly List<IModal> _modals = new List<IModal>();

        /// <summary>Creates canvases and the loading screen (before the game data is ready).</summary>
        public void CreateShell()
        {
            CreateEventSystem();
            SceneRoot = CreateCanvas("Scene Canvas", 0, false);
            HudRoot = CreateCanvas("HUD Canvas", 10, true);
            OverlayRoot = CreateCanvas("Overlay Canvas", 20, false);
            OverlaySafe = UiFactory.Rect("Safe Area", OverlayRoot).Stretch();
            OverlaySafe.gameObject.AddComponent<SafeAreaFitter>();
            TopRoot = CreateCanvas("Top Canvas", 30, false);
            Loading = new GameObject("Loading").AddComponent<LoadingScreen>();
            Loading.transform.SetParent(transform, false);
            Loading.Build(TopRoot);
        }

        /// <summary>Builds the in-game UI once the simulation exists.</summary>
        public void CreateGameUi()
        {
            Floating = gameObject.AddComponent<FloatingText>();
            Floating.Initialize(OverlayRoot);
            Toasts = gameObject.AddComponent<ToastStack>();
            Toasts.Initialize(OverlaySafe);
            Hud = gameObject.AddComponent<Hud>();
            Hud.Build(HudRoot);
            // Above panels and dialogs (20), below the loading screen (30).
            RectTransform tutorialRoot = CreateCanvas("Tutorial Canvas", 25, true);
            Tutorial = gameObject.AddComponent<TutorialController>();
            Tutorial.Initialize(tutorialRoot);
            StoryRoot = CreateCanvas("Story Canvas", 27, false);
        }

        private void CreateEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.transform.SetParent(transform, false);
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        private RectTransform CreateCanvas(string name, int order, bool safeArea)
        {
            var go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.pixelPerfect = false;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // Landscape phones are very wide: match height so vertical sizes stay consistent,
            // but lean slightly on width so 4:3 tablets do not get oversized controls.
            scaler.matchWidthOrHeight = 0.8f;
            scaler.referencePixelsPerUnit = 100f;
            go.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)go.transform;
            if (!safeArea) return root;
            RectTransform safe = UiFactory.Rect("Safe Area", root).Stretch();
            safe.gameObject.AddComponent<SafeAreaFitter>();
            return safe;
        }

        // ------------------------------------------------------------------ photo mode

        /// <summary>The interface is hidden so the map or the station can be enjoyed on its own.</summary>
        public bool PhotoMode { get; private set; }
        private RectTransform _photoRoot;

        public void SetPhotoMode(bool on)
        {
            if (PhotoMode == on) return;
            PhotoMode = on;
            foreach (RectTransform r in new[] { HudRoot, OverlayRoot })
            {
                Canvas c = r != null ? r.GetComponentInParent<Canvas>() : null;
                if (c != null) c.enabled = !on;
            }
            if (on && _photoRoot == null) BuildPhotoControls();
            if (_photoRoot != null) _photoRoot.gameObject.SetActive(on);
            Game.Audio?.Play(on ? "whoosh" : "close", 0.4f);
        }

        private void BuildPhotoControls()
        {
            _photoRoot = CreateCanvas("Photo Canvas", 26, true);
            UiButton back = UiFactory.Button("Show Interface", _photoRoot, null, "eye", ButtonStyle.Icon, () => SetPhotoMode(false));
            var rt = (RectTransform)back.transform;
            rt.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(84f, 84f));
            var group = back.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0.45f;
            TMPro.TextMeshProUGUI hint = UiFactory.Text("Hint", _photoRoot, "Tap the eye to bring the interface back", 22f,
                FontWeight.Medium, UiTheme.TextSecondary, TMPro.TextAlignmentOptions.Right);
            hint.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-128f, -48f), new Vector2(560f, 40f));
            Tweens.To(1f, 0f, 1.2f, a => { if (hint != null) hint.alpha = a; }, Ease.InCubic, delay: 3.5f, owner: hint);
        }

        /// <summary>A burst of embers over everything (wonders, new countries, story chapters).</summary>
        public void Celebrate(int count = 70)
        {
            Celebration.Burst(OverlayRoot, count);
            Haptics.Pulse();
        }

        // ------------------------------------------------------------------ modals

        public bool HasModal => _modals.Count > 0;

        /// <summary>True while a centred dialog (discovery, offline, confirm) is open.</summary>
        public bool HasPopup => _modals.Exists(m => m is ModalCard);

        public bool IsOpen(IModal modal) => _modals.Contains(modal);

        public void PushModal(IModal modal)
        {
            // Anything that asks for the player's attention brings the interface back.
            if (PhotoMode) SetPhotoMode(false);
            if (!_modals.Contains(modal)) _modals.Add(modal);
            Game.Input.MapInputEnabled = false;
        }

        public void PopModal(IModal modal)
        {
            _modals.Remove(modal);
            // Gestures are routed per view by the ViewDirector; only modals block them globally.
            if (_modals.Count == 0 && Game.Input != null) Game.Input.MapInputEnabled = true;
        }

        /// <summary>Closes the top-most modal. Returns false if there was none.</summary>
        public bool Back()
        {
            if (PhotoMode) { SetPhotoMode(false); return true; }
            if (_modals.Count == 0) return false;
            _modals[_modals.Count - 1].Close();
            return true;
        }

        public void CloseAll()
        {
            for (int i = _modals.Count - 1; i >= 0; i--) _modals[i].Close();
        }
    }

    public interface IModal
    {
        void Close();
    }
}
