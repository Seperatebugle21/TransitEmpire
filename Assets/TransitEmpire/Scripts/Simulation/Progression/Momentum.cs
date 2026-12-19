using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    // ====================================================================== rush hour

    /// <summary>
    /// The player's own lever: call a rush hour and, for a short while, every fare is doubled and
    /// every train runs faster. Then the timetable needs a few minutes to recover.
    /// </summary>
    public sealed class RushHour : IModifierSource
    {
        private readonly MomentumConfig _cfg;

        public RushHour(MomentumConfig cfg) => _cfg = cfg;

        /// <summary>Seconds of rush left (0 when not running).</summary>
        public float Remaining { get; private set; }
        /// <summary>Seconds until a rush can be called again.</summary>
        public float Cooldown { get; private set; }
        public int Called { get; private set; }

        public bool Active => Remaining > 0f;
        public bool Ready => !Active && Cooldown <= 0f;
        public float Duration => _cfg.rushSeconds;
        public float CooldownLength => _cfg.rushCooldown;
        /// <summary>0..1 how far the recharge has come (1 = ready).</summary>
        public float Charge => Active ? 0f : (_cfg.rushCooldown <= 0f ? 1f : 1f - Math.Max(0f, Cooldown) / _cfg.rushCooldown);

        public bool Trigger()
        {
            if (!Ready) return false;
            Remaining = _cfg.rushSeconds;
            Called++;
            return true;
        }

        /// <summary>Makes a rush available straight away (an opportunity, the daily timetable).</summary>
        public void Recharge()
        {
            Cooldown = 0f;
        }

        public void Tick(float dt)
        {
            if (Remaining > 0f)
            {
                Remaining -= dt;
                if (Remaining <= 0f)
                {
                    Remaining = 0f;
                    Cooldown = _cfg.rushCooldown;
                }
            }
            else if (Cooldown > 0f) Cooldown = Math.Max(0f, Cooldown - dt);
        }

        public float FareFactor => Active ? _cfg.rushFare : 1f;

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (!Active) return;
            if (stat == Stats.Fare) mult *= _cfg.rushFare;
            else if (stat == Stats.TrainSpeed || stat == Stats.Processing) mult *= _cfg.rushSpeed;
        }

        public void Load(float remaining, float cooldown, int called)
        {
            Remaining = Math.Max(0f, Math.Min(remaining, _cfg.rushSeconds));
            Cooldown = Math.Max(0f, Math.Min(cooldown, _cfg.rushCooldown));
            Called = Math.Max(0, called);
        }
    }

    // ====================================================================== opportunities

    public enum OpportunityKind
    {
        /// <summary>Lost property claimed: a small lump sum.</summary>
        Luggage,
        /// <summary>An investor visits: a large lump sum.</summary>
        Investor,
        /// <summary>A wave of tourists: every fare tripled for a while.</summary>
        TouristWave,
        /// <summary>A scout's tip: a new city, free of charge.</summary>
        FreeCity,
        /// <summary>An inventor's sketchbook: a burst of research.</summary>
        Inventor,
        /// <summary>A spare crew: rush hour ready again at once.</summary>
        SpareCrew,
    }

    public sealed class Opportunity
    {
        public OpportunityKind Kind;
        public int StationId;
        public float Remaining;
        public float Lifetime;
        /// <summary>Increases with every new opportunity (lets views tell them apart).</summary>
        public int Serial;

        public float Progress => Lifetime <= 0f ? 1f : 1f - Remaining / Lifetime;
    }

    public struct OpportunityReward
    {
        public OpportunityKind Kind;
        public int StationId;
        public double Money;
        public double Research;
        public float FrenzySeconds;
        public bool FreeCity;
        public DiscoveryResult Discovery;
    }

    /// <summary>
    /// Short-lived surprises at the stations: something worth tapping appears every minute or so and
    /// is gone again in a few seconds. What it holds is a mix of small and rare large rewards, so
    /// checking in always has a chance of paying off.
    /// </summary>
    public sealed class OpportunitySystem : IModifierSource
    {
        private readonly MomentumConfig _cfg;
        private float _timer;
        private int _serial;

        public OpportunitySystem(MomentumConfig cfg)
        {
            _cfg = cfg;
            _timer = cfg.opportunityFirst;
        }

        public Opportunity Current { get; private set; }
        public float FrenzyRemaining { get; private set; }
        public bool FrenzyActive => FrenzyRemaining > 0f;
        public int Collected { get; private set; }
        public int Missed { get; private set; }
        public float FareFactor => FrenzyActive ? _cfg.frenzyFare : 1f;

        public event Action<Opportunity> Appeared;
        public event Action<Opportunity> Expired;

        public static string Title(OpportunityKind k)
        {
            switch (k)
            {
                case OpportunityKind.Luggage: return "Lost luggage";
                case OpportunityKind.Investor: return "An investor";
                case OpportunityKind.TouristWave: return "Tourist wave";
                case OpportunityKind.FreeCity: return "Scout's tip";
                case OpportunityKind.Inventor: return "Inventor's notes";
                default: return "Spare crew";
            }
        }

        public static string Icon(OpportunityKind k)
        {
            switch (k)
            {
                case OpportunityKind.Luggage: return "coin";
                case OpportunityKind.Investor: return "chart";
                case OpportunityKind.TouristWave: return "people";
                case OpportunityKind.FreeCity: return "explore";
                case OpportunityKind.Inventor: return "spark";
                default: return "train";
            }
        }

        public void Tick(float dt, GameSimulation sim, Rng rng)
        {
            if (FrenzyRemaining > 0f) FrenzyRemaining = Math.Max(0f, FrenzyRemaining - dt);
            if (Current != null)
            {
                Current.Remaining -= dt;
                if (Current.Remaining > 0f) return;
                Opportunity gone = Current;
                Current = null;
                Missed++;
                _timer = rng.Range(_cfg.opportunityMin, _cfg.opportunityMax);
                Expired?.Invoke(gone);
                return;
            }
            if (sim.Network.Stations.Count < 2) return;
            _timer -= dt;
            if (_timer > 0f) return;
            Spawn(sim, rng);
        }

        /// <summary>Brings the next opportunity forward (tests, and the daily timetable).</summary>
        public Opportunity Spawn(GameSimulation sim, Rng rng)
        {
            if (Current != null || sim.Network.Stations.Count == 0) return Current;
            var kinds = new List<OpportunityKind>();
            var weights = new List<float>();
            void Add(OpportunityKind k, float w) { kinds.Add(k); weights.Add(w); }
            Add(OpportunityKind.Luggage, 34f);
            Add(OpportunityKind.Investor, 9f);
            if (!FrenzyActive) Add(OpportunityKind.TouristWave, 22f);
            if (sim.Network.Stations.Count >= 3 && sim.Exploration.HasRemainingSites()) Add(OpportunityKind.FreeCity, 13f);
            if (sim.Research.Current >= 0) Add(OpportunityKind.Inventor, 12f);
            if (!sim.Rush.Ready && !sim.Rush.Active) Add(OpportunityKind.SpareCrew, 10f);
            int pick = rng.WeightedIndex(weights);
            Current = new Opportunity
            {
                Kind = kinds[Math.Max(0, pick)],
                StationId = PickStation(sim, rng),
                Lifetime = _cfg.opportunityLifetime,
                Remaining = _cfg.opportunityLifetime,
                Serial = ++_serial,
            };
            Appeared?.Invoke(Current);
            return Current;
        }

        private static int PickStation(GameSimulation sim, Rng rng)
        {
            // Busy stations are likelier, but any station can host one.
            var weights = new List<float>(sim.Network.Stations.Count);
            foreach (Station s in sim.Network.Stations) weights.Add(1f + (float)Math.Sqrt(Math.Max(0, s.Waiting)) * 0.2f);
            return Math.Max(0, rng.WeightedIndex(weights));
        }

        /// <summary>Claims the current opportunity. The sim pays it out.</summary>
        internal bool Take(out Opportunity taken, Rng rng)
        {
            taken = Current;
            if (taken == null) return false;
            Current = null;
            Collected++;
            _timer = rng.Range(_cfg.opportunityMin, _cfg.opportunityMax);
            return true;
        }

        internal void StartFrenzy() => FrenzyRemaining = _cfg.frenzySeconds;

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (FrenzyActive && stat == Stats.Fare) mult *= _cfg.frenzyFare;
        }

        public void Load(int collected, int missed)
        {
            Collected = Math.Max(0, collected);
            Missed = Math.Max(0, missed);
        }
    }

    // ====================================================================== stars

    /// <summary>
    /// Every station earns stars as it is improved: each threshold of upgrade levels bought there
    /// multiplies its fares. Investing in a favourite station pays off in visible steps.
    /// </summary>
    public sealed class StationStars : IModifierSource
    {
        private readonly GameData _data;
        private readonly MomentumConfig _cfg;
        private readonly bool[] _counts;

        public StationStars(GameData data)
        {
            _data = data;
            _cfg = data.Balance.momentum;
            _counts = new bool[data.Upgrades.Count];
            for (int i = 0; i < _counts.Length; i++)
                _counts[i] = data.Upgrades[i].ParsedScope == UpgradeScope.Station && !data.Upgrades[i].IsLandmark;
        }

        public int MaxStars => _cfg.starThresholds.Count;

        /// <summary>Upgrade levels bought at a station (landmarks excepted).</summary>
        public int Levels(Station s)
        {
            if (s == null || s.UpgradeLevels == null) return 0;
            int n = 0;
            for (int i = 0; i < s.UpgradeLevels.Length && i < _counts.Length; i++) if (_counts[i]) n += s.UpgradeLevels[i];
            return n;
        }

        public int Stars(Station s) => StarsFor(Levels(s));

        public int StarsFor(int levels)
        {
            int stars = 0;
            foreach (int t in _cfg.starThresholds) if (levels >= t) stars++;
            return stars;
        }

        /// <summary>Levels needed for the next star (−1 when every star is earned).</summary>
        public int NextThreshold(Station s)
        {
            int levels = Levels(s);
            foreach (int t in _cfg.starThresholds) if (levels < t) return t;
            return -1;
        }

        public int PreviousThreshold(Station s)
        {
            int levels = Levels(s), prev = 0;
            foreach (int t in _cfg.starThresholds) if (levels >= t) prev = t;
            return prev;
        }

        public float FareMultiplier(int stars) => (float)Math.Pow(1.0 + _cfg.farePerStar, stars);

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (station == null || stat != Stats.Fare) return;
            int stars = Stars(station);
            if (stars > 0) mult *= FareMultiplier(stars);
        }
    }

    // ====================================================================== city finds

    public enum FindRarity { Common, Notable, Rare, Legendary }

    public sealed class CityFind
    {
        public FindRarity Rarity;
        public string Name;
        public string Description;
        public float Fare = 1f;
        public float Demand = 1f;
    }

    /// <summary>
    /// Not every town is alike: some turn out to hold something special (a market, a spa, a silver
    /// mine), which raises what travellers pay there. What a site holds is fixed by the world seed,
    /// so every discovery is a little draw from a deck nobody can see.
    /// </summary>
    public sealed class CityFinds : IModifierSource
    {
        private static readonly (string name, string text)[] Notable =
        {
            ("Market Town", "Farmers come in from miles around on market days."),
            ("Spa Waters", "Warm springs draw the weary and the wealthy."),
            ("Old University", "Students, professors and their visiting families."),
            ("Cathedral City", "Pilgrims and choirs fill the trains on feast days."),
            ("Fishing Fleet", "The catch goes inland by the morning train."),
            ("Garrison Town", "Soldiers on leave, and families visiting them."),
            ("Clockmakers' Quarter", "Fine workshops whose buyers travel far."),
            ("Racecourse", "Race days bring crowds and their money."),
        };

        private static readonly (string name, string text)[] Rare =
        {
            ("Silver Mine", "A rich seam: engineers, buyers and fortune hunters."),
            ("Royal Residence", "The court summers here, and so does everyone who wants its favour."),
            ("Pilgrim Shrine", "A holy well that pilgrims cross the country to reach."),
            ("Grand Harbour", "Liners dock here; their passengers continue by rail."),
            ("Festival City", "A season of music that fills every hotel."),
            ("Observatory Hill", "Astronomers and the curious, on every clear night."),
        };

        private static readonly (string name, string text)[] Legendary =
        {
            ("Gold Rush", "Gold in the river gravel. Everyone wants a ticket here."),
            ("Sunken Cathedral", "Bells under the lake at low water: a wonder people cross oceans for."),
            ("Comet Watch", "The finest view of the returning comet in a hundred years."),
            ("Mirror Lakes", "Still water that doubles the mountains; painters and honeymooners flock."),
        };

        private readonly int _seed;
        private readonly List<CityFind> _cache = new List<CityFind>();
        private static readonly CityFind CommonFind = new CityFind { Rarity = FindRarity.Common, Name = "", Description = "" };

        public CityFinds(int seed) => _seed = seed;

        public CityFind Of(Station s)
        {
            if (s == null) return CommonFind;
            while (_cache.Count <= s.Id) _cache.Add(null);
            return _cache[s.Id] ?? (_cache[s.Id] = Roll(_seed, s.SiteId, s.DiscoveryIndex));
        }

        public static CityFind Roll(int seed, int siteId, int discoveryIndex)
        {
            // The very first city is home; finds start with the first discovery.
            if (discoveryIndex <= 0) return CommonFind;
            int h = MathUtil.Hash(seed, siteId, 0x0F1D) & 0x7fffffff;
            int roll = h % 1000;
            int pick = (h / 1000) & 0xffff;
            if (roll < 18) return Make(FindRarity.Legendary, Legendary[pick % Legendary.Length], 3f, 1.3f);
            if (roll < 90) return Make(FindRarity.Rare, Rare[pick % Rare.Length], 1.75f, 1.15f);
            if (roll < 270) return Make(FindRarity.Notable, Notable[pick % Notable.Length], 1.3f, 1f);
            return CommonFind;
        }

        private static CityFind Make(FindRarity r, (string name, string text) t, float fare, float demand) =>
            new CityFind { Rarity = r, Name = t.name, Description = t.text, Fare = fare, Demand = demand };

        public static string RarityName(FindRarity r) =>
            r == FindRarity.Legendary ? "Legendary" : r == FindRarity.Rare ? "Rare" : r == FindRarity.Notable ? "Notable" : "";

        public int Count(GameSimulation sim, FindRarity rarity)
        {
            int n = 0;
            foreach (Station s in sim.Network.Stations) if (Of(s).Rarity == rarity) n++;
            return n;
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (station == null) return;
            if (stat == Stats.Fare)
            {
                CityFind f = Of(station);
                if (f.Fare != 1f) mult *= f.Fare;
            }
            else if (stat == Stats.Demand)
            {
                CityFind f = Of(station);
                if (f.Demand != 1f) mult *= f.Demand;
            }
        }
    }

    // ====================================================================== daily timetable

    public struct DailyReward
    {
        public int Day;
        public int Streak;
        public double Money;
        public double Research;
        public bool Rush;
    }

    /// <summary>
    /// A reward for coming back each day, growing through a seven-day week. Missing a day starts the
    /// week over; nothing is ever taken away.
    /// </summary>
    public sealed class DailyTimetable
    {
        private readonly MomentumConfig _cfg;

        public DailyTimetable(MomentumConfig cfg) => _cfg = cfg;

        public string LastClaim { get; private set; } = "";
        public int Streak { get; private set; }
        public int BestStreak { get; private set; }

        private static string Key(DateTime d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        private static bool TryParse(string s, out DateTime d) =>
            DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d);

        public bool CanClaim(DateTime localToday) => LastClaim != Key(localToday.Date);

        /// <summary>The streak the next claim would reach.</summary>
        public int NextStreak(DateTime localToday)
        {
            if (!TryParse(LastClaim, out DateTime last)) return 1;
            int days = (int)Math.Round((localToday.Date - last.Date).TotalDays);
            if (days <= 0) return Streak;
            return days == 1 ? Streak + 1 : 1;
        }

        public int DayOfWeek(int streak) => _cfg.dailyMinutes.Count == 0 ? 1 : ((Math.Max(1, streak) - 1) % _cfg.dailyMinutes.Count) + 1;

        public DailyReward Preview(DateTime localToday, double steadyIncome, double nextCityCost, float researchRate)
        {
            int streak = NextStreak(localToday);
            int day = DayOfWeek(streak);
            float minutes = _cfg.dailyMinutes.Count > 0 ? _cfg.dailyMinutes[day - 1] : 5f;
            double money = Math.Max(steadyIncome * minutes * 60.0, nextCityCost * (0.3 + 0.1 * day));
            return new DailyReward
            {
                Day = day,
                Streak = streak,
                Money = Pricing.RoundNicely(money),
                Research = Math.Round(Math.Max(1f, researchRate) * minutes * 6f),
                Rush = day >= 3,
            };
        }

        internal void MarkClaimed(DateTime localToday, int streak)
        {
            LastClaim = Key(localToday.Date);
            Streak = streak;
            BestStreak = Math.Max(BestStreak, streak);
        }

        public void Load(string last, int streak, int best)
        {
            LastClaim = last ?? "";
            Streak = Math.Max(0, streak);
            BestStreak = Math.Max(best, Streak);
        }
    }
}
