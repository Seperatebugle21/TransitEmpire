using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The always-visible layer: treasury and income (top left), clock and live events (top
    /// centre), company/settings (top right), the context card for the current station or map
    /// selection (bottom left) and the Explore call to action (bottom right).
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        private RectTransform _root;
        private TextMeshProUGUI _money, _income, _clock, _fps;
        private Image _clockIcon;
        private RectTransform _eventsRow;
        private readonly List<(ActiveEvent evt, Image ring)> _eventChips = new List<(ActiveEvent, Image)>();
        private int _eventSignature = -1;

        private UiButton _explore, _expedition, _viewToggle;
        private TextMeshProUGUI _exploreCost, _expeditionText;
        private Image _exploreProgress;

        private RectTransform _card;
        private TextMeshProUGUI _cardTitle, _cardSubtitle, _cardStats;
        private Image _cardStripe;
        private UiButton _cardPrimary, _cardSecondary;
        private int _cardStation = -2;
        private ViewMode _cardMode;

        private double _shownMoney;
        private float _slowTick;
        private float _fpsTime;
        private int _fpsFrames;

        // Targets the tutorial points at.
        public RectTransform TreasuryRect { get; private set; }
        public RectTransform ExploreRect => (RectTransform)_explore.transform;
        public RectTransform ExpeditionRect => (RectTransform)_expedition.transform;
        public RectTransform CompanyRect { get; private set; }
        public RectTransform SettingsRect { get; private set; }
        public RectTransform ViewToggleRect => (RectTransform)_viewToggle.transform;
        public RectTransform ManageRect => (RectTransform)_cardPrimary.transform;
        public RectTransform CardRect => _card;
        public RectTransform ClockRect { get; private set; }

        public MomentumHud Momentum { get; private set; }
        public StationPanel StationPanel { get; private set; }
        public OverviewScreen Overview { get; private set; }
        public RectTransform OverviewRect { get; private set; }
        public NetworkPanel NetworkPanel { get; private set; }
        public SettingsPanel SettingsPanel { get; private set; }
        public ResearchPanel ResearchPanel { get; private set; }
        public GoalsPanel GoalsPanel { get; private set; }
        public StatsPanel StatsPanel { get; private set; }
        public JournalPanel JournalPanel { get; private set; }
        public LogbookPanel LogbookPanel { get; private set; }
        public RectTransform JournalRect { get; private set; }
        private Image _journalDot;
        private UiButton _decisionChip;
        private TextMeshProUGUI _decisionText;
        private Image _decisionTimer;
        public RectTransform ResearchRect { get; private set; }
        public RectTransform GoalsRect { get; private set; }
        private Image _researchFill;
        private Image _goalsDot;
        private int _seenGoals = -1;

        public void Build(RectTransform root)
        {
            _root = root;
            BuildTreasury();
            BuildClock();
            BuildTopRight();
            BuildExplore();
            BuildCard();
            Momentum = gameObject.AddComponent<MomentumHud>();
            Momentum.Build(_root);
            Overview = OverviewScreen.Create(transform);
            StationPanel = StationPanel.Create(transform);
            NetworkPanel = NetworkPanel.Create(transform);
            SettingsPanel = SettingsPanel.Create(transform);
            ResearchPanel = ResearchPanel.Create(transform);
            GoalsPanel = GoalsPanel.Create(transform);
            StatsPanel = StatsPanel.Create(transform);
            JournalPanel = JournalPanel.Create(transform);
            LogbookPanel = LogbookPanel.Create(transform);
            BuildDecisionChip();
            _shownMoney = Game.Sim.Money;
            SetVisible(false, true);
        }

        // ------------------------------------------------------------------ construction

        private void BuildTreasury()
        {
            Image panel = UiFactory.Panel("Treasury", _root);
            RectTransform rt = (RectTransform)panel.transform.parent;
            rt.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(430f, 130f));
            TreasuryRect = rt;
            Image coin = UiFactory.Icon("Coin", rt, "coin", 56f, UiTheme.Accent);
            coin.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 8f), new Vector2(56f, 56f));
            _money = UiFactory.Text("Money", rt, "", 54f, FontWeight.Bold, UiTheme.Text);
            _money.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(98f, -12f), new Vector2(320f, 66f));
            _income = UiFactory.Text("Income", rt, "", 24f, FontWeight.Medium, UiTheme.Positive);
            _income.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(100f, 14f), new Vector2(320f, 34f));
            // Tapping the treasury opens the ledger.
            var ledger = rt.gameObject.AddComponent<UiButton>();
            ledger.Background = panel;
            ledger.BaseColor = panel.color;
            ledger.Clicked += () => StatsPanel.Open();
            Image chart = UiFactory.Icon("Ledger", rt, "chart", 26f, UiTheme.TextMuted);
            chart.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -16f), new Vector2(26f, 26f));

            // The company overview: every station, what it earns and what to buy next.
            UiButton overview = UiFactory.Button("Overview", _root, null, "list", ButtonStyle.Icon, () => Overview.Open());
            OverviewRect = (RectTransform)overview.transform;
            OverviewRect.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(474f, -24f), new Vector2(96f, 96f));
        }

        private void BuildClock()
        {
            Image panel = UiFactory.Panel("Clock", _root);
            RectTransform rt = (RectTransform)panel.transform.parent;
            rt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(300f, 76f));
            ClockRect = rt;
            _clockIcon = UiFactory.Icon("Sun", rt, "sun", 36f, UiTheme.Accent);
            _clockIcon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(36f, 36f));
            _clock = UiFactory.Text("Time", rt, "", 28f, FontWeight.SemiBold, UiTheme.Text, TextAlignmentOptions.Center);
            _clock.rectTransform.Stretch(60f, 18f, 0f, 0f);

            _eventsRow = UiFactory.Rect("Events", _root);
            _eventsRow.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(900f, 60f));
            var h = _eventsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;

            _fps = UiFactory.Text("FPS", _root, "", 20f, FontWeight.Medium, UiTheme.TextMuted);
            _fps.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -164f), new Vector2(200f, 28f));
        }

        private void BuildTopRight()
        {
            UiButton settings = UiFactory.Button("Settings", _root, null, "gear", ButtonStyle.Icon, () => SettingsPanel.Open());
            ((RectTransform)settings.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(96f, 96f));
            UiButton company = UiFactory.Button("Company", _root, null, "wrench", ButtonStyle.Icon, () => NetworkPanel.Open());
            ((RectTransform)company.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-140f, -24f), new Vector2(96f, 96f));
            CompanyRect = (RectTransform)company.transform;
            SettingsRect = (RectTransform)settings.transform;
            _viewToggle = UiFactory.Button("View", _root, null, "map", ButtonStyle.Icon, () => Game.Views.ToggleView());
            ((RectTransform)_viewToggle.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-252f, -24f), new Vector2(96f, 96f));

            UiButton research = UiFactory.Button("Research", _root, null, "spark", ButtonStyle.Icon, () => ResearchPanel.Open());
            ResearchRect = (RectTransform)research.transform;
            ResearchRect.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-364f, -24f), new Vector2(96f, 96f));
            _researchFill = UiFactory.ProgressBar("Progress", ResearchRect, UiTheme.Accent, out Image researchTrack);
            ((RectTransform)_researchFill.transform.parent).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(64f, 6f));
            researchTrack.color = new Color(1f, 1f, 1f, 0.1f);

            UiButton goals = UiFactory.Button("Goals", _root, null, "flag", ButtonStyle.Icon, () => GoalsPanel.Open());
            GoalsRect = (RectTransform)goals.transform;
            GoalsRect.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-476f, -24f), new Vector2(96f, 96f));
            _goalsDot = UiFactory.Image("Dot", GoalsRect, Game.Sprites.Circle, UiTheme.Accent);
            _goalsDot.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(22f, 22f));
            _goalsDot.gameObject.SetActive(false);

            UiButton journal = UiFactory.Button("Journal", _root, null, "book", ButtonStyle.Icon, () =>
            {
                _journalDot.gameObject.SetActive(false);
                JournalPanel.Open();
            });
            JournalRect = (RectTransform)journal.transform;
            JournalRect.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-588f, -24f), new Vector2(96f, 96f));
            _journalDot = UiFactory.Image("Dot", JournalRect, Game.Sprites.Circle, UiTheme.Accent);
            _journalDot.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(22f, 22f));
            _journalDot.gameObject.SetActive(false);
            StoryDirector.ChapterFiled += OnChapterFiled;
        }

        private void OnChapterFiled()
        {
            if (_journalDot != null) _journalDot.gameObject.SetActive(true);
        }

        private void OnDestroy() => StoryDirector.ChapterFiled -= OnChapterFiled;

        private void BuildDecisionChip()
        {
            _decisionChip = UiFactory.Button("Decision", _root, "", "info", ButtonStyle.Secondary, () => DecisionPopup.Show());
            RectTransform rt = (RectTransform)_decisionChip.transform;
            rt.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -200f), new Vector2(430f, 84f));
            _decisionChip.IconImage.color = UiTheme.Accent;
            _decisionText = _decisionChip.Label;
            TextScale.Size(_decisionText, 22f);
            _decisionText.alignment = TextAlignmentOptions.Left;
            _decisionTimer = UiFactory.ProgressBar("Timer", rt, UiTheme.Accent.WithAlpha(0.7f), out Image track);
            ((RectTransform)_decisionTimer.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(70f, 10f), new Vector2(330f, 4f));
            track.color = new Color(1f, 1f, 1f, 0.08f);
            _decisionChip.gameObject.SetActive(false);
        }

        private void BuildExplore()
        {
            _explore = UiFactory.Button("Explore", _root, "Explore new city", "explore", ButtonStyle.Primary, () => Game.Views.Explore());
            var rt = (RectTransform)_explore.transform;
            rt.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 28f), new Vector2(470f, 128f));
            _explore.Sound = "whoosh";
            _explore.Label.rectTransform.Stretch(96f, 24f, 14f, 50f);
            _explore.Label.alignment = TextAlignmentOptions.BottomLeft;
            TextScale.Size(_explore.Label, 32f);
            _explore.IconImage.rectTransform.sizeDelta = new Vector2(56f, 56f);
            _explore.IconImage.rectTransform.anchoredPosition = new Vector2(24f, 0f);
            _exploreCost = UiFactory.Text("Cost", rt, "", 28f, FontWeight.Bold, UiTheme.Ink);
            _exploreCost.rectTransform.Stretch(98f, 24f, 72f, 18f);
            _exploreProgress = UiFactory.ProgressBar("Progress", rt, UiTheme.Ink.WithAlpha(0.65f), out Image track);
            ((RectTransform)_exploreProgress.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(98f, 12f), new Vector2(340f, 6f));
            track.color = UiTheme.Ink.WithAlpha(0.15f);

            _expedition = UiFactory.Button("Expedition", _root, "", "globe", ButtonStyle.Secondary, () => Game.Views.OpenContinent());
            ((RectTransform)_expedition.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 172f), new Vector2(470f, 92f));
            _expedition.Sound = "whoosh";
            TextScale.Size(_expedition.Label, 24f);
            _expedition.Label.alignment = TextAlignmentOptions.Left;
            _expeditionText = _expedition.Label;

        }

        private void BuildCard()
        {
            Image panel = UiFactory.Panel("Context Card", _root);
            _card = (RectTransform)panel.transform.parent;
            _card.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f), new Vector2(620f, 248f));
            _cardStripe = UiFactory.Image("Stripe", _card, Game.Sprites.Pill, UiTheme.Accent);
            _cardStripe.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -28f), new Vector2(6f, 66f));
            _cardTitle = UiFactory.Text("Title", _card, "", 44f, FontWeight.Bold);
            _cardTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -16f), new Vector2(540f, 56f));
            _cardSubtitle = UiFactory.Caption("Subtitle", _card, "", 19f);
            _cardSubtitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -70f), new Vector2(540f, 28f));
            _cardStats = UiFactory.Text("Stats", _card, "", 22f, FontWeight.Medium, UiTheme.TextSecondary);
            _cardStats.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -104f), new Vector2(540f, 34f));
            _cardStats.textWrappingMode = TextWrappingModes.NoWrap;
            _cardStats.overflowMode = TextOverflowModes.Ellipsis;
            _cardPrimary = UiFactory.Button("Primary", _card, "Manage", "upgrade", ButtonStyle.Secondary, OnCardPrimary);
            ((RectTransform)_cardPrimary.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(250f, 76f));
            TextScale.Size(_cardPrimary.Label, 26f);
            _cardSecondary = UiFactory.Button("Secondary", _card, "Enter", "station", ButtonStyle.Ghost, OnCardSecondary);
            ((RectTransform)_cardSecondary.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-282f, 18f), new Vector2(200f, 76f));
            TextScale.Size(_cardSecondary.Label, 26f);
        }

        // ------------------------------------------------------------------ behaviour

        /// <summary>Whether the HUD is meant to be on screen (false while loading, in cinematics...).</summary>
        public bool IsVisible { get; private set; }

        public void SetVisible(bool visible, bool instant = false)
        {
            IsVisible = visible;
            CanvasGroup g = _root.Group();
            g.blocksRaycasts = visible;
            if (instant) g.alpha = visible ? 1f : 0f;
            else Tweens.To(g.alpha, visible ? 1f : 0f, 0.4f, a => g.alpha = a, Ease.OutCubic, owner: g);
        }

        private void OnCardPrimary()
        {
            int id = Game.Views.FocusStation;
            if (id >= 0) StationPanel.Open(id);
        }

        private void OnCardSecondary()
        {
            int id = Game.Views.FocusStation;
            if (id < 0) return;
            if (Game.Views.Mode == ViewMode.Map) Game.Views.EnterStation(id);
            else Game.Views.ShowMap();
        }

        private void Update()
        {
            GameSimulation sim = Game.Sim;
            if (sim == null) return;
            float dt = Time.unscaledDeltaTime;

            // Treasury counts towards the real value, so income "ticks up" visibly.
            double target = sim.Money;
            _shownMoney = System.Math.Abs(target - _shownMoney) < 0.5 ? target : _shownMoney + (target - _shownMoney) * (1.0 - System.Math.Exp(-8.0 * dt));
            _money.text = NumberFormat.Money(System.Math.Round(_shownMoney));

            ViewDirector views = Game.Views;
            double cost = sim.NextExplorationCost;
            ExploreBlocker blocker = sim.CanExplore();
            _explore.Interactable = blocker == ExploreBlocker.None && views.CanAct;
            string costText = NumberFormat.Money(cost);
            if (blocker == ExploreBlocker.NotEnoughMoney)
            {
                // How long until it is affordable: the next goal should always feel close.
                double wait = sim.SecondsToNextCity();
                if (wait > 0) costText += $"<size=75%><color=#3B3226>   in {NumberFormat.Duration((float)wait)}</color></size>";
            }
            else if (blocker == ExploreBlocker.None && sim.AutoScout && sim.AutoScoutUnlocked) costText += "<size=75%><color=#3B3226>   survey office on</color></size>";
            _exploreCost.text = blocker == ExploreBlocker.NoSitesLeft ? "Continent fully explored" : costText;
            _exploreProgress.fillAmount = blocker == ExploreBlocker.NoSitesLeft ? 1f : Mathf.Clamp01((float)(sim.Money / cost));
            _exploreProgress.transform.parent.gameObject.SetActive(blocker == ExploreBlocker.NotEnoughMoney);

            _slowTick -= dt;
            if (_slowTick <= 0f)
            {
                _slowTick = 0.25f;
                SlowUpdate(sim, views);
            }

            if (Game.Settings.showFps)
            {
                _fpsFrames++;
                _fpsTime += dt;
                if (_fpsTime >= 0.5f)
                {
                    _fps.text = $"{_fpsFrames / _fpsTime:0} FPS";
                    _fpsFrames = 0;
                    _fpsTime = 0f;
                }
            }
            else if (_fps.text.Length > 0) _fps.text = "";

        }

        private void SlowUpdate(GameSimulation sim, ViewDirector views)
        {
            float boost = sim.Rush.FareFactor * sim.Opportunities.FareFactor;
            _income.text = "+" + NumberFormat.MoneyShort(sim.Income.PerMinute) + " / min" + (boost > 1.01f ? $"  <color=#E3B66C>×{boost:0.#}</color>" : "");
            _clock.text = sim.Clock.Label;
            bool day = sim.Clock.Daylight > 0.5f;
            _clockIcon.sprite = Game.Sprites.Icon(day ? "sun" : "fog");

            // Expedition (next continent), then voyages to new countries once every continent is reached.
            int next = sim.NextContinent;
            int region = sim.NextRegion;
            bool voyage = next < 0 && region > 0;
            bool showExpedition = (next >= 0 || voyage) && sim.Network.Stations.Count >= 3;
            _expedition.gameObject.SetActive(showExpedition);
            if (showExpedition && !voyage)
            {
                string continent = sim.World.Continents[next].Name;
                if (!sim.ContinentRequirementMet(next))
                {
                    int need = sim.Exploration.StationsRequiredFor(next);
                    _expeditionText.text = $"Expedition to {continent}\n<size=80%><color=#8496A2>Needs {need} stations ({sim.Network.Stations.Count}/{need})</color></size>";
                    _expedition.Interactable = false;
                }
                else
                {
                    double c = sim.Exploration.ContinentCost(next);
                    _expeditionText.text = $"Expedition to {continent}\n<size=80%><color=#E3B66C>{NumberFormat.Money(c)}</color></size>";
                    _expedition.Interactable = sim.CanAfford(c) && views.CanAct;
                }
            }
            else if (showExpedition)
            {
                string country = sim.World.Regions[region].Name;
                if (!sim.RegionRequirementMet(region))
                {
                    int need = sim.StationsRequiredForRegion(region);
                    _expeditionText.text = $"Voyage to {country}\n<size=80%><color=#8496A2>Needs {need} stations ({sim.Network.Stations.Count}/{need})</color></size>";
                    _expedition.Interactable = false;
                }
                else
                {
                    double c = sim.RegionCost(region);
                    _expeditionText.text = $"Voyage to {country}\n<size=80%><color=#E3B66C>{NumberFormat.Money(c)}</color></size>";
                    _expedition.Interactable = sim.CanAfford(c) && views.CanAct;
                }
            }

            _viewToggle.gameObject.SetActive(views.MapUnlocked);
            if (_viewToggle.IconImage != null) _viewToggle.IconImage.sprite = Game.Sprites.Icon(views.Mode == ViewMode.Map ? "station" : "map");

            UpdateEvents(sim);
            UpdateCard(sim, views);

            // Research progress under its button; a dot on Goals when something new happened.
            int cur = sim.Research.Current;
            _researchFill.fillAmount = cur >= 0 ? sim.Research.Progress(cur) / sim.Data.Research[cur].cost : 0f;
            PendingDecision pending = sim.Decisions.Pending;
            bool chip = pending != null && DecisionPopup.Current == null;
            if (_decisionChip.gameObject.activeSelf != chip) _decisionChip.gameObject.SetActive(chip);
            if (chip)
            {
                _decisionText.text = "Decision: " + pending.Definition.title;
                _decisionTimer.fillAmount = pending.Remaining / sim.Data.Balance.progression.decisions.expiry;
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
                _decisionChip.IconImage.color = UiTheme.Accent.WithAlpha(pulse);
            }
            int goals = sim.Contracts.CompletedCount + sim.Achievements.UnlockedCount;
            if (_seenGoals < 0 || GoalsPanel.IsOpen) _seenGoals = goals;
            _goalsDot.gameObject.SetActive(goals > _seenGoals);
        }

        private void UpdateEvents(GameSimulation sim)
        {
            IReadOnlyList<ActiveEvent> active = sim.Events.Active;
            int signature = active.Count;
            foreach (ActiveEvent e in active) signature = signature * 31 + e.DefinitionIndex * 7 + e.StationId;
            if (signature != _eventSignature)
            {
                _eventSignature = signature;
                for (int i = _eventsRow.childCount - 1; i >= 0; i--) Destroy(_eventsRow.GetChild(i).gameObject);
                _eventChips.Clear();
                foreach (ActiveEvent e in active)
                {
                    Color c = Conversions.Hex(e.Definition.color);
                    Image chip = UiFactory.Image("Event", _eventsRow, Game.Sprites.Pill, UiTheme.Panel, true);
                    chip.rectTransform.sizeDelta = new Vector2(360f, 56f);
                    Image ring = UiFactory.Image("Ring", chip.rectTransform, Game.Sprites.Ring, c);
                    ring.type = Image.Type.Filled;
                    ring.fillMethod = Image.FillMethod.Radial360;
                    ring.fillOrigin = (int)Image.Origin360.Top;
                    ring.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(44f, 44f));
                    Image ic = UiFactory.Icon("Icon", ring.rectTransform, e.Definition.icon, 24f, c);
                    ic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
                    string where = e.StationId >= 0 && e.StationId < sim.Network.Stations.Count ? " · " + sim.Network.Stations[e.StationId].Name : "";
                    TextMeshProUGUI t = UiFactory.Text("Name", chip.rectTransform, e.Definition.name + where, 21f, FontWeight.Medium);
                    t.rectTransform.Stretch(62f, 16f, 0f, 0f);
                    _eventChips.Add((e, ring));
                }
            }
            foreach ((ActiveEvent e, Image ring) in _eventChips) ring.fillAmount = 1f - e.Progress;
        }

        private void UpdateCard(GameSimulation sim, ViewDirector views)
        {
            int id = views.FocusStation;
            bool show = id >= 0;
            if (_card.gameObject.activeSelf != show) _card.gameObject.SetActive(show);
            if (!show) return;
            Station s = sim.Network.Stations[id];
            if (id != _cardStation || views.Mode != _cardMode)
            {
                _cardStation = id;
                _cardMode = views.Mode;
                ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
                _cardTitle.text = s.Name;
                _cardSubtitle.text = (theme.cityLabel ?? theme.name).ToUpperInvariant() + "  ·  " + sim.World.Continents[s.ContinentId].Name.ToUpperInvariant();
                _cardSubtitle.color = Conversions.Hex(theme.color);
                _cardStripe.color = Conversions.Hex(theme.color);
                bool map = views.Mode == ViewMode.Map;
                _cardSecondary.SetLabel(map ? "Enter" : "Map");
                if (_cardSecondary.IconImage != null) _cardSecondary.IconImage.sprite = Game.Sprites.Icon(map ? "station" : "map");
                _cardSecondary.gameObject.SetActive(map || views.MapUnlocked);
                Tweens.To(0.96f, 1f, 0.3f, k => _card.localScale = new Vector3(k, k, 1f), Ease.OutBack, owner: _card);
            }
            _cardStats.text = $"{NumberFormat.Count(s.Waiting)} waiting   ·   {NumberFormat.MoneyShort(s.RevenueRate.PerMinute)}/min";
        }
    }
}
