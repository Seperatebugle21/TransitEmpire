using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Milestones defined in Resources/Data/achievements.json. Each tracks one metric (stations,
    /// passengers delivered, income...) and pays a one-off reward when its target is reached.
    /// </summary>
    public sealed class AchievementSystem
    {
        private readonly GameData _data;
        private readonly bool[] _unlocked;
        private float _timer;

        public int UnlockedCount { get; private set; }
        public event Action<AchievementDefinition> Unlocked;

        public AchievementSystem(GameData data)
        {
            _data = data;
            _unlocked = new bool[data.Achievements.Count];
        }

        public bool IsUnlocked(int index) => index >= 0 && index < _unlocked.Length && _unlocked[index];

        public void Tick(float dt, GameSimulation sim)
        {
            _timer -= dt;
            if (_timer > 0f) return;
            _timer = 1f;
            Evaluate(sim);
        }

        public void Evaluate(GameSimulation sim)
        {
            for (int i = 0; i < _unlocked.Length; i++)
            {
                if (_unlocked[i]) continue;
                AchievementDefinition a = _data.Achievements[i];
                if (sim.Metric(a.metric) + 1e-9 < a.target) continue;
                _unlocked[i] = true;
                UnlockedCount++;
                if (a.reward > 0) sim.GrantReward(a.reward);
                Unlocked?.Invoke(a);
            }
        }

        public List<string> Save()
        {
            var list = new List<string>();
            for (int i = 0; i < _unlocked.Length; i++) if (_unlocked[i]) list.Add(_data.Achievements[i].id);
            return list;
        }

        /// <summary>Restores unlocked flags without paying rewards again.</summary>
        public void Load(List<string> ids)
        {
            if (ids == null) return;
            var set = new HashSet<string>(ids);
            for (int i = 0; i < _unlocked.Length; i++)
                if (!_unlocked[i] && set.Contains(_data.Achievements[i].id)) { _unlocked[i] = true; UnlockedCount++; }
        }
    }
}
