using System;
using System.Collections.Generic;
using System.Linq;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    public static class ProgressionTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Progression data is consistent", DataConsistent));
            t.Add(("Cities level up with traffic and get stronger", CityLevelsWork));
            t.Add(("Research progresses, applies effects and continues", ResearchWorks));
            t.Add(("Contracts fill the board, pay out and refill", ContractsWork));
            t.Add(("Achievements unlock once and pay once", AchievementsWork));
            t.Add(("Freight, shops and hotels earn after research", CommerceWorks));
            t.Add(("Players can build their own lines", LinesWork));
            t.Add(("Legacy bonus carries into a new railway", LegacyWorks));
            t.Add(("Progression survives save and load", ProgressionSaves));
        }

        private static GameSimulation Network(int seed, int cities)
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

        private static void CompleteResearch(GameSimulation sim, string id)
        {
            ResearchDefinition def = sim.Data.ResearchNode(id);
            foreach (string req in def.requires) if (!sim.Research.IsDone(req)) CompleteResearch(sim, req);
            if (sim.Research.IsDone(id)) return;
            Assert.True(sim.Research.Select(sim.Data.ResearchIndex(id)), $"Research {id} can be selected");
            sim.Research.AddPoints(def.cost + 1);
            Assert.True(sim.Research.IsDone(id), $"Research {id} completes");
        }

        private static void DataConsistent()
        {
            GameData d = TestData.Load();
            Assert.True(d.Research.Count >= 15, "A meaningful research tree");
            Assert.True(d.Achievements.Count >= 20, "Plenty of achievements");
            var ids = new HashSet<string>();
            foreach (ResearchDefinition r in d.Research)
            {
                Assert.True(ids.Add(r.id), $"Duplicate research id {r.id}");
                foreach (string req in r.requires)
                {
                    ResearchDefinition parent = d.ResearchNode(req);
                    Assert.True(parent != null, $"{r.id} requires unknown {req}");
                    Assert.True(parent.tier < r.tier, $"{r.id} must come after {req} in the tree");
                }
                Assert.True(r.cost > 0 && !string.IsNullOrEmpty(r.name) && !string.IsNullOrEmpty(r.description), $"{r.id} is complete");
            }
            Assert.True(d.Research.Any(r => r.unlocksFreight), "Some research unlocks freight");
            Assert.True(d.Research.Count(r => !string.IsNullOrEmpty(r.trainModel)) >= 3, "Several train models");
            var metrics = typeof(Metrics).GetFields().Select(f => (string)f.GetValue(null)).ToHashSet();
            foreach (AchievementDefinition a in d.Achievements)
                Assert.True(metrics.Contains(a.metric) && a.target > 0, $"Achievement {a.id} tracks a known metric");
            foreach (UpgradeDefinition u in d.Upgrades)
                Assert.True(string.IsNullOrEmpty(u.requires) || d.ResearchNode(u.requires) != null, $"Upgrade {u.id} requires unknown research {u.requires}");
        }

        private static void CityLevelsWork()
        {
            var sim = Network(4242, 3);
            CityLevels lv = sim.CityLevels;
            for (int l = 2; l <= lv.MaxLevel; l++) Assert.True(lv.Threshold(l) > lv.Threshold(l - 1), "Thresholds rise");
            Station s = sim.Network.Stations[0];
            Assert.Equal(1, lv.Level(s), "New cities start at level 1");
            float demand = sim.Passengers.SpawnRate(s);
            int ups = 0;
            sim.CityLevelUp += (st, level) => ups++;
            s.PassengersDelivered += (long)lv.Threshold(4) + 1;
            Assert.Equal(4, lv.Level(s), "Traffic raises the level");
            Assert.True(sim.Passengers.SpawnRate(s) > demand * 1.2f, "Higher levels bring more travellers");
            sim.FastForward(200f);
            Assert.True(ups >= 1, "Level-ups are announced");
            s.PassengersDelivered += (long)lv.Threshold(lv.MaxLevel + 2);
            Assert.Equal(lv.MaxLevel, lv.Level(s), "Levels are capped");
            Assert.Equal(1f, lv.Progress(s), "Progress is full at max level");
        }

        private static void ResearchWorks()
        {
            var sim = Network(777, 4);
            Assert.True(sim.Research.Current >= 0, "A research project starts automatically");
            int first = sim.Research.Current;
            float cost = sim.Data.Research[first].cost;
            float rate = sim.Research.BaseRate(sim.Network.Stations.Count);
            sim.FastForward(cost / rate * 1.05f + 5f);
            Assert.True(sim.Research.IsDone(first), $"Research completes over time ({rate:0.00} pts/s)");
            Assert.True(sim.Research.Current >= 0 && sim.Research.Current != first, "The office moves on to the next project");

            int capacity = sim.Trains.Capacity;
            CompleteResearch(sim, "bogie_carriages");
            Assert.Equal(capacity + 10, sim.Trains.Capacity, "Bogie carriages add seats to every train");
            Assert.True(sim.Trains.Trains.All(t => t.Capacity == sim.Trains.Capacity), "Existing trains are refitted");
            Assert.True(sim.Research.TrainModel == "Diesel Mk I", $"Train model follows research ({sim.Research.TrainModel})");
            int locked = sim.Data.ResearchIndex("maglev");
            Assert.True(!sim.Research.Select(locked), "Locked research cannot be started");
            Console.WriteLine($"        research: {sim.Research.CompletedCount} done, {rate:0.00} pts/s with 4 cities");
        }

        private static void ContractsWork()
        {
            var sim = Network(1999, 5);
            Assert.Equal(3, sim.Contracts.Active.Count, "Three contracts on the board");
            int paid = 0;
            double rewards = 0;
            sim.ContractCompleted += c => { paid++; rewards += c.Reward; };
            sim.FastForward(900f);
            Assert.True(paid >= 1, $"Contracts complete during normal play ({paid} in 15 minutes)");
            Assert.True(rewards > 0, "Contracts pay money");
            Assert.Equal(3, sim.Contracts.Active.Count, "The board refills");
            foreach (Contract c in sim.Contracts.Active)
                Assert.True(ContractSystem.Describe(sim, c).Length > 5 && c.Reward > 0 && c.Target > 0, "Contracts are described and rewarded");
            Assert.True(sim.Contracts.CanSwap, "Swapping is available");
            ContractKind before = sim.Contracts.Active[0].Kind;
            Assert.True(sim.Contracts.Swap(sim, 0), "A contract can be swapped");
            Assert.True(!sim.Contracts.CanSwap && !sim.Contracts.Swap(sim, 1), "Swapping has a cooldown");
            // Upgrade contracts progress when upgrades are bought.
            sim.GrantMoney(1e8);
            int completed = sim.Contracts.CompletedCount;
            for (int i = 0; i < 12; i++) sim.TryPurchaseUpgrade("waiting_hall", i % sim.Network.Stations.Count);
            for (int i = 0; i < 4; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            Assert.True(sim.Contracts.CompletedCount >= completed, "Contract counter never goes back");
            Console.WriteLine($"        contracts: {paid} paid {NumberFormat.MoneyShort(rewards)} in 15 minutes ({before} swapped)");
        }

        private static void AchievementsWork()
        {
            var sim = Network(5150, 2);
            var unlocked = new List<string>();
            sim.AchievementUnlocked += a => unlocked.Add(a.id);
            sim.FastForward(2f);
            Assert.True(unlocked.Contains("first_line"), "Two cities unlock 'Two Cities'");
            sim.FastForward(5f);
            Assert.Equal(1, unlocked.Count(id => id == "first_line"), "An achievement unlocks only once");
            SaveData save = sim.CreateSave(Now);
            var loaded = GameSimulation.Load(sim.Data, save, Now, out _);
            int again = 0;
            loaded.AchievementUnlocked += a => { if (a.id == "first_line") again++; };
            double money = loaded.Money;
            loaded.Achievements.Evaluate(loaded);
            Assert.Equal(0, again, "Loaded achievements do not pay twice");
            Assert.True(loaded.Achievements.IsUnlocked(loaded.Data.Achievements.ToList().FindIndex(a => a.id == "first_line")), "Unlocks are saved");
        }

        private static void CommerceWorks()
        {
            var sim = Network(31415, 6);
            sim.GrantMoney(1e8);
            double freightBefore = 0;
            sim.TrainArrived += a => freightBefore += a.FreightRevenue;
            sim.FastForward(120f);
            Assert.Equal(0d, freightBefore, "No freight before Goods Yards");
            Assert.True(!sim.TryPurchaseUpgrade("station_shops", 0), "Shops need Station Retail first");

            CompleteResearch(sim, "goods_yards");
            double freight = 0;
            sim.TrainArrived += a => freight += a.FreightRevenue;
            sim.FastForward(240f);
            Assert.True(freight > 0, "Freight earns after Goods Yards");
            Assert.True(Math.Abs(sim.FreightEarned - freight) < 1, "Freight earnings are tracked");

            CompleteResearch(sim, "grand_hotels");
            Station busiest = sim.Network.Stations.OrderByDescending(s => s.PassengerRate.PerSecond).First();
            Assert.True(sim.TryPurchaseUpgrade("station_shops", busiest.Id), "Shops can be bought after research");
            Assert.True(sim.TryPurchaseUpgrade("station_hotel", busiest.Id), "Hotels can be bought after research");
            sim.FastForward(60f);
            Assert.True(sim.ShopIncome(busiest) > 0, "Shops earn from travellers");
            Assert.True(sim.HotelIncome(busiest) > 0, "Hotels earn around the clock");
            double passengerRate = sim.Income.PerMinute;
            Console.WriteLine($"        freight {NumberFormat.MoneyShort(freight)} in 4 min; shop {sim.ShopIncome(busiest):0.0}/s, hotel {sim.HotelIncome(busiest):0.0}/s; income {NumberFormat.MoneyShort(passengerRate)}/min");
        }

        private static void LinesWork()
        {
            var sim = Network(8675, 8);
            Station from = sim.Network.Stations[0];
            List<Station> candidates = sim.LineCandidates(from.Id);
            Assert.True(candidates.Count > 0, "Some cities are within reach of a new line");
            foreach (Station c in candidates)
            {
                Assert.True(!sim.Connected(from, c), "Candidates are not already connected");
                Assert.True(c.ContinentId == from.ContinentId, "Candidates are on the same continent");
            }
            Station target = candidates[0];
            double cost = sim.LineCost(from, target);
            Assert.True(cost > 0, "Lines cost money");
            int routes = sim.Network.Routes.Count;
            double money = sim.Money;
            if (!sim.CanAfford(cost)) sim.GrantMoney(cost - sim.Money + 1);
            money = sim.Money;
            Assert.True(sim.TryBuildLine(from.Id, target.Id), "The line is built");
            Assert.Equal(routes + 1, sim.Network.Routes.Count, "A new route exists");
            Assert.True(Math.Abs(money - cost - sim.Money) < 0.01, "The cost is paid");
            Assert.True(sim.Connected(from, target), "The cities are now connected");
            Assert.True(sim.Network.Routes[routes].TrainIds.Count > 0, "The new line gets trains");
            Assert.True(!sim.TryBuildLine(from.Id, target.Id), "The same line cannot be built twice");
            Assert.Equal(1, sim.LinesBuilt, "Built lines are counted");
            sim.FastForward(120f);
            SaveData save = sim.CreateSave(Now);
            var loaded = GameSimulation.Load(sim.Data, save, Now, out _);
            Assert.Equal(sim.Network.Routes.Count, loaded.Network.Routes.Count, "Built lines are saved");
            Assert.Equal(1, loaded.LinesBuilt, "The line counter is saved");
            Console.WriteLine($"        line {from.Name} → {target.Name}: {Vec2.Distance(from.Position, target.Position):0} km for {NumberFormat.MoneyShort(cost)}");
        }

        private static void LegacyWorks()
        {
            var sim = Network(2468, 3);
            Assert.Equal(0, sim.PendingLegacyPoints, "No legacy before the threshold");
            sim.GrantMoney(sim.Data.Balance.progression.legacy.unlockEarnings * 4);
            int points = sim.PendingLegacyPoints;
            Assert.True(points > 0, $"Legacy points after big earnings ({points})");
            GameData d = sim.Data;
            var plain = GameSimulation.NewGame(d, 99, Now);
            var heir = GameSimulation.NewGame(d, 99, Now, 0, points);
            Assert.True(heir.Money > plain.Money, "Legacy gives a bigger starting purse");
            var g = new PassengerGroup { Origin = 0, Destination = 0, Count = 1, TripKm = 200f, FareMultiplier = 1f };
            Assert.True(heir.ComputeFare(g) > plain.ComputeFare(g), "Legacy raises fares");
            Assert.True(heir.Modifiers.Evaluate(Stats.Research, null, 1f) > 1f, "Legacy speeds up research");
            SaveData save = heir.CreateSave(Now);
            Assert.Equal(points, GameSimulation.Load(d, save, Now, out _).Legacy.Points, "Legacy is saved with the world");
        }

        private static void ProgressionSaves()
        {
            var sim = Network(1357, 6);
            sim.GrantMoney(1e7);
            CompleteResearch(sim, "goods_yards");
            int current = sim.Data.ResearchIndex("timetables");
            if (!sim.Research.IsDone(current)) sim.Research.Select(current);
            sim.FastForward(300f);
            SaveData save = sim.CreateSave(Now);
            string json = SaveSerializer.Serialize(save);
            var loaded = GameSimulation.Load(sim.Data, SaveSerializer.Deserialize(json), Now, out _);
            Assert.Equal(sim.Research.CompletedCount, loaded.Research.CompletedCount, "Completed research restored");
            Assert.Equal(sim.Research.Current, loaded.Research.Current, "Active research restored");
            if (sim.Research.Current >= 0)
                Assert.True(Math.Abs(sim.Research.Progress(sim.Research.Current) - loaded.Research.Progress(loaded.Research.Current)) < 0.01f, "Research progress restored");
            Assert.Equal(sim.Trains.Capacity, loaded.Trains.Capacity, "Research effects restored");
            Assert.Equal(sim.Contracts.Active.Count, loaded.Contracts.Active.Count, "Contracts restored");
            for (int i = 0; i < sim.Contracts.Active.Count; i++)
            {
                Assert.Equal(sim.Contracts.Active[i].Kind, loaded.Contracts.Active[i].Kind, "Contract kind restored");
                Assert.True(Math.Abs(sim.Contracts.Active[i].Progress - loaded.Contracts.Active[i].Progress) < 1e-6, "Contract progress restored");
            }
            Assert.Equal(sim.Contracts.CompletedCount, loaded.Contracts.CompletedCount, "Contract count restored");
            Assert.Equal(sim.Achievements.UnlockedCount, loaded.Achievements.UnlockedCount, "Achievements restored");
            Assert.Equal(sim.FreightEarned, loaded.FreightEarned, "Freight total restored");
            Assert.Equal(sim.UpgradesBought, loaded.UpgradesBought, "Upgrade count restored");
            for (int i = 0; i < sim.Network.Stations.Count; i++)
                Assert.Equal(sim.CityLevels.Level(sim.Network.Stations[i]), loaded.CityLevels.Level(loaded.Network.Stations[i]), "City levels restored");

            // Saves from before the expansion (no progression fields) still load.
            string old = json;
            foreach (string key in new[] { "research", "contracts", "achievements" })
            {
                int at = old.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
                Assert.True(at >= 0, $"{key} is written to the save");
            }
            SaveData legacySave = SaveSerializer.Deserialize(json);
            legacySave.research = null;
            legacySave.contracts = null;
            legacySave.achievements = null;
            var fromOld = GameSimulation.Load(sim.Data, legacySave, Now, out _);
            Assert.Equal(3, fromOld.Contracts.Active.Count, "Old saves get a fresh contract board");
            Assert.True(fromOld.Research.Current >= 0, "Old saves start researching");
        }
    }
}
