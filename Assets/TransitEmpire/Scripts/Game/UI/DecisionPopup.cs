using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// A decision card: the situation, a lapse timer and one large button per option showing
    /// what it costs, what it pays and what it does. The outcome is announced with a toast.
    /// </summary>
    public sealed class DecisionPopup : ModalCard
    {
        private PendingDecision _decision;
        private Image _timer;
        private UiButton[] _buttons;
        private float _tick;

        public static DecisionPopup Current { get; private set; }

        public static void Show()
        {
            GameSimulation sim = Game.Sim;
            PendingDecision pending = sim?.Decisions.Pending;
            if (pending == null || Current != null) return;
            int options = pending.Definition.options.Count;
            DecisionPopup d = Create<DecisionPopup>("Decision", new Vector2(980f, 300f + options * 132f + 40f));
            Current = d;
            d._decision = pending;
            d.Closed += () => { if (Current == d) Current = null; };
            DecisionDefinition def = pending.Definition;

            Image icon = UiFactory.Icon("Icon", d.Body, def.icon, 56f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(56f, 56f));
            d.AddText(def.title, 40f, FontWeight.SemiBold, UiTheme.Text, -100f, 52f);
            d.AddText(DecisionSystem.Fill(def.body, sim, pending.StationId), 24f, FontWeight.Regular, UiTheme.TextSecondary, -160f, 100f, TextAlignmentOptions.Top, true);

            d._timer = UiFactory.ProgressBar("Timer", d.Body, UiTheme.Accent.WithAlpha(0.6f), out _);
            ((RectTransform)d._timer.transform.parent).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -268f), new Vector2(860f, 6f));

            d._buttons = new UiButton[options];
            for (int i = 0; i < options; i++)
            {
                int index = i;
                DecisionOption o = def.options[i];
                UiButton b = UiFactory.Button("Option", d.Body, "", null, i == 0 ? ButtonStyle.Primary : ButtonStyle.Secondary, () => d.Choose(index));
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -296f - i * 132f), new Vector2(860f, 116f));
                b.Label.text = o.label;
                b.Label.alignment = TextAlignmentOptions.TopLeft;
                b.Label.rectTransform.Stretch(28f, 220f, 16f, 50f);
                TextScale.Size(b.Label, 28f);
                Color sub = i == 0 ? UiTheme.Ink.WithAlpha(0.75f) : UiTheme.TextSecondary;
                TextMeshProUGUI detail = UiFactory.Text("Detail", b.transform, Detail(sim, o), 20f, FontWeight.Regular, sub, TextAlignmentOptions.BottomLeft);
                detail.rectTransform.Stretch(28f, 220f, 60f, 14f);
                double cost = sim.Decisions.OptionCost(i), reward = sim.Decisions.OptionReward(i);
                string price = cost > 0 ? "-" + NumberFormat.MoneyShort(cost) : (reward > 0 ? "+" + NumberFormat.MoneyShort(reward) : "Free");
                TextMeshProUGUI p = UiFactory.Text("Price", b.transform, price, 30f, FontWeight.Bold, i == 0 ? UiTheme.Ink : (reward > 0 ? UiTheme.Positive : UiTheme.Text), TextAlignmentOptions.Right);
                p.rectTransform.Stretch(600f, 28f, 0f, 0f);
                b.Sound = "purchase";
                d._buttons[i] = b;
            }
            Game.Audio?.Play("event", 0.7f);
        }

        private static string Detail(GameSimulation sim, DecisionOption o)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (EffectDefinition fx in o.effects)
            {
                string amount = fx.mode == "add" ? $"+{fx.value:0.#}" : (fx.value >= 1f ? $"+{(fx.value - 1f) * 100f:0}%" : $"-{(1f - fx.value) * 100f:0}%");
                parts.Add($"{amount} {UpgradeRow.StatLabel(fx.stat)}");
            }
            if (o.effects.Count > 0) parts.Add(NumberFormat.Duration(o.duration));
            if (o.population > 0f) parts.Add($"+{o.population * 100f:0}% population for good");
            if (o.research > 0f) parts.Add("research bonus");
            if (o.chance < 1f) parts.Add($"{o.chance * 100f:0}% chance");
            return parts.Count > 0 ? string.Join("  ·  ", parts) : "No effect";
        }

        private void Choose(int option)
        {
            GameSimulation sim = Game.Sim;
            if (sim.Decisions.Pending != _decision) { Close(); return; }
            if (!sim.CanAffordDecision(option))
            {
                _buttons[option].Shake();
                Game.Audio?.Play("error");
                return;
            }
            string title = _decision.Definition.title;
            if (sim.TryResolveDecision(option, out DecisionOutcome outcome))
            {
                string body = outcome.Text;
                if (outcome.Research > 0f) body += $"  ·  +{outcome.Research:0} research";
                Game.Ui.Toasts.Show(outcome.Success ? "check" : "warning", title, body, outcome.Success ? UiTheme.Positive : UiTheme.Negative, 5f);
            }
            Close();
        }

        private void Update()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 0.2f;
            GameSimulation sim = Game.Sim;
            if (sim == null || sim.Decisions.Pending != _decision) { Close(); return; }
            _timer.fillAmount = _decision.Remaining / sim.Data.Balance.progression.decisions.expiry;
            for (int i = 0; i < _buttons.Length; i++) _buttons[i].Interactable = sim.CanAffordDecision(i);
        }
    }
}
