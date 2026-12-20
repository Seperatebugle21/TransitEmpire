using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// One upgrade that could be bought (at a station, or for the whole fleet and network), with an
    /// estimate of what it adds to income and how long it takes to pay for itself.
    /// </summary>
    public struct UpgradeOption
    {
        public UpgradeDefinition Definition;
        /// <summary>The station it is for, or −1 for fleet and network upgrades.</summary>
        public int StationId;
        public double Cost;
        /// <summary>Estimated extra income per minute.</summary>
        public double GainPerMinute;
        /// <summary>Seconds until the extra income has paid the price (infinity when it adds no money).</summary>
        public double PaybackSeconds;
        public string Reason;
        /// <summary>The purchase earns the station its next star.</summary>
        public bool EarnsStar;
        public bool Valid => Definition != null;
        public bool Global => StationId < 0;
    }

    /// <summary>One line of the company overview: how a station is doing and what it needs next.</summary>
    public sealed class StationReport
    {
        public Station Station;
        public double IncomePerMinute;
        /// <summary>Fraction of the whole railway's station income (0..1).</summary>
        public double Share;
        public int CityLevel;
        public int Stars;
        public int UpgradeLevels;
        /// <summary>Upgrade levels still needed for the next star (−1 when every star is earned).</summary>
        public int LevelsToStar;
        /// <summary>Waiting travellers as a fraction of the concourse (above 0.8 the station turns people away).</summary>
        public float Crowding;
        /// <summary>Station upgrades that can be bought right now.</summary>
        public int AffordableUpgrades;
        /// <summary>Station upgrades still available at all (not maxed, unlocked).</summary>
        public int OpenUpgrades;
        /// <summary>The upgrade the advisor suggests here next.</summary>
        public UpgradeOption Advice;
        public CityFind Find;

        public bool Crowded => Crowding >= StationAdvisor.CrowdedAt;
        public bool NearStar => LevelsToStar > 0 && LevelsToStar <= StationAdvisor.NearStarLevels;
    }

    /// <summary>
    /// Reads the whole network for the company overview: income per station, stars, crowding, and
    /// what each upgrade would likely add. The estimate raises the upgrade one level, measures how
    /// much each affected stat changes (stars and finds included) and weighs that by how strongly
    /// the stat drives income where it applies. It is a guide, not a promise: traffic responds over
    /// minutes, and a crowded station gains more from room than an empty one.
    /// </summary>
    public static class StationAdvisor
    {
        public const float CrowdedAt = 0.8f;
        public const int NearStarLevels = 4;

        private static readonly HashSet<string> RoomStats = new HashSet<string>
        {
            Stats.WaitingCapacity, Stats.Platforms, Stats.Processing, Stats.DwellTime,
        };

        // ------------------------------------------------------------------ eligibility

        /// <summary>Whether a station upgrade can be bought at this station at all (ignoring money).</summary>
        public static bool Eligible(GameSimulation sim, UpgradeDefinition def, Station s) =>
            def != null && def.ParsedScope == UpgradeScope.Station && !def.IsLandmark && s != null
            && sim.UpgradeUnlocked(def) && !sim.Upgrades.IsMaxed(def, s);

        public static bool EligibleGlobal(GameSimulation sim, UpgradeDefinition def) =>
            def != null && def.ParsedScope != UpgradeScope.Station && !def.IsLandmark
            && sim.UpgradeUnlocked(def) && !sim.Upgrades.IsMaxed(def, null);

        private static bool AddsRoom(UpgradeDefinition def)
        {
            foreach (UpgradeEffectDefinition fx in def.effects) if (RoomStats.Contains(fx.stat)) return true;
            return false;
        }

        public static float Crowding(GameSimulation sim, Station s)
        {
            int cap = sim.Passengers.WaitingCapacity(s);
            return cap > 0 ? (float)s.Waiting / cap : 0f;
        }

        public static int LevelsToStar(GameSimulation sim, Station s)
        {
            int next = sim.Stars.NextThreshold(s);
            return next < 0 ? -1 : next - sim.Stars.Levels(s);
        }

        // ------------------------------------------------------------------ estimates

        /// <summary>How strongly a stat drives income (share of income gained per 100% more of it).</summary>
        private static float Weight(GameSimulation sim, string stat, bool crowded)
        {
            switch (stat)
            {
                case Stats.Fare: return 1f;
                case Stats.VipFare: return 0.06f;
                case Stats.VipChance: return 0.08f;
                case Stats.Demand: return crowded ? 0.25f : 0.85f;
                case Stats.WaitingCapacity: return crowded ? 0.6f : 0.04f;
                case Stats.Platforms: return crowded ? 0.45f : 0.04f;
                case Stats.Processing: return crowded ? 0.45f : 0.08f;
                case Stats.DwellTime: return crowded ? 0.35f : 0.08f;
                case Stats.TrainSpeed: return 0.45f;
                case Stats.TrainAcceleration: return 0.15f;
                case Stats.TrainCapacity: return crowded ? 0.5f : 0.2f;
                case Stats.TrainsPerRoute: return 0.55f;
                case Stats.LongRouteSpeed: return 0.25f;
                case Stats.Growth: return 0.2f;
                case Stats.Freight:
                case Stats.FreightSupply: return sim.Research.FreightUnlocked ? 0.25f : 0f;
                default: return stat.StartsWith(Stats.TypePrefix, StringComparison.Ordinal) ? 0.12f : 0f;
            }
        }

        private static float BaseValue(GameSimulation sim, string stat)
        {
            switch (stat)
            {
                case Stats.Platforms: return sim.Data.Balance.stations.basePlatforms;
                case Stats.WaitingCapacity: return sim.Data.Balance.stations.baseWaitingCapacity;
                case Stats.TrainsPerRoute: return 1f;
                default: return 1f;
            }
        }

        private static float StatValue(GameSimulation sim, string stat, Station s)
        {
            float v = sim.Modifiers.EvaluateUpgradesOnly(stat, s, BaseValue(sim, stat));
            if (stat == Stats.TrainsPerRoute) v = MathUtil.Clamp((int)Math.Round(v), 1, sim.Data.Balance.trains.maxTrainsPerRoute);
            if (stat == Stats.Platforms) v = Math.Max(1, (int)v);
            return v;
        }

        /// <summary>Estimates one more level of an upgrade (at a station, or globally when s is null).</summary>
        public static UpgradeOption Estimate(GameSimulation sim, UpgradeDefinition def, Station s, double scopeIncomePerMinute, bool crowded)
        {
            var o = new UpgradeOption
            {
                Definition = def,
                StationId = s != null ? s.Id : -1,
                Cost = sim.Upgrades.GetCost(def, s),
            };
            var stats = new List<string>(4);
            foreach (UpgradeEffectDefinition fx in def.effects) if (!stats.Contains(fx.stat)) stats.Add(fx.stat);
            // A new star raises fares here even when the upgrade itself does something else.
            if (s != null && !stats.Contains(Stats.Fare)) stats.Add(Stats.Fare);

            var before = new float[stats.Count];
            for (int i = 0; i < stats.Count; i++) before[i] = StatValue(sim, stats[i], s);
            double shopsBefore = s != null ? sim.ShopIncome(s) + sim.HotelIncome(s) : 0;
            int starsBefore = s != null ? sim.Stars.Stars(s) : 0;

            int level = sim.Upgrades.GetLevel(def, s);
            sim.Upgrades.SetLevel(def, s, level + 1);
            double gain = 0;
            try
            {
                for (int i = 0; i < stats.Count; i++)
                {
                    float after = StatValue(sim, stats[i], s);
                    if (before[i] <= 0f || after <= 0f) continue;
                    // Dwell time is better when shorter.
                    float ratio = stats[i] == Stats.DwellTime ? before[i] / after : after / before[i];
                    if (ratio > 1f) gain += scopeIncomePerMinute * Weight(sim, stats[i], crowded) * (ratio - 1f);
                }
                if (s != null)
                {
                    gain += Math.Max(0, sim.ShopIncome(s) + sim.HotelIncome(s) - shopsBefore) * 60.0;
                    o.EarnsStar = sim.Stars.Stars(s) > starsBefore;
                }
            }
            finally
            {
                sim.Upgrades.SetLevel(def, s, level);
            }
            o.GainPerMinute = gain;
            o.PaybackSeconds = gain > 0 ? o.Cost / (gain / 60.0) : double.PositiveInfinity;
            o.Reason = o.EarnsStar ? "Earns a star: fares ×" + sim.Stars.FareMultiplier(1).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " here"
                : crowded && AddsRoom(def) ? (s != null ? "Crowded: makes room" : "Crowded network: more capacity")
                : gain > 0 ? "Best value" : "No direct income";
            return o;
        }

        /// <summary>Every upgrade this station could take next, estimated.</summary>
        public static List<UpgradeOption> Options(GameSimulation sim, Station s)
        {
            var list = new List<UpgradeOption>();
            if (s == null) return list;
            bool crowded = Crowding(sim, s) >= CrowdedAt;
            double income = Math.Max(s.RevenueRate.PerMinute, 1.0);
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (Eligible(sim, def, s)) list.Add(Estimate(sim, def, s, income, crowded));
            return list;
        }

        /// <summary>Every fleet and network upgrade available, estimated against the whole railway.</summary>
        public static List<UpgradeOption> GlobalOptions(GameSimulation sim)
        {
            var list = new List<UpgradeOption>();
            double income = Math.Max(sim.Income.PerMinute, 1.0);
            float crowding = 0f;
            foreach (Station s in sim.Network.Stations) crowding += Crowding(sim, s);
            bool crowded = sim.Network.Stations.Count > 0 && crowding / sim.Network.Stations.Count >= 0.6f;
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (EligibleGlobal(sim, def)) list.Add(Estimate(sim, def, null, income, crowded));
            return list;
        }

        /// <summary>
        /// The next upgrade for a station: the one that pays for itself soonest; room first when the
        /// station is turning travellers away (unless room would take far longer to pay back); the
        /// cheapest step when nothing adds money directly.
        /// </summary>
        public static UpgradeOption Recommend(GameSimulation sim, Station s) => Pick(Options(sim, s), s != null && Crowding(sim, s) >= CrowdedAt);

        private static UpgradeOption Pick(List<UpgradeOption> options, bool crowded)
        {
            var best = default(UpgradeOption);
            var room = default(UpgradeOption);
            var cheapest = default(UpgradeOption);
            foreach (UpgradeOption o in options)
            {
                if (!cheapest.Valid || o.Cost < cheapest.Cost) cheapest = o;
                if (o.GainPerMinute > 0 && (!best.Valid || o.PaybackSeconds < best.PaybackSeconds)) best = o;
                if (crowded && AddsRoom(o.Definition) && (!room.Valid || o.Cost < room.Cost)) room = o;
            }
            if (room.Valid && (!best.Valid || room.PaybackSeconds <= best.PaybackSeconds * 3 || room.Cost <= best.Cost))
            {
                room.Reason = "Crowded: makes room";
                return room;
            }
            if (best.Valid) return best;
            if (cheapest.Valid) cheapest.Reason = "Cheapest step";
            return cheapest;
        }

        /// <summary>
        /// The purchases that pay for themselves soonest across the whole railway (stations, fleet and
        /// network), cheapest payback first. Only options up to <paramref name="maxCost"/> are listed.
        /// </summary>
        public static List<UpgradeOption> BestBuys(GameSimulation sim, int count, double maxCost)
        {
            var all = new List<UpgradeOption>();
            foreach (Station s in sim.Network.Stations) all.AddRange(Options(sim, s));
            all.AddRange(GlobalOptions(sim));
            return Rank(all, count, maxCost);
        }

        // ------------------------------------------------------------------ reports

        public static StationReport Report(GameSimulation sim, Station s, double totalIncome) => Report(sim, s, totalIncome, null);

        private static StationReport Report(GameSimulation sim, Station s, double totalIncome, List<UpgradeOption> collect)
        {
            var r = new StationReport
            {
                Station = s,
                IncomePerMinute = s.RevenueRate.PerMinute,
                CityLevel = sim.CityLevels.Level(s),
                Stars = sim.Stars.Stars(s),
                UpgradeLevels = sim.Stars.Levels(s),
                LevelsToStar = LevelsToStar(sim, s),
                Crowding = Crowding(sim, s),
                Find = sim.Finds.Of(s),
            };
            List<UpgradeOption> options = Options(sim, s);
            collect?.AddRange(options);
            r.Advice = Pick(options, r.Crowded);
            r.OpenUpgrades = options.Count;
            foreach (UpgradeOption o in options) if (sim.CanAfford(o.Cost)) r.AffordableUpgrades++;
            r.Share = totalIncome > 0 ? r.IncomePerMinute / totalIncome : 0;
            return r;
        }

        /// <summary>A report for every station (in station order).</summary>
        public static List<StationReport> Build(GameSimulation sim) => Build(sim, 0, 0, out _);

        /// <summary>Reports for every station and, from the same estimates, the best buys (one pass).</summary>
        public static List<StationReport> Build(GameSimulation sim, int buyCount, double maxCost, out List<UpgradeOption> bestBuys)
        {
            double total = 0;
            foreach (Station s in sim.Network.Stations) total += s.RevenueRate.PerMinute;
            var list = new List<StationReport>(sim.Network.Stations.Count);
            List<UpgradeOption> all = buyCount > 0 ? new List<UpgradeOption>() : null;
            foreach (Station s in sim.Network.Stations) list.Add(Report(sim, s, total, all));
            bestBuys = null;
            if (all != null)
            {
                all.AddRange(GlobalOptions(sim));
                bestBuys = Rank(all, buyCount, maxCost);
            }
            return list;
        }

        private static List<UpgradeOption> Rank(List<UpgradeOption> all, int count, double maxCost)
        {
            all.RemoveAll(o => o.GainPerMinute <= 0 || o.Cost > maxCost);
            all.Sort((a, b) => a.PaybackSeconds.CompareTo(b.PaybackSeconds));
            if (all.Count > count) all.RemoveRange(count, all.Count - count);
            return all;
        }

        // ------------------------------------------------------------------ buying

        /// <summary>
        /// Spends up to a budget on the purchases that pay back soonest, one at a time (each purchase
        /// is re-estimated before the next): the given stations' upgrades, plus fleet and network
        /// upgrades when <paramref name="includeGlobal"/>. Stops when nothing that adds income fits
        /// the remaining budget. Returns how many were bought.
        /// </summary>
        private static void RemoveDefinition(List<UpgradeOption> list, UpgradeDefinition def)
        {
            for (int i = list.Count - 1; i >= 0; i--) if (list[i].Definition == def) list.RemoveAt(i);
        }

        /// <summary>Whether an option adds income, fits what is left and pays back sooner than the current pick.</summary>
        private static bool Better(GameSimulation sim, UpgradeOption o, UpgradeOption best, double left)
        {
            if (o.GainPerMinute <= 0 || o.Cost > left + 1e-6 || !sim.CanAfford(o.Cost)) return false;
            return !best.Valid || o.PaybackSeconds < best.PaybackSeconds;
        }

        public static int UpgradeMany(GameSimulation sim, IList<int> stationIds, bool includeGlobal, double budget, out double spent, int maxPurchases = 400)
        {
            spent = 0;
            int bought = 0;
            if (budget <= 0) return 0;
            var perStation = new Dictionary<int, List<UpgradeOption>>();
            if (stationIds != null)
                foreach (int id in stationIds)
                    if (id >= 0 && id < sim.Network.Stations.Count) perStation[id] = Options(sim, sim.Network.Stations[id]);
            List<UpgradeOption> global = includeGlobal ? GlobalOptions(sim) : new List<UpgradeOption>();
            while (bought < maxPurchases)
            {
                double left = budget - spent;
                var best = default(UpgradeOption);
                foreach (List<UpgradeOption> list in perStation.Values)
                    for (int i = 0; i < list.Count; i++)
                        if (Better(sim, list[i], best, left)) best = list[i];
                for (int i = 0; i < global.Count; i++)
                    if (Better(sim, global[i], best, left)) best = global[i];
                if (!best.Valid) break;
                bool ok = sim.TryPurchaseUpgrade(best.Definition.id, best.StationId);
                if (ok)
                {
                    spent += best.Cost;
                    bought++;
                }
                if (best.Global)
                {
                    // Fleet and network upgrades change every station's numbers.
                    if (!ok) RemoveDefinition(global, best.Definition);
                    else
                    {
                        global = GlobalOptions(sim);
                        foreach (int id in new List<int>(perStation.Keys)) perStation[id] = Options(sim, sim.Network.Stations[id]);
                    }
                }
                else if (ok) perStation[best.StationId] = Options(sim, sim.Network.Stations[best.StationId]);
                else RemoveDefinition(perStation[best.StationId], best.Definition);
            }
            return bought;
        }
    }
}
