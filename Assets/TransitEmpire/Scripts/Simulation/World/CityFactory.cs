using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Rolls the identity of a newly discovered city: a unique name from the database, a theme
    /// weighted by the site's geography, a population and a flavour description.
    /// Adding a theme only requires a new entry in themes.json.
    /// </summary>
    public sealed class CityFactory
    {
        private readonly GameData _data;
        private readonly HashSet<string> _usedNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private readonly List<float> _weights = new List<float>();

        public CityFactory(GameData data) { _data = data; }

        public IEnumerable<string> UsedNames => _usedNames;
        public void MarkUsed(string name) { if (!string.IsNullOrEmpty(name)) _usedNames.Add(name); }

        public string RollName(Rng rng)
        {
            IReadOnlyList<string> pool = _data.CityNames;
            if (_usedNames.Count < pool.Count)
            {
                // Random probing first (fast while the pool is fresh), then a full scan.
                for (int attempt = 0; attempt < 64; attempt++)
                {
                    string candidate = pool[rng.Range(0, pool.Count)];
                    if (!_usedNames.Contains(candidate)) return candidate;
                }
                var remaining = new List<string>();
                foreach (string n in pool) if (!_usedNames.Contains(n)) remaining.Add(n);
                if (remaining.Count > 0) return rng.Pick(remaining);
            }
            return NameGenerator.UniqueCityName(rng, _usedNames);
        }

        public int RollTheme(Rng rng, CitySite site, int discoveryIndex, IReadOnlyList<Station> existing, int originTheme)
        {
            IReadOnlyList<ThemeDefinition> themes = _data.Themes;
            _weights.Clear();
            for (int i = 0; i < themes.Count; i++)
            {
                ThemeDefinition t = themes[i];
                float w = t.weight;
                if (discoveryIndex < t.minDiscoveryIndex) w = 0f;

                foreach (string req in t.requiresFeatures)
                    if (!site.Has(ParseFeature(req))) { w = 0f; break; }

                if (w > 0f)
                {
                    foreach (KeyValuePair<string, float> pref in t.featurePreference)
                        if (site.Has(ParseFeature(pref.Key))) w *= pref.Value;

                    int onContinent = 0;
                    foreach (Station s in existing)
                        if (s.ContinentId == site.ContinentId && s.ThemeIndex == i) onContinent++;
                    if (t.maxPerContinent > 0 && onContinent >= t.maxPerContinent) w = 0f;
                    // Encourage variety: themes already common on this continent become rarer.
                    w /= 1f + onContinent * 0.35f;
                    if (i == originTheme) w *= 0.6f;
                }
                _weights.Add(w);
            }
            int pick = rng.WeightedIndex(_weights);
            return pick >= 0 ? pick : 0;
        }

        public float RollPopulation(Rng rng, ThemeDefinition theme)
        {
            float t = rng.NextFloat();
            t *= t; // skew towards smaller cities; large ones feel special
            return (float)Pricing.RoundNicely(MathUtil.Lerp(theme.populationMin, theme.populationMax, t));
        }

        public string RollDescription(Rng rng, ThemeDefinition theme, CitySite site, string cityName, string continentName)
        {
            string template = theme.descriptions.Count > 0
                ? theme.descriptions[rng.Range(0, theme.descriptions.Count)]
                : "A new stop on the line {setting}.";
            return template
                .Replace("{name}", cityName)
                .Replace("{continent}", continentName)
                .Replace("{setting}", SettingPhrase(rng, site));
        }

        /// <summary>A short geographic phrase describing where the city sits.</summary>
        public static string SettingPhrase(Rng rng, CitySite site)
        {
            var options = new List<string>(4);
            if (site.Has(SiteFeature.Coastal)) options.Add(rng.Pick(new[] { "on a windswept stretch of coast", "beside a quiet grey harbour", "where the land meets the sea" }));
            if (site.Has(SiteFeature.River)) options.Add(rng.Pick(new[] { "on the banks of a slow, wide river", "where two rivers meet", "along a misty river valley" }));
            if (site.Has(SiteFeature.Mountain)) options.Add(rng.Pick(new[] { "in the shadow of the mountains", "at the foot of a high range", "below snow-dusted peaks" }));
            if (site.Has(SiteFeature.Forest)) options.Add(rng.Pick(new[] { "deep in the old forest", "in a clearing among dark pines", "at the edge of the woods" }));
            if (site.Has(SiteFeature.Desert)) options.Add(rng.Pick(new[] { "at the edge of the dunes", "on a pale desert plateau" }));
            if (site.Has(SiteFeature.Plains)) options.Add(rng.Pick(new[] { "out on the open plains", "among rolling fields", "on a wide, quiet steppe" }));
            if (site.Has(SiteFeature.Highland)) options.Add(rng.Pick(new[] { "high in the hills", "on a cold upland ridge" }));
            if (site.Has(SiteFeature.Cold)) options.Add(rng.Pick(new[] { "in the long northern twilight", "where winter lingers" }));
            if (options.Count == 0) options.Add("in the heart of the region");
            return rng.Pick(options);
        }

        public static SiteFeature ParseFeature(string name)
        {
            switch (name)
            {
                case "coastal": return SiteFeature.Coastal;
                case "river": return SiteFeature.River;
                case "mountain": return SiteFeature.Mountain;
                case "forest": return SiteFeature.Forest;
                case "plains": return SiteFeature.Plains;
                case "desert": return SiteFeature.Desert;
                case "cold": return SiteFeature.Cold;
                case "highland": return SiteFeature.Highland;
                default: return SiteFeature.None;
            }
        }
    }
}
