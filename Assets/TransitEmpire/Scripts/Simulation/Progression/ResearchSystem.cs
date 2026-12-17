using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// The engineering office. Research points trickle in from the size of the network and the
    /// passengers it carries; the player picks one node at a time from a data-driven tree
    /// (Resources/Data/research.json). Completed nodes apply permanent effects, rename the fleet
    /// (train models) or unlock new systems such as freight.
    /// </summary>
    public sealed class ResearchSystem : IModifierSource
    {
        private readonly GameData _data;
        private readonly bool[] _done;
        private readonly float[] _progress;

        public int Current { get; private set; } = -1;
        public double Points { get; private set; }
        public float LastRate { get; private set; }
        public int CompletedCount { get; private set; }

        public event Action<ResearchDefinition> Completed;

        public ResearchSystem(GameData data)
        {
            _data = data;
            _done = new bool[data.Research.Count];
            _progress = new float[data.Research.Count];
        }

        public bool IsDone(int index) => index >= 0 && index < _done.Length && _done[index];
        public bool IsDone(string id) => string.IsNullOrEmpty(id) || IsDone(_data.ResearchIndex(id));
        public float Progress(int index) => index >= 0 && index < _progress.Length ? _progress[index] : 0f;

        /// <summary>Number of foreign countries open (late research needs them).</summary>
        public Func<int> ForeignCountries;

        public bool RegionsMet(int index) => _data.Research[index].requiresRegions <= (ForeignCountries?.Invoke() ?? 0);

        public bool IsAvailable(int index)
        {
            if (index < 0 || index >= _done.Length || _done[index]) return false;
            if (!RegionsMet(index)) return false;
            foreach (string req in _data.Research[index].requires)
                if (!IsDone(req)) return false;
            return true;
        }

        public bool FreightUnlocked
        {
            get
            {
                for (int i = 0; i < _done.Length; i++) if (_done[i] && _data.Research[i].unlocksFreight) return true;
                return false;
            }
        }

        /// <summary>Name of the most advanced researched train model.</summary>
        public string TrainModel
        {
            get
            {
                string model = "Iron Horse";
                int bestTier = -1;
                for (int i = 0; i < _done.Length; i++)
                {
                    ResearchDefinition r = _data.Research[i];
                    if (_done[i] && !string.IsNullOrEmpty(r.trainModel) && r.tier >= bestTier) { bestTier = r.tier; model = r.trainModel; }
                }
                return model;
            }
        }

        /// <summary>
        /// Fleet generation for visuals: 0 before any train-model research, then 1, 2, ... in the
        /// order of the train-model nodes' tiers.
        /// </summary>
        public int TrainModelLevel
        {
            get
            {
                if (_modelLevel < 0) _modelLevel = ComputeModelLevel();
                return _modelLevel;
            }
        }

        private int _modelLevel = -1;

        private int ComputeModelLevel()
        {
            {
                var tiers = new List<int>();
                int best = -1;
                for (int i = 0; i < _done.Length; i++)
                {
                    ResearchDefinition r = _data.Research[i];
                    if (string.IsNullOrEmpty(r.trainModel)) continue;
                    if (!tiers.Contains(r.tier)) tiers.Add(r.tier);
                    if (_done[i]) best = Math.Max(best, r.tier);
                }
                if (best < 0) return 0;
                tiers.Sort();
                return tiers.IndexOf(best) + 1;
            }
        }

        public bool Select(int index)
        {
            if (!IsAvailable(index)) return false;
            Current = index;
            return true;
        }

        /// <summary>Research points per second for a network of this size (before modifiers).</summary>
        public float BaseRate(int stations)
        {
            ResearchConfig cfg = _data.Balance.progression.research;
            return cfg.basePerSecond + cfg.perStation * (float)Math.Pow(Math.Max(0, stations), cfg.stationExponent);
        }

        public void Tick(float dt, int stations, Modifiers modifiers, float flat = 0f)
        {
            float rate = modifiers.Evaluate(Stats.Research, null, BaseRate(stations) + flat);
            LastRate = rate;
            AddPoints(rate * dt);
        }

        public void OnDelivered(int passengers, Modifiers modifiers)
        {
            float pts = passengers * _data.Balance.progression.research.perThousandDelivered / 1000f;
            AddPoints(modifiers.Evaluate(Stats.Research, null, pts));
        }

        /// <summary>Adds research points straight to the active project (or the bank if idle).</summary>
        public void AddPoints(double amount)
        {
            if (amount <= 0) return;
            Points += amount;
            if (Current < 0) return;
            ResearchDefinition def = _data.Research[Current];
            double spend = Math.Min(Points, def.cost - _progress[Current]);
            _progress[Current] += (float)spend;
            Points -= spend;
            if (_progress[Current] >= def.cost - 1e-3f) Finish(Current);
        }

        private void Finish(int index)
        {
            _done[index] = true;
            _progress[index] = _data.Research[index].cost;
            CompletedCount++;
            _modelLevel = -1;
            Current = -1;
            Completed?.Invoke(_data.Research[index]);
            PickNextIfIdle();
        }

        /// <summary>Keeps momentum: continues with the cheapest available node when nothing is selected.</summary>
        public void PickNextIfIdle()
        {
            if (Current >= 0) return;
            int next = -1;
            for (int i = 0; i < _done.Length; i++)
                if (IsAvailable(i) && (next < 0 || _data.Research[i].cost < _data.Research[next].cost)) next = i;
            if (next >= 0) { Current = next; AddPoints(0.0001); }
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            for (int i = 0; i < _done.Length; i++)
            {
                if (!_done[i]) continue;
                List<EffectDefinition> effects = _data.Research[i].effects;
                for (int e = 0; e < effects.Count; e++)
                {
                    EffectDefinition fx = effects[e];
                    if (fx.stat != stat) continue;
                    if (fx.mode == "add") add += fx.value;
                    else mult *= fx.value;
                }
            }
        }

        public SavedResearch Save()
        {
            var save = new SavedResearch { points = Points, current = Current >= 0 ? _data.Research[Current].id : null };
            for (int i = 0; i < _done.Length; i++)
            {
                if (_done[i]) save.done.Add(_data.Research[i].id);
                else if (_progress[i] > 0f) save.progress[_data.Research[i].id] = _progress[i];
            }
            return save;
        }

        public void Load(SavedResearch save)
        {
            if (save == null) return;
            Points = Math.Max(0, save.points);
            foreach (string id in save.done)
            {
                int i = _data.ResearchIndex(id);
                if (i >= 0 && !_done[i]) { _done[i] = true; _progress[i] = _data.Research[i].cost; CompletedCount++; }
            }
            foreach (KeyValuePair<string, float> kv in save.progress)
            {
                int i = _data.ResearchIndex(kv.Key);
                if (i >= 0 && !_done[i]) _progress[i] = Math.Min(kv.Value, _data.Research[i].cost * 0.999f);
            }
            _modelLevel = -1;
            int cur = _data.ResearchIndex(save.current);
            Current = IsAvailable(cur) ? cur : -1;
        }
    }

    /// <summary>The permanent bonus earned by founding new railways (prestige).</summary>
    public sealed class LegacyBonus : IModifierSource
    {
        private readonly LegacyConfig _cfg;
        public int Points { get; set; }

        public LegacyBonus(LegacyConfig cfg) => _cfg = cfg;

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (Points <= 0) return;
            if (stat == Stats.Fare) mult *= 1f + _cfg.farePerPoint * Points;
            else if (stat == Stats.Research) mult *= 1f + _cfg.researchPerPoint * Points;
        }
    }
}
