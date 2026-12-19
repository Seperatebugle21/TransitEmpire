using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Runs every train: smooth acceleration and braking along the route polyline, platform
    /// reservation at busy stations, unloading (revenue on completed journeys), transfers and
    /// boarding. Trains are assigned automatically, one shuttle set per route; the assignment is
    /// data on each train, so a manual dispatch mode can later reassign trains freely.
    /// </summary>
    public sealed class TrainSystem
    {
        private const float HoldDistance = 6f;
        private const float ReserveDistance = 30f;

        private readonly GameData _data;
        private readonly TransportNetwork _network;
        private readonly PassengerSystem _passengers;
        private readonly Modifiers _modifiers;
        private readonly Func<PassengerGroup, double> _fare;
        private readonly List<PassengerGroup> _scratch = new List<PassengerGroup>();

        public readonly List<Train> Trains = new List<Train>();

        /// <summary>Raised after a train has unloaded and boarded at a station.</summary>
        public event Action<TrainArrival> Arrived;
        /// <summary>Raised when trains are added (route created or capacity upgrade).</summary>
        public event Action<Train> TrainAdded;

        public long Journeys { get; set; }
        public long Delivered { get; set; }
        public long VipDelivered { get; set; }

        public TrainSystem(GameData data, TransportNetwork network, PassengerSystem passengers, Modifiers modifiers, Func<PassengerGroup, double> fare)
        {
            _data = data;
            _network = network;
            _passengers = passengers;
            _modifiers = modifiers;
            _fare = fare;
        }

        private TrainConfig Cfg => _data.Balance.trains;

        public int TrainsPerRoute => MathUtil.Clamp((int)Math.Round(_modifiers.EvaluateUpgradesOnly(Stats.TrainsPerRoute, null, 1f)), 1, Cfg.maxTrainsPerRoute);
        public int Capacity => Math.Max(1, (int)_modifiers.EvaluateUpgradesOnly(Stats.TrainCapacity, null, Cfg.baseCapacity));
        public int Platforms(Station s) => Math.Max(1, (int)_modifiers.EvaluateUpgradesOnly(Stats.Platforms, s, _data.Balance.stations.basePlatforms));

        /// <summary>Extra multiplier on a fleet stat for one line (national works of the countries it touches).</summary>
        public Func<string, Route, float> LineFactor;
        /// <summary>Extra multiplier on a fleet stat at one station (national works of its country).</summary>
        public Func<string, Station, float> StationFactor;

        public float CruiseSpeed(Route route)
        {
            float v = _modifiers.Evaluate(Stats.TrainSpeed, null, Cfg.baseSpeed);
            if (LineFactor != null) v *= LineFactor(Stats.TrainSpeed, route);
            if (route.Overseas) v *= Cfg.overseasSpeedMultiplier;
            if (route.Length > 300f)
            {
                v = _modifiers.Evaluate(Stats.LongRouteSpeed, null, v);
                if (LineFactor != null) v *= LineFactor(Stats.LongRouteSpeed, route);
            }
            return Math.Max(1f, v);
        }

        /// <summary>Ensures every route runs the configured number of trains.</summary>
        public void EnsureTrainCounts()
        {
            int desired = TrainsPerRoute;
            int capacity = Capacity;
            foreach (Route route in _network.Routes)
            {
                while (route.TrainIds.Count < desired)
                {
                    int k = route.TrainIds.Count;
                    var train = new Train
                    {
                        Id = Trains.Count,
                        RouteId = route.Id,
                        Capacity = capacity,
                        State = TrainState.Moving,
                    };
                    // Spread trains over the round trip so they do not bunch up.
                    float phase = (k + 0.5f) / desired;
                    float loop = phase * 2f * route.Length;
                    if (loop <= route.Length) { train.Distance = loop; train.Direction = 1; }
                    else { train.Distance = 2f * route.Length - loop; train.Direction = -1; }
                    if (route.TrainIds.Count == 0 && desired == 1) { train.Distance = 0f; train.Direction = 1; }
                    Trains.Add(train);
                    route.TrainIds.Add(train.Id);
                    TrainAdded?.Invoke(train);
                }
            }
            foreach (Train t in Trains) t.Capacity = capacity;
        }

        public void Tick(float dt)
        {
            float accelMult = _modifiers.Evaluate(Stats.TrainAcceleration, null, 1f);
            for (int i = 0; i < Trains.Count; i++)
            {
                Train train = Trains[i];
                Route route = _network.Routes[train.RouteId];
                switch (train.State)
                {
                    case TrainState.Moving:
                        Move(train, route, dt, LineFactor != null ? accelMult * LineFactor(Stats.TrainAcceleration, route) : accelMult);
                        break;
                    case TrainState.Holding:
                        if (TryReserve(train, route)) train.State = TrainState.Moving;
                        break;
                    case TrainState.Dwelling:
                        train.Timer -= dt;
                        if (train.Timer <= 0f) Depart(train, route);
                        break;
                }
            }
        }

        private Station TargetStation(Train train, Route route) => _network.Stations[train.Direction > 0 ? route.B : route.A];

        private void Move(Train train, Route route, float dt, float accelMult)
        {
            float end = train.Direction > 0 ? route.Length : 0f;
            float remaining = Math.Abs(end - train.Distance);

            if (!train.HasPlatform && remaining < ReserveDistance && !TryReserve(train, route))
            {
                // Platforms full: brake to a stop at the signal outside the station.
                float stopAt = HoldDistance;
                if (remaining <= stopAt + 0.05f)
                {
                    train.Speed = 0f;
                    train.State = TrainState.Holding;
                    return;
                }
                remaining -= stopAt;
            }

            float accel = Cfg.acceleration * accelMult * (route.Overseas ? Cfg.overseasSpeedMultiplier : 1f);
            float cruise = CruiseSpeed(route);
            float brakeLimit = MathUtil.Sqrt(2f * accel * Math.Max(0f, remaining)) + 0.6f;
            float target = Math.Min(cruise, brakeLimit);
            if (train.Speed < target) train.Speed = Math.Min(target, train.Speed + accel * dt);
            else train.Speed = Math.Max(target, train.Speed - accel * 2f * dt);

            float step = train.Speed * dt;
            if (step >= remaining && train.HasPlatform)
            {
                train.Distance = end;
                Arrive(train, route);
                return;
            }
            train.Distance += Math.Min(step, remaining) * train.Direction;
        }

        private bool TryReserve(Train train, Route route)
        {
            if (train.HasPlatform) return true;
            Station target = TargetStation(train, route);
            if (target.PlatformsInUse >= Platforms(target)) return false;
            target.PlatformsInUse++;
            train.HasPlatform = true;
            return true;
        }

        private void Arrive(Train train, Route route)
        {
            Station station = TargetStation(train, route);
            train.Speed = 0f;
            train.State = TrainState.Dwelling;
            Journeys++;

            var arrival = new TrainArrival { TrainId = train.Id, StationId = station.Id, RouteId = train.RouteId };

            // Unload: completed journeys pay, everyone else transfers (if the concourse has room).
            int transferLimit = _passengers.WaitingCapacity(station) * 2;
            _scratch.Clear();
            _scratch.AddRange(train.Cargo);
            train.Cargo.Clear();
            train.Load = 0;
            train.VipOnboard = 0;
            foreach (PassengerGroup g in _scratch)
            {
                if (g.Destination == station.Id)
                {
                    double fare = _fare(g) * g.Count;
                    arrival.Revenue += fare;
                    arrival.Delivered += g.Count;
                    if (g.IsVip)
                    {
                        arrival.VipDelivered += g.Count;
                        arrival.VipRevenue += fare;
                    }
                }
                else if (station.Waiting + g.Count <= transferLimit && _passengers.Enqueue(station, g)) arrival.Transferred += g.Count;
                else
                {
                    station.PassengersLost += g.Count;
                    _passengers.Lost += g.Count;
                }
            }

            // Board passengers heading down this route.
            int queueIndex = station.QueueIndexForRoute(route.Id);
            if (queueIndex >= 0)
            {
                List<PassengerGroup> queue = station.Queues[queueIndex];
                arrival.Boarded = PassengerGroupList.TakeFront(queue, train.Cargo, train.Capacity);
                station.Waiting -= arrival.Boarded;
                int vip = PassengerGroupList.CountVip(train.Cargo);
                station.WaitingVip = Math.Max(0, station.WaitingVip - vip);
                train.Load = arrival.Boarded;
                train.VipOnboard = vip;
                station.PassengersDeparted += arrival.Boarded;
                station.PassengerRate.Add(arrival.Boarded);
            }

            Delivered += arrival.Delivered;
            VipDelivered += arrival.VipDelivered;
            station.PassengersDelivered += arrival.Delivered;
            station.RevenueTotal += arrival.Revenue;
            station.RevenueRate.Add(arrival.Revenue);
            station.Population = Math.Min(station.BasePopulation * _data.Balance.stations.maxPopulationMultiplier,
                station.Population + (arrival.Delivered + arrival.Boarded) * _data.Balance.stations.populationGrowthPerDelivered
                * _data.Themes[station.ThemeIndex].growthMultiplier * Math.Max(0f, _modifiers.EvaluateUpgradesOnly(Stats.Growth, station, 1f)));

            float processing = _modifiers.Evaluate(Stats.Processing, station, Cfg.processingRate);
            float baseDwell = _modifiers.Evaluate(Stats.DwellTime, null, Cfg.baseDwellSeconds);
            if (StationFactor != null) baseDwell *= StationFactor(Stats.DwellTime, station);
            float dwell = baseDwell + (arrival.Delivered + arrival.Transferred + arrival.Boarded) / Math.Max(1f, processing);
            train.Timer = Math.Min(Cfg.maxDwellSeconds, dwell);

            Arrived?.Invoke(arrival);
        }

        private void Depart(Train train, Route route)
        {
            Station station = TargetStation(train, route);
            if (train.HasPlatform)
            {
                station.PlatformsInUse = Math.Max(0, station.PlatformsInUse - 1);
                train.HasPlatform = false;
            }
            train.Direction = -train.Direction;
            train.State = TrainState.Moving;
            train.Speed = 0f;
        }

        /// <summary>Position along the route for rendering, with the train's facing direction.</summary>
        public Vec2 GetPose(Train train, out Vec2 facing)
        {
            Route route = _network.Routes[train.RouteId];
            Vec2 p = route.Sample(train.Distance, out Vec2 tangent);
            facing = train.Direction > 0 ? tangent : -tangent;
            return p;
        }
    }
}
