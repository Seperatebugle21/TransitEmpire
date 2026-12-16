using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Stations, routes and all-pairs routing. Routing tables are recomputed only when the network
    /// changes (a discovery), never per frame. For each (from, to) pair the table stores the route
    /// a passenger should take next and the shortest network distance.
    /// </summary>
    public sealed class TransportNetwork
    {
        public readonly List<Station> Stations = new List<Station>();
        public readonly List<Route> Routes = new List<Route>();

        private int[] _nextRoute = Array.Empty<int>();
        private float[] _distance = Array.Empty<float>();
        private int _size;

        /// <summary>Incremented on every topology change so dependants can lazily rebuild caches.</summary>
        public int Version { get; private set; }

        public Station AddStation(Station station)
        {
            station.Id = Stations.Count;
            Stations.Add(station);
            Version++;
            return station;
        }

        public Route AddRoute(Route route)
        {
            route.Id = Routes.Count;
            Routes.Add(route);
            Stations[route.A].RouteIds.Add(route.Id);
            Stations[route.A].Queues.Add(new List<PassengerGroup>());
            Stations[route.B].RouteIds.Add(route.Id);
            Stations[route.B].Queues.Add(new List<PassengerGroup>());
            Version++;
            return route;
        }

        public void RecomputeRouting()
        {
            int n = Stations.Count;
            _size = n;
            _nextRoute = new int[n * n];
            _distance = new float[n * n];
            var dist = new float[n];
            var firstRoute = new int[n];
            var heap = new MinHeap(n * 2);
            for (int src = 0; src < n; src++)
            {
                for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; firstRoute[i] = -1; }
                dist[src] = 0f;
                heap.Clear();
                heap.Push(src, 0f);
                while (heap.Count > 0)
                {
                    heap.Pop(out int u, out float du);
                    if (du > dist[u]) continue;
                    List<int> routes = Stations[u].RouteIds;
                    for (int r = 0; r < routes.Count; r++)
                    {
                        Route route = Routes[routes[r]];
                        int v = route.Other(u);
                        float nd = du + route.Length;
                        if (nd < dist[v] - 1e-3f)
                        {
                            dist[v] = nd;
                            firstRoute[v] = u == src ? route.Id : firstRoute[u];
                            heap.Push(v, nd);
                        }
                    }
                }
                int row = src * n;
                for (int dst = 0; dst < n; dst++)
                {
                    _distance[row + dst] = dist[dst] == float.MaxValue ? -1f : dist[dst];
                    _nextRoute[row + dst] = firstRoute[dst];
                }
            }
            Version++;
        }

        /// <summary>Route id to take from <paramref name="from"/> towards <paramref name="to"/>, or -1.</summary>
        public int NextRoute(int from, int to) => from < _size && to < _size ? _nextRoute[from * _size + to] : -1;

        /// <summary>Shortest network distance in km, or -1 when unreachable.</summary>
        public float PathDistance(int from, int to) => from < _size && to < _size ? _distance[from * _size + to] : -1f;

        public bool Reachable(int from, int to) => from != to && PathDistance(from, to) > 0f;

        /// <summary>Whether the shortest path between two stations uses an overseas link.</summary>
        public bool PathCrossesOcean(int from, int to)
        {
            int current = from, guard = 0;
            while (current != to && guard++ < _size)
            {
                int r = NextRoute(current, to);
                if (r < 0) return false;
                if (Routes[r].Overseas) return true;
                current = Routes[r].Other(current);
            }
            return false;
        }

        private sealed class MinHeap
        {
            private int[] _items;
            private float[] _keys;
            public int Count { get; private set; }

            public MinHeap(int capacity)
            {
                _items = new int[Math.Max(4, capacity)];
                _keys = new float[_items.Length];
            }

            public void Clear() => Count = 0;

            public void Push(int item, float key)
            {
                if (Count == _items.Length)
                {
                    Array.Resize(ref _items, Count * 2);
                    Array.Resize(ref _keys, Count * 2);
                }
                int i = Count++;
                _items[i] = item;
                _keys[i] = key;
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (_keys[parent] <= _keys[i]) break;
                    Swap(i, parent);
                    i = parent;
                }
            }

            public void Pop(out int item, out float key)
            {
                item = _items[0];
                key = _keys[0];
                Count--;
                _items[0] = _items[Count];
                _keys[0] = _keys[Count];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, smallest = i;
                    if (l < Count && _keys[l] < _keys[smallest]) smallest = l;
                    if (r < Count && _keys[r] < _keys[smallest]) smallest = r;
                    if (smallest == i) break;
                    Swap(i, smallest);
                    i = smallest;
                }
            }

            private void Swap(int a, int b)
            {
                (_items[a], _items[b]) = (_items[b], _items[a]);
                (_keys[a], _keys[b]) = (_keys[b], _keys[a]);
            }
        }
    }
}
