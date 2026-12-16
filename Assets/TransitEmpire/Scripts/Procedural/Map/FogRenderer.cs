using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Fog of war: a cold, deep mist over the unknown world. Land on reachable continents shows
    /// faintly through it (so the player can see where to expand), and every discovered city
    /// clears a soft, irregular pocket around itself. Rebuilt only when the network changes.
    /// </summary>
    public sealed class FogRenderer
    {
        public const float RevealRadiusKm = 330f;

        private readonly WorldMap _map;
        private readonly Noise _edgeNoise;
        public readonly int Width;
        public readonly int Height;
        private readonly float _kmPerPx;
        private readonly float[] _reveal;

        public FogRenderer(WorldMap map, int width = 512)
        {
            _map = map;
            Width = width;
            Height = Math.Max(1, (int)Math.Round(width * map.Height / map.Width));
            _kmPerPx = map.Width / width;
            _reveal = new float[Width * Height];
            _edgeNoise = new Noise(MathUtil.Hash(map.Seed, 201));
        }

        /// <summary>Renders the fog image for the given discovered stations and unlocked continents.</summary>
        public Image Render(IReadOnlyList<Station> stations, Func<int, bool> continentUnlocked)
        {
            Array.Clear(_reveal, 0, _reveal.Length);
            foreach (Station s in stations) Stamp(s.Position);

            var img = new Image(Width, Height);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var p = new Vec2((x + 0.5f) * _kmPerPx, (y + 0.5f) * _kmPerPx);
                    float e = _map.SampleElevation(p);
                    int continent = _map.ContinentAt(p);
                    bool reachableLand = e > _map.SeaLevel && continent >= 0 && continentUnlocked(continent);
                    float baseAlpha = reachableLand ? 0.62f : (e > _map.SeaLevel ? 0.8f : 0.86f);
                    float n = _edgeNoise.Fbm(p.x / 420f, p.y / 420f, 3);
                    baseAlpha = MathUtil.Clamp01(baseAlpha + n * 0.08f);
                    float a = baseAlpha * (1f - _reveal[y * Width + x]);
                    Rgba c = Rgba.Lerp(Palette.FogDeep, Palette.Mist, 0.35f + n * 0.3f);
                    img.Pixels[y * Width + x] = c.WithAlpha(a);
                }
            }
            return img;
        }

        private void Stamp(Vec2 center)
        {
            float r = RevealRadiusKm * 1.15f;
            int x0 = Math.Max(0, (int)((center.x - r) / _kmPerPx)), x1 = Math.Min(Width - 1, (int)((center.x + r) / _kmPerPx));
            int y0 = Math.Max(0, (int)((center.y - r) / _kmPerPx)), y1 = Math.Min(Height - 1, (int)((center.y + r) / _kmPerPx));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vec2((x + 0.5f) * _kmPerPx, (y + 0.5f) * _kmPerPx);
                    float d = Vec2.Distance(p, center) + _edgeNoise.Fbm(p.x / 150f, p.y / 150f, 2) * 70f;
                    float v = MathUtil.SmoothStep(RevealRadiusKm, RevealRadiusKm * 0.45f, d);
                    int i = y * Width + x;
                    if (v > _reveal[i]) _reveal[i] = v;
                }
            }
        }
    }
}
