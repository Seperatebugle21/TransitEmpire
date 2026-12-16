using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public sealed class ActiveEvent
    {
        public int DefinitionIndex;
        public EventDefinition Definition;
        public float Remaining;
        public float Duration;
        /// <summary>Target station for "station" events, otherwise -1.</summary>
        public int StationId = -1;
        public string TargetTag;

        public float Progress => Duration > 0f ? 1f - Remaining / Duration : 1f;
    }

    /// <summary>
    /// Schedules weighted random events with cooldowns and a no-repeat history, and answers
    /// "what is the combined event modifier on stat X at station Y" queries.
    /// </summary>
    public sealed class EventSystem
    {
        private readonly GameData _data;
        private readonly EventScheduleConfig _cfg;
        private readonly List<ActiveEvent> _active = new List<ActiveEvent>();
        private readonly float[] _cooldowns;
        private readonly List<int> _history = new List<int>();
        private readonly List<float> _weights = new List<float>();
        private readonly List<int> _candidates = new List<int>();

        public float TimeToNextEvent { get; private set; }
        public IReadOnlyList<ActiveEvent> Active => _active;

        public event System.Action<ActiveEvent> Started;
        public event System.Action<ActiveEvent> Ended;

        public EventSystem(GameData data)
        {
            _data = data;
            _cfg = data.Balance.events;
            _cooldowns = new float[data.Events.Count];
            TimeToNextEvent = _cfg.firstEventDelay;
        }

        public void Tick(float dt, TransportNetwork network, Rng rng)
        {
            for (int i = 0; i < _cooldowns.Length; i++) if (_cooldowns[i] > 0f) _cooldowns[i] -= dt;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveEvent e = _active[i];
                e.Remaining -= dt;
                if (e.Remaining <= 0f)
                {
                    _active.RemoveAt(i);
                    Ended?.Invoke(e);
                }
            }

            TimeToNextEvent -= dt;
            if (TimeToNextEvent > 0f) return;
            TimeToNextEvent = rng.Range(_cfg.intervalMin, _cfg.intervalMax);
            if (_active.Count >= _cfg.maxConcurrent) return;
            TryStartRandom(network, rng);
        }

        public ActiveEvent TryStartRandom(TransportNetwork network, Rng rng)
        {
            _candidates.Clear();
            _weights.Clear();
            for (int i = 0; i < _data.Events.Count; i++)
            {
                EventDefinition def = _data.Events[i];
                if (_cooldowns[i] > 0f || _history.Contains(i) || IsActive(i)) continue;
                if (network.Stations.Count < def.minStations) continue;
                if (def.target.StartsWith("tag:") && !AnyStationWithTag(network, def.target.Substring(4))) continue;
                _candidates.Add(i);
                _weights.Add(def.weight);
            }
            int pick = rng.WeightedIndex(_weights);
            if (pick < 0) return null;
            return Start(_candidates[pick], network, rng);
        }

        public ActiveEvent Start(int definitionIndex, TransportNetwork network, Rng rng, float? duration = null, int forcedStation = -1)
        {
            EventDefinition def = _data.Events[definitionIndex];
            var active = new ActiveEvent
            {
                DefinitionIndex = definitionIndex,
                Definition = def,
                Duration = duration ?? rng.Range(def.durationMin, def.durationMax),
            };
            active.Remaining = active.Duration;
            if (def.target == "station")
            {
                active.StationId = forcedStation >= 0 ? forcedStation : PickStation(def, network, rng);
                if (active.StationId < 0) return null;
            }
            else if (def.target.StartsWith("tag:")) active.TargetTag = def.target.Substring(4);

            _active.Add(active);
            _cooldowns[definitionIndex] = def.cooldown;
            _history.Add(definitionIndex);
            while (_history.Count > _cfg.historyLength) _history.RemoveAt(0);
            Started?.Invoke(active);
            return active;
        }

        private int PickStation(EventDefinition def, TransportNetwork network, Rng rng)
        {
            if (network.Stations.Count == 0) return -1;
            var weights = new List<float>(network.Stations.Count);
            foreach (Station s in network.Stations)
            {
                float w = 1f;
                if (!string.IsNullOrEmpty(def.preferTag) && _data.Themes[s.ThemeIndex].tags.Contains(def.preferTag)) w *= 4f;
                weights.Add(w);
            }
            return rng.WeightedIndex(weights);
        }

        private bool AnyStationWithTag(TransportNetwork network, string tag)
        {
            foreach (Station s in network.Stations) if (_data.Themes[s.ThemeIndex].tags.Contains(tag)) return true;
            return false;
        }

        private bool IsActive(int definitionIndex)
        {
            for (int i = 0; i < _active.Count; i++) if (_active[i].DefinitionIndex == definitionIndex) return true;
            return false;
        }

        /// <summary>Whether an active event affects the given station (null = network-wide query).</summary>
        public bool Affects(ActiveEvent e, EffectDefinition fx, Station station)
        {
            if (fx.global) return true;
            switch (e.Definition.target)
            {
                case "all": return true;
                case "station": return station != null && station.Id == e.StationId;
                default:
                    return station != null && e.TargetTag != null && _data.Themes[station.ThemeIndex].tags.Contains(e.TargetTag);
            }
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                ActiveEvent e = _active[i];
                List<EffectDefinition> effects = e.Definition.effects;
                for (int f = 0; f < effects.Count; f++)
                {
                    EffectDefinition fx = effects[f];
                    if (fx.stat != stat || !Affects(e, fx, station)) continue;
                    if (fx.mode == "add") add += fx.value;
                    else mult *= fx.value;
                }
            }
        }

        /// <summary>Whether any active event touches this station (for map indicators).</summary>
        public ActiveEvent EventAtStation(Station station)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                ActiveEvent e = _active[i];
                if (e.Definition.target == "station" && e.StationId == station.Id) return e;
                if (e.TargetTag != null && _data.Themes[station.ThemeIndex].tags.Contains(e.TargetTag)) return e;
            }
            return null;
        }

        // ---- persistence

        public List<SavedEvent> Save()
        {
            var list = new List<SavedEvent>();
            foreach (ActiveEvent e in _active)
                list.Add(new SavedEvent { id = e.Definition.id, remaining = e.Remaining, duration = e.Duration, station = e.StationId });
            return list;
        }

        public Dictionary<string, float> SaveCooldowns()
        {
            var dict = new Dictionary<string, float>();
            for (int i = 0; i < _cooldowns.Length; i++) if (_cooldowns[i] > 0f) dict[_data.Events[i].id] = _cooldowns[i];
            return dict;
        }

        public void Load(List<SavedEvent> active, Dictionary<string, float> cooldowns, float nextEvent, TransportNetwork network, Rng rng)
        {
            TimeToNextEvent = nextEvent > 0f ? nextEvent : _cfg.firstEventDelay;
            if (cooldowns != null)
                foreach (KeyValuePair<string, float> kv in cooldowns)
                {
                    int i = _data.EventIndex(kv.Key);
                    if (i >= 0) _cooldowns[i] = kv.Value;
                }
            if (active == null) return;
            foreach (SavedEvent saved in active)
            {
                int i = _data.EventIndex(saved.id);
                if (i < 0 || saved.remaining <= 0f) continue;
                if (saved.station >= network.Stations.Count) continue;
                ActiveEvent e = Start(i, network, rng, saved.duration, saved.station);
                if (e != null) e.Remaining = saved.remaining;
            }
        }
    }
}
