using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// All static game content: balance numbers, themes, events, upgrades and the city name pool.
    /// Loaded from raw text so the same files feed both the Unity runtime (TextAssets in
    /// Resources/Data) and the headless test harness (read straight from disk).
    /// </summary>
    public sealed class GameData
    {
        public BalanceConfig Balance { get; private set; }
        public IReadOnlyList<ThemeDefinition> Themes => _themes;
        public IReadOnlyList<EventDefinition> Events => _events;
        public IReadOnlyList<UpgradeDefinition> Upgrades => _upgrades;
        public IReadOnlyList<string> CityNames => _cityNames;
        public IReadOnlyList<ResearchDefinition> Research => _research;
        public IReadOnlyList<AchievementDefinition> Achievements => _achievements;
        public IReadOnlyList<DecisionDefinition> Decisions => _decisions;
        public IReadOnlyList<PassengerTypeDefinition> PassengerTypes => Balance.passengers.types;
        /// <summary>National works per culture and landscape (empty when the file is absent).</summary>
        public CountryWorksConfig CountryWorks { get; private set; } = new CountryWorksConfig();
        /// <summary>The story: chapters, their triggers and their pages (empty when the file is absent).</summary>
        public StoryDefinition Story { get; private set; } = new StoryDefinition();

        private List<ThemeDefinition> _themes;
        private List<EventDefinition> _events;
        private List<UpgradeDefinition> _upgrades;
        private List<string> _cityNames;
        private List<ResearchDefinition> _research;
        private List<AchievementDefinition> _achievements;
        private List<DecisionDefinition> _decisions;
        private readonly Dictionary<string, int> _researchIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _themeIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _upgradeIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _eventIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _typeIndex = new Dictionary<string, int>();

        public int VipTypeIndex { get; private set; } = -1;

        public static GameData FromText(string balanceJson, string themesJson, string eventsJson, string upgradesJson, string cityNamesText,
            string researchJson = null, string achievementsJson = null, string decisionsJson = null,
            string countryWorksJson = null, string storyJson = null)
        {
            var settings = new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Ignore,
                ObjectCreationHandling = ObjectCreationHandling.Replace,
            };
            var data = new GameData
            {
                Balance = JsonConvert.DeserializeObject<BalanceConfig>(balanceJson, settings) ?? new BalanceConfig(),
                _themes = JsonConvert.DeserializeObject<List<ThemeDefinition>>(themesJson, settings) ?? new List<ThemeDefinition>(),
                _events = JsonConvert.DeserializeObject<List<EventDefinition>>(eventsJson, settings) ?? new List<EventDefinition>(),
                _upgrades = JsonConvert.DeserializeObject<List<UpgradeDefinition>>(upgradesJson, settings) ?? new List<UpgradeDefinition>(),
                _cityNames = ParseNames(cityNamesText),
                _research = string.IsNullOrEmpty(researchJson) ? new List<ResearchDefinition>()
                    : JsonConvert.DeserializeObject<List<ResearchDefinition>>(researchJson, settings) ?? new List<ResearchDefinition>(),
                _achievements = string.IsNullOrEmpty(achievementsJson) ? new List<AchievementDefinition>()
                    : JsonConvert.DeserializeObject<List<AchievementDefinition>>(achievementsJson, settings) ?? new List<AchievementDefinition>(),
                _decisions = string.IsNullOrEmpty(decisionsJson) ? new List<DecisionDefinition>()
                    : JsonConvert.DeserializeObject<List<DecisionDefinition>>(decisionsJson, settings) ?? new List<DecisionDefinition>(),
            };
            if (!string.IsNullOrEmpty(countryWorksJson))
                data.CountryWorks = JsonConvert.DeserializeObject<CountryWorksConfig>(countryWorksJson, settings) ?? new CountryWorksConfig();
            if (!string.IsNullOrEmpty(storyJson))
                data.Story = JsonConvert.DeserializeObject<StoryDefinition>(storyJson, settings) ?? new StoryDefinition();
            data.BuildIndices();
            return data;
        }

        /// <summary>One name per line; blank lines and lines starting with '#' are ignored.</summary>
        public static List<string> ParseNames(string text)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return names;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (seen.Add(line)) names.Add(line);
            }
            return names;
        }

        private void BuildIndices()
        {
            if (_themes.Count == 0) throw new InvalidOperationException("Transit Empire: no city themes defined.");
            if (PassengerTypes.Count == 0) throw new InvalidOperationException("Transit Empire: no passenger types defined.");

            for (int i = 0; i < _themes.Count; i++) _themeIndex[_themes[i].id] = i;
            for (int i = 0; i < _events.Count; i++) _eventIndex[_events[i].id] = i;
            for (int i = 0; i < _upgrades.Count; i++)
            {
                var u = _upgrades[i];
                _upgradeIndex[u.id] = i;
                u.ParsedScope = u.scope == "fleet" ? UpgradeScope.Fleet : (u.scope == "network" ? UpgradeScope.Network : UpgradeScope.Station);
            }
            for (int i = 0; i < _research.Count; i++) _researchIndex[_research[i].id] = i;
            for (int i = 0; i < PassengerTypes.Count; i++)
            {
                _typeIndex[PassengerTypes[i].id] = i;
                if (PassengerTypes[i].isVip) VipTypeIndex = i;
            }
        }

        public int ThemeIndex(string id) => id != null && _themeIndex.TryGetValue(id, out int i) ? i : -1;
        public int UpgradeIndex(string id) => id != null && _upgradeIndex.TryGetValue(id, out int i) ? i : -1;
        public int EventIndex(string id) => id != null && _eventIndex.TryGetValue(id, out int i) ? i : -1;
        public int ResearchIndex(string id) => id != null && _researchIndex.TryGetValue(id, out int i) ? i : -1;
        public ResearchDefinition ResearchNode(string id) { int i = ResearchIndex(id); return i >= 0 ? _research[i] : null; }
        public int DecisionIndex(string id)
        {
            if (id == null) return -1;
            for (int i = 0; i < _decisions.Count; i++) if (_decisions[i].id == id) return i;
            return -1;
        }
        public int PassengerTypeIndex(string id) => id != null && _typeIndex.TryGetValue(id, out int i) ? i : -1;

        public ThemeDefinition Theme(string id) { int i = ThemeIndex(id); return i >= 0 ? _themes[i] : null; }
        public UpgradeDefinition Upgrade(string id) { int i = UpgradeIndex(id); return i >= 0 ? _upgrades[i] : null; }
        public EventDefinition Event(string id) { int i = EventIndex(id); return i >= 0 ? _events[i] : null; }
    }
}
