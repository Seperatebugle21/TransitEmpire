using System.Text;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>One purchasable upgrade: icon, name, level pips, effect summary and a buy button.</summary>
    public sealed class UpgradeRow : MonoBehaviour
    {
        private UpgradeDefinition _def;
        private CountryWork _work;
        private int _stationId;
        private TextMeshProUGUI _level, _effect;
        private UiButton _buy;
        private Image[] _pips;
        private int _shownLevel = -1;
        private bool _shownLocked;

        public static UpgradeRow Create(Transform parent, UpgradeDefinition def, int stationId)
        {
            UpgradeRow row = Build(parent, "Upgrade " + def.id, def.name, def.description, def.icon, def.maxLevel, false);
            row._def = def;
            row._stationId = stationId;
            row.Refresh();
            return row;
        }

        /// <summary>A national work of one country (see <see cref="CountryWorks"/>).</summary>
        public static UpgradeRow CreateWork(Transform parent, CountryWork work)
        {
            UpgradeRow row = Build(parent, "Work " + work.Id, work.Name, work.Description, work.Icon, work.MaxLevel, work.IsWonder);
            row._work = work;
            row._stationId = -1;
            row.Refresh();
            return row;
        }

        private static UpgradeRow Build(Transform parent, string objectName, string title, string description, string iconName, int maxLevel, bool wonder)
        {
            Image panel = UiFactory.Panel(objectName, parent, wonder ? new Color(0.24f, 0.22f, 0.17f, 0.9f) : UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = 168f;
            UpgradeRow row = rt.gameObject.AddComponent<UpgradeRow>();

            Image iconBg = UiFactory.Image("Icon Bg", rt, Game.Sprites.Circle, new Color(1f, 1f, 1f, 0.05f));
            iconBg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -24f), new Vector2(76f, 76f));
            Image icon = UiFactory.Icon("Icon", iconBg.rectTransform, iconName, 46f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

            TextMeshProUGUI name = UiFactory.Text("Name", rt, title, 30f, FontWeight.SemiBold);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -18f), new Vector2(wonder ? 380f : 300f, 40f));
            row._level = UiFactory.Caption("Level", rt, "", 18f, UiTheme.TextMuted, TextAlignmentOptions.Right);
            row._level.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(wonder ? 120f : 200f, 30f));

            TextMeshProUGUI desc = UiFactory.Text("Description", rt, description, 21f, FontWeight.Regular, UiTheme.TextSecondary);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.overflowMode = TextOverflowModes.Truncate;
            desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -60f), new Vector2(262f, 76f));

            row._effect = UiFactory.Text("Effect", rt, "", 21f, FontWeight.Medium, UiTheme.Positive);
            row._effect.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(118f, 12f), new Vector2(262f, 30f));

            int pipCount = Mathf.Min(maxLevel, 15);
            row._pips = new Image[pipCount];
            float pipW = Mathf.Min(14f, 150f / pipCount);
            for (int i = 0; i < pipCount; i++)
            {
                Image pip = UiFactory.Image("Pip", rt, Game.Sprites.Pill, new Color(1f, 1f, 1f, 0.12f));
                pip.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f - (pipCount - 1 - i) * (pipW + 4f), -60f), new Vector2(pipW, 8f));
                row._pips[i] = pip;
            }

            row._buy = UiFactory.Button("Buy", rt, "", "coin", ButtonStyle.Primary, row.Buy);
            ((RectTransform)row._buy.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(200f, 66f));
            row._buy.Sound = "purchase";
            TextScale.Size(row._buy.Label, 26f);
            return row;
        }

        private Station TargetStation => _def != null && _def.ParsedScope == UpgradeScope.Station ? Game.Sim.Network.Stations[_stationId] : null;

        private void Buy()
        {
            bool bought = _work != null
                ? Game.Sim.TryPurchaseCountryWork(_work.Id)
                : Game.Sim.TryPurchaseUpgrade(_def.id, _def.ParsedScope == UpgradeScope.Station ? _stationId : -1);
            if (bought)
            {
                Tweens.To(1.06f, 1f, 0.3f, s => { if (this != null) transform.localScale = new Vector3(s, s, 1f); }, Ease.OutBack, owner: this);
                Refresh();
            }
        }

        private float _timer;

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f) return;
            _timer = 0.15f;
            Refresh();
        }

        private void Refresh()
        {
            GameSimulation sim = Game.Sim;
            if (sim == null) return;
            if (_work != null) { RefreshWork(sim); return; }
            Station station = TargetStation;
            bool locked = !sim.UpgradeUnlocked(_def);
            if (locked)
            {
                if (!_shownLocked)
                {
                    _shownLocked = true;
                    _shownLevel = -1;
                    if (!sim.Research.IsDone(_def.requires))
                    {
                        string need = sim.Data.ResearchNode(_def.requires)?.name ?? _def.requires;
                        _effect.text = "Research " + need + " to unlock";
                    }
                    else _effect.text = _def.requiresRegions == 1 ? "Opens with your first foreign country" : $"Opens with {_def.requiresRegions} foreign countries";
                    _effect.color = UiTheme.TextMuted;
                    _level.text = "LOCKED";
                    _buy.gameObject.SetActive(false);
                }
                return;
            }
            if (!sim.LandmarkSlotFree(_def, station))
            {
                if (!_shownLocked)
                {
                    _shownLocked = true;
                    _shownLevel = -1;
                    _effect.text = "No free landmark slot";
                    _effect.color = UiTheme.TextMuted;
                    _level.text = "SLOTS FULL";
                    _buy.gameObject.SetActive(false);
                }
                return;
            }
            if (_shownLocked)
            {
                _shownLocked = false;
                _effect.color = UiTheme.Positive;
            }
            int level = sim.Upgrades.GetLevel(_def, station);
            bool maxed = sim.Upgrades.IsMaxed(_def, station);
            double cost = maxed ? 0 : sim.Upgrades.GetCost(_def, station);

            if (level != _shownLevel)
            {
                _shownLevel = level;
                int max = sim.Upgrades.MaxLevel(_def);
                _level.text = _def.IsLandmark ? (maxed ? "BUILT" : "LANDMARK") : (maxed ? "MAX" : $"LV {level} / {max}");
                int lit = max <= _pips.Length ? level : Mathf.RoundToInt((float)level / max * _pips.Length);
                for (int i = 0; i < _pips.Length; i++) _pips[i].color = i < lit ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.12f);
                _effect.text = maxed ? (_def.IsLandmark ? NextEffect() : _def.extraLevelsPerRegion > 0 && max < _def.LevelCap
                    ? "Max for now · each new country adds levels" : "Fully upgraded") : NextEffect();
            }
            _buy.gameObject.SetActive(!maxed);
            if (!maxed)
            {
                _buy.SetLabel(NumberFormat.MoneyShort(cost));
                _buy.Interactable = sim.CanAfford(cost);
            }
        }

        private void RefreshWork(GameSimulation sim)
        {
            CountryWorks works = sim.Works;
            int level = works.Level(_work);
            bool maxed = works.IsMaxed(_work);
            if (level != _shownLevel)
            {
                _shownLevel = level;
                _level.text = _work.IsWonder ? (maxed ? "BUILT" : "WONDER") : (maxed ? "MAX" : $"LV {level} / {_work.MaxLevel}");
                int lit = _work.MaxLevel <= _pips.Length ? level : Mathf.RoundToInt((float)level / _work.MaxLevel * _pips.Length);
                for (int i = 0; i < _pips.Length; i++) _pips[i].color = i < lit ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.12f);
                string scope = _work.IsWonder ? "  ·  every station" : "  ·  this country";
                _effect.text = maxed && !_work.IsWonder ? "Fully built" : EffectText(_work.Effects) + scope;
            }
            _buy.gameObject.SetActive(!maxed);
            if (!maxed)
            {
                double cost = works.Cost(_work);
                _buy.SetLabel(NumberFormat.MoneyShort(cost));
                _buy.Interactable = sim.CanAfford(cost);
            }
        }

        private string NextEffect() => EffectText(_def.effects);

        private static string EffectText(System.Collections.Generic.List<UpgradeEffectDefinition> effects)
        {
            var sb = new StringBuilder();
            foreach (UpgradeEffectDefinition fx in effects)
            {
                if (sb.Length > 0) sb.Append("   ");
                if (fx.mode == "add") sb.Append($"+{fx.perLevel:0.#}");
                else sb.Append(fx.perLevel < 0f ? $"{fx.perLevel * 100f:0}%" : $"+{fx.perLevel * 100f:0}%");
                sb.Append(' ').Append(StatLabel(fx.stat));
            }
            return sb.ToString();
        }

        public static string StatLabel(string stat)
        {
            switch (stat)
            {
                case Stats.Demand: return "travellers";
                case Stats.VipChance: return "VIP chance";
                case Stats.VipFare: return "VIP fares";
                case Stats.Fare: return "fares";
                case Stats.TrainSpeed: return "speed";
                case Stats.TrainAcceleration: return "acceleration";
                case Stats.TrainCapacity: return "seats";
                case Stats.Processing: return "boarding";
                case Stats.DwellTime: return "dwell time";
                case Stats.WaitingCapacity: return "waiting room";
                case Stats.Platforms: return "platform";
                case Stats.TrainsPerRoute: return "train per line";
                case Stats.LongRouteSpeed: return "long-line speed";
                case Stats.Growth: return "growth";
                case Stats.Research: return "research";
                case Stats.Freight: return "freight income";
                case Stats.ShopIncome: return "shop level";
                case Stats.HotelIncome: return "hotel level";
                case Stats.LineCost: return "line cost";
                case Stats.ContractReward: return "contract rewards";
                case Stats.FreightSupply: return "freight sent";
                case Stats.ResearchFlat: return "research / s";
                default: return stat.StartsWith(Stats.TypePrefix) ? stat.Substring(Stats.TypePrefix.Length) + " travellers" : stat;
            }
        }
    }
}
