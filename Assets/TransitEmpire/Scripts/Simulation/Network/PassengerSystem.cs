using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Generates passengers at every station and keeps them queued per outgoing route.
    /// Destinations follow a gravity model (bigger, more attractive, closer cities draw more
    /// travellers), with each passenger type preferring different city themes. All tables are
    /// cached and rebuilt only when the network changes or populations drift.
    /// </summary>
    public sealed class PassengerSystem
    {
        private const float SpawnInterval = 0.25f;
        private const float TableRefreshInterval = 30f;

        private readonly GameData _data;
        private readonly TransportNetwork _network;
        private readonly Modifiers _modifiers;
        private readonly GameClock _clock;

        private float[][] _destTables = Array.Empty<float[]>();
        private int _tableVersion = -1;
        private int _tableSize;
        private float _tableAge;
        private float _spawnTimer;
        private readonly int _typeCount;
        private readonly float[] _typeWeights;
        private readonly int _vipType;
        private readonly int _standardType;

        public long Lost { get; set; }

        public PassengerSystem(GameData data, TransportNetwork network, Modifiers modifiers, GameClock clock)
        {
            _data = data;
            _network = network;
            _modifiers = modifiers;
            _clock = clock;
            _typeCount = data.PassengerTypes.Count;
            _typeWeights = new float[_typeCount];
            _vipType = data.VipTypeIndex;
            _standardType = Math.Max(0, data.PassengerTypeIndex("standard"));
        }

        // ------------------------------------------------------------------ public queries

        public int WaitingCapacity(Station s) =>
            (int)_modifiers.Evaluate(Stats.WaitingCapacity, s, _data.Balance.stations.baseWaitingCapacity);

        /// <summary>Passengers generated per second at this station right now.</summary>
        public float SpawnRate(Station s)
        {
            PassengerConfig cfg = _data.Balance.passengers;
            int reachable = ReachableCount(s);
            if (reachable == 0) return 0f;
            ThemeDefinition theme = _data.Themes[s.ThemeIndex];
            float pop = MathUtil.Pow(Math.Max(1f, s.Population) / 100000f, cfg.populationExponent);
            float connectivity = Math.Min(cfg.maxConnectivityMultiplier,
                1f + cfg.connectivityBonusPerDoubling * (float)(Math.Log(reachable) / Math.Log(2)));
            float rate = cfg.baseSpawnPerSecond * pop * theme.demand * connectivity * _clock.DemandMultiplier;
            return _modifiers.Evaluate(Stats.Demand, s, rate);
        }

        public float VipChance(Station s)
        {
            float chance = _data.Balance.passengers.baseVipChance * _data.Themes[s.ThemeIndex].vipChanceMultiplier;
            return Math.Min(0.25f, _modifiers.Evaluate(Stats.VipChance, s, chance));
        }

        private int[] _reachable = Array.Empty<int>();

        private int ReachableCount(Station s)
        {
            if (_tableVersion == _network.Version && s.Id < _reachable.Length) return _reachable[s.Id];
            int n = 0;
            for (int i = 0; i < _network.Stations.Count; i++)
                if (i != s.Id && _network.PathDistance(s.Id, i) > 0f) n++;
            return n;
        }

        // ------------------------------------------------------------------ simulation

        public void Tick(float dt, Rng rng)
        {
            _tableAge += dt;
            if (_tableVersion != _network.Version || _tableAge > TableRefreshInterval) RebuildTables();

            _spawnTimer += dt;
            if (_spawnTimer < SpawnInterval) return;
            float step = _spawnTimer;
            _spawnTimer = 0f;

            List<Station> stations = _network.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                Station s = stations[i];
                s.SpawnAccumulator += SpawnRate(s) * step;
                int count = (int)s.SpawnAccumulator;
                if (count <= 0) continue;
                s.SpawnAccumulator -= count;
                Spawn(s, count, rng);
            }
        }

        private void Spawn(Station s, int count, Rng rng)
        {
            int capacity = WaitingCapacity(s);
            int room = capacity - s.Waiting;
            if (room <= 0)
            {
                s.PassengersLost += count;
                Lost += count;
                return;
            }
            if (count > room)
            {
                s.PassengersLost += count - room;
                Lost += count - room;
                count = room;
            }

            ThemeDefinition theme = _data.Themes[s.ThemeIndex];
            for (int t = 0; t < _typeCount; t++)
            {
                PassengerTypeDefinition def = _data.PassengerTypes[t];
                if (def.isVip) { _typeWeights[t] = 0f; continue; }
                theme.passengerWeights.TryGetValue(def.id, out float w);
                // Landmarks, research, national works and events all shift the mix of travellers.
                _typeWeights[t] = w * Math.Max(0f, _modifiers.Evaluate(Stats.TypePrefix + def.id, s, 1f));
            }

            float vipChance = VipChance(s);
            // Spawn in up to three batches so a burst still produces a mix of destinations.
            int batches = Math.Min(count, 3);
            for (int b = 0; b < batches; b++)
            {
                int batch = count / batches + (b < count % batches ? 1 : 0);
                bool vip = _vipType >= 0 && rng.Chance(vipChance * batch);
                int type = vip ? _vipType : rng.WeightedIndex(_typeWeights);
                if (type < 0) type = _standardType;
                int tableType = vip ? _standardType : type;
                int destination = PickDestination(s.Id, tableType, rng);
                if (destination < 0) return;

                var group = new PassengerGroup
                {
                    Origin = s.Id,
                    Destination = destination,
                    Type = type,
                    Count = vip ? 1 : batch,
                    TripKm = _network.PathDistance(s.Id, destination),
                    FareMultiplier = vip ? rng.Range(_data.Balance.passengers.vipFareMin, _data.Balance.passengers.vipFareMax) : 1f,
                    CrossesOcean = _network.PathCrossesOcean(s.Id, destination),
                    IsVip = vip,
                };
                Enqueue(s, group);
                if (vip && batch > 1)
                {
                    // The rest of the batch travels as ordinary passengers.
                    group.IsVip = false;
                    group.Type = _standardType;
                    group.Count = batch - 1;
                    group.FareMultiplier = 1f;
                    Enqueue(s, group);
                }
            }
        }

        private int PickDestination(int origin, int type, Rng rng)
        {
            if (origin >= _tableSize) return -1;
            float[] table = _destTables[origin * _typeCount + type];
            return table == null ? -1 : rng.PickCumulative(table, table.Length);
        }

        /// <summary>Queues a group at a station on the route towards its destination.</summary>
        public bool Enqueue(Station s, PassengerGroup group)
        {
            int route = _network.NextRoute(s.Id, group.Destination);
            int queue = route >= 0 ? s.QueueIndexForRoute(route) : -1;
            if (queue < 0) return false;
            PassengerGroupList.AddMerged(s.Queues[queue], group);
            s.Waiting += group.Count;
            if (group.IsVip) s.WaitingVip += group.Count;
            return true;
        }

        /// <summary>After a topology change, re-sorts every waiting passenger onto its new best route.</summary>
        public void RerouteAll()
        {
            var buffer = new List<PassengerGroup>();
            foreach (Station s in _network.Stations)
            {
                buffer.Clear();
                foreach (List<PassengerGroup> q in s.Queues)
                {
                    buffer.AddRange(q);
                    q.Clear();
                }
                s.Waiting = 0;
                s.WaitingVip = 0;
                foreach (PassengerGroup g in buffer) Enqueue(s, g);
            }
        }

        public void RebuildTables()
        {
            _tableVersion = _network.Version;
            _tableAge = 0f;
            List<Station> stations = _network.Stations;
            int n = stations.Count;
            _tableSize = n;
            if (_destTables.Length != n * _typeCount) _destTables = new float[n * _typeCount][];

            float gamma = _data.Balance.passengers.gravityDistanceExponent;
            var popFactor = new float[n];
            for (int d = 0; d < n; d++) popFactor[d] = MathUtil.Pow(Math.Max(1f, stations[d].Population) / 100000f, 0.8f);

            var attract = new float[_typeCount * n];
            for (int t = 0; t < _typeCount; t++)
            {
                string typeId = _data.PassengerTypes[t].id;
                for (int d = 0; d < n; d++)
                {
                    ThemeDefinition theme = _data.Themes[stations[d].ThemeIndex];
                    attract[t * n + d] = theme.attractiveness.TryGetValue(typeId, out float a) ? a : 1f;
                }
            }

            var distFactor = new float[n];
            if (_reachable.Length != n) _reachable = new int[n];
            for (int s = 0; s < n; s++)
            {
                int reachable = 0;
                for (int d = 0; d < n; d++) if (d != s && _network.PathDistance(s, d) > 0f) reachable++;
                _reachable[s] = reachable;
                for (int d = 0; d < n; d++)
                {
                    float dist = _network.PathDistance(s, d);
                    distFactor[d] = s == d || dist <= 0f ? 0f : MathUtil.Pow(Math.Max(0.4f, dist / 100f), -gamma);
                }
                for (int t = 0; t < _typeCount; t++)
                {
                    float[] table = _destTables[s * _typeCount + t];
                    if (table == null || table.Length != n) table = _destTables[s * _typeCount + t] = new float[n];
                    float total = 0f;
                    for (int d = 0; d < n; d++)
                    {
                        total += distFactor[d] * popFactor[d] * attract[t * n + d];
                        table[d] = total;
                    }
                }
            }
        }
    }
}
