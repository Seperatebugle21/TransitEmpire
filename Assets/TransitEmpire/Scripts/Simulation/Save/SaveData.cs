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
        public const int CurrentVersion = 1;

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
        public List<string> usedNames = new List<string>();
        public List<SavedStation> stations = new List<SavedStation>();
        public List<SavedRoute> routes = new List<SavedRoute>();
        public Dictionary<string, int> globalUpgrades = new Dictionary<string, int>();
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
        /// <summary>Permanent bonus from founding new railways; survives starting a new world.</summary>
        public int legacyPoints;
        public int railwaysFounded;
    }
}
