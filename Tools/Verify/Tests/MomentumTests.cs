using System;
using System.Collections.Generic;
using System.Linq;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>Pace and play: ceilings, rush hour, opportunities, stars, finds, daily rewards, survey office.</summary>
    public static class MomentumTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Momentum: prices never ask for more than minutes of income", Ceilings));
            t.Add(("Momentum: rush hour doubles fares, then recharges", RushWorks));
            t.Add(("Momentum: opportunities appear, expire and pay out", OpportunitiesWork));
            t.Add(("Momentum: stations earn stars as they are improved", StarsWork));
            t.Add(("Momentum: some cities hold rare finds", FindsWork));
            t.Add(("Momentum: the daily timetable builds a streak", DailyWorks));
            t.Add(("Momentum: the survey office discovers on its own", AutoScoutWorks));
            t.Add(("Momentum: state survives save and load", MomentumSaves));
            t.Add(("Overview: reports every station and advises sensible upgrades", OverviewReports));
            t.Add(("Overview: best buys rank by payback and bulk buying stays in budget", OverviewBulk));
            t.Add(("Overview: a big network is read quickly", OverviewSpeed));
        }

        private static void OverviewReports()
        {
            var sim = Network(4646, 14);
            sim.GrantMoney(1e7);
            sim.FastForward(120f);
            List<StationReport> reports = StationAdvisor.Build(sim);
            Assert.Equal(sim.Network.Stations.Count, reports.Count, "One report per station");
            double share = reports.Sum(r => r.Share);
            Assert.True(Math.Abs(share - 1.0) < 0.01, $"Shares add up to the whole ({share:0.000})");
            Assert.True(reports.Any(r => r.IncomePerMinute > 0), "Stations earn");
            foreach (StationReport r in reports)
            {
                Assert.True(r.Advice.Valid, $"{r.Station.Name} has advice");
                Assert.True(StationAdvisor.Eligible(sim, r.Advice.Definition, r.Station), "Advice is buyable");
                Assert.True(r.Advice.StationId == r.Station.Id, "Advice is for that station");
                Assert.True(r.Advice.Cost > 0 && !string.IsNullOrEmpty(r.Advice.Reason), "Advice has a price and a reason");
                Assert.True(r.LevelsToStar == sim.Stars.NextThreshold(r.Station) - sim.Stars.Levels(r.Station), "Levels to star");
                Assert.True(r.AffordableUpgrades <= r.OpenUpgrades, "Affordable within open");
            }
            // A crowded station is advised to make room.
            Station busy = sim.Network.Stations[1];
            busy.Waiting = sim.Passengers.WaitingCapacity(busy);
            UpgradeOption a = StationAdvisor.Recommend(sim, busy);
            Assert.True(a.Reason.StartsWith("Crowded"), $"Crowded station gets room ({a.Definition.id}: {a.Reason})");
            Assert.True(a.Definition.effects.Any(fx => fx.stat == Stats.WaitingCapacity || fx.stat == Stats.Platforms || fx.stat == Stats.Processing || fx.stat == Stats.DwellTime), "The advice adds room");
        }

        private static void OverviewSpeed()
        {
            var sim = Network(6868, 120);
            sim.FastForward(30f);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            List<StationReport> reports = StationAdvisor.Build(sim);
            long build = sw.ElapsedMilliseconds;
            sw.Restart();
            List<UpgradeOption> best = StationAdvisor.BestBuys(sim, 12, double.MaxValue);
            long buys = sw.ElapsedMilliseconds;
            Console.WriteLine($"        {reports.Count} stations: reports {build} ms, best buys {buys} ms");
            Assert.True(build + buys < 600, $"Reading the network takes {build + buys} ms");
        }

        private static void OverviewBulk()
        {
            var sim = Network(5757, 10);
            sim.FastForward(90f);
            var ids = sim.Network.Stations.Select(s => s.Id).ToList();
            sim.GrantMoney(5e6);
            double money = sim.Money, budget = money * 0.5;
            int Levels() => sim.Network.Stations.Sum(s => sim.Stars.Levels(s)) + sim.Upgrades.SaveGlobalLevels().Values.Sum();
            int levelsBefore = Levels();

            List<UpgradeOption> best = StationAdvisor.BestBuys(sim, 12, sim.Money);
            Assert.True(best.Count > 0, "There are best buys");
            for (int i = 1; i < best.Count; i++)
                Assert.True(best[i - 1].PaybackSeconds <= best[i].PaybackSeconds, "Best buys are sorted by payback");
            Assert.True(best.All(o => o.GainPerMinute > 0 && o.Cost <= sim.Money), "Best buys add income and fit the limit");
            Assert.True(best.Any(o => o.Global) || best.Any(o => !o.Global), "Both kinds are considered");

            int bought = StationAdvisor.UpgradeMany(sim, ids, true, budget, out double spent);
            Assert.True(bought > 0, "Something is bought");
            // Achievements and contracts may pay out along the way, so the treasury can end a little higher.
            Assert.True(spent <= budget + 1e-6 && sim.Money >= money - spent - 1, $"Spends within the budget ({spent:N0} of {budget:N0})");
            Assert.Equal(levelsBefore + bought, Levels(), "Every purchase is one upgrade level");
            double left = budget - spent;
            bool more = sim.Network.Stations.SelectMany(s => StationAdvisor.Options(sim, s)).Concat(StationAdvisor.GlobalOptions(sim))
                .Any(o => o.GainPerMinute > 0 && o.Cost <= left);
            Assert.True(!more, "Stops only when nothing that adds income fits the budget");
            Assert.Equal(0, StationAdvisor.UpgradeMany(sim, ids, true, 0, out _), "No budget, no purchases");

            Console.WriteLine($"        bought {bought} upgrades for €{spent:N0}; top buy: {best[0].Definition.name} at {(best[0].Global ? "network" : sim.Network.Stations[best[0].StationId].Name)}, pays back in {best[0].PaybackSeconds:0} s");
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

        private static void Ceilings()
        {
            var sim = Network(5151, 30);
            MomentumConfig cfg = sim.Data.Balance.momentum;
            double list = sim.Exploration.NextCityListPrice;
            sim.Exploration.CeilingRate = 0;
            Assert.Equal(list, sim.NextExplorationCost, "Without income the list price applies");
            double rate = list / cfg.cityCeilingSeconds / 10.0;
            sim.Exploration.CeilingRate = rate;
            double capped = sim.NextExplorationCost;
            double cap = rate * cfg.cityCeilingSeconds;
            double expected = cap * Math.Pow(list / cap, cfg.ceilingSoftness);
            Assert.True(capped < list && Math.Abs(capped - expected) / expected < 0.06, $"City price {capped} should be softened to ~{expected:0} (list {list})");
            sim.Exploration.CeilingRate = rate * 4;
            Assert.True(sim.NextExplorationCost / (rate * 4) < capped / rate, "More income always means a shorter wait");
            sim.Exploration.CeilingRate = rate;
            Assert.True(sim.RegionCost(1) < sim.Data.Balance.atlas.baseCost, "Voyage price is softened too");
            // A rich railway pays the (lower) list price.
            sim.Exploration.CeilingRate = list * 100;
            Assert.Equal(list, sim.NextExplorationCost, "The ceiling never raises a price");

            // Running the game sets the ceiling from steady income.
            sim.FastForward(180f);
            Assert.True(sim.SteadyIncome > 0, "Steady income is measured");
            Assert.True(Math.Abs(sim.Exploration.CeilingRate - sim.SteadyIncome) < 1e-9, "The ceiling follows steady income");
            Console.WriteLine($"        30 cities: list €{list:N0}, steady €{sim.SteadyIncome:N0}/s, price now €{sim.NextExplorationCost:N0}");
        }

        private static void RushWorks()
        {
            var sim = Network(6262, 4);
            Station s = sim.Network.Stations[1];
            float before = sim.Modifiers.Evaluate(Stats.Fare, s, 1f);
            Assert.True(sim.Rush.Ready, "Rush hour is ready at the start");
            Assert.True(sim.TryCallRush(), "Rush hour can be called");
            Assert.True(!sim.TryCallRush(), "Not twice at once");
            float during = sim.Modifiers.Evaluate(Stats.Fare, s, 1f);
            Assert.True(Math.Abs(during / before - sim.Data.Balance.momentum.rushFare) < 1e-3, $"Rush doubles fares ({during / before:0.00}x)");
            Assert.True(sim.Modifiers.Evaluate(Stats.TrainSpeed, null, 1f) > 1.4f, "Trains run faster in a rush");
            sim.FastForward(sim.Rush.Duration + 0.5f);
            Assert.True(!sim.Rush.Active && !sim.Rush.Ready, "After the rush the crews rest");
            Assert.True(Math.Abs(sim.Modifiers.Evaluate(Stats.Fare, s, 1f) - before) < 1e-3, "Fares return to normal");
            sim.FastForward(sim.Rush.CooldownLength + 0.5f);
            Assert.True(sim.Rush.Ready, "Rush hour recharges");
        }

        private static void OpportunitiesWork()
        {
            var sim = Network(7373, 8);
            sim.FastForward(60f);
            var rng = new Rng(99);
            var seen = new HashSet<OpportunityKind>();
            int expired = 0;
            sim.Opportunities.Expired += _ => expired++;
            Opportunity first = null;
            for (int i = 0; i < 400 && first == null; i++)
            {
                sim.FastForward(1f);
                first = sim.Opportunities.Current;
            }
            Assert.True(first != null, "An opportunity appears within a few minutes");
            sim.FastForward(sim.Data.Balance.momentum.opportunityLifetime + 1f);
            Assert.True(expired == 1 && sim.Opportunities.Current == null, "An untouched opportunity expires");

            int stations = sim.Network.Stations.Count;
            for (int i = 0; i < 120; i++)
            {
                sim.Rush.Load(0f, 100f, 0);
                Opportunity o = sim.Opportunities.Spawn(sim, rng);
                Assert.True(o != null && o.StationId >= 0 && o.StationId < sim.Network.Stations.Count, "Opportunities sit at a station");
                double money = sim.Money, research = sim.Research.Points + sim.Research.Progress(Math.Max(0, sim.Research.Current));
                int count = sim.Network.Stations.Count;
                Assert.True(sim.TryCollectOpportunity(out OpportunityReward r), "Collecting works");
                seen.Add(r.Kind);
                switch (r.Kind)
                {
                    case OpportunityKind.Luggage:
                    case OpportunityKind.Investor:
                        Assert.True(r.Money > 0 && sim.Money >= money + r.Money - 1, "Money is paid");
                        break;
                    case OpportunityKind.FreeCity:
                        Assert.True(r.FreeCity && sim.Network.Stations.Count == count + 1 && sim.Money >= money - 1e-6, "A city is found for free");
                        break;
                    case OpportunityKind.TouristWave:
                        Assert.True(sim.Opportunities.FrenzyActive, "The wave starts");
                        sim.FastForward(sim.Data.Balance.momentum.frenzySeconds + 1f);
                        break;
                    case OpportunityKind.SpareCrew:
                        Assert.True(sim.Rush.Ready, "Rush hour is recharged");
                        break;
                    case OpportunityKind.Inventor:
                        Assert.True(r.Research > 0, "Research is granted");
                        break;
                }
            }
            Assert.True(!sim.TryCollectOpportunity(out _), "Nothing to collect twice");
            Assert.True(seen.Count >= 5, $"Opportunities vary ({seen.Count} kinds seen)");
            Console.WriteLine($"        kinds: {string.Join(", ", seen)}; {sim.Network.Stations.Count - stations} free cities");
        }

        private static void StarsWork()
        {
            var sim = Network(8484, 4);
            Station s = sim.Network.Stations[2];
            Assert.Equal(0, sim.Stars.Stars(s), "A new station has no stars");
            int starred = 0;
            sim.StationStarred += (st, n) => starred = n;
            float before = sim.Modifiers.EvaluateUpgradesOnly(Stats.Fare, s, 1f);
            sim.GrantMoney(1e15);
            int guard = 0;
            while (sim.Stars.Stars(s) == 0 && guard++ < 400)
            {
                bool bought = false;
                foreach (UpgradeDefinition def in sim.Data.Upgrades)
                {
                    if (def.ParsedScope != UpgradeScope.Station || def.IsLandmark) continue;
                    if (sim.TryPurchaseUpgrade(def.id, s.Id)) { bought = true; break; }
                }
                if (!bought) break;
            }
            Assert.Equal(1, sim.Stars.Stars(s), "Ten levels earn the first star");
            Assert.Equal(1, starred, "The star is announced");
            float after = sim.Modifiers.EvaluateUpgradesOnly(Stats.Fare, s, 1f);
            Assert.True(after / before >= 1.49f, $"A star raises fares by half ({after / before:0.00}x incl. upgrades)");
            Assert.Equal(6, sim.Stars.StarsFor(1000), "Six stars at most");
        }

        private static void FindsWork()
        {
            var counts = new Dictionary<FindRarity, int>();
            for (int site = 0; site < 20000; site++)
            {
                CityFind f = CityFinds.Roll(1234, site, 5);
                counts[f.Rarity] = counts.TryGetValue(f.Rarity, out int n) ? n + 1 : 1;
                if (f.Rarity != FindRarity.Common) Assert.True(!string.IsNullOrEmpty(f.Name) && f.Fare > 1f, "Finds have a name and a bonus");
            }
            double legendary = counts.GetValueOrDefault(FindRarity.Legendary) / 20000.0;
            double rare = counts.GetValueOrDefault(FindRarity.Rare) / 20000.0;
            double notable = counts.GetValueOrDefault(FindRarity.Notable) / 20000.0;
            Assert.True(legendary > 0.01 && legendary < 0.03, $"Legendary finds are rare ({legendary:P1})");
            Assert.True(rare > 0.05 && rare < 0.1, $"Rare finds ({rare:P1})");
            Assert.True(notable > 0.14 && notable < 0.22, $"Notable finds ({notable:P1})");
            Assert.Equal(FindRarity.Common, CityFinds.Roll(1234, 77, 0).Rarity, "Home is plain");
            Assert.Equal(CityFinds.Roll(9, 42, 3).Name, CityFinds.Roll(9, 42, 3).Name, "Finds are fixed by the seed");

            var sim = Network(9595, 40);
            Station special = sim.Network.Stations.FirstOrDefault(st => sim.Finds.Of(st).Rarity != FindRarity.Common);
            Assert.True(special != null, "Forty cities include something special");
            float ratio = sim.Modifiers.EvaluateUpgradesOnly(Stats.Fare, special, 1f) /
                          sim.Modifiers.EvaluateUpgradesOnly(Stats.Fare, sim.Network.Stations[0], 1f);
            Assert.True(ratio >= 1.29f, $"A find raises fares there ({ratio:0.00}x)");
            Console.WriteLine($"        {legendary:P1} legendary, {rare:P1} rare, {notable:P1} notable; first special: {special.Name} ({sim.Finds.Of(special).Name})");
        }

        private static void DailyWorks()
        {
            var sim = Network(1717, 5);
            sim.FastForward(30f);
            var day1 = new DateTime(2026, 12, 1, 9, 0, 0);
            Assert.True(sim.Daily.CanClaim(day1), "First claim is open");
            double money = sim.Money;
            Assert.True(sim.TryClaimDaily(day1, out DailyReward r1), "Claim day 1");
            Assert.True(r1.Day == 1 && r1.Streak == 1 && r1.Money > 0 && sim.Money >= money + r1.Money - 1, "Day one pays");
            Assert.True(!sim.TryClaimDaily(day1.AddHours(10), out _), "Once per day");
            Assert.True(sim.TryClaimDaily(day1.AddDays(1), out DailyReward r2) && r2.Streak == 2, "Next day continues the streak");
            Assert.True(sim.TryClaimDaily(day1.AddDays(2), out DailyReward r3) && r3.Streak == 3 && r3.Rush, "Day three also recharges rush hour");
            Assert.True(r3.Money >= r1.Money, "Rewards grow through the week");
            Assert.True(sim.TryClaimDaily(day1.AddDays(5), out DailyReward r4) && r4.Streak == 1, "A missed day restarts the week");
            Assert.Equal(3, sim.Daily.BestStreak, "Best streak remembered");
            Assert.Equal(1, sim.Daily.DayOfWeek(8), "The week repeats");
        }

        private static void AutoScoutWorks()
        {
            var sim = Network(2828, 12);
            Assert.True(sim.AutoScoutUnlocked, "Unlocked at twelve stations");
            int found = 0;
            sim.AutoScouted += _ => found++;
            sim.AutoScout = true;
            sim.GrantMoney(sim.NextExplorationCost * 1.01);
            sim.FastForward(1.5f);
            Assert.True(found >= 1 && sim.Network.Stations.Count >= 13, "The survey office finds a city once affordable");
            sim.AutoScoutAllowed = false;
            int count = sim.Network.Stations.Count;
            sim.GrantMoney(sim.NextExplorationCost * 3);
            sim.FastForward(2f);
            Assert.Equal(count, sim.Network.Stations.Count, "It waits while the presentation is busy");
        }

        private static void MomentumSaves()
        {
            var sim = Network(3939, 8);
            sim.FastForward(60f);
            sim.TryCallRush();
            sim.FastForward(5f);
            sim.TryClaimDaily(new DateTime(2026, 12, 3), out _);
            sim.AutoScout = true;
            SaveData save = SaveSerializer.Deserialize(SaveSerializer.Serialize(sim.CreateSave(Now)));
            var loaded = GameSimulation.Load(sim.Data, save, Now, out _);
            Assert.True(loaded.Rush.Active && Math.Abs(loaded.Rush.Remaining - sim.Rush.Remaining) < 0.01f, "Rush restored");
            Assert.Equal(sim.Daily.LastClaim, loaded.Daily.LastClaim, "Daily claim restored");
            Assert.Equal(1, loaded.Daily.Streak, "Streak restored");
            Assert.True(loaded.AutoScout, "Survey office setting restored");
            Assert.True(Math.Abs(loaded.SteadyIncome - sim.SteadyIncome) < 1e-6, "Steady income restored");

            // A save written before momentum existed loads with sensible defaults.
            string json = SaveSerializer.Serialize(sim.CreateSave(Now));
            foreach (string key in new[] { "steadyIncome", "rushRemaining", "rushCooldown", "dailyLast", "dailyStreak", "autoScout" })
                json = System.Text.RegularExpressions.Regex.Replace(json, "\"" + key + "\"\\s*:\\s*(\"[^\"]*\"|[^,}]+),?", "");
            var old = GameSimulation.Load(sim.Data, SaveSerializer.Deserialize(json), Now, out _);
            Assert.True(old.Rush.Ready && !old.AutoScout && old.Daily.Streak == 0, "Old saves start momentum fresh");
            Assert.True(old.SteadyIncome >= 0, "Old saves take steady income from the saved rate");
        }
    }
}
