using System;
using System.Linq;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>
    /// Plays the game with a simple "reasonable player" bot and prints a pacing timeline:
    /// when each city is discovered, income over time, and what was bought. Used to tune balance.json.
    /// </summary>
    public static class BalanceReport
    {
        public static void Run()
        {
            GameData d = TestData.Load();
            foreach (int seed in new[] { 11, 2222, 98765 })
            {
                Console.WriteLine($"\n=== Balance run, seed {seed} ===");
                var sim = GameSimulation.NewGame(d, seed, DateTime.UtcNow);
                float nextReport = 0f;
                int upgradesBought = 0;
                const float hours = 3f;
                while (sim.PlayTime < hours * 3600f)
                {
                    sim.FastForward(1f);
                    int next = sim.NextContinent;
                    if (next >= 0 && sim.ContinentRequirementMet(next) && sim.CanAfford(sim.Exploration.ContinentCost(next)))
                    {
                        sim.TryOpenContinent(next, out DiscoveryResult r);
                        Console.WriteLine($"  {Clock(sim.PlayTime)}  NEW CONTINENT {sim.World.Continents[next].Name} for {NumberFormat.Money(r.Cost)}");
                        continue;
                    }
                    if (sim.CanExplore() == ExploreBlocker.None)
                    {
                        double cost = sim.NextExplorationCost;
                        sim.TryExplore(out DiscoveryResult r);
                        Station s = sim.Network.Stations[r.StationId];
                        Console.WriteLine($"  {Clock(sim.PlayTime)}  city {sim.Network.Stations.Count,3} {s.Name,-18} {d.Themes[s.ThemeIndex].name,-11} cost {NumberFormat.Money(cost),9}  income {NumberFormat.Money(sim.Income.PerSecond)}/s");
                        continue;
                    }
                    // Spend on the cheapest upgrade when it is small relative to the next exploration.
                    double budget = sim.NextExplorationCost * 0.3;
                    string bestId = null;
                    int bestStation = -1;
                    double bestCost = double.MaxValue;
                    foreach (UpgradeDefinition u in d.Upgrades)
                    {
                        if (u.ParsedScope == UpgradeScope.Station)
                        {
                            foreach (Station s in sim.Network.Stations)
                            {
                                if (sim.Upgrades.IsMaxed(u, s)) continue;
                                double c = sim.Upgrades.GetCost(u, s) * (u.id == "vip_lounge" ? 2 : 1);
                                if (c < bestCost) { bestCost = c; bestId = u.id; bestStation = s.Id; }
                            }
                        }
                        else if (!sim.Upgrades.IsMaxed(u, null))
                        {
                            double c = sim.Upgrades.GetCost(u, null) * 0.7; // global upgrades are worth more
                            if (c < bestCost) { bestCost = c; bestId = u.id; bestStation = -1; }
                        }
                    }
                    if (bestId != null && bestCost < budget && sim.TryPurchaseUpgrade(bestId, bestStation)) upgradesBought++;

                    if (sim.PlayTime >= nextReport)
                    {
                        nextReport += 900f;
                        int waiting = sim.Network.Stations.Sum(x => x.Waiting);
                        Console.WriteLine($"  {Clock(sim.PlayTime)}  -- money {NumberFormat.Money(sim.Money)}, income {NumberFormat.Money(sim.Income.PerSecond)}/s, waiting {waiting}, lost {sim.Passengers.Lost}, upgrades {upgradesBought}, VIPs {sim.Trains.VipDelivered}");
                    }
                }
            }
        }

        private static string Clock(float seconds) => $"{(int)(seconds / 3600)}:{(int)(seconds / 60) % 60:00}:{(int)seconds % 60:00}";
    }
}
