using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public enum TrainState { Moving, Holding, Dwelling }

    /// <summary>
    /// A train shuttling along one route. Position is a distance along the route polyline so the
    /// presentation layer can place it smoothly without the simulation knowing about transforms.
    /// The route assignment is a plain field, which keeps a future manual-dispatch mode simple.
    /// </summary>
    public sealed class Train
    {
        public int Id;
        public int RouteId;
        /// <summary>Distance from station A in km.</summary>
        public float Distance;
        /// <summary>+1 travelling A→B, -1 travelling B→A.</summary>
        public int Direction = 1;
        public TrainState State;
        public float Speed;
        public float Timer;
        public bool HasPlatform;
        public int Capacity;
        public readonly List<PassengerGroup> Cargo = new List<PassengerGroup>();
        public int Load;
        public int VipOnboard;
        public bool Retiring;
    }

    /// <summary>Reported to the presentation layer whenever a train finishes unloading.</summary>
    public struct TrainArrival
    {
        public int TrainId;
        public int StationId;
        public int RouteId;
        /// <summary>Goods revenue for the leg just completed (0 until freight is researched).</summary>
        public double FreightRevenue;
        public int Delivered;
        public int Transferred;
        public int Boarded;
        public int VipDelivered;
        public double Revenue;
        public double VipRevenue;
    }
}
