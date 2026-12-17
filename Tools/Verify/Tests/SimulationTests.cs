using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    public static class SimulationTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Data files load with expected content", DataLoads));
            t.Add(("Exploration costs follow the specified curve", ExplorationCurve));
            t.Add(("World generation is deterministic per seed", WorldDeterministic));
            t.Add(("Worlds are valid across many seeds", WorldsValid));
            t.Add(("Discoveries grow an organic, valid network", DiscoveryNetwork));
            t.Add(("Continents unlock with overseas links", ContinentUnlock));
            t.Add(("Passengers travel and pay only on arrival", PassengersPayOnArrival));
            t.Add(("Transfers route passengers across several hops", Transfers));
            t.Add(("Upgrades change gameplay values", UpgradesApply));
            t.Add(("Events trigger, apply and expire", EventsWork));
            t.Add(("Save/load round-trips the full state", SaveRoundTrip));
            t.Add(("Offline earnings are granted and capped", OfflineEarnings));
            t.Add(("Hundreds of discoveries stay playable", HundredsOfDiscoveries));
            t.Add(("Large network ticks within the frame budget", Performance));
        }

        private static void DataLoads()
        {
            GameData d = TestData.Load();
            Assert.True(d.CityNames.Count >= 300, $"Expected ≥300 city names, got {d.CityNames.Count}");
            Assert.True(d.Themes.Count >= 7, "Expected at least 7 themes");
            Assert.True(d.Events.Count >= 7, "Expected at least 7 events");
            Assert.True(d.Upgrades.Count >= 12, "Expected at least 12 upgrades");
            Assert.True(d.VipTypeIndex >= 0, "VIP passenger type missing");
            foreach (ThemeDefinition theme in d.Themes)
            {
                Assert.True(theme.descriptions.Count > 0, $"Theme {theme.id} has no descriptions");
                Assert.True(theme.passengerWeights.Count > 0, $"Theme {theme.id} has no passenger weights");
            }
        }

        private static void ExplorationCurve()
        {
            ExplorationConfig cfg = TestData.Load().Balance.exploration;
            Assert.Equal(5000d, Pricing.ExplorationCost(cfg, 2), "City 2 cost");
            Assert.Equal(15000d, Pricing.ExplorationCost(cfg, 3), "City 3 cost");
            double c4 = Pricing.ExplorationCost(cfg, 4), c5 = Pricing.ExplorationCost(cfg, 5);
            Assert.True(c4 >= 35000 && c4 <= 45000, $"City 4 cost {c4} should be ~40k");
            Assert.True(c5 >= 80000 && c5 <= 110000, $"City 5 cost {c5} should be ~100k");
            double prev = 0;
            for (int n = 2; n < 400; n++)
            {
                double c = Pricing.ExplorationCost(cfg, n);
                Assert.True(c > prev && !double.IsInfinity(c), $"Cost must grow monotonically (city {n})");
                prev = c;
            }
        }

        private static void WorldDeterministic()
        {
            GameData d = TestData.Load();
            WorldMap a = WorldGenerator.Generate(1234, d.Balance.world, d.Balance.continentNames);
            WorldMap b = WorldGenerator.Generate(1234, d.Balance.world, d.Balance.continentNames);
            WorldMap c = WorldGenerator.Generate(98765, d.Balance.world, d.Balance.continentNames);
            Assert.Equal(a.Sites.Count, b.Sites.Count, "Same seed, same site count");
            for (int i = 0; i < a.Elevation.Length; i++)
                Assert.True(a.Elevation[i] == b.Elevation[i], "Same seed must give identical terrain");
            for (int i = 0; i < a.Sites.Count; i++)
                Assert.True(a.Sites[i].Position.Equals(b.Sites[i].Position), "Same seed must give identical sites");
            int differences = 0;
            for (int i = 0; i < a.Elevation.Length; i++) if ((a.Elevation[i] > 0) != (c.Elevation[i] > 0)) differences++;
            Assert.True(differences > a.Elevation.Length / 10, "Different seeds should produce different worlds");
        }

        private static void WorldsValid()
        {
            GameData d = TestData.Load();
            var sw = Stopwatch.StartNew();
            for (int seed = 1; seed <= 40; seed++)
            {
                WorldMap w = WorldGenerator.Generate(seed * 7919, d.Balance.world, d.Balance.continentNames);
                Assert.Equal(d.Balance.world.continentCount, w.Continents.Count, $"Seed {seed}: continent count");
                Assert.True(w.Continents[0].SiteIds.Count >= 45, $"Seed {seed}: starting continent has only {w.Continents[0].SiteIds.Count} sites");
                foreach (Continent c in w.Continents)
                    Assert.True(c.SiteIds.Count >= 20, $"Seed {seed}: continent {c.Name} has only {c.SiteIds.Count} sites");
                foreach (CitySite s in w.Sites)
                    Assert.True(w.IsLand(s.Position) && w.ContinentAt(s.Position) == s.ContinentId, $"Seed {seed}: site {s.Id} not on its continent");
                Assert.True(w.Rivers.Count >= 6, $"Seed {seed}: too few rivers ({w.Rivers.Count})");
                var names = new HashSet<string>(w.Continents.Select(c => c.Name));
                Assert.Equal(w.Continents.Count, names.Count, "Continent names must be unique");
            }
            Console.WriteLine($"        40 worlds generated, {sw.ElapsedMilliseconds / 40} ms per world");
        }

        private static void DiscoveryNetwork()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 4242, Now);
            Assert.Equal(1, sim.Network.Stations.Count, "New game starts with one station");
            Station first = sim.Network.Stations[0];
            Continent start = sim.World.Continents[0];
            float maxSpan = Math.Max(start.MaxX - start.MinX, start.MaxY - start.MinY);
            Assert.True(Vec2.Distance(first.Position, start.Center) < maxSpan * 0.4f, "First city should be near the centre of the start continent");
            Assert.True(sim.CanExplore() == ExploreBlocker.None, "Starting money must cover the first exploration");

            for (int i = 0; i < 40; i++)
            {
                sim.GrantMoney(sim.NextExplorationCost);
                Assert.True(sim.TryExplore(out DiscoveryResult r), $"Discovery {i} failed");
                Station s = sim.Network.Stations[r.StationId];
                Assert.True(r.RouteId >= 0, "Every new city must be connected");
                Route route = sim.Network.Routes[r.RouteId];
                Assert.True(route.A == s.Id || route.B == s.Id, "Route must touch the new station");
                Assert.True(sim.World.IsLand(s.Position), "City must be on land");
                Assert.True(!string.IsNullOrEmpty(s.Description) && !s.Description.Contains("{"), "Description must be filled in");
                foreach (Station other in sim.Network.Stations)
                    if (other.Id != s.Id)
                        Assert.True(Vec2.Distance(other.Position, s.Position) >= d.Balance.world.minCityDistance * 0.999f, "Minimum city spacing violated");
            }
            var names = sim.Network.Stations.Select(s => s.Name).ToList();
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count(), "City names must be unique");
            for (int a = 0; a < sim.Network.Stations.Count; a++)
                Assert.True(sim.Network.PathDistance(0, a) >= 0, "Network must stay connected");
            var themes = sim.Network.Stations.Select(s => s.ThemeIndex).Distinct().Count();
            Assert.True(themes >= 5, $"Expected a variety of themes, got {themes}");
            int capitals = sim.Network.Stations.Count(s => d.Themes[s.ThemeIndex].id == "capital");
            Assert.True(capitals <= 1, "At most one capital per continent");
            foreach (Station s in sim.Network.Stations)
            {
                ThemeDefinition theme = d.Themes[s.ThemeIndex];
                if (theme.id == "coastal") Assert.True(s.Features.HasFlag(SiteFeature.Coastal), "Coastal cities must be on the coast");
            }
        }

        private static void ContinentUnlock()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 777, Now);
            int next = sim.NextContinent;
            Assert.Equal(1, next, "Second continent should be next");
            Assert.True(!sim.TryOpenContinent(next, out _), "Cannot open a continent before reaching the station requirement");
            while (!sim.ContinentRequirementMet(next))
            {
                sim.GrantMoney(sim.NextExplorationCost);
                sim.TryExplore(out _);
            }
            sim.GrantMoney(sim.Exploration.ContinentCost(next));
            Assert.True(sim.TryOpenContinent(next, out DiscoveryResult r), "Opening the continent should succeed");
            Assert.True(r.NewContinent && sim.Network.Routes[r.RouteId].Overseas, "First city must arrive with an overseas link");
            Assert.Equal(next, sim.Network.Stations[r.StationId].ContinentId, "New city on the new continent");
            for (int i = 0; i < 12; i++)
            {
                sim.GrantMoney(sim.NextExplorationCost);
                Assert.True(sim.TryExplore(out _), "Exploration continues after unlocking");
            }
            Assert.True(sim.Network.Stations.Count(s => s.ContinentId == next) > 1, "Exploration should also expand on the new continent");
        }

        private static GameSimulation SmallNetwork(int seed, int cities)
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, seed, Now);
            for (int i = 1; i < cities; i++)
            {
                sim.GrantMoney(sim.NextExplorationCost);
                sim.TryExplore(out _);
            }
            return sim;
        }

        private static void PassengersPayOnArrival()
        {
            var sim = SmallNetwork(31337, 2);
            double start = sim.Money;
            double arrivals = 0;
            int delivered = 0;
            sim.TrainArrived += a => { arrivals += a.Revenue + a.FreightRevenue; delivered += a.Delivered; };
            // Rewards from milestones and contracts are not fares: count them separately.
            double rewards = 0;
            sim.AchievementUnlocked += ach => rewards += ach.reward;
            sim.ContractCompleted += c => rewards += c.Reward;
            sim.FastForward(5f);
            Assert.Equal(start + rewards, sim.Money, "No fares before any train completes a journey");
            sim.FastForward(240f);
            Assert.True(delivered > 50, $"Passengers should be delivered (got {delivered})");
            Assert.True(Math.Abs((sim.Money - start) - arrivals - rewards) < 0.01, "All income comes from completed journeys (plus rewards)");
            double perPassenger = arrivals / delivered;
            float km = sim.Network.Routes[0].Length;
            Console.WriteLine($"        route {km:0} km, {delivered} delivered, avg fare €{perPassenger:0.0}, income €{sim.Income.PerSecond:0.0}/s");
            Assert.True(perPassenger > 10 && perPassenger < 120, $"Average fare looks wrong: {perPassenger}");
        }

        private static void Transfers()
        {
            var sim = SmallNetwork(2024, 8);
            int transferred = 0;
            sim.TrainArrived += a => transferred += a.Transferred;
            sim.FastForward(400f);
            Assert.True(transferred > 0, "Multi-hop passengers should transfer between trains");
            long lost = sim.Passengers.Lost;
            Console.WriteLine($"        8 cities: {sim.Trains.Delivered} delivered, {transferred} transfers, {lost} gave up");
        }

        private static void UpgradesApply()
        {
            var sim = SmallNetwork(99, 3);
            GameData d = sim.Data;
            Station s = sim.Network.Stations[0];
            Route route = sim.Network.Routes[0];
            float speed = sim.Trains.CruiseSpeed(route);
            int trains = sim.Network.Routes.Sum(r => r.TrainIds.Count);
            int capacity = sim.Trains.Capacity;
            int platforms = sim.Trains.Platforms(s);
            float demand = sim.Passengers.SpawnRate(s);

            sim.GrantMoney(1e7);
            Assert.True(sim.TryPurchaseUpgrade("traction_motors", -1), "Buy traction motors");
            Assert.True(sim.TryPurchaseUpgrade("extra_carriages", -1), "Buy carriages");
            Assert.True(sim.TryPurchaseUpgrade("additional_trains", -1), "Buy additional trains");
            Assert.True(sim.TryPurchaseUpgrade("extra_platform", s.Id), "Buy platform");
            Assert.True(sim.TryPurchaseUpgrade("city_marketing", s.Id), "Buy marketing");

            Assert.True(sim.Trains.CruiseSpeed(route) > speed * 1.1f, "Speed upgrade must raise cruise speed");
            Assert.True(sim.Trains.Capacity == capacity + 12, "Carriages add 12 seats");
            Assert.True(sim.Network.Routes.Sum(r => r.TrainIds.Count) == trains * 2, "Each route gets one more train");
            Assert.Equal(platforms + 1, sim.Trains.Platforms(s), "Platform upgrade adds a platform");
            Assert.True(sim.Passengers.SpawnRate(s) > demand * 1.1f, "Marketing raises demand");

            double before = sim.Upgrades.GetCost(d.Upgrade("traction_motors"), null);
            sim.TryPurchaseUpgrade("traction_motors", -1);
            Assert.True(sim.Upgrades.GetCost(d.Upgrade("traction_motors"), null) > before, "Costs rise with level");
            Assert.True(!sim.TryPurchaseUpgrade("extra_platform", -1), "Station upgrade needs a station");
        }

        private static void EventsWork()
        {
            var sim = SmallNetwork(5150, 6);
            var started = new List<string>();
            sim.Events.Started += e => started.Add(e.Definition.id);
            sim.FastForward(1500f);
            Assert.True(started.Count >= 6, $"Expected several events over 25 minutes, got {started.Count}");
            for (int i = 1; i < started.Count; i++)
                Assert.True(started[i] != started[i - 1], "The same event should not repeat back to back");
            Console.WriteLine("        events: " + string.Join(", ", started));

            // Direct effect check: rush hour raises demand network-wide.
            Station s = sim.Network.Stations[0];
            while (sim.Events.Active.Count > 0) sim.FastForward(5f);
            float baseRate = sim.Passengers.SpawnRate(s);
            int rush = sim.Data.EventIndex("rush_hour");
            var rng = new Rng(1);
            sim.Events.Start(rush, sim.Network, rng, 30f);
            float boosted = sim.Passengers.SpawnRate(s);
            Assert.True(boosted > baseRate * 1.5f, "Rush hour must raise demand");
            sim.FastForward(31f);
            Assert.True(sim.Events.Active.All(e => e.Definition.id != "rush_hour"), "Events must expire");
        }

        private static void SaveRoundTrip()
        {
            var sim = SmallNetwork(8080, 9);
            sim.GrantMoney(1e6);
            sim.TryPurchaseUpgrade("extra_carriages", -1);
            sim.TryPurchaseUpgrade("waiting_hall", 3);
            sim.FastForward(120f);
            SaveData save = sim.CreateSave(Now);
            string json = SaveSerializer.Serialize(save);
            SaveData parsed = SaveSerializer.Deserialize(json);
            var loaded = GameSimulation.Load(sim.Data, parsed, Now, out OfflineReport offline);

            Assert.Equal(0d, offline.Earnings, "No offline earnings for an immediate reload");
            Assert.Equal(sim.Money, loaded.Money, "Money restored");
            Assert.Equal(sim.Network.Stations.Count, loaded.Network.Stations.Count, "Stations restored");
            Assert.Equal(sim.Network.Routes.Count, loaded.Network.Routes.Count, "Routes restored");
            for (int i = 0; i < sim.Network.Stations.Count; i++)
            {
                Station a = sim.Network.Stations[i], b = loaded.Network.Stations[i];
                Assert.Equal(a.Name, b.Name, "Name restored");
                Assert.Equal(a.ThemeIndex, b.ThemeIndex, "Theme restored");
                Assert.True(a.Position.Equals(b.Position), "Position restored");
                Assert.Equal(a.Description, b.Description, "Description restored");
                Assert.True(a.UpgradeLevels.SequenceEqual(b.UpgradeLevels), "Station upgrades restored");
            }
            for (int i = 0; i < sim.Network.Routes.Count; i++)
                Assert.True(Math.Abs(sim.Network.Routes[i].Length - loaded.Network.Routes[i].Length) < 0.01f, "Route geometry regenerates identically");
            Assert.Equal(sim.Trains.Capacity, loaded.Trains.Capacity, "Fleet upgrades restored");
            Assert.Equal(sim.NextExplorationCost, loaded.NextExplorationCost, "Exploration progress restored");

            // The next discovery after loading must match the one the original game would make.
            sim.GrantMoney(1e9);
            loaded.GrantMoney(1e9);
            sim.TryExplore(out DiscoveryResult r1);
            loaded.TryExplore(out DiscoveryResult r2);
            Assert.Equal(sim.Network.Stations[r1.StationId].Name, loaded.Network.Stations[r2.StationId].Name, "Discoveries stay reproducible after load");

            Console.WriteLine($"        save size: {json.Length / 1024.0:0.0} KB for {sim.Network.Stations.Count} stations");
            bool threw = false;
            try { SaveSerializer.Deserialize("{\"version\": 999}"); } catch (FormatException) { threw = true; }
            Assert.True(threw, "Saves from a newer version must be rejected safely");
        }

        private static void OfflineEarnings()
        {
            var sim = SmallNetwork(606, 4);
            sim.FastForward(300f);
            SaveData save = sim.CreateSave(Now);
            Assert.True(save.averageIncomePerSecond > 0, "Income rate is saved");
            var loaded = GameSimulation.Load(sim.Data, save, Now.AddHours(2), out OfflineReport two);
            Assert.True(two.Earnings > 0 && Math.Abs(two.Seconds - 7200) < 1, "Two hours offline earns money");
            GameSimulation.Load(sim.Data, save, Now.AddDays(3), out OfflineReport capped);
            Assert.True(Math.Abs(capped.Seconds - sim.Data.Balance.economy.offlineMaxHours * 3600) < 1, "Offline time is capped");
            Assert.True(loaded.Money > sim.Money, "Offline earnings are added");
        }

        private static void HundredsOfDiscoveries()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 123456, Now);
            int discoveries = 0;
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < 400; i++)
            {
                int next = sim.NextContinent;
                if (next >= 0 && sim.ContinentRequirementMet(next))
                {
                    sim.GrantMoney(sim.Exploration.ContinentCost(next));
                    if (sim.TryOpenContinent(next, out _)) { discoveries++; continue; }
                }
                int region = sim.NextRegion;
                if (region > 0 && sim.RegionRequirementMet(region))
                {
                    sim.GrantMoney(sim.RegionCost(region));
                    if (sim.TryOpenRegion(region, out _)) { discoveries++; continue; }
                }
                sim.GrantMoney(sim.NextExplorationCost);
                if (!sim.TryExplore(out _)) break;
                discoveries++;
            }
            long ms = sw.ElapsedMilliseconds;
            Assert.True(discoveries >= 250, $"Expected hundreds of discoveries, got {discoveries}");
            Region home = sim.World.Regions[0];
            for (int c = 0; c < home.ContinentCount; c++) Assert.True(sim.Exploration.IsUnlocked(c), "All home continents eventually unlock");
            Assert.True(sim.Exploration.UnlockedRegionCount >= 3, $"Several countries open over a long game (got {sim.Exploration.UnlockedRegionCount})");
            Console.WriteLine($"        countries open: {sim.Exploration.UnlockedRegionCount}, continents: {sim.Exploration.UnlockedCount}");
            var names = sim.Network.Stations.Select(s => s.Name).ToList();
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Names unique even past the database size");
            for (int a = 0; a < sim.Network.Stations.Count; a++)
                Assert.True(sim.Network.PathDistance(0, a) >= 0, "All stations reachable");
            Console.WriteLine($"        {discoveries} discoveries in {ms} ms; cost of next city: {NumberFormat.Money(sim.NextExplorationCost)}");
        }

        private static void Performance()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 55555, Now);
            for (int i = 0; i < 250; i++)
            {
                int next = sim.NextContinent;
                if (next >= 0 && sim.ContinentRequirementMet(next))
                {
                    sim.GrantMoney(sim.Exploration.ContinentCost(next));
                    if (sim.TryOpenContinent(next, out _)) continue;
                }
                sim.GrantMoney(sim.NextExplorationCost);
                sim.TryExplore(out _);
            }
            sim.GrantMoney(1e30);
            for (int i = 0; i < 2; i++) sim.TryPurchaseUpgrade("additional_trains", -1);
            sim.FastForward(60f, 1f / 30f); // warm up
            var sw = Stopwatch.StartNew();
            const int frames = 600;
            for (int i = 0; i < frames; i++) sim.Tick(1f / 60f);
            double msPerFrame = sw.Elapsed.TotalMilliseconds / frames;
            int waiting = sim.Network.Stations.Sum(s => s.Waiting);
            Console.WriteLine($"        {sim.Network.Stations.Count} stations, {sim.Trains.Trains.Count} trains, {waiting} waiting: {msPerFrame:0.000} ms per frame (desktop)");
            Assert.True(msPerFrame < 1.5, $"Simulation too slow: {msPerFrame:0.00} ms/frame");
        }
    }
}
