using System.Collections.Generic;
using System.Linq;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The ledger: income and passenger charts over the last half hour, where the money comes
    /// from (fares, freight, shops and hotels, rewards) and the busiest stations.
    /// </summary>
    public sealed class StatsPanel : SidePanel
    {
        private const int Bars = 60;
        private const float ChartWidth = 620f, ChartHeight = 200f;

        private sealed class Chart
        {
            public Image[] Bars;
            public TextMeshProUGUI Max, Now;
        }

        private Chart _income, _passengers;
        private readonly List<(Image bar, TextMeshProUGUI value, TextMeshProUGUI name)> _leaders = new List<(Image, TextMeshProUGUI, TextMeshProUGUI)>();
        private readonly Image[] _sourceBars = new Image[4];
        private readonly TextMeshProUGUI[] _sourceLabels = new TextMeshProUGUI[4];
        private TextMeshProUGUI _summary;
        private float _tick;

        private static readonly string[] SourceNames = { "Fares", "Freight", "Shops & hotels", "Rewards" };
        private static readonly Color[] SourceColors =
        {
            Conversions.Hex("#E3B66C"), Conversions.Hex("#8FA9C9"), Conversions.Hex("#9CC2B4"), Conversions.Hex("#B98FA8"),
        };

        public static StatsPanel Create(Transform host)
        {
            StatsPanel p = host.gameObject.AddComponent<StatsPanel>();
            p.BuildShell("Ledger", "chart");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            _leaders.Clear();
            GameSimulation sim = Game.Sim;
            Subtitle.text = $"Day {sim.Clock.Day}  ·  {NumberFormat.Duration(sim.PlayTime)} played";
            Subtitle.color = UiTheme.TextMuted;

            _summary = UiFactory.Text("Summary", Content, "", 22f, FontWeight.Medium, UiTheme.TextSecondary);
            _summary.textWrappingMode = TextWrappingModes.Normal;
            Height(_summary, 64f);

            Section("Income per minute · last 30 minutes");
            _income = CreateChart(UiTheme.Accent);
            Section("Passengers per minute");
            _passengers = CreateChart(UiTheme.Moonlight);

            Section("Where the money comes from");
            RectTransform stack = UiFactory.Rect("Sources", Content);
            Height(stack, 150f);
            Image track = UiFactory.Image("Track", stack, Game.Sprites.Pill, new Color(1f, 1f, 1f, 0.06f));
            track.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(ChartWidth, 22f));
            for (int i = 0; i < 4; i++)
            {
                Image seg = UiFactory.Image("Segment", stack, Game.Sprites.RoundedSmall, SourceColors[i]);
                seg.rectTransform.anchorMin = seg.rectTransform.anchorMax = new Vector2(0f, 1f);
                seg.rectTransform.pivot = new Vector2(0f, 1f);
                _sourceBars[i] = seg;
                Image dot = UiFactory.Image("Dot", stack, Game.Sprites.Circle, SourceColors[i]);
                float x = 6f + (i % 2) * 320f, y = -50f - (i / 2) * 44f;
                dot.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y - 6f), new Vector2(16f, 16f));
                _sourceLabels[i] = UiFactory.Text("Label", stack, "", 20f, FontWeight.Medium, UiTheme.TextSecondary);
                _sourceLabels[i].rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x + 26f, y), new Vector2(290f, 30f));
            }

            Section("Busiest stations · revenue per minute");
            for (int i = 0; i < 8; i++)
            {
                RectTransform row = UiFactory.Rect("Leader", Content);
                Height(row, 54f);
                TextMeshProUGUI name = UiFactory.Text("Name", row, "", 22f, FontWeight.Medium, UiTheme.Text);
                name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, 0f), new Vector2(300f, 30f));
                TextMeshProUGUI value = UiFactory.Text("Value", row, "", 22f, FontWeight.SemiBold, UiTheme.Accent, TextAlignmentOptions.Right);
                value.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, 0f), new Vector2(200f, 30f));
                Image bar = UiFactory.Image("Bar", row, Game.Sprites.Pill, UiTheme.Accent.WithAlpha(0.55f));
                bar.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 6f), new Vector2(10f, 8f));
                _leaders.Add((bar, value, name));
            }
            _tick = 0f;
            Tick();
        }

        private Chart CreateChart(Color color)
        {
            RectTransform area = UiFactory.Rect("Chart", Content);
            Height(area, ChartHeight + 40f);
            Image bg = UiFactory.Image("Background", area, Game.Sprites.RoundedSmall, new Color(1f, 1f, 1f, 0.03f));
            bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(ChartWidth + 12f, ChartHeight + 12f));
            var chart = new Chart { Bars = new Image[Bars] };
            float w = ChartWidth / Bars;
            for (int i = 0; i < Bars; i++)
            {
                Image bar = UiFactory.Image("Bar", area, null, color.WithAlpha(0.35f + 0.65f * i / Bars));
                bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(0f, 1f);
                bar.rectTransform.pivot = new Vector2(0f, 0f);
                bar.rectTransform.anchoredPosition = new Vector2(6f + i * w, -ChartHeight - 6f);
                bar.rectTransform.sizeDelta = new Vector2(w - 2f, 0f);
                chart.Bars[i] = bar;
            }
            chart.Max = UiFactory.Caption("Max", area, "", 16f, UiTheme.TextMuted);
            chart.Max.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -8f), new Vector2(240f, 24f));
            chart.Now = UiFactory.Text("Now", area, "", 20f, FontWeight.SemiBold, color, TextAlignmentOptions.Right);
            chart.Now.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(ChartWidth - 294f, 2f), new Vector2(300f, 30f));
            return chart;
        }

        private static void Fill(Chart chart, List<float> history, bool money)
        {
            // Aggregate the history into the bar count (most recent on the right).
            int n = history.Count;
            int per = Mathf.Max(1, Mathf.CeilToInt(GameSimulation.HistoryLength / (float)Bars));
            var values = new float[Bars];
            float max = 1f;
            for (int b = 0; b < Bars; b++)
            {
                int end = n - (Bars - 1 - b) * per;
                int start = end - per;
                float sum = 0f;
                int count = 0;
                for (int i = Mathf.Max(0, start); i < end; i++) { if (i < 0) continue; sum += history[i]; count++; }
                values[b] = count > 0 ? sum / count : 0f;
                max = Mathf.Max(max, values[b]);
            }
            for (int b = 0; b < Bars; b++)
            {
                RectTransform rt = chart.Bars[b].rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(values[b] > 0f ? 2f : 0f, values[b] / max * (ChartHeight - 30f)));
            }
            chart.Max.text = "PEAK " + (money ? NumberFormat.MoneyShort(max) : NumberFormat.Count(max));
            float now = n > 0 ? history[n - 1] : 0f;
            chart.Now.text = n == 0 ? "Collecting data..." : (money ? NumberFormat.MoneyShort(now) : NumberFormat.Count(now)) + " / min";
        }

        protected override void Tick()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 1f;
            GameSimulation sim = Game.Sim;
            Fill(_income, sim.IncomeHistory, true);
            Fill(_passengers, sim.PassengerHistory, false);
            _summary.text = $"Total earned {NumberFormat.MoneyShort(sim.TotalEarned)}  ·  {NumberFormat.Count(sim.Trains.Delivered)} passengers  ·  {NumberFormat.Count(sim.Trains.VipDelivered)} VIPs  ·  best {NumberFormat.MoneyShort(sim.BestIncomePerSecond * 60)}/min";

            double[] sources = { sim.FaresEarned, sim.FreightEarned, sim.CommerceEarned, sim.RewardsEarned };
            double total = sources.Sum();
            float x = 6f;
            for (int i = 0; i < 4; i++)
            {
                float w = total > 0 ? (float)(sources[i] / total) * ChartWidth : 0f;
                _sourceBars[i].rectTransform.anchoredPosition = new Vector2(x, -6f);
                _sourceBars[i].rectTransform.sizeDelta = new Vector2(w, 22f);
                _sourceBars[i].enabled = w > 1f;
                x += w;
                float pct = total > 0 ? (float)(sources[i] / total) : 0f;
                _sourceLabels[i].text = $"{SourceNames[i]}  {NumberFormat.MoneyShort(sources[i])}  ({pct * 100f:0}%)";
            }

            List<Station> top = sim.Network.Stations.OrderByDescending(s => s.RevenueRate.PerMinute).Take(_leaders.Count).ToList();
            double best = top.Count > 0 ? System.Math.Max(1.0, top[0].RevenueRate.PerMinute) : 1.0;
            for (int i = 0; i < _leaders.Count; i++)
            {
                (Image bar, TextMeshProUGUI value, TextMeshProUGUI name) = _leaders[i];
                bool on = i < top.Count;
                bar.transform.parent.gameObject.SetActive(on);
                if (!on) continue;
                Station s = top[i];
                name.text = $"{i + 1}.  {s.Name}  <size=75%><color=#8496A2>LV {sim.CityLevels.Level(s)}</color></size>";
                value.text = NumberFormat.MoneyShort(s.RevenueRate.PerMinute);
                bar.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, (float)(s.RevenueRate.PerMinute / best) * ChartWidth), 8f);
            }
        }
    }
}
