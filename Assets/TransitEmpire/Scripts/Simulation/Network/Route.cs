using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>A rail connection between two stations, with a smooth polyline path.</summary>
    public sealed class Route
    {
        public int Id;
        public int A;
        public int B;
        public bool Overseas;
        public float Length;
        public readonly List<Vec2> Path = new List<Vec2>();
        public float[] Cumulative;
        public readonly List<int> TrainIds = new List<int>();

        public int Other(int stationId) => stationId == A ? B : A;

        public void SetPath(List<Vec2> points)
        {
            Path.Clear();
            Path.AddRange(points);
            Cumulative = new float[Path.Count];
            float total = 0f;
            for (int i = 1; i < Path.Count; i++)
            {
                total += Vec2.Distance(Path[i - 1], Path[i]);
                Cumulative[i] = total;
            }
            Length = Math.Max(total, 1f);
        }

        /// <summary>Position and unit tangent at a distance (km) measured from station A.</summary>
        public Vec2 Sample(float distance, out Vec2 tangent)
        {
            if (Path.Count < 2)
            {
                tangent = new Vec2(1f, 0f);
                return Path.Count == 1 ? Path[0] : Vec2.Zero;
            }
            distance = MathUtil.Clamp(distance, 0f, Cumulative[Cumulative.Length - 1]);
            int lo = 0, hi = Cumulative.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (Cumulative[mid] <= distance) lo = mid; else hi = mid;
            }
            float segLen = Cumulative[hi] - Cumulative[lo];
            float t = segLen > 1e-5f ? (distance - Cumulative[lo]) / segLen : 0f;
            Vec2 a = Path[lo], b = Path[hi];
            tangent = (b - a).Normalized;
            return Vec2.Lerp(a, b, t);
        }
    }

    /// <summary>
    /// Generates organic rail alignments. Paths wander gently, bend around open water where
    /// possible and are smoothed with Chaikin subdivision. Geometry is a pure function of the
    /// world seed and the two station ids, so it is rebuilt identically on load instead of saved.
    /// </summary>
    public static class RouteGeometry
    {
        public static List<Vec2> Build(WorldMap world, Vec2 a, Vec2 b, bool overseas, int seed)
        {
            var rng = new Rng(seed);
            float length = Vec2.Distance(a, b);
            Vec2 dir = length > 1e-3f ? (b - a) / length : new Vec2(1f, 0f);
            Vec2 perp = dir.Perp;
            var points = new List<Vec2>();

            if (overseas)
            {
                // Long, elegant arc across the ocean.
                float bend = length * rng.Range(0.08f, 0.16f) * (rng.Chance(0.5f) ? 1f : -1f);
                const int steps = 24;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    points.Add(Vec2.Lerp(a, b, t) + perp * (MathUtil.Sin(t * MathUtil.Pi) * bend));
                }
                return points;
            }

            int segments = Math.Max(2, (int)(length / 32f));
            float amplitude = Math.Min(length * 0.07f, 34f);
            float phase1 = rng.NextFloat() * MathUtil.Tau, phase2 = rng.NextFloat() * MathUtil.Tau;
            float freq2 = rng.Range(2.2f, 3.4f);

            points.Add(a);
            for (int i = 1; i < segments; i++)
            {
                float t = i / (float)segments;
                float taper = MathUtil.Sin(t * MathUtil.Pi);
                float wobble = (MathUtil.Sin(t * MathUtil.Pi * 1.3f + phase1) * 0.65f + MathUtil.Sin(t * MathUtil.Pi * freq2 + phase2) * 0.35f) * amplitude * taper;
                Vec2 p = Vec2.Lerp(a, b, t) + perp * wobble;
                if (!world.IsLand(p)) p = NudgeOntoLand(world, p, perp, taper);
                points.Add(p);
            }
            points.Add(b);

            Chaikin(points, 2);
            return points;
        }

        private static Vec2 NudgeOntoLand(WorldMap world, Vec2 p, Vec2 perp, float taper)
        {
            float maxOffset = 90f * Math.Max(0.35f, taper);
            for (float o = 8f; o <= maxOffset; o += 8f)
            {
                Vec2 left = p + perp * o;
                if (world.IsLand(left)) return left;
                Vec2 right = p - perp * o;
                if (world.IsLand(right)) return right;
            }
            return p; // short bridge across the water
        }

        /// <summary>Corner-cutting subdivision; keeps the first and last point fixed.</summary>
        public static void Chaikin(List<Vec2> points, int iterations)
        {
            var buffer = new List<Vec2>(points.Count * 2);
            for (int it = 0; it < iterations; it++)
            {
                if (points.Count < 3) return;
                buffer.Clear();
                buffer.Add(points[0]);
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vec2 p0 = points[i], p1 = points[i + 1];
                    buffer.Add(Vec2.Lerp(p0, p1, 0.25f));
                    buffer.Add(Vec2.Lerp(p0, p1, 0.75f));
                }
                buffer.Add(points[points.Count - 1]);
                points.Clear();
                points.AddRange(buffer);
            }
        }
    }
}
