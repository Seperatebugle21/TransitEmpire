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
        public CityLevels CityLevels { get; }
        public ResearchSystem Research { get; }
        public ContractSystem Contracts { get; }
        public AchievementSystem Achievements { get; }
        public LegacyBonus Legacy { get; }
        public DecisionSystem Decisions { get; }

        public double FaresEarned { get; private set; }
        public double CommerceEarned { get; private set; }
        public double RewardsEarned { get; private set; }
        /// <summary>Income per minute sampled every <see cref="HistoryInterval"/> seconds (oldest first).</summary>
        public List<float> IncomeHistory { get; } = new List<float>();
        /// <summary>Passengers delivered per minute, sampled with the income history.</summary>
        public List<float> PassengerHistory { get; } = new List<float>();
        public const float HistoryInterval = 10f;
        public const int HistoryLength = 180;
        private float _historyTimer, _logbookTimer;
        private long _historyDelivered;

        public int LinesBuilt { get; private set; }
        public double FreightEarned { get; private set; }
        public int UpgradesBought { get; private set; }
        public RollingRate FreightIncome { get; } = new RollingRate(60);
        private double _commerceBuffer;
        private float _commerceTimer;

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
        public event Action<Station, int> CityLevelUp;
        public event Action<Route> LineBuilt;
        public event Action<Contract> ContractCompleted;
        public event Action<AchievementDefinition> AchievementUnlocked;
        public event Action<ResearchDefinition> ResearchCompleted;
        public event Action<PendingDecision> DecisionPosed;
        /// <summary>A city found by the survey office on its own (no cinematic: the map just grows).</summary>
        public event Action<DiscoveryResult> AutoScouted;
        /// <summary>A station earned a star (station, stars now).</summary>
        public event Action<Station, int> StationStarred;

        // ------------------------------------------------------------------ momentum

        /// <summary>The player's rush-hour lever.</summary>
        public RushHour Rush { get; }
        /// <summary>Short-lived surprises worth tapping.</summary>
        public OpportunitySystem Opportunities { get; }
        /// <summary>Stars stations earn as they are improved.</summary>
        public StationStars Stars { get; }
        /// <summary>What is special about each city.</summary>
        public CityFinds Finds { get; }
        /// <summary>The daily reward week.</summary>
        public DailyTimetable Daily { get; }
        /// <summary>Income without rush-hour or tourist-wave boosts (what price ceilings follow).</summary>
        public RollingRate BaseIncome { get; } = new RollingRate(60);
        /// <summary>Smoothed boost-free income per second.</summary>
        public double SteadyIncome { get; private set; }
        /// <summary>The survey office: discovers cities on its own whenever one is affordable.</summary>
        public bool AutoScout { get; set; }
        /// <summary>Set false by the presentation while it must not change the network (cinematics).</summary>
        public bool AutoScoutAllowed { get; set; } = true;
        public bool AutoScoutUnlocked => Network.Stations.Count >= Data.Balance.momentum.autoScoutFromStations;
        public int AutoScoutFound { get; private set; }
        private float _autoTimer;
        private float _fareBoost = 1f;

        private GameSimulation(GameData data, int seed, int sessionSalt, ICollection<int> legacyRegions = null, ICollection<int> openedRegions = null)
        {
            Data = data;
            Seed = seed;
            World = AtlasGenerator.Generate(seed, data.Balance.world, data.Balance.atlas, data.Balance.continentNames, legacyRegions, openedRegions);
            Clock = new GameClock(data.Balance.time);
            Upgrades = new UpgradeSystem(data);
            Upgrades.StationPriceScale = st => World.WealthOf(st.ContinentId);
            Upgrades.ForeignCountries = () => ForeignCountries;
            Events = new EventSystem(data);
            Modifiers = new Modifiers(Upgrades, Events);
            Passengers = new PassengerSystem(data, Network, Modifiers, Clock);
            Trains = new TrainSystem(data, Network, Passengers, Modifiers, ComputeFare);
            Cities = new CityFactory(data);
            Exploration = new ExplorationSystem(data, World, Network, Cities, Upgrades);
            Weather = new WeatherModel(World);
            ProgressionConfig prog = data.Balance.progression;
            CityLevels = new CityLevels(prog.cityLevels);
            Research = new ResearchSystem(data);
            Research.ForeignCountries = () => ForeignCountries;
            Contracts = new ContractSystem(data, MathUtil.Hash(seed, sessionSalt, 77));
            Achievements = new AchievementSystem(data);
            Legacy = new LegacyBonus(prog.legacy);
            Decisions = new DecisionSystem(data);
            Works = new CountryWorks(data, World, id => Exploration.IsRegionUnlocked(id));
            Story = new StorySystem(data);
            TrainClasses = new TrainCatalog(World, seed);
            Logbook = new Logbook();
            Rush = new RushHour(data.Balance.momentum);
            Opportunities = new OpportunitySystem(data.Balance.momentum);
            Stars = new StationStars(data);
            Finds = new CityFinds(seed);
            Daily = new DailyTimetable(data.Balance.momentum);
            Trains.LineFactor = (stat, route) => Works.LineFactor(stat, Network.Stations[route.A], Network.Stations[route.B]);
            Trains.StationFactor = (stat, station) => Works.StationFactor(stat, station);
            Modifiers.AddSource(Works);
            Modifiers.AddSource(Decisions);
            Modifiers.AddSource(CityLevels);
            Modifiers.AddSource(Research);
            Modifiers.AddSource(Legacy);
            Modifiers.AddSource(Logbook);
            Modifiers.AddSource(Rush);
            Modifiers.AddSource(Opportunities);
            Modifiers.AddSource(Stars);
            Modifiers.AddSource(Finds);
            _rng = new Rng(MathUtil.Hash(seed, sessionSalt));
            Trains.Arrived += OnTrainArrived;
            Research.Completed += r =>
            {
                Trains.EnsureTrainCounts();
                ResearchCompleted?.Invoke(r);
            };
            Contracts.ContractCompleted += c => ContractCompleted?.Invoke(c);
            Achievements.Unlocked += a => AchievementUnlocked?.Invoke(a);
            Decisions.Posed += d => DecisionPosed?.Invoke(d);
        }

        // ------------------------------------------------------------------ lifecycle

        public static GameSimulation NewGame(GameData data, int seed, DateTime nowUtc, int sessionSalt = 0, int legacyPoints = 0)
        {
            var sim = new GameSimulation(data, seed, sessionSalt)
            {
                Money = data.Balance.economy.startingMoney * (1.0 + data.Balance.progression.legacy.startingMoneyPerPoint * Math.Max(0, legacyPoints)),
                CreatedUtc = nowUtc,
            };
            sim.Legacy.Points = Math.Max(0, legacyPoints);
            sim.Exploration.CreateStartingCity(seed);
            sim.Network.RecomputeRouting();
            sim.InitProgression();
            return sim;
        }

        private void InitProgression()
        {
            _knownLevels.Clear();
            foreach (Station s in Network.Stations) _knownLevels.Add(CityLevels.Level(s));
            if (Research.Current < 0)
            {
                for (int i = 0; i < Data.Research.Count; i++)
                    if (Research.IsAvailable(i) && (Research.Current < 0 || Data.Research[i].cost < Data.Research[Research.Current].cost)) Research.Select(i);
            }
            Contracts.Fill(this);
        }

        private readonly List<int> _knownLevels = new List<int>();

        public static GameSimulation Load(GameData data, SaveData save, DateTime nowUtc, out OfflineReport offline, int sessionSalt = 0)
        {
            // Countries opened by the first atlas keep their original land (no terrain style).
            var legacy = new List<int>();
            if (save.legacyRegions != null) foreach (int r in save.legacyRegions) if (r > 0) legacy.Add(r);
            var opened = new List<int> { 0 };
            if (save.unlockedRegions != null) opened.AddRange(save.unlockedRegions);
            var sim = new GameSimulation(data, save.seed, sessionSalt, legacy, opened)
            {
                Money = save.money,
                TotalEarned = save.totalEarned,
                PlayTime = save.playTime,
                TutorialDone = save.tutorialDone,
                TutorialStep = save.tutorialStep,
                BestIncomePerSecond = save.stats?.bestIncomePerSecond ?? 0,
            };
            sim.CreatedUtc = ParseUtc(save.createdUtc, nowUtc);
            sim.Clock.Restore(save.timeOfDay, save.day);

            if (save.unlockedRegions != null) foreach (int r in save.unlockedRegions) sim.Exploration.MarkRegionUnlocked(r);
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
            sim.Works.Load(save.countryWorks);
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

            // Offline earnings: a fraction of the recent income rate, capped. Only real elapsed time
            // counts: a clock set backwards or a reopen within a minute pays nothing.
            sim.Income.Prime(save.averageIncomePerSecond);
            double steady = save.steadyIncome >= 0 ? save.steadyIncome : save.averageIncomePerSecond;
            sim.BaseIncome.Prime(steady);
            sim.SteadyIncome = Math.Max(0, steady);
            sim.Exploration.CeilingRate = sim.SteadyIncome;
            DateTime saved = ParseUtc(save.savedUtc, nowUtc);
            offline = sim.GrantOfflineEarnings((nowUtc - saved).TotalSeconds, save.averageIncomePerSecond);

            sim.Legacy.Points = Math.Max(0, save.legacyPoints);
            sim.LinesBuilt = save.linesBuilt;
            sim.FreightEarned = save.freightEarned;
            sim.UpgradesBought = save.upgradesBought;
            sim.Research.Load(save.research);
            sim.Achievements.Load(save.achievements);
            sim.Contracts.Load(save.contracts, save.contractsCompleted, save.contractSwapCooldown, sim.Network.Stations.Count, sessionSalt);
            sim.Decisions.Load(save.decisions, sim.Network.Stations.Count);
            sim.FaresEarned = save.faresEarned;
            sim.CommerceEarned = save.commerceEarned;
            sim.RewardsEarned = save.rewardsEarned;
            if (save.incomeHistory != null) sim.IncomeHistory.AddRange(save.incomeHistory);
            if (save.passengerHistory != null) sim.PassengerHistory.AddRange(save.passengerHistory);
            sim._historyDelivered = sim.Trains.Delivered;
            sim.Trains.EnsureTrainCounts();
            sim.Story.Load(save.storyTold, sim);
            sim.Logbook.Load(save.spottedTrains, save.spottedStations);
            sim.Rush.Load(save.rushRemaining, save.rushCooldown, save.rushCalled);
            sim.Opportunities.Load(save.opportunitiesCollected, save.opportunitiesMissed);
            sim.Daily.Load(save.dailyLast, save.dailyStreak, save.dailyBest);
            sim.AutoScout = save.autoScout;
            sim.AutoScoutFound = save.autoScoutFound;
            sim.InitProgression();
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
                research = Research.Save(),
                contracts = Contracts.Save(),
                contractsCompleted = Contracts.CompletedCount,
                contractSwapCooldown = Contracts.SwapCooldown,
                achievements = Achievements.Save(),
                linesBuilt = LinesBuilt,
                freightEarned = FreightEarned,
                upgradesBought = UpgradesBought,
                legacyPoints = Legacy.Points,
                decisions = Decisions.Save(),
                faresEarned = FaresEarned,
                commerceEarned = CommerceEarned,
                rewardsEarned = RewardsEarned,
                incomeHistory = new List<float>(IncomeHistory),
                passengerHistory = new List<float>(PassengerHistory),
                steadyIncome = SteadyIncome,
                rushRemaining = Rush.Remaining,
                rushCooldown = Rush.Cooldown,
                rushCalled = Rush.Called,
                opportunitiesCollected = Opportunities.Collected,
                opportunitiesMissed = Opportunities.Missed,
                dailyLast = Daily.LastClaim,
                dailyStreak = Daily.Streak,
                dailyBest = Daily.BestStreak,
                autoScout = AutoScout,
                autoScoutFound = AutoScoutFound,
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
            save.countryWorks = Works.Save();
            save.storyTold = Story.Save();
            save.spottedTrains = Logbook.SaveTrains();
            save.spottedStations = Logbook.SaveStations();
            save.unlockedRegions = new List<int>(Exploration.UnlockedRegions);
            save.unlockedRegions.Sort();
            save.legacyRegions = new List<int>();
            foreach (Region r in World.Regions) if (r.Id > 0 && r.Generated && r.Terrain == null) save.legacyRegions.Add(r.Id);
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

        /// <summary>
        /// Reads a stored timestamp as UTC. Saves write the round-trip form ("o", with a Z); a string
        /// without zone information is taken as UTC as well, never as device-local time (reading it
        /// as local is what used to add the UTC offset, an hour in Central Europe, to every absence).
        /// </summary>
        public static DateTime ParseUtc(string value, DateTime fallback)
        {
            if (string.IsNullOrEmpty(value)) return fallback;
            const System.Globalization.DateTimeStyles styles =
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal;
            return DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, styles, out DateTime d)
                ? DateTime.SpecifyKind(d, DateTimeKind.Utc)
                : fallback;
        }

        /// <summary>
        /// Pays for time the game did not run (closed, or suspended in the background): a fraction of
        /// the recent income rate, capped at the configured hours. Absences of a minute or less pay
        /// nothing. Returns what was paid.
        /// </summary>
        public OfflineReport GrantOfflineEarnings(double seconds, double incomePerSecond = -1)
        {
            var report = default(OfflineReport);
            if (double.IsNaN(seconds) || seconds <= 60) return report;
            double rate = incomePerSecond >= 0 ? incomePerSecond : Income.PerSecond;
            if (rate <= 0 || double.IsNaN(rate) || double.IsInfinity(rate)) return report;
            EconomyConfig eco = Data.Balance.economy;
            report.Seconds = Math.Min(seconds, eco.offlineMaxHours * 3600.0);
            report.Earnings = Math.Floor(rate * report.Seconds * eco.offlineEarningsFraction);
            // A windfall, not live income: counting it as income would inflate the rate that the
            // next absence is paid from.
            if (report.Earnings > 0) AddMoney(report.Earnings, false);
            return report;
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
            Rush.Tick(dt);
            Opportunities.Tick(dt, this, _rng);
            _fareBoost = Rush.FareFactor * Opportunities.FareFactor;
            Passengers.Tick(dt, _rng);
            Trains.Tick(dt);
            Income.Advance(dt);
            BaseIncome.Advance(dt);
            FreightIncome.Advance(dt);
            foreach (Station s in Network.Stations)
            {
                s.RevenueRate.Advance(dt);
                s.PassengerRate.Advance(dt);
            }
            float flat = 0f;
            foreach (Station s in Network.Stations) flat += Modifiers.EvaluateUpgradesOnly(Stats.ResearchFlat, s, 0f);
            Research.Tick(dt, Network.Stations.Count, Modifiers, flat);
            Decisions.Tick(dt, this, _rng);
            _logbookTimer += dt;
            if (_logbookTimer >= 2f)
            {
                _logbookTimer = 0f;
                Logbook.Observe(this);
            }
            _historyTimer += dt;
            if (_historyTimer >= HistoryInterval)
            {
                _historyTimer -= HistoryInterval;
                IncomeHistory.Add((float)Income.PerMinute);
                PassengerHistory.Add((Trains.Delivered - _historyDelivered) * (60f / HistoryInterval));
                _historyDelivered = Trains.Delivered;
                if (IncomeHistory.Count > HistoryLength) IncomeHistory.RemoveAt(0);
                if (PassengerHistory.Count > HistoryLength) PassengerHistory.RemoveAt(0);
            }
            Contracts.Tick(dt);
            Achievements.Tick(dt, this);
            TickCommerce(dt);
            double rate = Income.PerSecond;
            if (PlayTime > 60f && rate > BestIncomePerSecond) BestIncomePerSecond = rate;
            TickPace(dt);
        }

        private void TickPace(float dt)
        {
            MomentumConfig cfg = Data.Balance.momentum;
            double baseRate = BaseIncome.PerSecond;
            double k = 1.0 - Math.Exp(-dt / Math.Max(1f, cfg.steadyIncomeSmoothing));
            SteadyIncome += (baseRate - SteadyIncome) * k;
            if (double.IsNaN(SteadyIncome) || SteadyIncome < 0) SteadyIncome = 0;
            Exploration.CeilingRate = SteadyIncome;

            _autoTimer += dt;
            if (_autoTimer < 1f) return;
            _autoTimer = 0f;
            if (!AutoScout || !AutoScoutAllowed || !AutoScoutUnlocked || CanExplore() != ExploreBlocker.None) return;
            if (TryExplore(out DiscoveryResult found))
            {
                AutoScoutFound++;
                AutoScouted?.Invoke(found);
            }
        }

        /// <summary>Calls a rush hour if the crews are ready.</summary>
        public bool TryCallRush() => Network.Stations.Count >= 2 && Rush.Trigger();

        /// <summary>Claims the opportunity on screen and pays it out.</summary>
        public bool TryCollectOpportunity(out OpportunityReward reward)
        {
            reward = default;
            if (!Opportunities.Take(out Opportunity o, _rng)) return false;
            reward.Kind = o.Kind;
            reward.StationId = o.StationId;
            double city = NextExplorationCost;
            switch (o.Kind)
            {
                case OpportunityKind.Investor:
                    reward.Money = Math.Max(SteadyIncome * _rng.Range(240f, 360f), city * 0.6);
                    break;
                case OpportunityKind.TouristWave:
                    Opportunities.StartFrenzy();
                    reward.FrenzySeconds = Data.Balance.momentum.frenzySeconds;
                    break;
                case OpportunityKind.FreeCity:
                    if (TryExploreFree(out DiscoveryResult found))
                    {
                        reward.FreeCity = true;
                        reward.Discovery = found;
                    }
                    else
                    {
                        reward.Kind = OpportunityKind.Luggage;
                        reward.Money = Math.Max(SteadyIncome * _rng.Range(60f, 120f), city * 0.12);
                    }
                    break;
                case OpportunityKind.Inventor:
                    reward.Research = Math.Round(Math.Max(5f, Research.LastRate * 120f));
                    Research.AddPoints(reward.Research);
                    break;
                case OpportunityKind.SpareCrew:
                    Rush.Recharge();
                    break;
                default:
                    reward.Money = Math.Max(SteadyIncome * _rng.Range(60f, 120f), city * 0.12);
                    break;
            }
            if (reward.Money > 0)
            {
                reward.Money = Pricing.RoundNicely(reward.Money);
                GrantReward(reward.Money);
            }
            return true;
        }

        /// <summary>Discovers a city without paying for it (a scout's tip).</summary>
        public bool TryExploreFree(out DiscoveryResult result)
        {
            result = default;
            if (!Exploration.HasRemainingSites()) return false;
            if (!Exploration.TryDiscover(Seed, out result)) return false;
            result.Cost = 0;
            AfterNetworkChange();
            Contracts.OnDiscovery(this);
            CityDiscovered?.Invoke(result);
            return true;
        }

        public DailyReward DailyPreview(DateTime localToday) =>
            Daily.Preview(localToday, SteadyIncome, NextExplorationCost, Research.LastRate);

        /// <summary>Claims today's timetable reward (once per local calendar day).</summary>
        public bool TryClaimDaily(DateTime localToday, out DailyReward reward)
        {
            reward = default;
            if (Network.Stations.Count < 2 || !Daily.CanClaim(localToday)) return false;
            reward = DailyPreview(localToday);
            Daily.MarkClaimed(localToday, reward.Streak);
            if (reward.Money > 0) GrantReward(reward.Money);
            if (reward.Research > 0) Research.AddPoints(reward.Research);
            if (reward.Rush) Rush.Recharge();
            return true;
        }

        /// <summary>Seconds until the next city is affordable at the steady income (0 if now, −1 if never).</summary>
        public double SecondsToNextCity()
        {
            double missing = NextExplorationCost - Money;
            if (missing <= 0) return 0;
            double rate = Math.Max(Income.PerSecond, SteadyIncome);
            return rate > 0 ? missing / rate : -1;
        }

        /// <summary>Simulates a stretch of time quickly (used by tests and balancing tools).</summary>
        public void FastForward(float seconds, float step = 0.1f)
        {
            for (float t = 0f; t < seconds; t += step) Step(step);
        }

        // ------------------------------------------------------------------ economy

        private void OnTrainArrived(TrainArrival arrival)
        {
            arrival.FreightRevenue = ComputeFreight(arrival);
            if (arrival.FreightRevenue > 0)
            {
                FreightEarned += arrival.FreightRevenue;
                FreightIncome.Add(arrival.FreightRevenue);
                Station st = Network.Stations[arrival.StationId];
                st.RevenueTotal += arrival.FreightRevenue;
                st.RevenueRate.Add(arrival.FreightRevenue);
            }
            double total = arrival.Revenue + arrival.FreightRevenue;
            FaresEarned += arrival.Revenue;
            if (total > 0) BaseIncome.Add(arrival.Revenue / Math.Max(1f, _fareBoost) + arrival.FreightRevenue);
            if (total > 0) AddMoney(total);
            if (arrival.Delivered > 0) Research.OnDelivered(arrival.Delivered, Modifiers);
            CheckCityLevel(arrival.StationId);
            if (arrival.RouteId >= 0 && arrival.RouteId < Network.Routes.Count)
            {
                // The departure end of the leg also gained travellers when this train boarded there.
                Route r = Network.Routes[arrival.RouteId];
                CheckCityLevel(r.Other(arrival.StationId));
            }
            Contracts.OnArrival(this, arrival);
            TrainArrived?.Invoke(arrival);
        }

        private void CheckCityLevel(int stationId)
        {
            if (stationId < 0 || stationId >= Network.Stations.Count) return;
            while (_knownLevels.Count < Network.Stations.Count) _knownLevels.Add(CityLevels.Level(Network.Stations[_knownLevels.Count]));
            Station s = Network.Stations[stationId];
            int level = CityLevels.Level(s);
            if (level <= _knownLevels[stationId]) return;
            _knownLevels[stationId] = level;
            CityLevelUp?.Invoke(s, level);
            Contracts.CheckCompleted(this);
        }

        private void AddMoney(double amount, bool countsAsFares = true)
        {
            Money += amount;
            TotalEarned += amount;
            // Rewards and grants are windfalls: they do not count as income or towards fare contracts.
            if (countsAsFares)
            {
                Income.Add(amount);
                Contracts?.OnEarned(this, amount);
            }
            MoneyChanged?.Invoke(Money);
        }

        /// <summary>Pays a completed contract (called by the contract board).</summary>
        internal void PayContract(Contract c)
        {
            if (c.Reward > 0) { AddMoney(c.Reward, false); RewardsEarned += c.Reward; }
            if (c.ResearchReward > 0) Research.AddPoints(c.ResearchReward);
        }

        /// <summary>One-off rewards (achievements). Counted as earnings.</summary>
        internal void GrantReward(double amount)
        {
            AddMoney(amount, false);
            RewardsEarned += amount;
        }

        // ------------------------------------------------------------------ freight & commerce

        /// <summary>
        /// Goods carried on the leg that just ended: tonnage depends on what the origin city
        /// produces and the destination consumes, revenue on the distance travelled.
        /// </summary>
        public double ComputeFreight(TrainArrival arrival)
        {
            if (!Research.FreightUnlocked || arrival.RouteId < 0 || arrival.RouteId >= Network.Routes.Count) return 0;
            Route route = Network.Routes[arrival.RouteId];
            Station to = Network.Stations[arrival.StationId];
            Station from = Network.Stations[route.Other(arrival.StationId)];
            double tonnes = FreightTonnes(from, to);
            if (tonnes <= 0) return 0;
            FreightConfig cfg = Data.Balance.progression.freight;
            double revenue = tonnes * cfg.ratePerKm * Math.Pow(Math.Max(1f, route.Length), 0.9);
            return Math.Round(Modifiers.Evaluate(Stats.Freight, to, (float)revenue));
        }

        public double FreightTonnes(Station from, Station to)
        {
            FreightConfig cfg = Data.Balance.progression.freight;
            cfg.produces.TryGetValue(Data.Themes[from.ThemeIndex].id, out float p);
            cfg.consumes.TryGetValue(Data.Themes[to.ThemeIndex].id, out float c);
            double supply = Modifiers.EvaluateUpgradesOnly(Stats.FreightSupply, from, 1f);
            return cfg.baseTonnes * supply * Math.Sqrt(p * c + 0.1) * Math.Sqrt(Math.Max(0.2, from.Population / 100000.0));
        }

        /// <summary>Shop takings per second at a station.</summary>
        public double ShopIncome(Station s)
        {
            float levels = Modifiers.EvaluateUpgradesOnly(Stats.ShopIncome, s, 0f);
            if (levels <= 0f) return 0;
            return levels * Data.Balance.progression.commerce.shopPerTraveller * s.PassengerRate.PerSecond;
        }

        /// <summary>Hotel income per second at a station.</summary>
        public double HotelIncome(Station s)
        {
            float levels = Modifiers.EvaluateUpgradesOnly(Stats.HotelIncome, s, 0f);
            if (levels <= 0f) return 0;
            ThemeDefinition theme = Data.Themes[s.ThemeIndex];
            theme.attractiveness.TryGetValue("tourist", out float tourism);
            if (tourism <= 0f) tourism = 1f;
            return levels * Data.Balance.progression.commerce.hotelPerSecond * Math.Sqrt(s.Population / 100000.0) * tourism;
        }

        private void TickCommerce(float dt)
        {
            foreach (Station s in Network.Stations)
            {
                double income = (ShopIncome(s) + HotelIncome(s)) * dt;
                if (income <= 0) continue;
                _commerceBuffer += income;
                s.RevenueTotal += income;
                s.RevenueRate.Add(income);
            }
            _commerceTimer += dt;
            if (_commerceTimer >= 1f && _commerceBuffer > 0)
            {
                _commerceTimer = 0f;
                double pay = _commerceBuffer;
                _commerceBuffer = 0;
                CommerceEarned += pay;
                BaseIncome.Add(pay);
                AddMoney(pay);
            }
        }

        // ------------------------------------------------------------------ lines

        /// <summary>Nearby stations on the same continent that a new line from this station could reach.</summary>
        public List<Station> LineCandidates(int stationId)
        {
            var result = new List<Station>();
            if (stationId < 0 || stationId >= Network.Stations.Count) return result;
            Station from = Network.Stations[stationId];
            LineConfig cfg = Data.Balance.progression.lines;
            foreach (Station s in Network.Stations)
            {
                if (s.Id == from.Id || s.ContinentId != from.ContinentId || Connected(from, s)) continue;
                if (Vec2.Distance(from.Position, s.Position) > cfg.maxLengthKm) continue;
                result.Add(s);
            }
            result.Sort((a, b) => Vec2.SqrDistance(a.Position, from.Position).CompareTo(Vec2.SqrDistance(b.Position, from.Position)));
            if (result.Count > cfg.candidates) result.RemoveRange(cfg.candidates, result.Count - cfg.candidates);
            return result;
        }

        public bool Connected(Station a, Station b)
        {
            foreach (int id in a.RouteIds)
                if (Network.Routes[id].Other(a.Id) == b.Id) return true;
            return false;
        }

        public double LineCost(Station a, Station b)
        {
            LineConfig cfg = Data.Balance.progression.lines;
            float km = Vec2.Distance(a.Position, b.Position);
            double cost = cfg.baseCost + cfg.costPerKm * Math.Pow(km, cfg.costExponent);
            cost = Modifiers.Evaluate(Stats.LineCost, null, (float)cost);
            return Math.Round(cost / 10) * 10;
        }

        public bool TryBuildLine(int fromId, int toId)
        {
            if (fromId < 0 || toId < 0 || fromId >= Network.Stations.Count || toId >= Network.Stations.Count || fromId == toId) return false;
            Station a = Network.Stations[fromId], b = Network.Stations[toId];
            if (a.ContinentId != b.ContinentId || Connected(a, b)) return false;
            if (Vec2.Distance(a.Position, b.Position) > Data.Balance.progression.lines.maxLengthKm) return false;
            double cost = LineCost(a, b);
            if (!TrySpend(cost)) return false;
            Route route = Exploration.Connect(a, b, false);
            LinesBuilt++;
            AfterNetworkChange();
            LineBuilt?.Invoke(route);
            return true;
        }

        // ------------------------------------------------------------------ legacy

        public bool LegacyAvailable => TotalEarned >= Data.Balance.progression.legacy.unlockEarnings;

        /// <summary>Legacy points a new railway founded now would add.</summary>
        public int PendingLegacyPoints
        {
            get
            {
                if (!LegacyAvailable) return 0;
                return (int)Math.Floor(Math.Sqrt(TotalEarned / Data.Balance.progression.legacy.divisor));
            }
        }

        // ------------------------------------------------------------------ metrics

        public double Metric(string id)
        {
            switch (id)
            {
                case Metrics.Stations: return Network.Stations.Count;
                case Metrics.Lines: return Network.Routes.Count;
                case Metrics.Delivered: return Trains.Delivered;
                case Metrics.VipDelivered: return Trains.VipDelivered;
                case Metrics.TotalEarned: return TotalEarned;
                case Metrics.IncomePerMinute: return Income.PerMinute;
                case Metrics.Continents: return Exploration.UnlockedCount;
                case Metrics.Regions: return Exploration.UnlockedRegionCount;
                case Metrics.MaxCityLevel:
                {
                    int best = 0;
                    foreach (Station s in Network.Stations) best = Math.Max(best, CityLevels.Level(s));
                    return best;
                }
                case Metrics.Research: return Research.CompletedCount;
                case Metrics.Contracts: return Contracts.CompletedCount;
                case Metrics.LinesBuilt: return LinesBuilt;
                case Metrics.Freight: return FreightEarned;
                case Metrics.Upgrades: return UpgradesBought;
                case Metrics.Legacy: return Legacy.Points;
                case Metrics.Decisions: return Decisions.Answered;
                case Metrics.Rushes: return Rush.Called;
                case Metrics.Opportunities: return Opportunities.Collected;
                case Metrics.MaxStars:
                {
                    int best = 0;
                    foreach (Station s in Network.Stations) best = Math.Max(best, Stars.Stars(s));
                    return best;
                }
                case Metrics.Finds: return Finds.Count(this, FindRarity.Rare) + Finds.Count(this, FindRarity.Legendary);
                case Metrics.Legendary: return Finds.Count(this, FindRarity.Legendary);
                case Metrics.Streak: return Daily.BestStreak;
                case Metrics.Surveyed: return AutoScoutFound;
                case Metrics.Landmarks:
                {
                    int n = 0;
                    foreach (Station s in Network.Stations) n += LandmarksBuilt(s);
                    return n;
                }
                default: return 0;
            }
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
            fare *= World.WealthOf(origin.ContinentId);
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
            Contracts.OnDiscovery(this);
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
            Contracts.OnDiscovery(this);
            CityDiscovered?.Invoke(result);
            return true;
        }

        // ------------------------------------------------------------------ countries

        /// <summary>The next country of the atlas that can be opened, or -1.</summary>
        public int NextRegion => Exploration.NextLockedRegion;

        public double RegionCost(int regionId) => Exploration.RegionCost(regionId);

        public int StationsRequiredForRegion(int regionId) => Exploration.StationsRequiredForRegion(regionId);

        /// <summary>A new country needs every continent of the open countries reached and enough stations.</summary>
        public bool RegionRequirementMet(int regionId) =>
            regionId > 0 && Exploration.AllOpenRegionsExplored && Network.Stations.Count >= Exploration.StationsRequiredForRegion(regionId);

        public bool TryOpenRegion(int regionId, out DiscoveryResult result)
        {
            result = default;
            if (regionId != NextRegion || !RegionRequirementMet(regionId)) return false;
            if (ExtendWorldSynchronously && !RegionReady(regionId)) ExtendWorldNow();
            if (!RegionReady(regionId)) return false;
            double cost = RegionCost(regionId);
            if (!CanAfford(cost)) return false;
            if (!Exploration.TryOpenRegion(Seed, regionId, out result)) return false;
            TrySpend(cost);
            result.Cost = cost;
            AfterNetworkChange();
            Research.PickNextIfIdle();
            Contracts.OnDiscovery(this);
            if (ExtendWorldSynchronously) ExtendWorldNow();
            CityDiscovered?.Invoke(result);
            return true;
        }

        // ------------------------------------------------------------------ atlas streaming

        /// <summary>
        /// When true (tests, tools) the atlas generates newly needed countries on the spot. The game
        /// sets it false and generates them on a worker thread instead (see <see cref="WorldBehind"/>).
        /// </summary>
        public bool ExtendWorldSynchronously { get; set; } = true;

        /// <summary>Highest country id the opened countries need generated (neighbours and the next one).</summary>
        public int WorldRequiredThrough => AtlasGenerator.RequiredThrough(World, Exploration.UnlockedRegions);

        /// <summary>True while countries that should be visible have not been generated yet.</summary>
        public bool WorldBehind => World.Atlas != null && World.GeneratedRegions <= WorldRequiredThrough;

        public bool RegionReady(int regionId) => regionId >= 0 && regionId < World.Regions.Count && World.Regions[regionId].Generated;

        /// <summary>Raised after countries were added to the atlas (views rebuild terrain, mist and towns).</summary>
        public event Action WorldExtended;

        /// <summary>Generates every country the atlas needs right now, on this thread.</summary>
        public void ExtendWorldNow()
        {
            if (!WorldBehind) return;
            AtlasGenerator.EnsureThrough(World, WorldRequiredThrough);
            WorldExtended?.Invoke();
        }

        /// <summary>Attaches countries generated elsewhere (in id order, starting at the next missing one).</summary>
        public void AttachGeneratedRegions(int from, WorldMap[] data)
        {
            if (data == null || from != World.GeneratedRegions) return;
            for (int i = 0; i < data.Length; i++) AtlasGenerator.Attach(World, from + i, data[i]);
            if (data.Length > 0) WorldExtended?.Invoke();
        }

        private void AfterNetworkChange()
        {
            Network.RecomputeRouting();
            Passengers.RebuildTables();
            Passengers.RerouteAll();
            Trains.EnsureTrainCounts();
            while (_knownLevels.Count < Network.Stations.Count) _knownLevels.Add(CityLevels.Level(Network.Stations[_knownLevels.Count]));
        }

        /// <summary>Foreign countries open (the home country does not count).</summary>
        public int ForeignCountries => Math.Max(0, Exploration.UnlockedRegionCount - 1);

        /// <summary>Whether enough foreign countries are open for an upgrade (otherwise it is not shown at all).</summary>
        public bool CountryRequirementMet(UpgradeDefinition def) => def != null && ForeignCountries >= def.requiresRegions;

        /// <summary>Whether an upgrade's research and country requirements are met.</summary>
        public bool UpgradeUnlocked(UpgradeDefinition def) =>
            def != null && Research.IsDone(def.requires) && ForeignCountries >= def.requiresRegions;

        // ------------------------------------------------------------------ landmarks

        public int LandmarkSlots(Station s)
        {
            LandmarkConfig cfg = Data.Balance.progression.landmarks;
            int level = CityLevels.Level(s), slots = cfg.baseSlots;
            foreach (int l in cfg.extraSlotLevels) if (level >= l) slots++;
            return slots;
        }

        public int LandmarksBuilt(Station s)
        {
            int count = 0;
            for (int i = 0; i < Data.Upgrades.Count; i++)
                if (Data.Upgrades[i].IsLandmark && s.UpgradeLevels[i] > 0) count++;
            return count;
        }

        /// <summary>Whether a landmark could be placed in this city (a free slot and not built yet).</summary>
        public bool LandmarkSlotFree(UpgradeDefinition def, Station s) =>
            !def.IsLandmark || s == null || Upgrades.GetLevel(def, s) > 0 || LandmarksBuilt(s) < LandmarkSlots(s);

        // ------------------------------------------------------------------ decisions

        public bool CanAffordDecision(int option) => CanAfford(Decisions.OptionCost(option));

        public bool TryResolveDecision(int option, out DecisionOutcome outcome)
        {
            outcome = default;
            PendingDecision pending = Decisions.Pending;
            if (pending == null) return false;
            double cost = Decisions.OptionCost(option), reward = Decisions.OptionReward(option);
            if (!CanAfford(cost)) return false;
            if (!Decisions.Resolve(this, option, _rng, out outcome)) return false;
            if (cost > 0) TrySpend(cost);
            if (reward > 0) { AddMoney(reward, false); RewardsEarned += reward; }
            if (outcome.Research > 0)
            {
                outcome.Research *= (float)Math.Sqrt(Math.Max(1, Network.Stations.Count));
                Research.AddPoints(outcome.Research);
            }
            return true;
        }

        /// <summary>National works of every country (only those of opened countries can be bought).</summary>
        public CountryWorks Works { get; }

        /// <summary>The story told as the railway grows (chapters, journal).</summary>
        public StorySystem Story { get; }

        /// <summary>Every train class of every country's railway.</summary>
        public TrainCatalog TrainClasses { get; }

        /// <summary>Train classes and station types seen so far.</summary>
        public Logbook Logbook { get; }

        /// <summary>The country a line belongs to: the one its first station stands in.</summary>
        public int RegionOfRoute(Route route)
        {
            Region r = World.RegionOfContinent(Network.Stations[route.A].ContinentId);
            return r != null ? r.Id : 0;
        }

        /// <summary>The class a train runs as (its line's country, the fleet generation, and the train's id).</summary>
        public TrainClass ClassOf(Train t)
        {
            if (t == null || t.RouteId < 0 || t.RouteId >= Network.Routes.Count) return null;
            return TrainClasses.ClassFor(t.Id, RegionOfRoute(Network.Routes[t.RouteId]), Research.TrainModelLevel);
        }

        /// <summary>The station building a city has now (its architecture never changes; its grade follows the city).</summary>
        public StationType StationTypeOf(Station s)
        {
            if (s == null) return null;
            Region r = World.RegionOfContinent(s.ContinentId);
            int culture = r != null ? Math.Max(0, Math.Min(StationCatalog.Cultures - 1, r.Style)) : 0;
            string theme = s.ThemeIndex >= 0 && s.ThemeIndex < Data.Themes.Count ? Data.Themes[s.ThemeIndex].id : "";
            int archetype = StationCatalog.ArchetypeFor(theme, s.Features, MathUtil.Hash(Seed, s.SiteId));
            return StationCatalog.Create(culture, archetype, StationCatalog.GradeFor(CityLevels.Level(s)));
        }

        public bool TryPurchaseCountryWork(string workId)
        {
            CountryWork work = Works.Get(workId);
            if (work == null || !Works.IsAvailable(work) || Works.IsMaxed(work)) return false;
            if (!TrySpend(Works.Cost(work))) return false;
            Works.Raise(work);
            UpgradesBought++;
            UpgradePurchased?.Invoke(workId, -1);
            Contracts.OnUpgrade(this);
            return true;
        }

        public bool TryPurchaseUpgrade(string upgradeId, int stationId)
        {
            UpgradeDefinition def = Data.Upgrade(upgradeId);
            if (def == null || !UpgradeUnlocked(def)) return false;
            Station station = def.ParsedScope == UpgradeScope.Station && stationId >= 0 && stationId < Network.Stations.Count
                ? Network.Stations[stationId] : null;
            if (def.ParsedScope == UpgradeScope.Station && station == null) return false;
            if (!LandmarkSlotFree(def, station)) return false;
            if (Upgrades.IsMaxed(def, station)) return false;
            double cost = Upgrades.GetCost(def, station);
            if (!TrySpend(cost)) return false;
            int starsBefore = station != null ? Stars.Stars(station) : 0;
            Upgrades.SetLevel(def, station, Upgrades.GetLevel(def, station) + 1);
            Trains.EnsureTrainCounts();
            if (station != null)
            {
                int starsAfter = Stars.Stars(station);
                if (starsAfter > starsBefore) StationStarred?.Invoke(station, starsAfter);
            }
            UpgradesBought++;
            UpgradePurchased?.Invoke(upgradeId, station != null ? station.Id : -1);
            Contracts.OnUpgrade(this);
            return true;
        }

        /// <summary>Debug/cheat hook used by tests and the in-editor balancing menu.</summary>
        public void GrantMoney(double amount) => AddMoney(amount, false);
    }
}
