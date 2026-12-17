using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Fog of war: a cold, deep mist over the unknown world. Inside opened countries, land on
    /// reachable continents shows faintly through it and every discovered city clears a soft,
    /// irregular pocket around itself. Countries that are not open yet (and the edge of the world
    /// beyond the atlas) lie under an opaque bank of mist that thickens gradually from their
    /// border, so there is never a hard edge. Rebuilt only when the network changes.
    /// </summary>
    public sealed class FogRenderer
    {
        public const float RevealRadiusKm = 330f;
        /// <summary>How far the mist extends beyond the atlas (km), so the world never ends in a hard edge.</summary>
        public const float MarginKm = 2400f;
        /// <summary>Distance over which the mist thickens into a locked country (km).</summary>
        public const float BorderFadeKm = 520f;

        private readonly WorldMap _map;
        private readonly Noise _edgeNoise;
        public readonly int Width;
        public readonly int Height;
        /// <summary>World position of the fog image's lower-left corner and its scale.</summary>
        public readonly float X0, Y0, KmPerPx;
        private readonly float[] _reveal;

        public FogRenderer(WorldMap map, int width = 512)
        {
            _map = map;
            Width = width;
            X0 = map.MinX - MarginKm;
            Y0 = map.MinY - MarginKm;
            float spanX = map.Width + MarginKm * 2f, spanY = map.Height + MarginKm * 2f;
            Height = Math.Max(1, (int)Math.Round(width * spanY / spanX));
            KmPerPx = spanX / width;
            _reveal = new float[Width * Height];
            _edgeNoise = new Noise(MathUtil.Hash(map.Seed, 201));
        }

        public float SpanX => Width * KmPerPx;
        public float SpanY => Height * KmPerPx;

        /// <summary>Renders the fog for the given stations, unlocked continents and opened countries.</summary>
        public Image Render(IReadOnlyList<Station> stations, Func<int, bool> continentUnlocked, Func<int, bool> regionUnlocked = null)
        {
            Array.Clear(_reveal, 0, _reveal.Length);
            foreach (Station s in stations) Stamp(s.Position);

            var open = new List<Region>();
            foreach (Region r in _map.Regions) if (r.Id == 0 || (regionUnlocked != null && regionUnlocked(r.Id))) open.Add(r);

            var img = new Image(Width, Height);
            Parallel.For(0, Height, y =>
            {
                for (int x = 0; x < Width; x++)
                {
                    var p = new Vec2(X0 + (x + 0.5f) * KmPerPx, Y0 + (y + 0.5f) * KmPerPx);
                    float n = _edgeNoise.Fbm(p.x / 420f, p.y / 420f, 3);
                    // Distance into closed territory (0 inside an opened country).
                    float outside = open.Count == 0 ? 0f : float.MaxValue;
                    foreach (Region r in open)
                    {
                        float dx = Math.Max(Math.Max(r.MinX - p.x, p.x - r.MaxX), 0f);
                        float dy = Math.Max(Math.Max(r.MinY - p.y, p.y - r.MaxY), 0f);
                        outside = Math.Min(outside, MathUtil.Sqrt(dx * dx + dy * dy));
                    }
                    float closed = MathUtil.SmoothStep(0f, BorderFadeKm, outside + n * 140f);
                    float a;
                    if (closed >= 0.999f) a = 1f;
                    else
                    {
                        float e = _map.InBounds(p) ? _map.SampleElevation(p) : -1f;
                        int continent = e > _map.SeaLevel ? _map.ContinentAt(p) : -1;
                        bool reachableLand = continent >= 0 && continentUnlocked(continent);
                        float baseAlpha = reachableLand ? 0.62f : (e > _map.SeaLevel ? 0.8f : 0.86f);
                        baseAlpha = MathUtil.Clamp01(baseAlpha + n * 0.08f);
                        float local = baseAlpha * (1f - _reveal[y * Width + x]);
                        a = MathUtil.Lerp(local, 1f, closed);
                    }
                    Rgba c = Rgba.Lerp(Palette.FogDeep, Palette.Mist, 0.35f + n * 0.3f);
                    img.Pixels[y * Width + x] = c.WithAlpha(a);
                }
            });
            return img;
        }

        private void Stamp(Vec2 center)
        {
            float r = RevealRadiusKm * 1.15f;
            int x0 = Math.Max(0, (int)((center.x - r - X0) / KmPerPx)), x1 = Math.Min(Width - 1, (int)((center.x + r - X0) / KmPerPx));
            int y0 = Math.Max(0, (int)((center.y - r - Y0) / KmPerPx)), y1 = Math.Min(Height - 1, (int)((center.y + r - Y0) / KmPerPx));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vec2(X0 + (x + 0.5f) * KmPerPx, Y0 + (y + 0.5f) * KmPerPx);
                    float d = Vec2.Distance(p, center) + _edgeNoise.Fbm(p.x / 150f, p.y / 150f, 2) * 70f;
                    float v = MathUtil.SmoothStep(RevealRadiusKm, RevealRadiusKm * 0.45f, d);
                    int i = y * Width + x;
                    if (v > _reveal[i]) _reveal[i] = v;
                }
            }
        }
    }
}
