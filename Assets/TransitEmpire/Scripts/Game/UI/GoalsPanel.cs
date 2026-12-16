using System;
using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Goals: the contract board (short-term jobs with rewards), the legacy card (found a new
    /// railway for a permanent bonus) and the list of achievements with their progress.
    /// </summary>
    public sealed class GoalsPanel : SidePanel
    {
        private sealed class ContractCard
        {
            public Image Fill;
            public TextMeshProUGUI Progress;
            public UiButton Swap;
            public Contract Contract;
        }

        private readonly List<ContractCard> _cards = new List<ContractCard>();
        private readonly List<(int index, Image fill, TextMeshProUGUI value)> _achievementRows = new List<(int, Image, TextMeshProUGUI)>();
        private Image _legacyFill;
        private TextMeshProUGUI _legacyText;
        private UiButton _found;
        private float _tick;
        private int _shownCompleted = -1, _shownUnlocked = -1;
        private bool _shownLegacy;

        /// <summary>Raised when the player confirms founding a new railway.</summary>
        public event Action FoundRailwayRequested;

        public static GoalsPanel Create(Transform host)
        {
            GoalsPanel p = host.gameObject.AddComponent<GoalsPanel>();
            p.BuildShell("Goals", "flag");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            _cards.Clear();
            _achievementRows.Clear();
            GameSimulation sim = Game.Sim;
            _shownCompleted = sim.Contracts.CompletedCount;
            _shownUnlocked = sim.Achievements.UnlockedCount;
            _shownLegacy = sim.LegacyAvailable;
            Subtitle.text = $"{sim.Contracts.CompletedCount} contracts completed  ·  {sim.Achievements.UnlockedCount} / {sim.Data.Achievements.Count} achievements";
            Subtitle.color = UiTheme.TextMuted;

            Section("Contracts");
            for (int i = 0; i < sim.Contracts.Active.Count; i++) _cards.Add(CreateContract(i, sim.Contracts.Active[i]));

            Section("Legacy");
            CreateLegacy();

            Section("Achievements");
            for (int i = 0; i < sim.Data.Achievements.Count; i++) CreateAchievement(i);
            _tick = 0f;
            Tick();
        }

        private ContractCard CreateContract(int index, Contract c)
        {
            GameSimulation sim = Game.Sim;
            Image panel = UiFactory.Panel("Contract", Content, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 168f);
            var card = new ContractCard { Contract = c };

            Image iconBg = UiFactory.Image("Icon Bg", rt, Game.Sprites.Circle, new Color(1f, 1f, 1f, 0.05f));
            iconBg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -22f), new Vector2(72f, 72f));
            Image icon = UiFactory.Icon("Icon", iconBg.rectTransform, ContractSystem.Icon(c), 40f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));

            TextMeshProUGUI title = UiFactory.Text("Title", rt, ContractSystem.Describe(sim, c), 26f, FontWeight.SemiBold);
            title.textWrappingMode = TextWrappingModes.Normal;
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -16f), new Vector2(500f, 70f));
            title.fontSizeMin = 20f;
            title.enableAutoSizing = true;
            TextMeshProUGUI reward = UiFactory.Text("Reward", rt, $"Reward  {NumberFormat.MoneyShort(c.Reward)}  ·  +{c.ResearchReward:0} research", 21f, FontWeight.Medium, UiTheme.Accent);
            reward.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 50f), new Vector2(370f, 30f));

            card.Fill = UiFactory.ProgressBar("Bar", rt, UiTheme.Moonlight, out _);
            ((RectTransform)card.Fill.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 24f), new Vector2(240f, 10f));
            card.Progress = UiFactory.Caption("Progress", rt, "", 17f, UiTheme.TextMuted);
            card.Progress.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(362f, 14f), new Vector2(130f, 28f));

            card.Swap = UiFactory.Button("Swap", rt, "Swap", null, ButtonStyle.Ghost, () =>
            {
                if (Game.Sim.Contracts.Swap(Game.Sim, index)) Refresh();
                else card.Swap.Shake();
            });
            ((RectTransform)card.Swap.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 12f), new Vector2(124f, 54f));
            card.Swap.Label.fontSize = 22f;
            return card;
        }

        private void CreateLegacy()
        {
            GameSimulation sim = Game.Sim;
            LegacyConfig cfg = sim.Data.Balance.progression.legacy;
            Image panel = UiFactory.Panel("Legacy", Content, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 236f);
            Image icon = UiFactory.Icon("Icon", rt, "crown", 44f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -26f), new Vector2(44f, 44f));
            int points = sim.Legacy.Points;
            string current = points > 0
                ? $"Legacy {points}: +{cfg.farePerPoint * points * 100f:0}% fares, +{cfg.researchPerPoint * points * 100f:0}% research"
                : "Found a new railway to earn legacy";
            TextMeshProUGUI title = UiFactory.Text("Title", rt, current, 26f, FontWeight.SemiBold);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -22f), new Vector2(520f, 40f));
            TextMeshProUGUI body = UiFactory.Text("Body", rt,
                "Sell this railway and start again in a new, unknown world. Legacy points stay forever: higher fares, faster research and a bigger starting purse.",
                20f, FontWeight.Regular, UiTheme.TextSecondary);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -66f), new Vector2(530f, 80f));
            _legacyFill = UiFactory.ProgressBar("Bar", rt, UiTheme.Accent, out _);
            ((RectTransform)_legacyFill.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, 36f), new Vector2(280f, 10f));
            _legacyText = UiFactory.Caption("Progress", rt, "", 18f, UiTheme.TextMuted);
            _legacyText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(90f, 54f), new Vector2(300f, 28f));
            _found = UiFactory.Button("Found", rt, "Found new railway", "crown", ButtonStyle.Primary, ConfirmFound);
            ((RectTransform)_found.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(260f, 70f));
            _found.Label.fontSize = 22f;
        }

        private void ConfirmFound()
        {
            GameSimulation sim = Game.Sim;
            int gain = sim.PendingLegacyPoints;
            if (gain <= 0) { _found.Shake(); return; }
            ConfirmDialog.Show("Found a new railway?",
                $"This world and its network will be left behind. You keep +{gain} legacy points forever and start fresh in a new, unknown world.",
                "Found it", true, () => { Close(); FoundRailwayRequested?.Invoke(); });
        }

        private void CreateAchievement(int index)
        {
            GameSimulation sim = Game.Sim;
            AchievementDefinition a = sim.Data.Achievements[index];
            bool done = sim.Achievements.IsUnlocked(index);
            Image row = UiFactory.Image("Achievement " + a.id, Content, Game.Sprites.RoundedSmall, new Color(1f, 1f, 1f, done ? 0.06f : 0.025f));
            Height(row, 104f);
            Image icon = UiFactory.Icon("Icon", row.rectTransform, done ? a.icon : "lock", 38f, done ? UiTheme.Accent : UiTheme.TextMuted);
            icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(38f, 38f));
            TextMeshProUGUI name = UiFactory.Text("Name", row.rectTransform, a.name, 24f, FontWeight.SemiBold, done ? UiTheme.Text : UiTheme.TextSecondary);
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(84f, -12f), new Vector2(360f, 34f));
            string rewardText = a.reward > 0 ? $"  ·  {NumberFormat.MoneyShort(a.reward)}" : "";
            TextMeshProUGUI desc = UiFactory.Text("Description", row.rectTransform, a.description + rewardText, 19f, FontWeight.Regular, UiTheme.TextMuted);
            desc.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(84f, 14f), new Vector2(400f, 30f));
            TextMeshProUGUI value = UiFactory.Text("Value", row.rectTransform, "", 20f, FontWeight.Medium, done ? UiTheme.Positive : UiTheme.TextSecondary, TextAlignmentOptions.Right);
            value.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(150f, 30f));
            Image fill = null;
            if (!done)
            {
                fill = UiFactory.ProgressBar("Bar", row.rectTransform, UiTheme.Moonlight, out _);
                ((RectTransform)fill.transform.parent).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 24f), new Vector2(130f, 8f));
            }
            else value.text = "DONE";
            _achievementRows.Add((index, fill, value));
        }

        protected override void Tick()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 0.25f;
            GameSimulation sim = Game.Sim;
            if (sim.Contracts.CompletedCount != _shownCompleted || sim.Achievements.UnlockedCount != _shownUnlocked || sim.LegacyAvailable != _shownLegacy)
            {
                float scroll = Scroll.verticalNormalizedPosition;
                Refresh();
                Scroll.verticalNormalizedPosition = scroll;
                return;
            }
            bool canSwap = sim.Contracts.CanSwap;
            foreach (ContractCard card in _cards)
            {
                Contract c = card.Contract;
                card.Fill.fillAmount = c.Fraction;
                card.Progress.text = c.Kind == ContractKind.Earn || c.Kind == ContractKind.Freight
                    ? $"{NumberFormat.MoneyShort(c.Progress)} / {NumberFormat.MoneyShort(c.Target)}"
                    : $"{NumberFormat.Count(Math.Floor(c.Progress))} / {NumberFormat.Count(c.Target)}";
                card.Swap.Interactable = canSwap;
                card.Swap.SetLabel(canSwap ? "Swap" : NumberFormat.Duration(sim.Contracts.SwapCooldown));
            }

            LegacyConfig cfg = sim.Data.Balance.progression.legacy;
            int gain = sim.PendingLegacyPoints;
            if (sim.LegacyAvailable)
            {
                _legacyFill.fillAmount = 1f;
                _legacyText.text = $"Ready: +{gain} legacy points";
            }
            else
            {
                _legacyFill.fillAmount = (float)(sim.TotalEarned / cfg.unlockEarnings);
                _legacyText.text = $"Earn {NumberFormat.MoneyShort(cfg.unlockEarnings)} in total ({NumberFormat.MoneyShort(sim.TotalEarned)})";
            }
            _found.Interactable = gain > 0;

            foreach ((int index, Image fill, TextMeshProUGUI value) in _achievementRows)
            {
                if (fill == null) continue;
                AchievementDefinition a = sim.Data.Achievements[index];
                double m = sim.Metric(a.metric);
                fill.fillAmount = (float)Math.Min(1.0, m / a.target);
                value.text = a.metric == Metrics.TotalEarned || a.metric == Metrics.IncomePerMinute || a.metric == Metrics.Freight
                    ? NumberFormat.MoneyShort(Math.Min(m, a.target))
                    : $"{NumberFormat.Count(Math.Min(m, a.target))} / {NumberFormat.Count(a.target)}";
            }
        }
    }
}
