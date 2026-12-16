using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Small, fast, deterministic PCG32 random generator. System.Random is avoided because its
    /// sequence is not guaranteed to be identical across runtimes (Mono, IL2CPP, .NET), which would
    /// break seed reproducibility of worlds.
    /// </summary>
    public sealed class Rng
    {
        private ulong _state;
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        public Rng(int seed) { Reseed(seed); }
        public Rng(ulong state, bool rawState) { _state = state; }

        public ulong State => _state;

        public void Reseed(int seed)
        {
            _state = 0UL;
            NextUInt();
            _state += (ulong)(uint)seed + 0x853C49E6748FEA9BUL;
            NextUInt();
        }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + Increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Uniform int in [min, max) (max exclusive).</summary>
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(NextUInt() % (uint)(max - min));
        }

        public bool Chance(float probability) => NextFloat() < probability;

        /// <summary>Approximately normal distributed value (Irwin–Hall, 4 samples).</summary>
        public float Gaussian(float mean, float stdDev)
        {
            float sum = NextFloat() + NextFloat() + NextFloat() + NextFloat();
            return mean + (sum - 2f) * 1.7320508f * stdDev;
        }

        public Vec2 InsideUnitCircle()
        {
            float angle = NextFloat() * MathUtil.Tau;
            float radius = MathUtil.Sqrt(NextFloat());
            return new Vec2(MathUtil.Cos(angle) * radius, MathUtil.Sin(angle) * radius);
        }

        public T Pick<T>(IReadOnlyList<T> list) => list[Range(0, list.Count)];

        /// <summary>Weighted index selection. Returns -1 when all weights are zero.</summary>
        public int WeightedIndex(IReadOnlyList<float> weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++) total += Math.Max(0f, weights[i]);
            if (total <= 0f) return -1;
            float roll = NextFloat() * total;
            for (int i = 0; i < weights.Count; i++)
            {
                float w = Math.Max(0f, weights[i]);
                if (roll < w) return i;
                roll -= w;
            }
            for (int i = weights.Count - 1; i >= 0; i--) if (weights[i] > 0f) return i;
            return -1;
        }

        /// <summary>Binary search pick on a cumulative weight table (last entry = total).</summary>
        public int PickCumulative(float[] cumulative, int count)
        {
            if (count <= 0) return -1;
            float total = cumulative[count - 1];
            if (total <= 0f) return -1;
            float roll = NextFloat() * total;
            int lo = 0, hi = count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cumulative[mid] > roll) hi = mid; else lo = mid + 1;
            }
            return lo;
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
