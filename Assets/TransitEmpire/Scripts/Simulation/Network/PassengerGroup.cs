using System;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// A bundle of passengers sharing origin, destination and type. The simulation moves these
    /// value types around instead of individual passenger objects, so tens of thousands of
    /// travellers cost only a few hundred small structs.
    /// </summary>
    public struct PassengerGroup
    {
        public int Origin;
        public int Destination;
        public int Type;
        public int Count;
        /// <summary>Shortest network distance origin→destination at spawn time (km).</summary>
        public float TripKm;
        /// <summary>Extra fare multiplier (VIPs roll a random premium).</summary>
        public float FareMultiplier;
        public bool CrossesOcean;
        public bool IsVip;

        public bool CanMerge(in PassengerGroup other) =>
            !IsVip && !other.IsVip && Origin == other.Origin && Destination == other.Destination && Type == other.Type;
    }

    public static class PassengerGroupList
    {
        /// <summary>Adds a group, merging it into an existing compatible group when possible.</summary>
        public static void AddMerged(System.Collections.Generic.List<PassengerGroup> list, PassengerGroup group)
        {
            for (int i = list.Count - 1; i >= 0 && i >= list.Count - 24; i--)
            {
                if (list[i].CanMerge(group))
                {
                    PassengerGroup g = list[i];
                    g.Count += group.Count;
                    list[i] = g;
                    return;
                }
            }
            list.Add(group);
        }

        public static int Total(System.Collections.Generic.List<PassengerGroup> list)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++) n += list[i].Count;
            return n;
        }

        public static int CountVip(System.Collections.Generic.List<PassengerGroup> list)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].IsVip) n += list[i].Count;
            return n;
        }

        /// <summary>Removes up to <paramref name="max"/> passengers from the front, appending them to <paramref name="into"/>.</summary>
        public static int TakeFront(System.Collections.Generic.List<PassengerGroup> from, System.Collections.Generic.List<PassengerGroup> into, int max)
        {
            int taken = 0;
            int consumed = 0;
            while (consumed < from.Count && taken < max)
            {
                PassengerGroup g = from[consumed];
                int take = Math.Min(g.Count, max - taken);
                PassengerGroup moved = g;
                moved.Count = take;
                AddMerged(into, moved);
                taken += take;
                if (take == g.Count) consumed++;
                else
                {
                    g.Count -= take;
                    from[consumed] = g;
                }
            }
            if (consumed > 0) from.RemoveRange(0, consumed);
            return taken;
        }
    }
}
