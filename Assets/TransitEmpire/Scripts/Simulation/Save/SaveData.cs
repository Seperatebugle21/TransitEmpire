using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Versioned, engine-independent save format. Terrain and route geometry are NOT stored:
    /// they are regenerated deterministically from the seed. Everything the player built or
    /// discovered is stored explicitly so a future change to generation can never alter an
    /// existing save's cities.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>2: the atlas grew to 9×5 and gained terrain styles; <see cref="legacyRegions"/> added.</summary>
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int seed;
        public string createdUtc;
        public string savedUtc;
        public double money;
        public double totalEarned;
        public float playTime;
        public float timeOfDay;
        public int day = 1;
        public double averageIncomePerSecond;
        public List<int> unlockedContinents = new List<int>();
        /// <summary>Opened countries of the atlas (missing in older saves: home only).</summary>
        public List<int> unlockedRegions = new List<int> { 0 };
        /// <summary>Foreign countries whose land comes from the first atlas generator (opened before
        /// version 2). They are generated the old way so their stations stay where they are.</summary>
        public List<int> legacyRegions = new List<int>();
        public List<string> usedNames = new List<string>();
        public List<SavedStation> stations = new List<SavedStation>();
        public List<SavedRoute> routes = new List<SavedRoute>();
        public Dictionary<string, int> globalUpgrades = new Dictionary<string, int>();
        /// <summary>Levels of national works by id ("r3_snow_galleries"); absent in older saves.</summary>
        public Dictionary<string, int> countryWorks = new Dictionary<string, int>();
        /// <summary>Story chapters already told. Null in saves from before the story (they are caught up on load).</summary>
        public List<string> storyTold;
        /// <summary>Logbook: train class ids and station type keys seen so far.</summary>
        public List<int> spottedTrains = new List<int>();
        public List<int> spottedStations = new List<int>();
        public List<SavedEvent> activeEvents = new List<SavedEvent>();
        public Dictionary<string, float> eventCooldowns = new Dictionary<string, float>();
        public float nextEventIn;
        public SavedStats stats = new SavedStats();
        public bool tutorialDone;
        /// <summary>Guided tutorial progress (0 = not started). Added without a version bump: older saves read 0.</summary>
        public int tutorialStep;

        // ---- progression (added in the expansion; absent in older saves, which read defaults)
        public SavedResearch research = new SavedResearch();
        public List<SavedContract> contracts = new List<SavedContract>();
        public int contractsCompleted;
        public float contractSwapCooldown;
        public List<string> achievements = new List<string>();
        public int linesBuilt;
        public double freightEarned;
        public int upgradesBought;
        public int legacyPoints;
        public SavedDecisions decisions = new SavedDecisions();
        public double faresEarned;
        public double commerceEarned;
        public double rewardsEarned;
        public List<float> incomeHistory = new List<float>();
        public List<float> passengerHistory = new List<float>();
        // Momentum (all optional: older saves load with defaults).
        /// <summary>Boost-free smoothed income per second (−1 in saves from before it existed).</summary>
        public double steadyIncome = -1;
        public float rushRemaining;
        public float rushCooldown;
        public int rushCalled;
        public int opportunitiesCollected;
        public int opportunitiesMissed;
        /// <summary>Local calendar day ("yyyy-MM-dd") of the last daily timetable reward.</summary>
        public string dailyLast;
        public int dailyStreak;
        public int dailyBest;
        public bool autoScout;
        public int autoScoutFound;
    }

    [Serializable]
    public class SavedDecisions
    {
        public float timer;
        public int answered;
        public string pending;
        public int station = -1;
        public float remaining;
        public double scale;
        public List<SavedDecisionEffect> effects = new List<SavedDecisionEffect>();
        public Dictionary<string, float> cooldowns = new Dictionary<string, float>();
    }

    [Serializable]
    public class SavedDecisionEffect
    {
        public string source;
        public int station = -1;
        public float remaining;
        /// <summary>Option index; negative (-(i+1)) means the option's failure effects.</summary>
        public int option;
    }

    [Serializable]
    public class SavedResearch
    {
        public double points;
        public string current;
        public List<string> done = new List<string>();
        public Dictionary<string, float> progress = new Dictionary<string, float>();
    }

    [Serializable]
    public class SavedContract
    {
        public string kind;
        public int station = -1;
        public double target;
        public double progress;
        public double reward;
        public float research;
        public float difficulty = 1f;
    }

    [Serializable]
    public class SavedStation
    {
        public int site;
        public string name;
        public string theme;
        public string description;
        public float basePopulation;
        public float population;
        public int discoveryIndex;
        public Dictionary<string, int> upgrades = new Dictionary<string, int>();
        public double revenue;
        public long delivered;
        public long departed;
    }

    [Serializable]
    public class SavedRoute
    {
        public int a;
        public int b;
        public bool overseas;
    }

    [Serializable]
    public class SavedEvent
    {
        public string id;
        public float remaining;
        public float duration;
        public int station = -1;
    }

    [Serializable]
    public class SavedStats
    {
        public long passengersDelivered;
        public long vipDelivered;
        public long passengersLost;
        public long journeys;
        public double bestIncomePerSecond;
    }

    /// <summary>Player preferences; stored separately so they survive starting a new world.</summary>
    [Serializable]
    public class SettingsData
    {
        public int version = 1;
        public float musicVolume = 0.6f;
        public float sfxVolume = 0.8f;
        public bool batterySaver;
        public bool showFps;
        public bool reduceMotion;
        /// <summary>Play story chapters as they are reached (off: they go straight to the journal).</summary>
        public bool storyAutoplay = true;
        /// <summary>Interface text size: 0 normal, 1 large, 2 larger.</summary>
        public int textSize;
        /// <summary>Rising "+€" labels where trains earn.</summary>
        public bool floatingIncome = true;
        /// <summary>A buzz on big moments (new city, new country, story chapter). Phones only.</summary>
        public bool haptics;
        /// <summary>Keep the screen from dimming while the game is open.</summary>
        public bool keepAwake;
        /// <summary>The "pace and play" introduction has been shown (once per install).</summary>
        public bool seenMomentumIntro;
        /// <summary>Permanent bonus from founding new railways; survives starting a new world.</summary>
        public int legacyPoints;
        public int railwaysFounded;
    }
}
