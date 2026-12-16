using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>A discovered city and the player's station in it.</summary>
    public sealed class Station
    {
        public int Id;
        public int SiteId;
        public int ContinentId;
        public Vec2 Position;
        public string Name;
        public int ThemeIndex;
        public string Description;
        public float BasePopulation;
        public float Population;
        /// <summary>0 for the starting city, 1 for the first discovery, ...</summary>
        public int DiscoveryIndex;
        public SiteFeature Features;
        /// <summary>Levels of station-scope upgrades, indexed by upgrade index in GameData.</summary>
        public int[] UpgradeLevels;

        // ---- runtime state (not saved; rebuilt on load)
        public readonly List<int> RouteIds = new List<int>();
        /// <summary>Waiting passengers grouped per outgoing route (parallel to RouteIds).</summary>
        public readonly List<List<PassengerGroup>> Queues = new List<List<PassengerGroup>>();
        public int Waiting;
        public int WaitingVip;
        public int PlatformsInUse;
        public float SpawnAccumulator;

        // ---- statistics
        public double RevenueTotal;
        public long PassengersDelivered;
        public long PassengersDeparted;
        public long PassengersLost;
        public readonly RollingRate RevenueRate = new RollingRate(60);
        public readonly RollingRate PassengerRate = new RollingRate(60);

        public int QueueIndexForRoute(int routeId)
        {
            for (int i = 0; i < RouteIds.Count; i++) if (RouteIds[i] == routeId) return i;
            return -1;
        }
    }
}
