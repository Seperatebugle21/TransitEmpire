using System.Collections.Generic;
using System.Text;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The engineering office: the current project with its progress, the points coming in, the
    /// fleet's train model, and the whole research tree by era with what each node does.
    /// </summary>
    public sealed class ResearchPanel : SidePanel
    {
        private sealed class NodeRow
        {
            public int Index;
            public Image Fill;
            public TextMeshProUGUI State;
        }

        private readonly List<NodeRow> _rows = new List<NodeRow>();
        private Image _headerFill;
        private TextMeshProUGUI _headerTitle, _headerState, _rate;
        private float _tick;
        private int _shownCompleted = -1;
        private int _shownCurrent = -2;

        private static readonly string[] Eras =
        {
            "Era I · Steam gives way", "Era II · The busy years", "Era III · Wires and comfort", "Era IV · Speed", "Era V · The far future",
            "Era VI · Across borders", "Era VII · The great cities", "Era VIII · One world railway",
        };

        public static ResearchPanel Create(Transform host)
        {
            ResearchPanel p = host.gameObject.AddComponent<ResearchPanel>();
            p.BuildShell("Research", "spark");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            _rows.Clear();
            GameSimulation sim = Game.Sim;
            ResearchSystem research = sim.Research;
            _shownCompleted = research.CompletedCount;
            _shownCurrent = research.Current;
            Subtitle.text = $"Fleet: {research.TrainModel}  ·  {research.CompletedCount} of {sim.Data.Research.Count} researched";
            Subtitle.color = UiTheme.TextMuted;

            // Current project.
            Image card = UiFactory.Panel("Current", Content, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)card.transform.parent;
            Height(rt, 150f);
            TextMeshProUGUI caption = UiFactory.Caption("Caption", rt, "NOW RESEARCHING", 18f, UiTheme.TextMuted);
            caption.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(400f, 26f));
            _headerTitle = UiFactory.Text("Title", rt, "", 32f, FontWeight.SemiBold, UiTheme.Text);
            _headerTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -44f), new Vector2(600f, 44f));
            _headerFill = UiFactory.ProgressBar("Bar", rt, UiTheme.Accent, out _);
            ((RectTransform)_headerFill.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 46f), new Vector2(590f, 12f));
            _headerState = UiFactory.Text("State", rt, "", 21f, FontWeight.Medium, UiTheme.TextSecondary);
            _headerState.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(360f, 30f));
            _rate = UiFactory.Text("Rate", rt, "", 21f, FontWeight.Medium, UiTheme.Positive, TextAlignmentOptions.Right);
            _rate.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 10f), new Vector2(260f, 30f));

            TextMeshProUGUI hint = UiFactory.Text("Hint", Content, "Points come from the size of your network and every passenger delivered. Contracts add a bonus.", 20f, FontWeight.Regular, UiTheme.TextMuted);
            hint.textWrappingMode = TextWrappingModes.Normal;
            Height(hint, 56f);

            // Research that needs countries the player has not reached yet stays out of sight;
            // a single line hints that the tree continues beyond the mist.
            int maxTier = 0, hidden = 0;
            foreach (ResearchDefinition r in sim.Data.Research) maxTier = Mathf.Max(maxTier, r.tier);
            for (int tier = 0; tier <= maxTier; tier++)
            {
                bool header = false;
                for (int i = 0; i < sim.Data.Research.Count; i++)
                {
                    if (sim.Data.Research[i].tier != tier) continue;
                    if (!sim.Research.IsDone(i) && sim.Data.Research[i].requiresRegions > sim.ForeignCountries) { hidden++; continue; }
                    if (!header) { Section(tier < Eras.Length ? Eras[tier] : $"Era {tier + 1}"); header = true; }
                    _rows.Add(CreateRow(i));
                }
            }
            if (hidden > 0) Teaser(hidden == 1 ? "One more field of study waits in lands beyond the mist." : $"{hidden} more fields of study wait in lands beyond the mist.");
            _tick = 0f;
            Tick();
        }

        private NodeRow CreateRow(int index)
        {
            GameSimulation sim = Game.Sim;
            ResearchDefinition def = sim.Data.Research[index];
            ResearchSystem research = sim.Research;
            bool done = research.IsDone(index), available = research.IsAvailable(index), current = research.Current == index;

            Image panel = UiFactory.Panel("Node " + def.id, Content, current ? UiTheme.PanelRaised : new Color(1f, 1f, 1f, 0.03f), false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 176f);
            var row = new NodeRow { Index = index };

            Color iconColor = done ? UiTheme.Positive : (available ? UiTheme.Accent : UiTheme.TextMuted);
            Image iconBg = UiFactory.Image("Icon Bg", rt, Game.Sprites.Circle, new Color(1f, 1f, 1f, 0.05f));
            iconBg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -24f), new Vector2(72f, 72f));
            Image icon = UiFactory.Icon("Icon", iconBg.rectTransform, done ? "check" : (available ? def.icon : "lock"), 40f, iconColor);
            icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));

            TextMeshProUGUI name = UiFactory.Text("Name", rt, def.name, 28f, FontWeight.SemiBold, available || done ? UiTheme.Text : UiTheme.TextSecondary);
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -16f), new Vector2(330f, 38f));
            TextMeshProUGUI cost = UiFactory.Caption("Cost", rt, done ? "DONE" : $"{def.cost:#,0} PTS", 18f, done ? UiTheme.Positive : UiTheme.TextMuted, TextAlignmentOptions.Right);
            cost.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -22f), new Vector2(180f, 28f));

            TextMeshProUGUI desc = UiFactory.Text("Description", rt, def.description, 20f, FontWeight.Regular, UiTheme.TextSecondary);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Truncate;
            desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -56f), new Vector2(300f, 76f));

            TextMeshProUGUI effect = UiFactory.Text("Effect", rt, Effects(def), 20f, FontWeight.Medium, UiTheme.Positive);
            effect.textWrappingMode = TextWrappingModes.Normal;
            effect.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 10f), new Vector2(300f, 30f));

            row.State = UiFactory.Text("State", rt, "", 19f, FontWeight.Medium, UiTheme.TextMuted, TextAlignmentOptions.Right);
            row.State.textWrappingMode = TextWrappingModes.Normal;
            row.State.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 64f), new Vector2(200f, 56f));

            if (current)
            {
                row.Fill = UiFactory.ProgressBar("Bar", rt, UiTheme.Accent, out _);
                ((RectTransform)row.Fill.transform.parent).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 30f), new Vector2(190f, 10f));
            }
            else if (available)
            {
                int captured = index;
                UiButton start = UiFactory.Button("Start", rt, "Research", null, ButtonStyle.Secondary, () =>
                {
                    if (Game.Sim.Research.Select(captured)) Refresh();
                });
                ((RectTransform)start.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(190f, 60f));
                TextScale.Size(start.Label, 24f);
            }
            else if (!done)
            {
                var needs = new List<string>();
                foreach (string req in def.requires)
                    if (!research.IsDone(req)) needs.Add(sim.Data.ResearchNode(req)?.name ?? req);
                if (!research.RegionsMet(index))
                    needs.Add(def.requiresRegions == 1 ? "a foreign country" : def.requiresRegions + " foreign countries");
                row.State.text = "Needs " + string.Join(", ", needs);
            }
            return row;
        }

        /// <summary>One-line summary of what a research node does.</summary>
        public static string Effects(ResearchDefinition def)
        {
            var sb = new StringBuilder();
            foreach (EffectDefinition fx in def.effects)
            {
                if (sb.Length > 0) sb.Append("   ");
                if (fx.mode == "add") sb.Append($"+{fx.value:0.#} ");
                else sb.Append(fx.value >= 1f ? $"+{(fx.value - 1f) * 100f:0}% " : $"-{(1f - fx.value) * 100f:0}% ");
                sb.Append(UpgradeRow.StatLabel(fx.stat));
            }
            if (def.unlocksFreight) sb.Append(sb.Length > 0 ? "   " : "").Append("Unlocks freight");
            if (!string.IsNullOrEmpty(def.trainModel)) sb.Append(sb.Length > 0 ? "   " : "").Append("New fleet: ").Append(def.trainModel);
            foreach (UpgradeDefinition u in Game.Sim.Data.Upgrades)
                if (u.requires == def.id) sb.Append(sb.Length > 0 ? "   " : "").Append("Unlocks ").Append(u.name);
            return sb.ToString();
        }

        protected override void Tick()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 0.2f;
            GameSimulation sim = Game.Sim;
            ResearchSystem research = sim.Research;
            if (research.CompletedCount != _shownCompleted || research.Current != _shownCurrent)
            {
                float scroll = Scroll.verticalNormalizedPosition;
                Refresh();
                Scroll.verticalNormalizedPosition = scroll;
                return;
            }
            float rate = research.LastRate;
            _rate.text = $"+{rate:0.0} pts / s";
            if (research.Current >= 0)
            {
                ResearchDefinition def = sim.Data.Research[research.Current];
                float p = research.Progress(research.Current);
                _headerTitle.text = def.name;
                _headerFill.fillAmount = p / def.cost;
                float remaining = rate > 0.001f ? (def.cost - p) / rate : 0f;
                _headerState.text = $"{p:#,0} / {def.cost:#,0} pts  ·  ~{NumberFormat.Duration(remaining)}";
            }
            else
            {
                _headerTitle.text = research.CompletedCount >= sim.Data.Research.Count ? "Everything researched" : "Choose a project below";
                _headerFill.fillAmount = 0f;
                _headerState.text = research.Points > 0 ? $"{research.Points:#,0} pts banked" : "";
            }
            foreach (NodeRow row in _rows)
            {
                if (row.Fill == null) continue;
                ResearchDefinition def = sim.Data.Research[row.Index];
                float p = research.Progress(row.Index);
                row.Fill.fillAmount = p / def.cost;
                row.State.text = $"{p / def.cost * 100f:0}%";
            }
        }
    }
}
