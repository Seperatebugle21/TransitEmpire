using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public struct DiscoveryResult
    {
        public int StationId;
        public int RouteId;
        public int ConnectedToStationId;
        public int ContinentId;
        public bool NewContinent;
        /// <summary>True when this discovery opened a new country of the atlas.</summary>
        public bool NewRegion;
        public double Cost;
    }

    /// <summary>
    /// Grows the network organically. A new city is found near a random existing city on an
    /// unlocked continent (never at a random spot on the map), must respect a minimum spacing,
    /// must sit on valid land, and is linked to the nearest suitable existing station.
    /// Every decision uses an RNG derived from (seed, discovery number), so a world's discovery
    /// sequence is reproducible from its seed yet unknowable in advance.
    /// </summary>
    public sealed class ExplorationSystem
    {
        private readonly GameData _data;
        private readonly WorldMap _world;
        private readonly TransportNetwork _network;
        private readonly CityFactory _cities;
        private readonly UpgradeSystem _upgrades;
        private readonly HashSet<int> _usedSites = new HashSet<int>();
        private readonly HashSet<int> _unlocked = new HashSet<int>();
        private readonly HashSet<int> _unlockedRegions = new HashSet<int> { 0 };

        public ExplorationSystem(GameData data, WorldMap world, TransportNetwork network, CityFactory cities, UpgradeSystem upgrades)
        {
            _data = data;
            _world = world;
            _network = network;
            _cities = cities;
            _upgrades = upgrades;
        }

        public IEnumerable<int> UnlockedContinents => _unlocked;
        public int UnlockedCount => _unlocked.Count;
        public bool IsUnlocked(int continentId) => _unlocked.Contains(continentId);
        public void MarkUnlocked(int continentId) => _unlocked.Add(continentId);
        public void MarkSiteUsed(int siteId) => _usedSites.Add(siteId);

        public IEnumerable<int> UnlockedRegions => _unlockedRegions;
        public int UnlockedRegionCount => _unlockedRegions.Count;
        public bool IsRegionUnlocked(int regionId) => _unlockedRegions.Contains(regionId);
        public void MarkRegionUnlocked(int regionId)
        {
            if (regionId >= 0 && regionId < _world.Regions.Count) _unlockedRegions.Add(regionId);
        }

        /// <summary>Whether a point lies in an opened country (the camera and mist follow this).</summary>
        public bool IsPointInUnlockedRegion(Vec2 p)
        {
            Region r = _world.RegionAt(p);
            return r != null && _unlockedRegions.Contains(r.Id);
        }

        private AtlasConfig Atlas => _data.Balance.atlas;

        private WorldConfig Cfg => _data.Balance.world;

        // ------------------------------------------------------------------ costs & status

        public double NextCityCost => Ceiling(Pricing.ExplorationCost(_data.Balance.exploration, _network.Stations.Count + 1), Pace.cityCeilingSeconds);

        /// <summary>
        /// Steady income per second the price ceilings are measured against (0 = no ceiling). Set by
        /// the simulation every step: a price never asks for more than a few minutes of earning.
        /// </summary>
        public double CeilingRate { get; set; }

        private MomentumConfig Pace => _data.Balance.momentum;

        /// <summary>
        /// Softens a price that would ask for more than the configured seconds of steady income:
        /// cap · (price / cap)^softness. A railway that earns well pays close to the cap (the next goal
        /// stays minutes away), one that skimped on upgrades still pays more, and more income always
        /// means a shorter wait, so improving the network keeps paying off.
        /// </summary>
        public double Ceiling(double price, float seconds)
        {
            if (CeilingRate <= 0 || seconds <= 0 || _network.Stations.Count < Pace.ceilingFromStations) return price;
            double cap = CeilingRate * seconds;
            if (cap <= 0 || cap >= price) return price;
            double soft = cap * Math.Pow(price / cap, Math.Max(0f, Math.Min(1f, Pace.ceilingSoftness)));
            return Math.Min(price, Pricing.RoundNicely(soft));
        }

        /// <summary>The price a city would have without the ceiling (for the "saved" readout).</summary>
        public double NextCityListPrice => Pricing.ExplorationCost(_data.Balance.exploration, _network.Stations.Count + 1);

        /// <summary>The next continent that can be opened, or -1 when all are open.</summary>
        public int NextLockedContinent
        {
            get
            {
                for (int i = 0; i < _world.Continents.Count; i++)
                    if (!_unlocked.Contains(i) && _unlockedRegions.Contains(_world.Continents[i].RegionId) && _world.Continents[i].SiteIds.Count > 0) return i;
                return -1;
            }
        }

        // ------------------------------------------------------------------ countries

        /// <summary>The next country that can be opened, or -1 when the whole atlas is open.</summary>
        public int NextLockedRegion
        {
            get
            {
                for (int i = 0; i < _world.Regions.Count; i++) if (!_unlockedRegions.Contains(i)) return i;
                return -1;
            }
        }

        public int StationsRequiredForRegion(int regionId)
        {
            int early = Math.Min(Math.Max(0, regionId - 1), Math.Max(0, Atlas.lateRegionFrom - 1));
            int late = Math.Max(0, regionId - Math.Max(1, Atlas.lateRegionFrom));
            return Atlas.stationsRequired + Atlas.stationsPerRegion * early + Atlas.lateStationsPerRegion * late;
        }

        /// <summary>A voyage abroad: a fixed, steeply rising price, but never less than a few city discoveries.</summary>
        public double RegionCost(int regionId)
        {
            int early = Math.Min(Math.Max(0, regionId - 1), Math.Max(0, Atlas.lateRegionFrom - 1));
            int late = Math.Max(0, regionId - Math.Max(1, Atlas.lateRegionFrom));
            double fixedPrice = Atlas.baseCost * Math.Pow(Atlas.costGrowth, early) * Math.Pow(Atlas.lateCostGrowth, late);
            return Ceiling(Pricing.RoundNicely(Math.Max(fixedPrice, NextCityCost * Atlas.cityCostFactor)), Pace.regionCeilingSeconds);
        }

        /// <summary>Every continent of every opened country has been reached.</summary>
        public bool AllOpenRegionsExplored
        {
            get
            {
                foreach (int r in _unlockedRegions)
                {
                    Region region = _world.Regions[r];
                    for (int c = region.FirstContinent; c < region.FirstContinent + region.ContinentCount; c++)
                        if (!_unlocked.Contains(c) && _world.Continents[c].SiteIds.Count > 0) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Opens a new country: founds a port city on its main continent (the one nearest its heart)
        /// and links it to the closest existing station with a long international sea route.
        /// </summary>
        public bool TryOpenRegion(int seed, int regionId, out DiscoveryResult result)
        {
            result = default;
            if (regionId <= 0 || regionId >= _world.Regions.Count || _unlockedRegions.Contains(regionId)) return false;
            Region region = _world.Regions[regionId];
            if (!region.Generated || region.ContinentCount == 0) return false;
            // Land at the continent nearest the country's heart that has room for a city.
            int continentId = -1;
            for (int c = region.FirstContinent; c < region.FirstContinent + region.ContinentCount && continentId < 0; c++)
                if (_world.Continents[c].SiteIds.Count > 0) continentId = c;
            if (continentId < 0) return false;
            _unlockedRegions.Add(regionId);
            if (!TryOpenContinent(seed, continentId, out result))
            {
                _unlockedRegions.Remove(regionId);
                return false;
            }
            result.NewRegion = true;
            return true;
        }

        public int StationsRequiredFor(int continentId)
        {
            Region region = _world.RegionOfContinent(continentId);
            if (region != null && region.Id > 0)
                return StationsRequiredForRegion(region.Id) + 10 * (continentId - region.FirstContinent);

            List<int> req = _data.Balance.exploration.continentStationRequirements;
            int index = Math.Max(0, continentId - 1);
            if (req.Count == 0) return 10 * continentId;
            if (index < req.Count) return req[index];
            int last = req[req.Count - 1];
            return last + (index - req.Count + 1) * 12;
        }

        public double ContinentCost(int continentId)
        {
            Region region = _world.RegionOfContinent(continentId);
            int regionId = region != null ? region.Id : 0;
            int local = region != null && regionId > 0 ? continentId - region.FirstContinent : continentId;
            double cost = NextCityCost * _data.Balance.exploration.continentCostMultiplier * (1.0 + 0.5 * Math.Max(0, local - 1));
            if (regionId > 0)
            {
                int early = Math.Min(regionId, Math.Max(0, Atlas.lateRegionFrom - 1));
                cost *= Math.Pow(Atlas.continentCostPerRegion, early) * Math.Pow(Atlas.lateContinentCostPerRegion, regionId - early);
            }
            return Ceiling(Pricing.RoundNicely(cost), Pace.continentCeilingSeconds);
        }

        public bool HasRemainingSites()
        {
            foreach (int c in _unlocked)
                foreach (int siteId in _world.Continents[c].SiteIds)
                    if (IsSiteFree(siteId)) return true;
            return false;
        }

        // ------------------------------------------------------------------ discovery

        public Station CreateStartingCity(int seed)
        {
            var rng = new Rng(MathUtil.Hash(seed, 0xD15C, 0));
            Continent start = _world.Continents[0];
            _unlocked.Add(0);
            // The first city sits near the heart of the starting continent.
            CitySite best = null;
            float bestScore = float.MaxValue;
            foreach (int siteId in start.SiteIds)
            {
                CitySite site = _world.Sites[siteId];
                float score = Vec2.Distance(site.Position, start.Center) * rng.Range(0.85f, 1.15f);
                if (site.Has(SiteFeature.Highland)) score *= 1.4f;
                if (score < bestScore) { bestScore = score; best = site; }
            }
            if (best == null) throw new InvalidOperationException("Starting continent has no city sites.");
            return CreateStation(best, rng, -1);
        }

        public bool TryDiscover(int seed, out DiscoveryResult result)
        {
            result = default;
            int index = _network.Stations.Count;
            var rng = new Rng(MathUtil.Hash(seed, 0xD15C, index));

            int continent = PickContinent(rng);
            if (continent < 0) return false;

            Station origin = PickOrigin(rng, continent);
            CitySite site = origin != null ? PickSiteNear(rng, origin, continent) : null;
            if (site == null) site = PickAnySite(rng, continent);
            if (site == null) return false;

            Station station = CreateStation(site, rng, origin != null ? origin.ThemeIndex : -1);
            Station target = FindConnectionTarget(station, continent);
            Route route = target != null ? Connect(station, target, false) : null;

            result = new DiscoveryResult
            {
                StationId = station.Id,
                RouteId = route != null ? route.Id : -1,
                ConnectedToStationId = target != null ? target.Id : -1,
                ContinentId = continent,
            };
            return true;
        }

        /// <summary>Opens a new continent: founds a port city there and links it across the sea.</summary>
        public bool TryOpenContinent(int seed, int continentId, out DiscoveryResult result)
        {
            result = default;
            if (continentId < 0 || continentId >= _world.Continents.Count || _unlocked.Contains(continentId)) return false;
            var rng = new Rng(MathUtil.Hash(seed, 0xC047, continentId));
            Continent cont = _world.Continents[continentId];

            // Find the (site, existing station) pair with the shortest sea crossing, preferring coastal sites.
            CitySite bestSite = null;
            Station bestStation = null;
            float bestScore = float.MaxValue;
            foreach (int siteId in cont.SiteIds)
            {
                CitySite site = _world.Sites[siteId];
                if (!IsSiteFree(siteId)) continue;
                float coastalFactor = site.Has(SiteFeature.Coastal) ? 1f : 1.35f;
                foreach (Station s in _network.Stations)
                {
                    float d = Vec2.Distance(site.Position, s.Position) * coastalFactor * rng.Range(0.95f, 1.05f);
                    if (d < bestScore) { bestScore = d; bestSite = site; bestStation = s; }
                }
            }
            if (bestSite == null || bestStation == null) return false;

            _unlocked.Add(continentId);
            Station station = CreateStation(bestSite, rng, -1);
            Route route = Connect(station, bestStation, true);
            result = new DiscoveryResult
            {
                StationId = station.Id,
                RouteId = route.Id,
                ConnectedToStationId = bestStation.Id,
                ContinentId = continentId,
                NewContinent = true,
            };
            return true;
        }

        private int PickContinent(Rng rng)
        {
            var ids = new List<int>();
            var weights = new List<float>();
            foreach (int c in _unlocked)
            {
                int free = 0, owned = 0;
                foreach (int siteId in _world.Continents[c].SiteIds) if (IsSiteFree(siteId)) free++;
                foreach (Station s in _network.Stations) if (s.ContinentId == c) owned++;
                if (free == 0) continue;
                ids.Add(c);
                // Younger, emptier continents attract more exploration.
                weights.Add(MathUtil.Sqrt(free) / (1f + owned * 0.08f));
            }
            int pick = rng.WeightedIndex(weights);
            return pick >= 0 ? ids[pick] : -1;
        }

        private Station PickOrigin(Rng rng, int continent)
        {
            var candidates = new List<Station>();
            var weights = new List<float>();
            foreach (Station s in _network.Stations)
            {
                if (s.ContinentId != continent) continue;
                candidates.Add(s);
                // Prefer stations with few links so the network branches like a real one.
                weights.Add(1f / (1f + s.RouteIds.Count * 0.7f));
            }
            int pick = rng.WeightedIndex(weights);
            return pick >= 0 ? candidates[pick] : null;
        }

        private CitySite PickSiteNear(Rng rng, Station origin, int continent)
        {
            float rMin = Cfg.expansionRadiusMin, rMax = Cfg.expansionRadiusMax;
            var candidates = new List<CitySite>();
            var weights = new List<float>();
            for (int growth = 0; growth < 6; growth++)
            {
                candidates.Clear();
                weights.Clear();
                foreach (int siteId in _world.Continents[continent].SiteIds)
                {
                    if (!IsSiteFree(siteId)) continue;
                    CitySite site = _world.Sites[siteId];
                    float d = Vec2.Distance(site.Position, origin.Position);
                    if (d < rMin || d > rMax) continue;
                    if (!RespectsSpacing(site.Position)) continue;
                    candidates.Add(site);
                    weights.Add(SiteAppeal(site));
                }
                if (candidates.Count > 0) break;
                rMax *= 1.4f;
                rMin *= 0.85f;
            }
            int pick = rng.WeightedIndex(weights);
            return pick >= 0 ? candidates[pick] : null;
        }

        private CitySite PickAnySite(Rng rng, int continent)
        {
            CitySite best = null;
            float bestScore = float.MaxValue;
            foreach (int siteId in _world.Continents[continent].SiteIds)
            {
                if (!IsSiteFree(siteId)) continue;
                CitySite site = _world.Sites[siteId];
                float nearest = float.MaxValue;
                foreach (Station s in _network.Stations)
                    if (s.ContinentId == continent) nearest = Math.Min(nearest, Vec2.Distance(s.Position, site.Position));
                if (nearest == float.MaxValue) nearest = 0f;
                float score = nearest * rng.Range(0.9f, 1.1f);
                if (score < bestScore) { bestScore = score; best = site; }
            }
            return best;
        }

        private static float SiteAppeal(CitySite site)
        {
            float w = 1f;
            if (site.Has(SiteFeature.River)) w *= 1.4f;
            if (site.Has(SiteFeature.Coastal)) w *= 1.25f;
            if (site.Has(SiteFeature.Highland)) w *= 0.7f;
            if (site.Has(SiteFeature.Desert)) w *= 0.75f;
            return w;
        }

        private bool IsSiteFree(int siteId) => !_usedSites.Contains(siteId);

        private bool RespectsSpacing(Vec2 p)
        {
            float min = Cfg.minCityDistance;
            foreach (Station s in _network.Stations)
                if (Vec2.Distance(s.Position, p) < min) return false;
            return true;
        }

        private Station CreateStation(CitySite site, Rng rng, int originTheme)
        {
            int discoveryIndex = _network.Stations.Count;
            int themeIndex = _cities.RollTheme(rng, site, discoveryIndex, _network.Stations, originTheme);
            ThemeDefinition theme = _data.Themes[themeIndex];
            string name = _cities.RollName(rng);
            _cities.MarkUsed(name);
            float population = _cities.RollPopulation(rng, theme);
            var station = new Station
            {
                SiteId = site.Id,
                ContinentId = site.ContinentId,
                Position = site.Position,
                Name = name,
                ThemeIndex = themeIndex,
                BasePopulation = population,
                Population = population,
                DiscoveryIndex = discoveryIndex,
                Features = site.Features,
                UpgradeLevels = _upgrades.CreateStationLevels(),
                Description = _cities.RollDescription(rng, theme, site, name, _world.Continents[site.ContinentId].Name),
            };
            _usedSites.Add(site.Id);
            return _network.AddStation(station);
        }

        /// <summary>
        /// Nearest station on the same continent whose straight-line connection does not require
        /// an unreasonable water crossing. Falls back to the plain nearest station.
        /// </summary>
        private Station FindConnectionTarget(Station station, int continent)
        {
            var sorted = new List<Station>();
            foreach (Station s in _network.Stations)
                if (s.Id != station.Id && s.ContinentId == continent) sorted.Add(s);
            if (sorted.Count == 0) return null;
            sorted.Sort((a, b) => Vec2.SqrDistance(a.Position, station.Position).CompareTo(Vec2.SqrDistance(b.Position, station.Position)));
            int checks = Math.Min(4, sorted.Count);
            for (int i = 0; i < checks; i++)
            {
                _world.WaterAlong(station.Position, sorted[i].Position, out float longestRun);
                if (longestRun <= Cfg.maxWaterCrossing) return sorted[i];
            }
            return sorted[0];
        }

        public Route Connect(Station a, Station b, bool overseas)
        {
            var route = new Route { A = a.Id, B = b.Id, Overseas = overseas };
            route.SetPath(RouteGeometry.Build(_world, a.Position, b.Position, overseas, MathUtil.Hash(_world.Seed, Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id))));
            return _network.AddRoute(route);
        }

        /// <summary>Recreates a saved station exactly (used by the loader).</summary>
        public Station RestoreStation(SavedStation saved)
        {
            CitySite site = _world.Sites[saved.site];
            int themeIndex = Math.Max(0, _data.ThemeIndex(saved.theme));
            var station = new Station
            {
                SiteId = site.Id,
                ContinentId = site.ContinentId,
                Position = site.Position,
                Name = saved.name,
                ThemeIndex = themeIndex,
                BasePopulation = saved.basePopulation,
                Population = saved.population,
                DiscoveryIndex = saved.discoveryIndex,
                Features = site.Features,
                UpgradeLevels = _upgrades.CreateStationLevels(),
                Description = saved.description,
                RevenueTotal = saved.revenue,
                PassengersDelivered = saved.delivered,
                PassengersDeparted = saved.departed,
            };
            if (saved.upgrades != null)
                foreach (KeyValuePair<string, int> kv in saved.upgrades)
                {
                    int u = _data.UpgradeIndex(kv.Key);
                    if (u >= 0) station.UpgradeLevels[u] = Math.Min(kv.Value, _data.Upgrades[u].LevelCap);
                }
            _usedSites.Add(site.Id);
            _cities.MarkUsed(saved.name);
            return _network.AddStation(station);
        }
    }
}
