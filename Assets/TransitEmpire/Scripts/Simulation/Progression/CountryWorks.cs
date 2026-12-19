using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>One national work of one country (expanded from a <see cref="WorkTemplate"/>).</summary>
    public sealed class CountryWork
    {
        public string Id;
        public int Region;
        public string Name;
        public string Description;
        public string Icon;
        public int MaxLevel;
        public double BaseCost;
        public float CostGrowth;
        public List<UpgradeEffectDefinition> Effects;
        /// <summary>A one-off monument whose (smaller) effect reaches every station in the atlas.</summary>
        public bool IsWonder;
        /// <summary>Where the work comes from: the country's culture, its landscape, or home.</summary>
        public string Origin;
    }

    /// <summary>
    /// National works: every country of the atlas has its own set (five from its culture, one from
    /// its landscape and a wonder), priced against that country's opening price. A work only
    /// affects stations in its own country; wonders reach the whole railway. Works of countries the
    /// player has not opened do not exist as far as the interface is concerned.
    /// </summary>
    public sealed class CountryWorks : IModifierSource
    {
        private readonly WorldMap _world;
        private readonly Func<int, bool> _regionOpen;
        private readonly List<CountryWork> _works = new List<CountryWork>();
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>();
        private readonly int[] _levels;
        // Effect totals per country (index = region id) and for wonders, rebuilt after each change.
        private Dictionary<string, (float mult, float add)>[] _byRegion;
        private Dictionary<string, (float mult, float add)> _wonders;
        private bool _anyRegional;

        /// <summary>Stats evaluated for the whole railway (no station): country works apply them nationwide.</summary>
        private static readonly HashSet<string> NationwideStats = new HashSet<string> { Stats.Research, Stats.ContractReward, Stats.LineCost };

        public IReadOnlyList<CountryWork> All => _works;
        public event Action Changed;

        public CountryWorks(GameData data, WorldMap world, Func<int, bool> regionOpen)
        {
            _world = world;
            _regionOpen = regionOpen;
            CountryWorksConfig cfg = data.CountryWorks ?? new CountryWorksConfig();
            AtlasConfig atlas = data.Balance.atlas;
            foreach (Region r in world.Regions)
            {
                double price = RegionPrice(atlas, r.Id) * cfg.costShare;
                if (r.Id == 0)
                {
                    if (cfg.home?.work != null) Add(cfg.home.work, r, price, false, "Home");
                    continue;
                }
                CultureWorks culture = cfg.cultures.Find(c => c.style == r.Style);
                if (culture != null)
                {
                    foreach (WorkTemplate w in culture.works) Add(w, r, price, false, culture.name);
                }
                string terrain = r.Terrain != null ? r.Terrain.Name : "Shires";
                LandscapeWork land = cfg.landscapes.Find(l => l.terrain == terrain);
                if (land?.work != null) Add(land.work, r, price, false, terrain);
                if (culture?.wonder != null) Add(culture.wonder, r, price, true, culture.name);
            }
            _levels = new int[_works.Count];
            Rebuild();
        }

        /// <summary>The fixed opening price of a country (home: a quarter of country 1's).</summary>
        private static double RegionPrice(AtlasConfig a, int regionId)
        {
            if (regionId <= 0) return a.baseCost * 0.25;
            int early = Math.Min(regionId - 1, Math.Max(0, a.lateRegionFrom - 1));
            int late = Math.Max(0, regionId - Math.Max(1, a.lateRegionFrom));
            return a.baseCost * Math.Pow(a.costGrowth, early) * Math.Pow(a.lateCostGrowth, late);
        }

        private void Add(WorkTemplate t, Region r, double price, bool wonder, string origin)
        {
            var work = new CountryWork
            {
                Id = "r" + r.Id + "_" + t.id,
                Region = r.Id,
                Name = (t.name ?? t.id).Replace("{country}", r.Name),
                Description = t.description ?? "",
                Icon = string.IsNullOrEmpty(t.icon) ? "upgrade" : t.icon,
                MaxLevel = wonder ? 1 : Math.Max(1, t.maxLevel),
                BaseCost = Pricing.RoundNicely(price * Math.Max(0.0001, t.costFactor)),
                CostGrowth = Math.Max(1f, t.costGrowth),
                Effects = t.effects ?? new List<UpgradeEffectDefinition>(),
                IsWonder = wonder,
                Origin = origin,
            };
            _index[work.Id] = _works.Count;
            _works.Add(work);
        }

        public CountryWork Get(string id) => id != null && _index.TryGetValue(id, out int i) ? _works[i] : null;

        /// <summary>Works of one country, in display order.</summary>
        public IEnumerable<CountryWork> OfRegion(int region)
        {
            foreach (CountryWork w in _works) if (w.Region == region) yield return w;
        }

        public bool IsAvailable(CountryWork w) => w != null && _regionOpen(w.Region);

        public int Level(CountryWork w) => w != null && _index.TryGetValue(w.Id, out int i) ? _levels[i] : 0;

        public bool IsMaxed(CountryWork w) => Level(w) >= w.MaxLevel;

        public double Cost(CountryWork w) => Pricing.RoundNicely(w.BaseCost * Math.Pow(w.CostGrowth, Level(w)));

        /// <summary>Total levels bought in every country (achievements, statistics).</summary>
        public int TotalLevels
        {
            get { int n = 0; foreach (int l in _levels) n += l; return n; }
        }

        public int WondersBuilt
        {
            get { int n = 0; for (int i = 0; i < _works.Count; i++) if (_works[i].IsWonder && _levels[i] > 0) n++; return n; }
        }

        /// <summary>Raises a work one level (the caller has already paid).</summary>
        public void Raise(CountryWork w)
        {
            if (!_index.TryGetValue(w.Id, out int i) || _levels[i] >= w.MaxLevel) return;
            _levels[i]++;
            Rebuild();
            Changed?.Invoke();
        }

        public Dictionary<string, int> Save()
        {
            var result = new Dictionary<string, int>();
            for (int i = 0; i < _works.Count; i++) if (_levels[i] > 0) result[_works[i].Id] = _levels[i];
            return result;
        }

        public void Load(Dictionary<string, int> levels)
        {
            Array.Clear(_levels, 0, _levels.Length);
            if (levels != null)
                foreach (KeyValuePair<string, int> kv in levels)
                    if (_index.TryGetValue(kv.Key, out int i)) _levels[i] = MathUtil.Clamp(kv.Value, 0, _works[i].MaxLevel);
            Rebuild();
        }

        private void Rebuild()
        {
            _byRegion = new Dictionary<string, (float, float)>[_world.Regions.Count];
            _wonders = new Dictionary<string, (float, float)>();
            _anyRegional = false;
            for (int i = 0; i < _works.Count; i++)
            {
                int level = _levels[i];
                if (level <= 0) continue;
                CountryWork w = _works[i];
                Dictionary<string, (float, float)> target;
                if (w.IsWonder) target = _wonders;
                else
                {
                    if (w.Region < 0 || w.Region >= _byRegion.Length) continue;
                    target = _byRegion[w.Region] ?? (_byRegion[w.Region] = new Dictionary<string, (float, float)>());
                    _anyRegional = true;
                }
                foreach (UpgradeEffectDefinition fx in w.Effects)
                {
                    target.TryGetValue(fx.stat, out (float mult, float add) acc);
                    if (acc.mult == 0f) acc.mult = 1f;
                    if (fx.mode == "add") acc.add += fx.perLevel * level;
                    else acc.mult *= 1f + fx.perLevel * level;
                    target[fx.stat] = acc;
                }
            }
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (_wonders.TryGetValue(stat, out (float mult, float add) w)) { mult *= w.mult; add += w.add; }
            if (!_anyRegional) return;
            if (station == null)
            {
                if (!NationwideStats.Contains(stat)) return;
                foreach (Dictionary<string, (float, float)> region in _byRegion)
                    if (region != null && region.TryGetValue(stat, out (float m, float a) r)) { mult *= r.m; add += r.a; }
                return;
            }
            Region home = _world.RegionOfContinent(station.ContinentId);
            if (home == null || home.Id >= _byRegion.Length) return;
            Dictionary<string, (float, float)> own = _byRegion[home.Id];
            if (own != null && own.TryGetValue(stat, out (float m, float a) v)) { mult *= v.m; add += v.a; }
        }

        /// <summary>
        /// Multiplier on a train stat for a line (speed, acceleration and dwell are evaluated for the
        /// whole fleet; national works speed up the lines that touch their country).
        /// </summary>
        public float LineFactor(string stat, Station a, Station b)
        {
            if (!_anyRegional) return 1f;
            float fa = RegionMult(stat, a), fb = b != null ? RegionMult(stat, b) : fa;
            return (fa + fb) * 0.5f;
        }

        public float StationFactor(string stat, Station s) => RegionMult(stat, s);

        private float RegionMult(string stat, Station s)
        {
            if (s == null || !_anyRegional) return 1f;
            Region r = _world.RegionOfContinent(s.ContinentId);
            if (r == null || r.Id >= _byRegion.Length) return 1f;
            Dictionary<string, (float, float)> own = _byRegion[r.Id];
            return own != null && own.TryGetValue(stat, out (float m, float a) v) ? v.m : 1f;
        }
    }
}
