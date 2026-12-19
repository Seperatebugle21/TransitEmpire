using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    // Plain data definitions, deserialised from the JSON files in Resources/Data.
    // Every gameplay number lives in data so designers can rebalance without touching code,
    // and new themes, events, upgrades and passenger types can be added by editing JSON.

    [Serializable]
    public class BalanceConfig
    {
        public WorldConfig world = new WorldConfig();
        public EconomyConfig economy = new EconomyConfig();
        public ExplorationConfig exploration = new ExplorationConfig();
        public PassengerConfig passengers = new PassengerConfig();
        public TrainConfig trains = new TrainConfig();
        public StationConfig stations = new StationConfig();
        public EventScheduleConfig events = new EventScheduleConfig();
        public TimeConfig time = new TimeConfig();
        public ProgressionConfig progression = new ProgressionConfig();
        public AtlasConfig atlas = new AtlasConfig();
        public MomentumConfig momentum = new MomentumConfig();
        public List<string> continentNames = new List<string>();
    }

    /// <summary>
    /// Pace and play: what keeps the railway moving between big purchases. Ceilings keep the next
    /// goal minutes away (a price never exceeds that many seconds of steady income); rush hour is the
    /// player's own lever; opportunities are short-lived surprises worth tapping; stars reward
    /// investing in one station; the daily timetable rewards coming back.
    /// </summary>
    [Serializable]
    public class MomentumConfig
    {
        /// <summary>A new city never costs more than this many seconds of steady income.</summary>
        public float cityCeilingSeconds = 150f;
        /// <summary>The ceiling only applies once the railway has this many stations.</summary>
        public int ceilingFromStations = 6;
        /// <summary>How much of the excess over the ceiling is still asked (0 = hard cap, 1 = no ceiling).</summary>
        public float ceilingSoftness = 0.25f;
        public float continentCeilingSeconds = 540f;
        public float regionCeilingSeconds = 1500f;
        /// <summary>Smoothing time of the steady income the ceilings are measured against.</summary>
        public float steadyIncomeSmoothing = 45f;

        public float rushSeconds = 40f;
        public float rushCooldown = 180f;
        public float rushFare = 2f;
        public float rushSpeed = 1.5f;

        public float opportunityFirst = 25f;
        public float opportunityMin = 45f;
        public float opportunityMax = 105f;
        public float opportunityLifetime = 15f;
        public float frenzySeconds = 30f;
        public float frenzyFare = 3f;

        public List<int> starThresholds = new List<int> { 10, 25, 45, 70, 100, 140 };
        public float farePerStar = 0.5f;

        /// <summary>Daily timetable rewards in minutes of steady income, day 1 to 7 (then it repeats).</summary>
        public List<float> dailyMinutes = new List<float> { 5f, 8f, 12f, 16f, 20f, 25f, 40f };

        public int autoScoutFromStations = 12;
    }

    /// <summary>
    /// The atlas: a grid of region-sized countries around the home country. Changing the layout
    /// changes which countries exist in existing saves (the home country never changes).
    /// </summary>
    [Serializable]
    public class AtlasConfig
    {
        public int columns = 5;
        public int rows = 3;
        public int homeColumn = 2;
        public int homeRow = 1;
        /// <summary>The first atlas (5×3, home at 2,1): kept as the inner block so its countries and
        /// their order never change.</summary>
        public int legacyColumns = 5;
        public int legacyRows = 3;
        public int legacyHomeColumn = 2;
        public int legacyHomeRow = 1;
        public List<string> regionNames = new List<string>();
        /// <summary>Names for the countries beyond the first list.</summary>
        public List<string> regionNamesExtra = new List<string>();
        /// <summary>From this country id on, prices and station requirements grow more gently
        /// (the outer ring of the atlas would otherwise be out of reach).</summary>
        public int lateRegionFrom = 15;
        public float lateCostGrowth = 2.3f;
        public int lateStationsPerRegion = 14;
        public float lateContinentCostPerRegion = 1.45f;
        /// <summary>Price of opening country #1; each further country costs costGrowth× more.</summary>
        public double baseCost = 2.5e10;
        public float costGrowth = 3.6f;
        /// <summary>Lower bound: the price is at least this many next-city discoveries.</summary>
        public float cityCostFactor = 4f;
        /// <summary>Stations needed before country #1, and the extra per further country.</summary>
        public int stationsRequired = 60;
        public int stationsPerRegion = 25;
        /// <summary>Wealth of country n = 1 + wealthPerRegion × n (fares and local upgrade prices).</summary>
        public float wealthPerRegion = 0.6f;
        /// <summary>Climate shift per row away from the home row (north colder, south warmer).</summary>
        public float temperaturePerRow = 0.13f;
        /// <summary>Continent cost multiplier per country (applied on top of the classic formula).</summary>
        public float continentCostPerRegion = 2.2f;
    }

    [Serializable]
    public class WorldConfig
    {
        /// <summary>World size in kilometres.</summary>
        public float width = 6400f;
        public float height = 4000f;
        /// <summary>Simulation grid resolution (cells along X). Height follows aspect ratio.</summary>
        public int gridWidth = 448;
        public int continentCount = 5;
        public float seaLevel = 0.0f;
        public float siteSpacing = 150f;
        public float minCityDistance = 130f;
        public float expansionRadiusMin = 140f;
        public float expansionRadiusMax = 330f;
        public float maxWaterCrossing = 60f;
    }

    [Serializable]
    public class EconomyConfig
    {
        public double startingMoney = 6000;
        public float fareBase = 8f;
        public float farePerKm = 0.12f;
        public float fareDistanceExponent = 1.0f;
        public float overseasFareMultiplier = 1.35f;
        public float offlineEarningsFraction = 0.4f;
        public float offlineMaxHours = 4f;
    }

    [Serializable]
    public class ExplorationConfig
    {
        /// <summary>From this city number on, each further city costs at most lateGrowth× the last (0 = off).</summary>
        public int lateFrom = 160;
        public double lateGrowth = 1.12;
        /// <summary>Cost of discovering city #2.</summary>
        public double baseCost = 5000;
        /// <summary>Initial growth factor between consecutive cities.</summary>
        public float initialGrowth = 3.0f;
        /// <summary>Asymptotic growth factor for late game.</summary>
        public float minimumGrowth = 1.18f;
        /// <summary>How quickly the growth factor decays from initial to minimum (in discoveries).</summary>
        public float growthDecay = 4f;
        /// <summary>Number of stations required before each additional continent can be reached.</summary>
        public List<int> continentStationRequirements = new List<int> { 8, 16, 26, 38 };
        /// <summary>Overseas expedition cost = next city cost × this multiplier.</summary>
        public float continentCostMultiplier = 5f;
    }

    [Serializable]
    public class PassengerConfig
    {
        /// <summary>Passengers per second for a 100k population city at demand 1.</summary>
        public float baseSpawnPerSecond = 0.9f;
        public float populationExponent = 0.5f;
        public float connectivityBonusPerDoubling = 0.18f;
        public float maxConnectivityMultiplier = 3f;
        public float gravityDistanceExponent = 0.85f;
        public float baseVipChance = 0.004f;
        public float vipFareMin = 3f;
        public float vipFareMax = 5f;
        public List<PassengerTypeDefinition> types = new List<PassengerTypeDefinition>();
    }

    [Serializable]
    public class PassengerTypeDefinition
    {
        public string id;
        public string name;
        public string color = "#FFFFFF";
        public float fareMultiplier = 1f;
        public bool isVip;
    }

    [Serializable]
    public class TrainConfig
    {
        /// <summary>Cruise speed in km per (real) second.</summary>
        public float baseSpeed = 16f;
        public float acceleration = 7f;
        public int baseCapacity = 40;
        public float baseDwellSeconds = 2.2f;
        /// <summary>Passengers boarded or alighted per second.</summary>
        public float processingRate = 18f;
        public float maxDwellSeconds = 9f;
        public float overseasSpeedMultiplier = 2.2f;
        public int maxTrainsPerRoute = 6;
    }

    [Serializable]
    public class StationConfig
    {
        public int baseWaitingCapacity = 140;
        public int basePlatforms = 1;
        public float populationGrowthPerDelivered = 2.5f;
        public float maxPopulationMultiplier = 2.5f;
    }

    [Serializable]
    public class EventScheduleConfig
    {
        public float firstEventDelay = 75f;
        public float intervalMin = 70f;
        public float intervalMax = 140f;
        public int maxConcurrent = 2;
        public int historyLength = 3;
    }

    [Serializable]
    public class TimeConfig
    {
        /// <summary>Real seconds per in-game day.</summary>
        public float dayLengthSeconds = 420f;
        public float startHour = 7.5f;
        /// <summary>Demand curve sampled over 24 hours (one entry per hour).</summary>
        public List<float> hourlyDemand = new List<float>();
    }

    [Serializable]
    public class ThemeDefinition
    {
        public string id;
        public string name;
        public string cityLabel;
        public string color = "#FFFFFF";
        public string icon;
        public float weight = 10f;
        public List<string> tags = new List<string>();
        public float populationMin = 50000f;
        public float populationMax = 150000f;
        public float demand = 1f;
        public float fareMultiplier = 1f;
        public float vipChanceMultiplier = 1f;
        public float upgradeCostMultiplier = 1f;
        public float upgradeEffectMultiplier = 1f;
        public float growthMultiplier = 1f;
        /// <summary>Weights of passenger types generated at this city, keyed by passenger type id.</summary>
        public Dictionary<string, float> passengerWeights = new Dictionary<string, float>();
        /// <summary>How attractive this city is as a destination for each passenger type.</summary>
        public Dictionary<string, float> attractiveness = new Dictionary<string, float>();
        /// <summary>Site features this theme requires (e.g. "coastal"). Empty = anywhere.</summary>
        public List<string> requiresFeatures = new List<string>();
        /// <summary>Weight multipliers by site feature, e.g. { "river": 1.5 }.</summary>
        public Dictionary<string, float> featurePreference = new Dictionary<string, float>();
        public int minDiscoveryIndex;
        /// <summary>0 = unlimited.</summary>
        public int maxPerContinent;
        public List<string> descriptions = new List<string>();
        public List<string> bonuses = new List<string>();
    }

    [Serializable]
    public class EventDefinition
    {
        public string id;
        public string name;
        public string description;
        public string icon;
        public string color = "#F2A541";
        public bool negative;
        public float weight = 10f;
        public float durationMin = 40f;
        public float durationMax = 70f;
        public float cooldown = 240f;
        public int minStations = 2;
        /// <summary>"all", "station" (one random station) or "tag:xyz" (stations whose theme has the tag).</summary>
        public string target = "all";
        /// <summary>For target "station": optional theme tag that raises a station's chance of being chosen.</summary>
        public string preferTag;
        public List<EffectDefinition> effects = new List<EffectDefinition>();
    }

    [Serializable]
    public class EffectDefinition
    {
        /// <summary>Stat id, see <see cref="Stats"/>.</summary>
        public string stat;
        public float value = 1f;
        /// <summary>"mult" (multiplicative) or "add" (additive).</summary>
        public string mode = "mult";
        /// <summary>When true the effect applies network-wide even if the event targets one station.</summary>
        public bool global;
    }

    public enum UpgradeScope { Station, Fleet, Network }

    [Serializable]
    public class UpgradeDefinition
    {
        public string id;
        public string name;
        public string description;
        public string icon;
        public string scope = "station";
        public int maxLevel = 10;
        public double baseCost = 1000;
        public float costGrowth = 1.6f;
        /// <summary>Research node that must be completed before this upgrade can be bought (optional).</summary>
        public string requires;
        /// <summary>"landmark" for one-off city buildings that take a landmark slot.</summary>
        public string category;
        public bool IsLandmark => category == "landmark";
        /// <summary>Foreign countries that must be open before this upgrade appears (late game).</summary>
        public int requiresRegions;
        /// <summary>Extra levels unlocked by every foreign country opened (prices keep climbing).</summary>
        public int extraLevelsPerRegion;
        /// <summary>Highest level any save can hold (all countries open).</summary>
        public int LevelCap => maxLevel + extraLevelsPerRegion * 16;
        public List<UpgradeEffectDefinition> effects = new List<UpgradeEffectDefinition>();

        [NonSerialized] public UpgradeScope ParsedScope;
    }

    /// <summary>A national work as written in country_works.json (expanded per country at runtime).</summary>
    [Serializable]
    public class WorkTemplate
    {
        public string id;
        public string name;
        public string description;
        public string icon = "upgrade";
        public int maxLevel = 1;
        public double costFactor = 1;
        public float costGrowth = 1f;
        public List<UpgradeEffectDefinition> effects = new List<UpgradeEffectDefinition>();
    }

    [Serializable]
    public class CultureWorks
    {
        /// <summary>Matches <see cref="Region.Style"/> (1 northern … 5 canal).</summary>
        public int style;
        public string name;
        public List<WorkTemplate> works = new List<WorkTemplate>();
        public WorkTemplate wonder;
    }

    [Serializable]
    public class LandscapeWork
    {
        /// <summary>Matches <see cref="TerrainStyle.Name"/>.</summary>
        public string terrain;
        public WorkTemplate work;
    }

    [Serializable]
    public class HomeWork
    {
        public WorkTemplate work;
    }

    /// <summary>National works: every country has its own, hidden until it is opened.</summary>
    [Serializable]
    public class CountryWorksConfig
    {
        /// <summary>Price of a work's first level as a share of its country's opening price.</summary>
        public double costShare = 0.0016;
        public List<CultureWorks> cultures = new List<CultureWorks>();
        public List<LandscapeWork> landscapes = new List<LandscapeWork>();
        public HomeWork home;
    }

    [Serializable]
    public class UpgradeEffectDefinition
    {
        public string stat;
        public float perLevel;
        public string mode = "mult";
    }

    /// <summary>Well known stat identifiers shared by themes, upgrades and events.</summary>
    public static class Stats
    {
        public const string Demand = "demand";
        public const string VipChance = "vipChance";
        public const string VipFare = "vipFare";
        public const string Fare = "fare";
        public const string TrainSpeed = "trainSpeed";
        public const string TrainAcceleration = "trainAcceleration";
        public const string TrainCapacity = "trainCapacity";
        public const string Processing = "processing";
        public const string DwellTime = "dwellTime";
        public const string WaitingCapacity = "waitingCapacity";
        public const string Platforms = "platforms";
        public const string TrainsPerRoute = "trainsPerRoute";
        public const string LongRouteSpeed = "longRouteSpeed";
        public const string Growth = "growth";
        public const string Research = "research";
        public const string Freight = "freight";
        public const string ShopIncome = "shopIncome";
        public const string HotelIncome = "hotelIncome";
        public const string LineCost = "lineCost";
        public const string ContractReward = "contractReward";
        public const string FreightSupply = "freightSupply";
        /// <summary>Flat research points per second contributed by a city (universities).</summary>
        public const string ResearchFlat = "researchFlat";
        /// <summary>Prefix for passenger-type weight stats, e.g. "type:tourist".</summary>
        public const string TypePrefix = "type:";
    }

    // ------------------------------------------------------------------ progression

    [Serializable]
    public class ProgressionConfig
    {
        public CityLevelConfig cityLevels = new CityLevelConfig();
        public ResearchConfig research = new ResearchConfig();
        public ContractConfig contracts = new ContractConfig();
        public FreightConfig freight = new FreightConfig();
        public CommerceConfig commerce = new CommerceConfig();
        public LineConfig lines = new LineConfig();
        public LegacyConfig legacy = new LegacyConfig();
        public DecisionConfig decisions = new DecisionConfig();
        public LandmarkConfig landmarks = new LandmarkConfig();
    }

    [Serializable]
    public class DecisionConfig
    {
        public float firstDelay = 150f;
        public float intervalMin = 200f;
        public float intervalMax = 340f;
        /// <summary>An unanswered decision lapses after this many seconds.</summary>
        public float expiry = 150f;
        public int minStations = 2;
    }

    [Serializable]
    public class LandmarkConfig
    {
        /// <summary>Landmark slots a city has at level 1; more open at the levels listed.</summary>
        public int baseSlots = 1;
        public List<int> extraSlotLevels = new List<int> { 4, 8 };
    }

    [Serializable]
    public class DecisionDefinition
    {
        public string id;
        public string title;
        /// <summary>Body text; "{city}" is replaced by the target city's name.</summary>
        public string body;
        public string icon = "info";
        public float weight = 10f;
        public float cooldown = 900f;
        public int minStations = 2;
        /// <summary>"all" or "station" (a random city is chosen and named).</summary>
        public string target = "all";
        public List<DecisionOption> options = new List<DecisionOption>();
    }

    [Serializable]
    public class DecisionOption
    {
        public string label;
        public string description;
        /// <summary>Cost as a fraction of the next city's exploration cost.</summary>
        public float cost;
        /// <summary>Money received, as a fraction of the next city's cost.</summary>
        public float reward;
        public float research;
        /// <summary>Permanent population change for the target city (e.g. 0.1 = +10%).</summary>
        public float population;
        public float duration = 180f;
        public List<EffectDefinition> effects = new List<EffectDefinition>();
        /// <summary>Probability that the option works out (1 = always).</summary>
        public float chance = 1f;
        public string failText;
        public List<EffectDefinition> failEffects = new List<EffectDefinition>();
    }

    [Serializable]
    public class CityLevelConfig
    {
        public int maxLevel = 10;
        /// <summary>Travellers handled (arrivals + departures) to reach level 2.</summary>
        public float firstLevelXp = 150f;
        public float xpGrowth = 2.1f;
        public float demandPerLevel = 0.08f;
        public float waitingPerLevel = 0.1f;
        public float farePerLevel = 0.025f;
    }

    [Serializable]
    public class ResearchConfig
    {
        /// <summary>Research points per second from the network: base + perStation * stations^exponent.</summary>
        public float basePerSecond = 0.25f;
        public float perStation = 0.12f;
        public float stationExponent = 0.8f;
        /// <summary>Research points per thousand passengers delivered.</summary>
        public float perThousandDelivered = 6f;
    }

    [Serializable]
    public class ContractConfig
    {
        public int active = 3;
        public float swapCooldown = 90f;
        /// <summary>Reward = next city cost × this × the contract's difficulty.</summary>
        public float rewardFactor = 0.25f;
        public float researchReward = 30f;
    }

    [Serializable]
    public class FreightConfig
    {
        /// <summary>Euro per tonne-kilometre-ish unit; scales freight revenue per arrival.</summary>
        public float ratePerKm = 0.6f;
        public float baseTonnes = 18f;
        /// <summary>Supply and demand of goods by theme id (0..2).</summary>
        public Dictionary<string, float> produces = new Dictionary<string, float>();
        public Dictionary<string, float> consumes = new Dictionary<string, float>();
    }

    [Serializable]
    public class CommerceConfig
    {
        /// <summary>Shop takings per traveller handled, per shop level.</summary>
        public float shopPerTraveller = 1.0f;
        /// <summary>Hotel income per second per level for a 100k city (scaled by sqrt(population)).</summary>
        public float hotelPerSecond = 4.0f;
    }

    [Serializable]
    public class LineConfig
    {
        public double baseCost = 4000;
        public float costPerKm = 55f;
        public float costExponent = 1.15f;
        public float maxLengthKm = 900f;
        public int candidates = 5;
    }

    [Serializable]
    public class LegacyConfig
    {
        /// <summary>Total earnings needed before a new railway can be founded.</summary>
        public double unlockEarnings = 2000000;
        /// <summary>Legacy points = floor(sqrt(totalEarned / divisor)).</summary>
        public double divisor = 250000;
        public float farePerPoint = 0.04f;
        public float researchPerPoint = 0.05f;
        public float startingMoneyPerPoint = 0.1f;
    }

    [Serializable]
    public class ResearchDefinition
    {
        public string id;
        public string name;
        public string description;
        public string icon = "spark";
        /// <summary>Column in the tree (era), used for ordering.</summary>
        public int tier;
        public float cost = 100f;
        public List<string> requires = new List<string>();
        public List<EffectDefinition> effects = new List<EffectDefinition>();
        /// <summary>When set, researching this node renames the fleet (train model).</summary>
        public string trainModel;
        /// <summary>Unlocks freight on every line.</summary>
        public bool unlocksFreight;
        /// <summary>Foreign countries that must be open before this node can be researched.</summary>
        public int requiresRegions;
    }

    [Serializable]
    public class AchievementDefinition
    {
        public string id;
        public string name;
        public string description;
        public string icon = "crown";
        /// <summary>Metric id, see <see cref="Metrics"/>.</summary>
        public string metric;
        public double target;
        public double reward;
    }

    /// <summary>Measurable quantities that achievements and contracts track.</summary>
    public static class Metrics
    {
        public const string Stations = "stations";
        public const string Lines = "lines";
        public const string Delivered = "delivered";
        public const string VipDelivered = "vipDelivered";
        public const string TotalEarned = "totalEarned";
        public const string IncomePerMinute = "incomePerMinute";
        public const string Continents = "continents";
        public const string MaxCityLevel = "maxCityLevel";
        public const string Research = "research";
        public const string Contracts = "contracts";
        public const string LinesBuilt = "linesBuilt";
        public const string Freight = "freight";
        public const string Upgrades = "upgrades";
        public const string Legacy = "legacy";
        public const string Decisions = "decisions";
        public const string Landmarks = "landmarks";
        public const string Regions = "regions";
        public const string Rushes = "rushes";
        public const string Opportunities = "opportunities";
        public const string MaxStars = "maxStars";
        /// <summary>Rare and legendary cities owned.</summary>
        public const string Finds = "finds";
        public const string Legendary = "legendary";
        /// <summary>Best daily timetable streak.</summary>
        public const string Streak = "streak";
        /// <summary>Cities found by the survey office.</summary>
        public const string Surveyed = "surveyed";
    }
}
