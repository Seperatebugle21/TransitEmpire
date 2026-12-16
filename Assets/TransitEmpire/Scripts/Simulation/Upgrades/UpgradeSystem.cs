using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Owns upgrade levels for the fleet and network (global) and evaluates upgrade effects.
    /// Station-scope levels live on each <see cref="Station"/>.
    /// </summary>
    public sealed class UpgradeSystem
    {
        private readonly GameData _data;
        private readonly int[] _globalLevels;

        public UpgradeSystem(GameData data)
        {
            _data = data;
            _globalLevels = new int[data.Upgrades.Count];
        }

        public int[] CreateStationLevels() => new int[_data.Upgrades.Count];

        public int GetLevel(UpgradeDefinition def, Station station)
        {
            int index = _data.UpgradeIndex(def.id);
            if (index < 0) return 0;
            if (def.ParsedScope == UpgradeScope.Station) return station != null ? station.UpgradeLevels[index] : 0;
            return _globalLevels[index];
        }

        public void SetLevel(UpgradeDefinition def, Station station, int level)
        {
            int index = _data.UpgradeIndex(def.id);
            if (index < 0) return;
            if (def.ParsedScope == UpgradeScope.Station)
            {
                if (station != null) station.UpgradeLevels[index] = level;
            }
            else _globalLevels[index] = level;
        }

        public double GetCost(UpgradeDefinition def, Station station)
        {
            float themeMultiplier = 1f;
            if (def.ParsedScope == UpgradeScope.Station && station != null)
                themeMultiplier = _data.Themes[station.ThemeIndex].upgradeCostMultiplier;
            return Pricing.UpgradeCost(def, GetLevel(def, station), themeMultiplier);
        }

        public bool IsMaxed(UpgradeDefinition def, Station station) => GetLevel(def, station) >= def.maxLevel;

        /// <summary>
        /// Accumulates upgrade effects on <paramref name="stat"/> for a station (or globally when
        /// station is null) into the multiplicative and additive terms.
        /// </summary>
        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            IReadOnlyList<UpgradeDefinition> upgrades = _data.Upgrades;
            for (int i = 0; i < upgrades.Count; i++)
            {
                UpgradeDefinition def = upgrades[i];
                int level;
                float efficiency = 1f;
                if (def.ParsedScope == UpgradeScope.Station)
                {
                    if (station == null) continue;
                    level = station.UpgradeLevels[i];
                    efficiency = _data.Themes[station.ThemeIndex].upgradeEffectMultiplier;
                }
                else level = _globalLevels[i];
                if (level <= 0) continue;

                for (int e = 0; e < def.effects.Count; e++)
                {
                    UpgradeEffectDefinition fx = def.effects[e];
                    if (fx.stat != stat) continue;
                    // Theme efficiency scales percentage effects; flat additions (platforms, trains) stay whole.
                    if (fx.mode == "add") add += fx.perLevel * level;
                    else mult *= 1f + fx.perLevel * level * efficiency;
                }
            }
        }

        public Dictionary<string, int> SaveGlobalLevels()
        {
            var result = new Dictionary<string, int>();
            for (int i = 0; i < _globalLevels.Length; i++)
                if (_globalLevels[i] > 0) result[_data.Upgrades[i].id] = _globalLevels[i];
            return result;
        }

        public void LoadGlobalLevels(Dictionary<string, int> levels)
        {
            if (levels == null) return;
            foreach (KeyValuePair<string, int> kv in levels)
            {
                int index = _data.UpgradeIndex(kv.Key);
                if (index >= 0 && _data.Upgrades[index].ParsedScope != UpgradeScope.Station)
                    _globalLevels[index] = System.Math.Min(kv.Value, _data.Upgrades[index].maxLevel);
            }
        }
    }
}
