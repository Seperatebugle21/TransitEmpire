using System.Collections.Generic;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>Station management sheet: identity, live statistics and station upgrades.</summary>
    public sealed class StationPanel : SidePanel
    {
        private int _stationId = -1;
        private readonly Dictionary<string, TextMeshProUGUI> _stats = new Dictionary<string, TextMeshProUGUI>();
        private Image _waitingFill;
        private TextMeshProUGUI _eventLine;
        private float _tick;

        public static StationPanel Create(Transform host)
        {
            StationPanel p = host.gameObject.AddComponent<StationPanel>();
            p.BuildShell("Station", "station");
            return p;
        }

        public void Open(int stationId)
        {
            _stationId = stationId;
            Open();
        }

        protected override void Refresh()
        {
            ClearContent();
            _stats.Clear();
            GameSimulation sim = Game.Sim;
            if (_stationId < 0 || _stationId >= sim.Network.Stations.Count) return;
            Station s = sim.Network.Stations[_stationId];
            ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
            Color themeColor = Conversions.Hex(theme.color);

            Title.text = s.Name;
            Subtitle.text = $"{theme.cityLabel ?? theme.name}  ·  {sim.World.Continents[s.ContinentId].Name}";
            Subtitle.color = themeColor;

            // Identity card.
            Image card = UiFactory.Panel("Identity", Content, UiTheme.PanelRaised, false);
            RectTransform cardRt = (RectTransform)card.transform.parent;
            Height(cardRt, 0f).preferredHeight = -1f;
            TextMeshProUGUI desc = UiFactory.Text("Description", cardRt, s.Description, 23f, FontWeight.Regular, UiTheme.TextSecondary);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.fontStyle = FontStyles.Italic;
            desc.rectTransform.Stretch(24f, 24f, 20f, 20f);
            var fit = cardRt.gameObject.AddComponent<VerticalLayoutGroup>();
            fit.padding = new RectOffset(24, 24, 20, 20);
            fit.childControlHeight = true;
            fit.childControlWidth = true;
            fit.childForceExpandHeight = false;
            // Only the description participates in layout; decorative children ignore it.
            foreach (Transform child in cardRt)
                if (child != desc.transform) child.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            foreach (string bonus in theme.bonuses)
            {
                TextMeshProUGUI b = UiFactory.Text("Bonus", cardRt, "◆  " + bonus, 21f, FontWeight.Medium, themeColor);
                b.textWrappingMode = TextWrappingModes.Normal;
            }

            Section("Live");
            RectTransform grid = UiFactory.Rect("Stats", Content);
            Height(grid, 250f);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(306f, 112f);
            gl.spacing = new Vector2(12f, 12f);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 2;
            StatTile(grid, "revenue", "Revenue / min", "coin");
            StatTile(grid, "population", "Population", "people");
            StatTile(grid, "delivered", "Arrivals", "check");
            StatTile(grid, "lines", "Lines · platforms", "train");

            Section("Concourse");
            RectTransform waiting = UiFactory.Rect("Waiting", Content);
            Height(waiting, 74f);
            TextMeshProUGUI wl = UiFactory.Text("Label", waiting, "", 24f, FontWeight.Medium);
            wl.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, 0f), new Vector2(620f, 34f));
            _stats["waiting"] = wl;
            _waitingFill = UiFactory.ProgressBar("Bar", waiting, UiTheme.Moonlight, out Image track);
            ((RectTransform)_waitingFill.transform.parent).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 10f), new Vector2(620f, 12f));
            _eventLine = UiFactory.Text("Event", Content, "", 22f, FontWeight.Medium, UiTheme.Accent);
            Height(_eventLine, 34f);

            Section("Station upgrades");
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (def.ParsedScope == UpgradeScope.Station) UpgradeRow.Create(Content, def, _stationId);

            Tick();
        }

        private void StatTile(Transform parent, string key, string caption, string icon)
        {
            Image tile = UiFactory.Image("Tile " + key, parent, Game.Sprites.RoundedSmall, new Color(1f, 1f, 1f, 0.035f));
            Image ic = UiFactory.Icon("Icon", tile.rectTransform, icon, 30f, UiTheme.TextMuted);
            ic.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(30f, 30f));
            TextMeshProUGUI c = UiFactory.Caption("Caption", tile.rectTransform, caption, 17f, UiTheme.TextMuted);
            c.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -20f), new Vector2(250f, 26f));
            TextMeshProUGUI v = UiFactory.Text("Value", tile.rectTransform, "", 36f, FontWeight.SemiBold);
            v.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(290f, 50f));
            _stats[key] = v;
        }

        protected override void Tick()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f || _stationId < 0) return;
            _tick = 0.25f;
            GameSimulation sim = Game.Sim;
            Station s = sim.Network.Stations[_stationId];
            Set("revenue", NumberFormat.MoneyShort(s.RevenueRate.PerMinute));
            Set("population", NumberFormat.Compact(s.Population));
            Set("delivered", NumberFormat.Count(s.PassengersDelivered));
            Set("lines", $"{s.RouteIds.Count} · {s.PlatformsInUse}/{sim.Trains.Platforms(s)}");
            int cap = sim.Passengers.WaitingCapacity(s);
            Set("waiting", $"{NumberFormat.Count(s.Waiting)} waiting of {NumberFormat.Count(cap)}" + (s.PassengersLost > 0 ? $"   ·   {NumberFormat.Count(s.PassengersLost)} gave up" : ""));
            float fill = cap > 0 ? Mathf.Clamp01((float)s.Waiting / cap) : 0f;
            _waitingFill.fillAmount = Mathf.Lerp(_waitingFill.fillAmount, fill, 0.5f);
            _waitingFill.color = fill > 0.85f ? UiTheme.Negative : UiTheme.Moonlight;
            ActiveEvent e = sim.Events.EventAtStation(s);
            _eventLine.text = e != null ? $"{e.Definition.name}  ·  {NumberFormat.Duration(e.Remaining)} left" : "";
        }

        private void Set(string key, string value)
        {
            if (_stats.TryGetValue(key, out TextMeshProUGUI t) && t.text != value) t.text = value;
        }
    }
}
