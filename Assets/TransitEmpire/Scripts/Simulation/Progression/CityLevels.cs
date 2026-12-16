using System;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Cities grow in level as travellers pass through them (arrivals + departures). Levels are
    /// derived from the station's saved statistics, so they need no storage of their own. Each
    /// level adds demand, concourse room and a little fare.
    /// </summary>
    public sealed class CityLevels : IModifierSource
    {
        private readonly CityLevelConfig _cfg;

        public CityLevels(CityLevelConfig cfg) => _cfg = cfg;

        public int MaxLevel => _cfg.maxLevel;

        public static double Experience(Station s) => s.PassengersDelivered + s.PassengersDeparted;

        /// <summary>Total experience needed to reach <paramref name="level"/> (level 1 needs 0).</summary>
        public double Threshold(int level)
        {
            if (level <= 1) return 0;
            // Geometric series: first * (g^(level-1) - 1) / (g - 1).
            double g = _cfg.xpGrowth;
            return _cfg.firstLevelXp * (Math.Pow(g, level - 1) - 1) / (g - 1);
        }

        public int Level(Station s)
        {
            double xp = Experience(s);
            int level = 1;
            while (level < _cfg.maxLevel && xp >= Threshold(level + 1)) level++;
            return level;
        }

        /// <summary>Progress 0..1 towards the next level (1 at max level).</summary>
        public float Progress(Station s)
        {
            int level = Level(s);
            if (level >= _cfg.maxLevel) return 1f;
            double a = Threshold(level), b = Threshold(level + 1);
            return (float)Math.Max(0, Math.Min(1, (Experience(s) - a) / (b - a)));
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (station == null) return;
            float perLevel;
            switch (stat)
            {
                case Stats.Demand: perLevel = _cfg.demandPerLevel; break;
                case Stats.WaitingCapacity: perLevel = _cfg.waitingPerLevel; break;
                case Stats.Fare: perLevel = _cfg.farePerLevel; break;
                default: return;
            }
            int bonusLevels = Level(station) - 1;
            if (bonusLevels > 0) mult *= 1f + perLevel * bonusLevels;
        }
    }
}
