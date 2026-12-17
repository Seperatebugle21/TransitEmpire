using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>The atlas of countries, and above all: existing saves must not change.</summary>
    public static class AtlasTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Home country is bit-identical to the classic world", HomeIdentical));
            t.Add(("Old saves load with identical stations and lines", OldSaveCompatible));
            t.Add(("Atlas is 10x larger with unique, consistent ids", AtlasShape));
            t.Add(("Countries open only after serious progress", CountriesOpen));
        }

        private static void HomeIdentical()
        {
            GameData d = TestData.Load();
            foreach (int seed in new[] { 1234, 98765, 424242 })
            {
                WorldMap classic = WorldGenerator.Generate(seed, d.Balance.world, d.Balance.continentNames);
                var sw = Stopwatch.StartNew();
                WorldMap atlas = AtlasGenerator.Generate(seed, d.Balance.world, d.Balance.atlas, d.Balance.continentNames);
                if (seed == 1234) Console.WriteLine($"        atlas generated in {sw.ElapsedMilliseconds} ms ({atlas.Regions.Count} countries, {atlas.Sites.Count} sites)");

                Assert.True(atlas.Sites.Count > classic.Sites.Count, "Atlas adds sites");
                for (int i = 0; i < classic.Sites.Count; i++)
                {
                    CitySite a = classic.Sites[i], b = atlas.Sites[i];
                    Assert.True(a.Position.x == b.Position.x && a.Position.y == b.Position.y, $"Site {i} position unchanged");
                    Assert.Equal(a.ContinentId, b.ContinentId, $"Site {i} continent unchanged");
                    Assert.Equal(a.Features, b.Features, $"Site {i} features unchanged");
                    Assert.Equal(a.Biome, b.Biome, $"Site {i} biome unchanged");
                }
                for (int c = 0; c < classic.Continents.Count; c++)
                {
                    Assert.Equal(classic.Continents[c].Name, atlas.Continents[c].Name, "Home continent names unchanged");
                    Assert.True(classic.Continents[c].SiteIds.SequenceEqual(atlas.Continents[c].SiteIds), "Home continent sites unchanged");
                    Assert.Equal(0, atlas.Continents[c].RegionId, "Home continents belong to the home country");
                }

                // Terrain sampling inside the home country (away from its border) is bit-identical.
                var rng = new Rng(seed);
                float margin = classic.CellSize * 3f;
                for (int k = 0; k < 4000; k++)
                {
                    var p = new Vec2(rng.Range(margin, classic.Width - margin), rng.Range(margin, classic.Height - margin));
                    Assert.True(classic.SampleElevation(p) == atlas.SampleElevation(p), "Elevation identical");
                    Assert.True(classic.SampleMoisture(p) == atlas.SampleMoisture(p), "Moisture identical");
                    Assert.Equal(classic.ContinentAt(p), atlas.ContinentAt(p), "Continent lookup identical");
                    Assert.Equal(classic.IsLand(p), atlas.IsLand(p), "Land check identical");
                }

                // Lines between home cities regenerate point for point.
                for (int k = 0; k < 40; k++)
                {
                    int i = rng.Range(0, classic.Sites.Count), j = rng.Range(0, classic.Sites.Count);
                    if (i == j) continue;
                    bool overseas = k % 5 == 0;
                    int h = MathUtil.Hash(seed, Math.Min(i, j), Math.Max(i, j));
                    List<Vec2> pa = RouteGeometry.Build(classic, classic.Sites[i].Position, classic.Sites[j].Position, overseas, h);
                    List<Vec2> pb = RouteGeometry.Build(atlas, atlas.Sites[i].Position, atlas.Sites[j].Position, overseas, h);
                    Assert.Equal(pa.Count, pb.Count, "Route point count identical");
                    for (int q = 0; q < pa.Count; q++)
                        Assert.True(pa[q].x == pb[q].x && pa[q].y == pb[q].y, "Route geometry identical");
                }
            }
        }

        private static void OldSaveCompatible()
        {
            GameData d = TestData.Load();
            const int seed = 5150;
            var sim = GameSimulation.NewGame(d, seed, Now);
            for (int i = 1; i < 30; i++)
            {
                sim.GrantMoney(sim.NextExplorationCost);
                sim.TryExplore(out _);
                if (sim.NextContinent >= 0 && sim.ContinentRequirementMet(sim.NextContinent))
                {
                    sim.GrantMoney(sim.Exploration.ContinentCost(sim.NextContinent));
                    sim.TryOpenContinent(sim.NextContinent, out _);
                }
            }
            sim.GrantMoney(1e7);
            sim.TryPurchaseUpgrade("waiting_hall", 2);

            // Strip the atlas field: this is exactly what a save from the previous version looks like.
            string json = SaveSerializer.Serialize(sim.CreateSave(Now));
            int at = json.IndexOf("\"unlockedRegions\"", StringComparison.Ordinal);
            Assert.True(at > 0, "New saves store the opened countries");
            int end = json.IndexOf(']', at);
            string oldJson = json.Remove(at, end - at + 1);
            oldJson = oldJson.Replace(",,", ",").Replace("{,", "{").Replace(",}", "}");
            Assert.True(!oldJson.Contains("unlockedRegions"), "Old-format save prepared");

            SaveData old = SaveSerializer.Deserialize(oldJson);
            var loaded = GameSimulation.Load(d, old, Now, out _);
            WorldMap classic = WorldGenerator.Generate(seed, d.Balance.world, d.Balance.continentNames);

            Assert.Equal(sim.Network.Stations.Count, loaded.Network.Stations.Count, "All stations kept");
            Assert.Equal(sim.Network.Routes.Count, loaded.Network.Routes.Count, "All lines kept");
            Assert.Equal(sim.Money, loaded.Money, "Money kept");
            foreach (Station s in loaded.Network.Stations)
            {
                Vec2 expected = classic.Sites[s.SiteId].Position;
                Assert.True(s.Position.x == expected.x && s.Position.y == expected.y, $"{s.Name} stays exactly where it was");
                Assert.Equal(0, loaded.World.Continents[s.ContinentId].RegionId, "Old stations are all in the home country");
            }
            foreach (Route r in loaded.Network.Routes)
            {
                Station a = loaded.Network.Stations[r.A], b = loaded.Network.Stations[r.B];
                List<Vec2> classicPath = RouteGeometry.Build(classic, classic.Sites[a.SiteId].Position, classic.Sites[b.SiteId].Position,
                    r.Overseas, MathUtil.Hash(seed, Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id)));
                var classicRoute = new Route();
                classicRoute.SetPath(classicPath);
                Assert.True(classicRoute.Length == r.Length, "Line lengths identical to the previous version");
            }
            Assert.True(loaded.Exploration.IsRegionUnlocked(0) && loaded.Exploration.UnlockedRegionCount == 1, "Old saves start with the home country only");
            for (int i = 0; i < sim.Network.Stations.Count; i++)
                Assert.True(sim.Network.Stations[i].UpgradeLevels.SequenceEqual(loaded.Network.Stations[i].UpgradeLevels), "Upgrades kept");
            Assert.Equal(sim.Upgrades.GetCost(d.Upgrades[d.UpgradeIndex("waiting_hall")], sim.Network.Stations[2]),
                loaded.Upgrades.GetCost(d.Upgrades[d.UpgradeIndex("waiting_hall")], loaded.Network.Stations[2]), "Home prices unchanged");
        }

        private static void AtlasShape()
        {
            GameData d = TestData.Load();
            WorldMap classic = WorldGenerator.Generate(77, d.Balance.world, d.Balance.continentNames);
            WorldMap atlas = AtlasGenerator.Generate(77, d.Balance.world, d.Balance.atlas, d.Balance.continentNames);
            float ratio = atlas.Width * atlas.Height / (classic.Width * classic.Height);
            Assert.True(ratio >= 10f, $"Atlas must be at least 10x the classic map (is {ratio:0.0}x)");
            Assert.True(atlas.Regions.Count >= 10, "At least ten countries");
            Assert.True(atlas.Continents.Count < 255, "Continent ids fit the grid");
            var names = new HashSet<string>();
            for (int i = 0; i < atlas.Sites.Count; i++)
            {
                Assert.Equal(i, atlas.Sites[i].Id, "Site ids are indices");
                Assert.True(atlas.InBounds(atlas.Sites[i].Position), "Sites inside the atlas");
                Assert.True(atlas.IsLand(atlas.Sites[i].Position), "Sites on land");
                Region r = atlas.RegionAt(atlas.Sites[i].Position);
                Assert.True(r != null && r.OwnsContinent(atlas.Sites[i].ContinentId), "A site lies in the country of its continent");
            }
            foreach (Continent c in atlas.Continents)
            {
                Assert.True(names.Add(c.Name), $"Continent name {c.Name} is unique");
                Assert.Equal(c.Id, atlas.ContinentAt(atlas.Sites[c.SiteIds[0]].Position), "Grid continent ids match");
            }
            var regionNames = new HashSet<string>();
            for (int i = 0; i < atlas.Regions.Count; i++)
            {
                Region r = atlas.Regions[i];
                Assert.Equal(i, r.Id, "Region ids are indices");
                Assert.True(regionNames.Add(r.Name), "Country names are unique");
                Assert.True(r.SiteCount > 20 && r.ContinentCount >= 3, $"Country {r.Name} has land and sites");
                if (i > 0) Assert.True(r.Wealth > atlas.Regions[i - 1].Wealth, "Countries further out are wealthier");
            }
            Assert.Equal(1f, atlas.Regions[0].Wealth, "Home wealth is neutral");
        }

        private static void CountriesOpen()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 2468, Now);
            Assert.Equal(1, sim.NextRegion, "Country 1 is next");
            sim.GrantMoney(sim.RegionCost(1) * 2);
            Assert.True(!sim.TryOpenRegion(1, out _), "A new country cannot open early");
            int guard = 0;
            while (!sim.RegionRequirementMet(1) && guard++ < 400)
            {
                int next = sim.NextContinent;
                if (next >= 0 && sim.ContinentRequirementMet(next))
                {
                    sim.GrantMoney(sim.Exploration.ContinentCost(next));
                    sim.TryOpenContinent(next, out _);
                    continue;
                }
                sim.GrantMoney(sim.NextExplorationCost);
                if (!sim.TryExplore(out _)) break;
            }
            Assert.True(sim.RegionRequirementMet(1), "Requirement is reachable by playing");
            Assert.True(sim.Network.Stations.Count >= d.Balance.atlas.stationsRequired, "Needs serious progress");
            Assert.Equal(-1, sim.NextContinent, "All home continents reached before going abroad");
            UpgradeDefinition metro = d.Upgrades[d.UpgradeIndex("metro_interchange")];
            UpgradeDefinition posters = d.Upgrades[d.UpgradeIndex("city_marketing")];
            Assert.True(!sim.UpgradeUnlocked(metro), "Late-game upgrades wait for a foreign country");
            int postersMax = sim.Upgrades.MaxLevel(posters);
            Assert.Equal(posters.maxLevel, postersMax, "Classic level cap at home");
            int lateResearch = d.ResearchIndex("customs_union");
            Assert.True(!sim.Research.RegionsMet(lateResearch), "Late research waits for a foreign country");
            sim.GrantMoney(sim.RegionCost(1));
            Assert.True(sim.TryOpenRegion(1, out DiscoveryResult res), "Country opens");
            Assert.True(sim.UpgradeUnlocked(metro), "A foreign country unlocks new upgrades");
            Assert.Equal(postersMax + posters.extraLevelsPerRegion, sim.Upgrades.MaxLevel(posters), "Each country adds upgrade levels");
            Assert.True(sim.Research.RegionsMet(lateResearch), "Late research opens up");
            Assert.True(res.NewRegion && res.NewContinent, "Result marks the new country");
            Station port = sim.Network.Stations[res.StationId];
            Assert.Equal(1, sim.World.Continents[port.ContinentId].RegionId, "Port city founded abroad");
            Assert.True(sim.Network.Routes[res.RouteId].Overseas, "International sea route");
            Assert.True(sim.World.Regions[1].Contains(port.Position), "Port lies inside the new country");
            Assert.True(sim.Exploration.IsPointInUnlockedRegion(port.Position), "The mist lifts over the new country");
            int nc = sim.NextContinent;
            Assert.True(nc >= 0 && sim.World.Continents[nc].RegionId == 1, "Next continent is in the new country");
            Assert.True(sim.RegionCost(2) > sim.RegionCost(1), "Each country costs more");

            var homeStation = sim.Network.Stations[1];
            UpgradeDefinition hall = d.Upgrades[d.UpgradeIndex("waiting_hall")];
            double homeCost = sim.Upgrades.GetCost(hall, homeStation) / d.Themes[homeStation.ThemeIndex].upgradeCostMultiplier;
            double abroadCost = sim.Upgrades.GetCost(hall, port) / d.Themes[port.ThemeIndex].upgradeCostMultiplier;
            Assert.True(abroadCost > homeCost * 1.3, "Upgrades abroad are pricier");

            for (int i = 0; i < 10; i++)
            {
                sim.GrantMoney(sim.NextExplorationCost);
                sim.TryExplore(out _);
            }
            Assert.True(sim.Network.Stations.Count(s => sim.World.Continents[s.ContinentId].RegionId == 1) > 1, "Exploration spreads abroad");

            var loaded = GameSimulation.Load(d, SaveSerializer.Deserialize(SaveSerializer.Serialize(sim.CreateSave(Now))), Now, out _);
            Assert.True(loaded.Exploration.IsRegionUnlocked(1), "Opened countries persist");
            Assert.Equal(sim.NextContinent, loaded.NextContinent, "Progress abroad persists");
        }
    }
}
