using System;
using System.Collections.Generic;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Anti-aliased vector drawing on an <see cref="Image"/> using signed distance functions.
    /// Coordinates are in pixels with y up. Every primitive is resolution independent, so the
    /// same icon code produces crisp @2x and @3x sprites.
    /// </summary>
    public sealed class Painter
    {
        public readonly Image Target;
        public BlendMode Mode = BlendMode.Normal;

        public Painter(Image target) { Target = target; }

        private delegate float Sdf(float x, float y);

        // ------------------------------------------------------------------ core fill

        private void FillSdf(Sdf sdf, float minX, float minY, float maxX, float maxY, Rgba color, float softness = 1f)
        {
            int x0 = Math.Max(0, (int)Math.Floor(minX - softness - 1)), y0 = Math.Max(0, (int)Math.Floor(minY - softness - 1));
            int x1 = Math.Min(Target.Width - 1, (int)Math.Ceiling(maxX + softness + 1)), y1 = Math.Min(Target.Height - 1, (int)Math.Ceiling(maxY + softness + 1));
            float inv = 1f / Math.Max(0.5f, softness);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = sdf(x + 0.5f, y + 0.5f);
                    float coverage = 0.5f - d * inv;
                    if (coverage <= 0f) continue;
                    Target.Blend(x, y, color, coverage > 1f ? 1f : coverage, Mode);
                }
            }
        }

        // ------------------------------------------------------------------ primitives

        public void Circle(float cx, float cy, float radius, Rgba color, float softness = 1f)
        {
            FillSdf((x, y) => Dist(x - cx, y - cy) - radius, cx - radius, cy - radius, cx + radius, cy + radius, color, softness);
        }

        public void Ring(float cx, float cy, float radius, float thickness, Rgba color, float softness = 1f)
        {
            float half = thickness * 0.5f;
            FillSdf((x, y) => Math.Abs(Dist(x - cx, y - cy) - radius) - half, cx - radius - half, cy - radius - half, cx + radius + half, cy + radius + half, color, softness);
        }

        /// <summary>Partial ring from angle a0 to a1 (radians, counter-clockwise from +x).</summary>
        public void Arc(float cx, float cy, float radius, float thickness, float a0, float a1, Rgba color, bool roundCaps = true)
        {
            float half = thickness * 0.5f;
            var p0 = new Simulation.Vec2(cx + (float)Math.Cos(a0) * radius, cy + (float)Math.Sin(a0) * radius);
            var p1 = new Simulation.Vec2(cx + (float)Math.Cos(a1) * radius, cy + (float)Math.Sin(a1) * radius);
            FillSdf((x, y) =>
            {
                float ang = (float)Math.Atan2(y - cy, x - cx);
                if (InArc(ang, a0, a1)) return Math.Abs(Dist(x - cx, y - cy) - radius) - half;
                if (!roundCaps) return 1e6f;
                return Math.Min(Dist(x - p0.x, y - p0.y), Dist(x - p1.x, y - p1.y)) - half;
            }, cx - radius - half, cy - radius - half, cx + radius + half, cy + radius + half, color);
        }

        public void RoundedRect(float x0, float y0, float x1, float y1, float radius, Rgba color, float softness = 1f)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f;
            radius = Math.Min(radius, Math.Min(hx, hy));
            FillSdf((x, y) =>
            {
                float qx = Math.Abs(x - cx) - hx + radius, qy = Math.Abs(y - cy) - hy + radius;
                return Dist(Math.Max(qx, 0f), Math.Max(qy, 0f)) + Math.Min(Math.Max(qx, qy), 0f) - radius;
            }, x0, y0, x1, y1, color, softness);
        }

        public void Rect(float x0, float y0, float x1, float y1, Rgba color) => RoundedRect(x0, y0, x1, y1, 0f, color);

        /// <summary>Stroked rounded rectangle outline.</summary>
        public void RoundedRectOutline(float x0, float y0, float x1, float y1, float radius, float thickness, Rgba color)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f, hy = (y1 - y0) * 0.5f;
            radius = Math.Min(radius, Math.Min(hx, hy));
            float half = thickness * 0.5f;
            FillSdf((x, y) =>
            {
                float qx = Math.Abs(x - cx) - hx + radius, qy = Math.Abs(y - cy) - hy + radius;
                float d = Dist(Math.Max(qx, 0f), Math.Max(qy, 0f)) + Math.Min(Math.Max(qx, qy), 0f) - radius;
                return Math.Abs(d + half) - half;
            }, x0, y0, x1, y1, color);
        }

        /// <summary>Line segment with round caps (a "capsule").</summary>
        public void Line(float ax, float ay, float bx, float by, float width, Rgba color, float softness = 1f)
        {
            float half = width * 0.5f;
            float dx = bx - ax, dy = by - ay;
            float lenSq = dx * dx + dy * dy;
            FillSdf((x, y) =>
            {
                float t = lenSq > 1e-6f ? Clamp01(((x - ax) * dx + (y - ay) * dy) / lenSq) : 0f;
                return Dist(x - (ax + dx * t), y - (ay + dy * t)) - half;
            }, Math.Min(ax, bx) - half, Math.Min(ay, by) - half, Math.Max(ax, bx) + half, Math.Max(ay, by) + half, color, softness);
        }

        public void Polyline(IReadOnlyList<Simulation.Vec2> points, float width, Rgba color)
        {
            for (int i = 0; i < points.Count - 1; i++) Line(points[i].x, points[i].y, points[i + 1].x, points[i + 1].y, width, color);
        }

        /// <summary>Filled polygon (any winding), anti-aliased via edge distance.</summary>
        public void Polygon(IReadOnlyList<Simulation.Vec2> pts, Rgba color, float softness = 1f)
        {
            if (pts.Count < 3) return;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in pts)
            {
                minX = Math.Min(minX, p.x); minY = Math.Min(minY, p.y);
                maxX = Math.Max(maxX, p.x); maxY = Math.Max(maxY, p.y);
            }
            int n = pts.Count;
            FillSdf((x, y) =>
            {
                float d = float.MaxValue;
                bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    var a = pts[j];
                    var b = pts[i];
                    float ex = b.x - a.x, ey = b.y - a.y;
                    float wx = x - a.x, wy = y - a.y;
                    float len = ex * ex + ey * ey;
                    float t = len > 1e-9f ? Clamp01((wx * ex + wy * ey) / len) : 0f;
                    d = Math.Min(d, Dist(wx - ex * t, wy - ey * t));
                    if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                }
                return inside ? -d : d;
            }, minX, minY, maxX, maxY, color, softness);
        }

        public void Triangle(float ax, float ay, float bx, float by, float cx, float cy, Rgba color)
        {
            Polygon(new[] { new Simulation.Vec2(ax, ay), new Simulation.Vec2(bx, by), new Simulation.Vec2(cx, cy) }, color);
        }

        /// <summary>Soft radial glow with Gaussian-like falloff.</summary>
        public void Glow(float cx, float cy, float radius, Rgba color, float intensity = 1f)
        {
            int x0 = Math.Max(0, (int)(cx - radius)), x1 = Math.Min(Target.Width - 1, (int)(cx + radius));
            int y0 = Math.Max(0, (int)(cy - radius)), y1 = Math.Min(Target.Height - 1, (int)(cy + radius));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Dist(x + 0.5f - cx, y + 0.5f - cy) / radius;
                    if (d >= 1f) continue;
                    float falloff = (float)Math.Exp(-d * d * 4.5f) * (1f - d);
                    Target.Blend(x, y, color, falloff * intensity, Mode);
                }
            }
        }

        /// <summary>Vertical gradient over a rectangle (bottom colour → top colour).</summary>
        public void VerticalGradient(int x0, int y0, int x1, int y1, Rgba bottom, Rgba top)
        {
            for (int y = Math.Max(0, y0); y <= Math.Min(Target.Height - 1, y1); y++)
            {
                float t = y1 > y0 ? (y - y0) / (float)(y1 - y0) : 0f;
                Rgba c = Rgba.Lerp(bottom, top, t);
                for (int x = Math.Max(0, x0); x <= Math.Min(Target.Width - 1, x1); x++) Target.Blend(x, y, c, 1f, Mode);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static float Dist(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static bool InArc(float a, float a0, float a1)
        {
            const float tau = (float)(Math.PI * 2);
            float span = a1 - a0;
            float rel = a - a0;
            rel -= (float)Math.Floor(rel / tau) * tau;
            span -= (float)Math.Floor(span / tau) * tau;
            if (span == 0f) span = tau;
            return rel <= span;
        }
    }
}
