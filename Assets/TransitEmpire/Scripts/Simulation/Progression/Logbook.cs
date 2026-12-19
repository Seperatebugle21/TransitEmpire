using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// The trainspotter's logbook: every train class that has run on the network and every kind of
    /// station building the railway has owned. Each ten entries of either kind add 1% to fares
    /// (enthusiasts travel to see them).
    /// </summary>
    public sealed class Logbook : IModifierSource
    {
        public const float FarePerTen = 0.01f;

        private readonly HashSet<int> _trains = new HashSet<int>();
        private readonly HashSet<int> _stations = new HashSet<int>();
        private readonly List<TrainClass> _newTrains = new List<TrainClass>();
        private readonly List<StationType> _newStations = new List<StationType>();

        public int TrainCount => _trains.Count;
        public int StationCount => _stations.Count;
        public bool HasTrain(int id) => _trains.Contains(id);
        public bool HasStation(int key) => _stations.Contains(key);

        /// <summary>Fare bonus from the collection (0.05 = +5%).</summary>
        public float FareBonus => FarePerTen * (TrainCount / 10 + StationCount / 10);

        /// <summary>New entries since the last observation (raised once per batch).</summary>
        public event Action<IReadOnlyList<TrainClass>, IReadOnlyList<StationType>> Logged;

        /// <summary>Notes every train class running and every station type standing right now.</summary>
        public void Observe(GameSimulation sim)
        {
            _newTrains.Clear();
            _newStations.Clear();
            foreach (Train t in sim.Trains.Trains)
            {
                if (t.Retiring) continue;
                TrainClass c = sim.ClassOf(t);
                if (c != null && _trains.Add(c.Id)) _newTrains.Add(c);
            }
            foreach (Station s in sim.Network.Stations)
            {
                StationType type = sim.StationTypeOf(s);
                if (type != null && _stations.Add(type.Id)) _newStations.Add(type);
            }
            if (_newTrains.Count > 0 || _newStations.Count > 0) Logged?.Invoke(_newTrains, _newStations);
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            if (stat == Stats.Fare) mult *= 1f + FareBonus;
        }

        public List<int> SaveTrains() => new List<int>(_trains);
        public List<int> SaveStations() => new List<int>(_stations);

        public void Load(List<int> trains, List<int> stations)
        {
            _trains.Clear();
            _stations.Clear();
            if (trains != null) foreach (int id in trains) _trains.Add(id);
            if (stations != null) foreach (int id in stations) _stations.Add(id);
        }
    }
}
