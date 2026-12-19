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
        private Image _waitingFill, _levelFill;
        private TextMeshProUGUI _commerceLine;
        private readonly List<(UiButton button, double cost)> _lineButtons = new List<(UiButton, double)>();
        private TextMeshProUGUI _eventLine;
        private float _tick;
        private readonly List<Image> _starIcons = new List<Image>();
        private Image _starFill;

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
            StationType building = sim.StationTypeOf(s);
            Subtitle.text = $"{theme.cityLabel ?? theme.name}  ·  {sim.World.Continents[s.ContinentId].Name}" + (building != null ? $"  ·  {building.Name}" : "");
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
            CityFind find = sim.Finds.Of(s);
            if (find.Rarity != FindRarity.Common)
            {
                Color fc = MomentumHud.RarityColor(find.Rarity);
                TextMeshProUGUI f = UiFactory.Text("Find", cardRt,
                    $"<b>{CityFinds.RarityName(find.Rarity).ToUpperInvariant()} · {find.Name}</b>  ·  fares ×{find.Fare:0.##}\n<size=85%><color=#8496A2>{find.Description}</color></size>",
                    21f, FontWeight.Medium, fc);
                f.textWrappingMode = TextWrappingModes.Normal;
            }

            // Stars: every few upgrade levels bought here multiply the fares.
            Section("Stars");
            RectTransform starRow = UiFactory.Rect("Stars", Content);
            Height(starRow, 112f);
            _starIcons.Clear();
            for (int i = 0; i < sim.Stars.MaxStars; i++)
            {
                Image star = UiFactory.Icon("Star", starRow, "star", 44f, UiTheme.TextMuted);
                star.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f + i * 52f, -2f), new Vector2(44f, 44f));
                _starIcons.Add(star);
            }
            TextMeshProUGUI starHint = UiFactory.Caption("Next", starRow, "", 18f, UiTheme.TextMuted, TextAlignmentOptions.Right);
            starHint.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -10f), new Vector2(300f, 30f));
            _stats["starHint"] = starHint;
            _starFill = UiFactory.ProgressBar("Bar", starRow, UiTheme.Accent, out _);
            ((RectTransform)_starFill.transform.parent).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -60f), new Vector2(620f, 10f));
            TextMeshProUGUI starText = UiFactory.Text("Bonus", starRow, "", 19f, FontWeight.Regular, UiTheme.TextMuted);
            starText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 2f), new Vector2(620f, 30f));
            _stats["starText"] = starText;

            // City level.
            Section("City");
            RectTransform levelRow = UiFactory.Rect("Level", Content);
            Height(levelRow, 120f);
            TextMeshProUGUI levelText = UiFactory.Text("Level", levelRow, "", 34f, FontWeight.SemiBold);
            levelText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, 0f), new Vector2(300f, 44f));
            _stats["level"] = levelText;
            TextMeshProUGUI levelHint = UiFactory.Caption("Next", levelRow, "", 18f, UiTheme.TextMuted, TextAlignmentOptions.Right);
            levelHint.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -8f), new Vector2(330f, 30f));
            _stats["levelHint"] = levelHint;
            _levelFill = UiFactory.ProgressBar("Bar", levelRow, UiTheme.Accent, out _);
            ((RectTransform)_levelFill.transform.parent).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -58f), new Vector2(620f, 12f));
            CityLevelConfig lc = sim.Data.Balance.progression.cityLevels;
            TextMeshProUGUI levelBonus = UiFactory.Text("Bonus", levelRow,
                $"Each level: +{lc.demandPerLevel * 100f:0}% travellers, +{lc.waitingPerLevel * 100f:0}% waiting room, +{lc.farePerLevel * 100f:0.#}% fares", 19f, FontWeight.Regular, UiTheme.TextMuted);
            levelBonus.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 4f), new Vector2(620f, 30f));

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
            _commerceLine = UiFactory.Text("Commerce", Content, "", 21f, FontWeight.Medium, UiTheme.TextSecondary);
            Height(_commerceLine, 32f);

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

            BuildLines(sim, s);

            Section("Station upgrades");
            int hidden = 0;
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
            {
                if (def.ParsedScope != UpgradeScope.Station || def.IsLandmark) continue;
                if (!sim.CountryRequirementMet(def)) { hidden++; continue; }
                UpgradeRow.Create(Content, def, _stationId);
            }

            LandmarkConfig lmc = sim.Data.Balance.progression.landmarks;
            Section($"Landmarks · {sim.LandmarksBuilt(s)} of {sim.LandmarkSlots(s)} slots");
            TextMeshProUGUI lmHint = UiFactory.Text("Hint", Content,
                $"One-off buildings that shape the city. More slots open at city level {string.Join(" and ", lmc.extraSlotLevels)}.", 20f, FontWeight.Regular, UiTheme.TextMuted);
            lmHint.textWrappingMode = TextWrappingModes.Normal;
            Height(lmHint, 56f);
            // Built landmarks first, then the rest.
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (def.IsLandmark && sim.Upgrades.GetLevel(def, s) > 0) UpgradeRow.Create(Content, def, _stationId);
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
            {
                if (!def.IsLandmark || sim.Upgrades.GetLevel(def, s) > 0) continue;
                if (!sim.CountryRequirementMet(def)) { hidden++; continue; }
                UpgradeRow.Create(Content, def, _stationId);
            }
            if (hidden > 0) Teaser("Grander works are drawn up in countries you have not reached yet.");

            Tick();
        }

        private void BuildLines(GameSimulation sim, Station s)
        {
            List<Station> candidates = sim.LineCandidates(s.Id);
            Section("Build a new line");
            if (candidates.Count == 0)
            {
                TextMeshProUGUI none = UiFactory.Text("None", Content,
                    s.RouteIds.Count > 0 ? "Every city within reach is already connected to this station." : "No other city is within reach yet.",
                    20f, FontWeight.Regular, UiTheme.TextMuted);
                none.textWrappingMode = TextWrappingModes.Normal;
                Height(none, 56f);
                return;
            }
            TextMeshProUGUI hint = UiFactory.Text("Hint", Content, "Direct lines shorten journeys and spread the crowds. Each new line gets its own trains.", 20f, FontWeight.Regular, UiTheme.TextMuted);
            hint.textWrappingMode = TextWrappingModes.Normal;
            Height(hint, 56f);
            _lineButtons.Clear();
            foreach (Station target in candidates)
            {
                ThemeDefinition theme = sim.Data.Themes[target.ThemeIndex];
                Image row = UiFactory.Image("Line to " + target.Name, Content, Game.Sprites.RoundedSmall, new Color(1f, 1f, 1f, 0.035f));
                Height(row, 96f);
                Image dot = UiFactory.Icon("Theme", row.rectTransform, theme.icon ?? theme.id, 36f, Conversions.Hex(theme.color));
                dot.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(36f, 36f));
                TextMeshProUGUI name = UiFactory.Text("Name", row.rectTransform, target.Name, 26f, FontWeight.SemiBold);
                name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -12f), new Vector2(330f, 36f));
                float km = Vec2.Distance(s.Position, target.Position);
                TextMeshProUGUI info = UiFactory.Caption("Info", row.rectTransform, $"{NumberFormat.Distance(km)}  ·  LV {sim.CityLevels.Level(target)}  ·  {theme.name}", 18f, UiTheme.TextMuted);
                info.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(76f, 12f), new Vector2(340f, 28f));
                double cost = sim.LineCost(s, target);
                int targetId = target.Id, fromId = s.Id;
                UiButton build = UiFactory.Button("Build", row.rectTransform, NumberFormat.MoneyShort(cost), "signal", ButtonStyle.Primary, () =>
                {
                    if (Game.Sim.TryBuildLine(fromId, targetId))
                    {
                        float scroll = Scroll.verticalNormalizedPosition;
                        Refresh();
                        Scroll.verticalNormalizedPosition = scroll;
                    }
                });
                ((RectTransform)build.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(210f, 66f));
                TextScale.Size(build.Label, 24f);
                build.Sound = "purchase";
                _lineButtons.Add((build, cost));
            }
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
            int stars = sim.Stars.Stars(s), levels = sim.Stars.Levels(s), next = sim.Stars.NextThreshold(s), prev = sim.Stars.PreviousThreshold(s);
            for (int i = 0; i < _starIcons.Count; i++)
                if (_starIcons[i] != null) _starIcons[i].color = i < stars ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.12f);
            if (_starFill != null) _starFill.fillAmount = next < 0 ? 1f : Mathf.Clamp01((levels - prev) / (float)Mathf.Max(1, next - prev));
            Set("starHint", next < 0 ? "EVERY STAR EARNED" : $"{levels} / {next} UPGRADE LEVELS");
            Set("starText", $"Fares here ×{sim.Stars.FareMultiplier(stars):0.##}" + (next < 0 ? "" : $"   ·   next star ×{sim.Stars.FareMultiplier(stars + 1):0.##}"));
            int level = sim.CityLevels.Level(s);
            Set("level", $"Level {level}");
            float lp = sim.CityLevels.Progress(s);
            _levelFill.fillAmount = lp;
            Set("levelHint", level >= sim.CityLevels.MaxLevel ? "MAXIMUM LEVEL"
                : $"{NumberFormat.Count(CityLevels.Experience(s))} / {NumberFormat.Count(sim.CityLevels.Threshold(level + 1))} TRAVELLERS");
            double shops = sim.ShopIncome(s) * 60, hotel = sim.HotelIncome(s) * 60;
            string commerce = "";
            if (shops > 0) commerce += $"Shops {NumberFormat.MoneyShort(shops)}/min";
            if (hotel > 0) commerce += (commerce.Length > 0 ? "   ·   " : "") + $"Hotel {NumberFormat.MoneyShort(hotel)}/min";
            if (sim.Research.FreightUnlocked && s.RouteIds.Count > 0) commerce += (commerce.Length > 0 ? "   ·   " : "") + "Freight on every line";
            if (_commerceLine.text != commerce) _commerceLine.text = commerce;
            foreach ((UiButton button, double cost) in _lineButtons) if (button != null) button.Interactable = sim.CanAfford(cost);
            ActiveEvent e = sim.Events.EventAtStation(s);
            _eventLine.text = e != null ? $"{e.Definition.name}  ·  {NumberFormat.Duration(e.Remaining)} left" : "";
        }

        private void Set(string key, string value)
        {
            if (_stats.TryGetValue(key, out TextMeshProUGUI t) && t.text != value) t.text = value;
        }
    }
}
