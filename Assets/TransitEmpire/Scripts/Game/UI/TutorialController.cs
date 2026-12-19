using System;
using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Guided first-session tutorial. Each step shows a coach card next to the thing it talks
    /// about, with a pulsing highlight, and either waits for the player to do it (explore, select
    /// a city, open a panel…) or offers a Next button. It never blocks the game: the player can
    /// play through it, skip it, or replay it from Settings. Progress is stored in the save.
    /// </summary>
    public sealed class TutorialController : MonoBehaviour
    {
        public const int Finished = 100;

        private sealed class Step
        {
            public string Title, Body;
            public Func<RectTransform> Target;   // UI element to highlight
            public Func<Vector3?> WorldTarget;    // map position to highlight
            public Func<bool> Done;               // auto-advance condition (null = Next button)
            public bool AllowOverPopups;
            public string NextLabel = "Next";
        }

        private readonly List<Step> _steps = new List<Step>();
        private RectTransform _root, _card, _highlight, _ring;
        private CanvasGroup _group;
        private TextMeshProUGUI _title, _body, _progress;
        private UiButton _next;
        private int _shownStep = -1;
        private float _alpha;
        private int _stepStartStations;
        private int _upgradesBought;

        private static GameSimulation Sim => Game.Sim;
        private static Hud Hud => Game.Ui.Hud;

        public void Initialize(RectTransform root)
        {
            _root = root;
            BuildSteps();
            BuildVisuals();
            Sim.UpgradePurchased += (_, __) => _upgradesBought++;
        }

        // ------------------------------------------------------------------ content

        private void BuildSteps()
        {
            _steps.Add(new Step
            {
                Title = "Welcome, stationmaster",
                Body = "You run a small railway at the edge of an uncharted land. One station, one city, and mist everywhere else. Let's change that.",
                NextLabel = "Let's go",
            });
            _steps.Add(new Step
            {
                Title = "Your treasury",
                Body = "Passengers pay their fare when they reach their destination. Longer journeys pay more. Your income per minute is shown below.",
                Target = () => Hud.TreasuryRect,
            });
            _steps.Add(new Step
            {
                Title = "Explore a new city",
                Body = "Tap Explore to send surveyors into the mist. They will find a city and connect it to your nearest station with a new line.",
                Target = () => Hud.ExploreRect,
                Done = () => Sim.Network.Stations.Count > _stepStartStations && !Game.Views.Transitioning && !Game.Ui.HasPopup,
            });
            _steps.Add(new Step
            {
                Title = "The world map",
                Body = "Trains now run between your cities on their own. Drag to look around, pinch to zoom. Tap a city to select it.",
                WorldTarget = () => NewestStation(),
                Done = () => (Game.Views.Mode == ViewMode.Map && Game.Views.FocusStation >= 0) || Game.Views.Mode == ViewMode.Station,
            });
            _steps.Add(new Step
            {
                Title = "Visit the station",
                Body = "Tap the selected city again, or press Enter, to go down to its platforms.",
                WorldTarget = () => Game.Views.FocusStation >= 0 ? (Vector3?)Game.Map.StationPosition(Game.Views.FocusStation) : NewestStation(),
                Done = () => Game.Views.Mode == ViewMode.Station && !Game.Views.Transitioning,
            });
            _steps.Add(new Step
            {
                Title = "Life on the platform",
                Body = "Travellers gather here and board when a train arrives. Drag sideways to look along the station. Busy stations earn the most.",
            });
            _steps.Add(new Step
            {
                Title = "Manage the station",
                Body = "Open Manage to see this station's numbers and buy upgrades for it.",
                Target = () => Hud.ManageRect,
                Done = () => Hud.StationPanel.IsOpen,
            });
            _steps.Add(new Step
            {
                Title = "Station upgrades",
                Body = "A bigger waiting hall, posters, faster gates, extra platforms… Buy one when you can afford it, or close the panel to continue.",
                Done = () => _upgradesBought > 0 || !Hud.StationPanel.IsOpen,
            });
            _steps.Add(new Step
            {
                Title = "Company upgrades",
                Body = "Here you improve every train and every line at once: faster motors, more carriages, extra trains per line.",
                Target = () => Hud.CompanyRect,
            });
            _steps.Add(new Step
            {
                Title = "Research",
                Body = "Your engineers research new trains, freight, shops and hotels. Points come in by themselves; pick what to study next here.",
                Target = () => Hud.ResearchRect,
            });
            _steps.Add(new Step
            {
                Title = "Goals",
                Body = "Contracts pay a bonus for short jobs, achievements reward milestones, and later you can found a new railway for a lasting legacy.",
                Target = () => Hud.GoalsRect,
            });
            _steps.Add(new Step
            {
                Title = "Keep the lanterns lit",
                Body = "Explore further, grow your cities and build your own lines between them. With enough stations, expeditions reach other continents by ferry. Good luck!",
                Target = () => Hud.ExpeditionRect.gameObject.activeInHierarchy ? Hud.ExpeditionRect : Hud.ExploreRect,
                NextLabel = "Finish",
            });
        }

        private Vector3? NewestStation()
        {
            int n = Sim.Network.Stations.Count;
            return n > 0 ? (Vector3?)Game.Map.StationPosition(n - 1) : null;
        }

        // ------------------------------------------------------------------ visuals

        private void BuildVisuals()
        {
            SpriteFactory s = Game.Sprites;
            _highlight = UiFactory.Image("Highlight", _root, s.Outline, UiTheme.Accent).rectTransform;
            _highlight.GetComponent<Image>().pixelsPerUnitMultiplier = 0.6f;
            _ring = UiFactory.Image("Ring", _root, s.Ring, UiTheme.Accent).rectTransform;
            _ring.sizeDelta = new Vector2(120f, 120f);

            Image panel = UiFactory.Panel("Coach Card", _root, UiTheme.PanelRaised);
            _card = (RectTransform)panel.transform.parent;
            _card.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 270f));
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            Image stripe = UiFactory.Image("Accent", _card, s.Pill, UiTheme.Accent);
            stripe.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -30f), new Vector2(6f, 40f));
            _title = UiFactory.Text("Title", _card, "", 32f, FontWeight.SemiBold);
            _title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -22f), new Vector2(460f, 48f));
            _progress = UiFactory.Caption("Progress", _card, "", 17f, UiTheme.TextMuted, TextAlignmentOptions.Right);
            _progress.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -32f), new Vector2(140f, 26f));
            _body = UiFactory.Text("Body", _card, "", 23f, FontWeight.Regular, UiTheme.TextSecondary);
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.overflowMode = TextOverflowModes.Overflow;
            _body.rectTransform.Stretch(50f, 32f, 78f, 96f);

            _next = UiFactory.Button("Next", _card, "Next", null, ButtonStyle.Primary, Advance);
            ((RectTransform)_next.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 22f), new Vector2(200f, 66f));
            TextScale.Size(_next.Label, 26f);
            UiButton skip = UiFactory.Button("Skip", _card, "Skip tutorial", null, ButtonStyle.Ghost, Skip);
            ((RectTransform)skip.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 22f), new Vector2(230f, 66f));
            TextScale.Size(skip.Label, 22f);
            skip.Sound = "close";
        }

        // ------------------------------------------------------------------ flow

        public bool Active => Sim != null && Sim.TutorialStep < Finished && Sim.TutorialStep < _steps.Count;

        public void Restart()
        {
            Sim.TutorialStep = 0;
            Sim.TutorialDone = false;
            _shownStep = -1;
        }

        private void Advance()
        {
            Sim.TutorialStep++;
            if (Sim.TutorialStep >= _steps.Count) Finish();
        }

        private void Skip() => Finish();

        private void Finish()
        {
            Sim.TutorialStep = Finished;
            Sim.TutorialDone = true;
            Game.Session.SaveNow();
        }

        private void Update()
        {
            if (Sim == null || Game.Views == null) return;
            bool active = Active;
            Step step = active ? _steps[Sim.TutorialStep] : null;

            if (active && Sim.TutorialStep != _shownStep) Show(Sim.TutorialStep);
            if (active && step.Done != null && step.Done()) { Advance(); return; }

            bool blocked = Game.Views.Transitioning || StoryDirector.HoldsTutorial || (!step?.AllowOverPopups ?? true) && Game.Ui.HasPopup;
            float target = active && !blocked ? 1f : 0f;
            _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime * 4f);
            _group.alpha = _alpha;
            _group.blocksRaycasts = _alpha > 0.5f;
            if (!active || _alpha <= 0f) return;

            Position(step);
        }

        private void Show(int index)
        {
            _shownStep = index;
            _stepStartStations = Sim.Network.Stations.Count;
            _upgradesBought = 0;
            Step step = _steps[index];
            _title.text = step.Title;
            _body.text = step.Body;
            _progress.text = $"{index + 1} / {_steps.Count}";
            _next.gameObject.SetActive(step.Done == null);
            _next.SetLabel(step.NextLabel);
            Tweens.To(0.94f, 1f, 0.35f, k => { if (_card != null) _card.localScale = new Vector3(k, k, 1f); }, Ease.OutBack, owner: _card);
            Game.Audio?.Play("tap", 0.5f);
        }

        private void Position(Step step)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            Rect? focus = null;

            RectTransform target = step.Target?.Invoke();
            bool uiTarget = target != null && target.gameObject.activeInHierarchy;
            _highlight.gameObject.SetActive(uiTarget);
            if (uiTarget)
            {
                Rect r = LocalRect(target);
                float pad = 14f + pulse * 6f;
                _highlight.anchorMin = _highlight.anchorMax = new Vector2(0.5f, 0.5f);
                _highlight.pivot = new Vector2(0.5f, 0.5f);
                _highlight.anchoredPosition = r.center;
                _highlight.sizeDelta = r.size + new Vector2(pad * 2f, pad * 2f);
                _highlight.GetComponent<Image>().color = UiTheme.Accent.WithAlpha(0.55f + 0.45f * pulse);
                focus = r;
            }

            Vector3? world = step.WorldTarget?.Invoke();
            bool worldTarget = world.HasValue && Game.Views.Mode == ViewMode.Map && Game.Camera != null;
            _ring.gameObject.SetActive(worldTarget);
            if (worldTarget)
            {
                Vector2 screen = Game.Camera.Cam.WorldToScreenPoint(world.Value);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
                local -= _root.rect.center;
                float size = 110f + pulse * 24f;
                _ring.anchorMin = _ring.anchorMax = new Vector2(0.5f, 0.5f);
                _ring.anchoredPosition = local;
                _ring.sizeDelta = new Vector2(size, size);
                _ring.GetComponent<Image>().color = UiTheme.Accent.WithAlpha(0.9f - 0.5f * pulse);
                focus = new Rect(local - new Vector2(60f, 60f), new Vector2(120f, 120f));
            }

            // Place the card beside the focus, never on top of it.
            Vector2 half = _root.rect.size * 0.5f;
            Vector2 cardHalf = _card.sizeDelta * 0.5f;
            Vector2 pos;
            if (focus.HasValue)
            {
                Rect f = focus.Value;
                bool lower = f.center.y < 0f;
                float y = lower ? f.yMax + 40f + cardHalf.y : f.yMin - 40f - cardHalf.y;
                float x = Mathf.Clamp(f.center.x, -half.x + cardHalf.x + 24f, half.x - cardHalf.x - 24f);
                pos = new Vector2(x, Mathf.Clamp(y, -half.y + cardHalf.y + 24f, half.y - cardHalf.y - 24f));
            }
            else if (Hud.StationPanel.IsOpen)
            {
                pos = new Vector2(-half.x + cardHalf.x + 40f, 0f); // beside the sheet on the right
            }
            else pos = new Vector2(0f, -half.y * 0.25f);
            _card.anchoredPosition = Vector2.Lerp(_card.anchoredPosition, pos, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }

        /// <summary>A RectTransform's bounds in this root's centred local space.</summary>
        private Rect LocalRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector3 c in corners)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, c);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local);
                local -= _root.rect.center;
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
