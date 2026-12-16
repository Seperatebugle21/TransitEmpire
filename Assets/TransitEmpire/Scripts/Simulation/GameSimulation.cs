using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public enum ExploreBlocker { None, NotEnoughMoney, NoSitesLeft }

    public struct OfflineReport
    {
        public double Seconds;
        public double Earnings;
    }

    /// <summary>
    /// Facade over the whole simulation. The presentation layer only talks to this class:
    /// it calls <see cref="Tick"/>, issues commands (explore, upgrade, open continent) and listens
    /// to the C# events to drive visuals and audio. Contains no engine code.
    /// </summary>
    public sealed class GameSimulation
    {
        public GameData Data { get; }
        public WorldMap World { get; }
        public int Seed { get; }
        public GameClock Clock { get; }
        public TransportNetwork Network { get; } = new TransportNetwork();
        public UpgradeSystem Upgrades { get; }
        public EventSystem Events { get; }
        public Modifiers Modifiers { get; }
        public PassengerSystem Passengers { get; }
        public TrainSystem Trains { get; }
        public CityFactory Cities { get; }
        public ExplorationSystem Exploration { get; }
        public RollingRate Income { get; } = new RollingRate(60);
        public WeatherModel Weather { get; }

        public double Money { get; private set; }
        public double TotalEarned { get; private set; }
        public float PlayTime { get; private set; }
        public double BestIncomePerSecond { get; private set; }
        public bool TutorialDone { get; set; }
        public int TutorialStep { get; set; }
        public DateTime CreatedUtc { get; private set; }

        private readonly Rng _rng;

        public event Action<DiscoveryResult> CityDiscovered;
        public event Action<TrainArrival> TrainArrived;
        public event Action<string, int> UpgradePurchased;
        public event Action<double> MoneyChanged;

        private GameSimulation(GameData data, int seed, int sessionSalt)
        {
            Data = data;
            Seed = seed;
            World = WorldGenerator.Generate(seed, data.Balance.world, data.Balance.continentNames);
            Clock = new GameClock(data.Balance.time);
            Upgrades = new UpgradeSystem(data);
            Events = new EventSystem(data);
            Modifiers = new Modifiers(Upgrades, Events);
            Passengers = new PassengerSystem(data, Network, Modifiers, Clock);
            Trains = new TrainSystem(data, Network, Passengers, Modifiers, ComputeFare);
            Cities = new CityFactory(data);
            Exploration = new ExplorationSystem(data, World, Network, Cities, Upgrades);
            Weather = new WeatherModel(World);
            _rng = new Rng(MathUtil.Hash(seed, sessionSalt));
            Trains.Arrived += OnTrainArrived;
        }

        // ------------------------------------------------------------------ lifecycle

        public static GameSimulation NewGame(GameData data, int seed, DateTime nowUtc, int sessionSalt = 0)
        {
            var sim = new GameSimulation(data, seed, sessionSalt)
            {
                Money = data.Balance.economy.startingMoney,
                CreatedUtc = nowUtc,
            };
            sim.Exploration.CreateStartingCity(seed);
            sim.Network.RecomputeRouting();
            return sim;
        }

        public static GameSimulation Load(GameData data, SaveData save, DateTime nowUtc, out OfflineReport offline, int sessionSalt = 0)
        {
            var sim = new GameSimulation(data, save.seed, sessionSalt)
            {
                Money = save.money,
                TotalEarned = save.totalEarned,
                PlayTime = save.playTime,
                TutorialDone = save.tutorialDone,
                TutorialStep = save.tutorialStep,
                BestIncomePerSecond = save.stats?.bestIncomePerSecond ?? 0,
            };
            sim.CreatedUtc = ParseDate(save.createdUtc, nowUtc);
            sim.Clock.Restore(save.timeOfDay, save.day);

            foreach (int c in save.unlockedContinents) sim.Exploration.MarkUnlocked(c);
            sim.Exploration.MarkUnlocked(0);
            foreach (string name in save.usedNames) sim.Cities.MarkUsed(name);
            foreach (SavedStation st in save.stations)
            {
                if (st.site < 0 || st.site >= sim.World.Sites.Count) throw new FormatException($"Save references unknown site {st.site}.");
                sim.Exploration.RestoreStation(st);
            }
            foreach (SavedRoute r in save.routes)
            {
                if (r.a < 0 || r.b < 0 || r.a >= sim.Network.Stations.Count || r.b >= sim.Network.Stations.Count) continue;
                sim.Exploration.Connect(sim.Network.Stations[r.a], sim.Network.Stations[r.b], r.overseas);
            }
            sim.Upgrades.LoadGlobalLevels(save.globalUpgrades);
            sim.Network.RecomputeRouting();
            sim.Trains.EnsureTrainCounts();
            sim.Events.Load(save.activeEvents, save.eventCooldowns, save.nextEventIn, sim.Network, sim._rng);

            if (save.stats != null)
            {
                sim.Trains.Delivered = save.stats.passengersDelivered;
                sim.Trains.VipDelivered = save.stats.vipDelivered;
                sim.Trains.Journeys = save.stats.journeys;
                sim.Passengers.Lost = save.stats.passengersLost;
            }

            // Offline earnings: a fraction of the recent income rate, capped.
            offline = default;
            DateTime saved = ParseDate(save.savedUtc, nowUtc);
            double seconds = Math.Max(0, (nowUtc - saved).TotalSeconds);
            EconomyConfig eco = data.Balance.economy;
            seconds = Math.Min(seconds, eco.offlineMaxHours * 3600.0);
            if (seconds > 60 && save.averageIncomePerSecond > 0)
            {
                offline.Seconds = seconds;
                offline.Earnings = Math.Floor(save.averageIncomePerSecond * seconds * eco.offlineEarningsFraction);
                sim.AddMoney(offline.Earnings);
            }
            sim.Income.Prime(save.averageIncomePerSecond);
            return sim;
        }

        public SaveData CreateSave(DateTime nowUtc)
        {
            var save = new SaveData
            {
                seed = Seed,
                createdUtc = CreatedUtc.ToString("o"),
                savedUtc = nowUtc.ToString("o"),
                money = Money,
                totalEarned = TotalEarned,
                playTime = PlayTime,
                timeOfDay = Clock.TimeOfDay,
                day = Clock.Day,
                averageIncomePerSecond = Income.PerSecond,
                globalUpgrades = Upgrades.SaveGlobalLevels(),
                activeEvents = Events.Save(),
                eventCooldowns = Events.SaveCooldowns(),
                nextEventIn = Events.TimeToNextEvent,
                tutorialDone = TutorialDone,
                tutorialStep = TutorialStep,
                stats = new SavedStats
                {
                    passengersDelivered = Trains.Delivered,
                    vipDelivered = Trains.VipDelivered,
                    passengersLost = Passengers.Lost,
                    journeys = Trains.Journeys,
                    bestIncomePerSecond = BestIncomePerSecond,
                },
            };
            save.unlockedContinents.AddRange(Exploration.UnlockedContinents);
            save.usedNames.AddRange(Cities.UsedNames);
            foreach (Station s in Network.Stations)
            {
                var saved = new SavedStation
                {
                    site = s.SiteId,
                    name = s.Name,
                    theme = Data.Themes[s.ThemeIndex].id,
                    description = s.Description,
                    basePopulation = s.BasePopulation,
                    population = s.Population,
                    discoveryIndex = s.DiscoveryIndex,
                    revenue = s.RevenueTotal,
                    delivered = s.PassengersDelivered,
                    departed = s.PassengersDeparted,
                };
                for (int u = 0; u < s.UpgradeLevels.Length; u++)
                    if (s.UpgradeLevels[u] > 0) saved.upgrades[Data.Upgrades[u].id] = s.UpgradeLevels[u];
                save.stations.Add(saved);
            }
            foreach (Route r in Network.Routes) save.routes.Add(new SavedRoute { a = r.A, b = r.B, overseas = r.Overseas });
            return save;
        }

        private static DateTime ParseDate(string value, DateTime fallback)
        {
            return DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out DateTime d) ? d.ToUniversalTime() : fallback;
        }

        // ------------------------------------------------------------------ tick

        /// <summary>Advances the simulation. Large steps are split so trains never skip stations.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            const float maxStep = 0.1f;
            while (dt > 0f)
            {
                float step = Math.Min(dt, maxStep);
                dt -= step;
                Step(step);
            }
        }

        private void Step(float dt)
        {
            PlayTime += dt;
            Clock.Advance(dt);
            Events.Tick(dt, Network, _rng);
            Passengers.Tick(dt, _rng);
            Trains.Tick(dt);
            Income.Advance(dt);
            foreach (Station s in Network.Stations)
            {
                s.RevenueRate.Advance(dt);
                s.PassengerRate.Advance(dt);
            }
            double rate = Income.PerSecond;
            if (PlayTime > 60f && rate > BestIncomePerSecond) BestIncomePerSecond = rate;
        }

        /// <summary>Simulates a stretch of time quickly (used by tests and balancing tools).</summary>
        public void FastForward(float seconds, float step = 0.1f)
        {
            for (float t = 0f; t < seconds; t += step) Step(step);
        }

        // ------------------------------------------------------------------ economy

        private void OnTrainArrived(TrainArrival arrival)
        {
            if (arrival.Revenue > 0) AddMoney(arrival.Revenue);
            TrainArrived?.Invoke(arrival);
        }

        private void AddMoney(double amount)
        {
            Money += amount;
            TotalEarned += amount;
            Income.Add(amount);
            MoneyChanged?.Invoke(Money);
        }

        public bool CanAfford(double cost) => Money + 1e-6 >= cost;

        private bool TrySpend(double cost)
        {
            if (!CanAfford(cost)) return false;
            Money -= cost;
            MoneyChanged?.Invoke(Money);
            return true;
        }

        /// <summary>Ticket price for a completed journey, including type, theme, upgrades and events.</summary>
        public double ComputeFare(PassengerGroup g)
        {
            Station origin = Network.Stations[g.Origin];
            Station destination = Network.Stations[g.Destination];
            PassengerTypeDefinition type = Data.PassengerTypes[g.Type];
            double fare = Pricing.BaseFare(Data.Balance.economy, g.TripKm);
            fare *= type.fareMultiplier * g.FareMultiplier;
            fare *= Data.Themes[origin.ThemeIndex].fareMultiplier;
            if (g.CrossesOcean) fare *= Data.Balance.economy.overseasFareMultiplier;
            fare = Modifiers.Evaluate(Stats.Fare, destination, (float)fare);
            if (g.IsVip) fare = Modifiers.Evaluate(Stats.VipFare, destination, (float)fare);
            return Math.Max(1.0, fare);
        }

        // ------------------------------------------------------------------ commands

        public double NextExplorationCost => Exploration.NextCityCost;

        public ExploreBlocker CanExplore()
        {
            if (!Exploration.HasRemainingSites()) return ExploreBlocker.NoSitesLeft;
            if (!CanAfford(NextExplorationCost)) return ExploreBlocker.NotEnoughMoney;
            return ExploreBlocker.None;
        }

        public bool TryExplore(out DiscoveryResult result)
        {
            result = default;
            if (CanExplore() != ExploreBlocker.None) return false;
            double cost = NextExplorationCost;
            if (!Exploration.TryDiscover(Seed, out result)) return false;
            TrySpend(cost);
            result.Cost = cost;
            AfterNetworkChange();
            CityDiscovered?.Invoke(result);
            return true;
        }

        public int NextContinent => Exploration.NextLockedContinent;

        public bool ContinentRequirementMet(int continentId) =>
            continentId >= 0 && Network.Stations.Count >= Exploration.StationsRequiredFor(continentId);

        public bool TryOpenContinent(int continentId, out DiscoveryResult result)
        {
            result = default;
            if (continentId != NextContinent || !ContinentRequirementMet(continentId)) return false;
            double cost = Exploration.ContinentCost(continentId);
            if (!CanAfford(cost)) return false;
            if (!Exploration.TryOpenContinent(Seed, continentId, out result)) return false;
            TrySpend(cost);
            result.Cost = cost;
            AfterNetworkChange();
            CityDiscovered?.Invoke(result);
            return true;
        }

        private void AfterNetworkChange()
        {
            Network.RecomputeRouting();
            Passengers.RebuildTables();
            Passengers.RerouteAll();
            Trains.EnsureTrainCounts();
        }

        public bool TryPurchaseUpgrade(string upgradeId, int stationId)
        {
            UpgradeDefinition def = Data.Upgrade(upgradeId);
            if (def == null) return false;
            Station station = def.ParsedScope == UpgradeScope.Station && stationId >= 0 && stationId < Network.Stations.Count
                ? Network.Stations[stationId] : null;
            if (def.ParsedScope == UpgradeScope.Station && station == null) return false;
            if (Upgrades.IsMaxed(def, station)) return false;
            double cost = Upgrades.GetCost(def, station);
            if (!TrySpend(cost)) return false;
            Upgrades.SetLevel(def, station, Upgrades.GetLevel(def, station) + 1);
            Trains.EnsureTrainCounts();
            UpgradePurchased?.Invoke(upgradeId, station != null ? station.Id : -1);
            return true;
        }

        /// <summary>Debug/cheat hook used by tests and the in-editor balancing menu.</summary>
        public void GrantMoney(double amount) => AddMoney(amount);
    }
}
