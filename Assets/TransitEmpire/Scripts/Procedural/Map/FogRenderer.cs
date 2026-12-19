using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>A rendered fog mask and where it lies in the world.</summary>
    public sealed class FogImage
    {
        public Image Image;
        /// <summary>World position of the lower-left corner, and km per pixel.</summary>
        public float X0, Y0, KmPerPx;
        public float SpanX => Image.Width * KmPerPx;
        public float SpanY => Image.Height * KmPerPx;
    }

    /// <summary>
    /// Fog of war: a cold, deep mist over the unknown world. Inside opened countries, land on
    /// reachable continents shows faintly through it and every discovered city clears a soft,
    /// irregular pocket around itself. Countries that are not open yet (and the edge of the world
    /// beyond the atlas) lie under an opaque bank of mist that thickens gradually from their
    /// border, so there is never a hard edge. The mask covers only the opened countries plus a
    /// margin (the camera cannot go further), so it stays sharp however large the atlas grows.
    /// Rendering is pure: it only reads the snapshots it is given, so it is safe on a worker thread.
    /// </summary>
    public sealed class FogRenderer
    {
        public const float RevealRadiusKm = 330f;
        /// <summary>How far the mist extends beyond the opened countries (km), so the view never ends in a hard edge.</summary>
        public const float MarginKm = 2400f;
        /// <summary>Distance over which the mist thickens into a locked country (km).</summary>
        public const float BorderFadeKm = 520f;
        /// <summary>Over this distance from the mask's border the mist settles to <see cref="EdgeColor"/>.</summary>
        public const float EdgeSettleKm = 600f;

        /// <summary>
        /// The mist's colour along the mask's border. The game surrounds the mask with endless mist of
        /// exactly this colour, so however far the camera zooms out the view never ends in an edge.
        /// </summary>
        public static Rgba EdgeColor => Rgba.Lerp(Palette.FogDeep, Palette.Mist, 0.35f);

        private readonly WorldMap _map;
        private readonly Noise _edgeNoise;
        private readonly int _maxSide;

        public FogRenderer(WorldMap map, int maxSide = 1024)
        {
            _map = map;
            _maxSide = Math.Max(64, maxSide);
            _edgeNoise = new Noise(MathUtil.Hash(map.Seed, 201));
        }

        /// <summary>
        /// Renders the fog for the given stations, unlocked continents and opened countries
        /// (pass snapshots: this may run on a worker thread).
        /// </summary>
        public FogImage Render(IReadOnlyList<Vec2> stations, ICollection<int> unlockedContinents, ICollection<int> openRegions)
        {
            var open = new List<Region>();
            foreach (Region r in _map.Regions) if (r.Id == 0 || (openRegions != null && openRegions.Contains(r.Id))) open.Add(r);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Region r in open)
            {
                minX = Math.Min(minX, r.MinX); minY = Math.Min(minY, r.MinY);
                maxX = Math.Max(maxX, r.MaxX); maxY = Math.Max(maxY, r.MaxY);
            }
            if (open.Count == 0) { minX = _map.MinX; minY = _map.MinY; maxX = _map.MaxX; maxY = _map.MaxY; }
            float x0 = minX - MarginKm, y0 = minY - MarginKm;
            float spanX = maxX - minX + MarginKm * 2f, spanY = maxY - minY + MarginKm * 2f;
            float kmPerPx = Math.Max(spanX, spanY) / _maxSide;
            int width = Math.Max(1, (int)Math.Ceiling(spanX / kmPerPx));
            int height = Math.Max(1, (int)Math.Ceiling(spanY / kmPerPx));

            var reveal = new float[width * height];
            foreach (Vec2 s in stations) Stamp(reveal, width, height, x0, y0, kmPerPx, s);

            var img = new Image(width, height);
            Parallel.For(0, height, y =>
            {
                for (int x = 0; x < width; x++)
                {
                    var p = new Vec2(x0 + (x + 0.5f) * kmPerPx, y0 + (y + 0.5f) * kmPerPx);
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
                        bool reachableLand = continent >= 0 && unlockedContinents.Contains(continent);
                        float baseAlpha = reachableLand ? 0.62f : (e > _map.SeaLevel ? 0.8f : 0.86f);
                        baseAlpha = MathUtil.Clamp01(baseAlpha + n * 0.08f);
                        float local = baseAlpha * (1f - reveal[y * width + x]);
                        a = MathUtil.Lerp(local, 1f, closed);
                    }
                    // Towards the border the texture settles to the plain edge colour (and full cover).
                    float border = Math.Min(Math.Min(x + 0.5f, width - x - 0.5f), Math.Min(y + 0.5f, height - y - 0.5f)) * kmPerPx;
                    float settle = MathUtil.SmoothStep(0f, EdgeSettleKm, border);
                    a = MathUtil.Lerp(1f, a, settle);
                    Rgba c = Rgba.Lerp(Palette.FogDeep, Palette.Mist, 0.35f + n * 0.3f * settle);
                    img.Pixels[y * width + x] = c.WithAlpha(a);
                }
            });
            return new FogImage { Image = img, X0 = x0, Y0 = y0, KmPerPx = kmPerPx };
        }

        private void Stamp(float[] reveal, int width, int height, float ox, float oy, float kmPerPx, Vec2 center)
        {
            float r = RevealRadiusKm * 1.15f;
            int x0 = Math.Max(0, (int)((center.x - r - ox) / kmPerPx)), x1 = Math.Min(width - 1, (int)((center.x + r - ox) / kmPerPx));
            int y0 = Math.Max(0, (int)((center.y - r - oy) / kmPerPx)), y1 = Math.Min(height - 1, (int)((center.y + r - oy) / kmPerPx));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vec2(ox + (x + 0.5f) * kmPerPx, oy + (y + 0.5f) * kmPerPx);
                    float d = Vec2.Distance(p, center) + _edgeNoise.Fbm(p.x / 150f, p.y / 150f, 2) * 70f;
                    float v = MathUtil.SmoothStep(RevealRadiusKm, RevealRadiusKm * 0.45f, d);
                    int i = y * width + x;
                    if (v > reveal[i]) reveal[i] = v;
                }
            }
        }
    }
}
