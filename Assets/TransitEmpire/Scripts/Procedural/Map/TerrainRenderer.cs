using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Paints the world map in the "Dusk Atlas" style: smooth climate-driven land colour, relief
    /// lit by a cold moon from the upper left, ridged mountain detail with snow, forest canopy
    /// stippling, depth-graded abyssal water, a thin pale coastline with a luminous halo, meandering
    /// rivers, and a cool desaturated grade with paper grain.
    /// Everything runs on worker threads (Parallel.For) so Unity can build it off the main thread.
    /// </summary>
    public static class TerrainRenderer
    {
        public static Image Render(WorldMap map, int width)
        {
            int height = Math.Max(1, (int)Math.Round(width * map.Height / map.Width));
            float kmPerPx = map.Width / width;
            int n = width * height;

            var detail = new Noise(MathUtil.Hash(map.Seed, 101));
            var grain = new Noise(MathUtil.Hash(map.Seed, 102));
            var stipple = new Noise(MathUtil.Hash(map.Seed, 103));
            var warp = new Noise(MathUtil.Hash(map.Seed, 104));
            var ridges = new Noise(MathUtil.Hash(map.Seed, 105));

            // Pass 1: base elevation (identical to gameplay) and render-only relief detail.
            var baseElev = new float[n];
            var relief = new float[n];
            Parallel.For(0, height, py =>
            {
                for (int px = 0; px < width; px++)
                {
                    var p = new Vec2((px + 0.5f) * kmPerPx, (py + 0.5f) * kmPerPx);
                    float e = map.SampleElevation(p);
                    baseElev[py * width + px] = e;
                    float landMask = MathUtil.SmoothStep(0.01f, 0.18f, e);
                    float mountainMask = MathUtil.SmoothStep(0.3f, 0.85f, e);
                    float r = ridges.Ridged(p.x / 95f, p.y / 95f, 4);
                    float hills = detail.Fbm(p.x / 60f, p.y / 60f, 3);
                    relief[py * width + px] = e + landMask * (hills * 0.035f + r * r * 0.12f) + mountainMask * r * r * r * 0.35f;
                }
            });

            // Pass 2: signed distance to the coastline in pixels (positive on land).
            float[] coast = SignedCoastDistance(baseElev, width, height, map.SeaLevel);

            // Pass 3: colour.
            var img = new Image(width, height);
            Rgba grade = Rgba.Hex("#CCD9E6");
            float heightScale = 46f / kmPerPx * 3.2f;
            Parallel.For(0, height, py =>
            {
                for (int px = 0; px < width; px++)
                {
                    int i = py * width + px;
                    var p = new Vec2((px + 0.5f) * kmPerPx, (py + 0.5f) * kmPerPx);
                    float e = baseElev[i];
                    float cd = coast[i];
                    Rgba c;

                    if (cd <= 0f)
                    {
                        float depth = map.SeaLevel - e;
                        float shore = -cd;
                        c = Rgba.Lerp(Palette.Shallows, Palette.Ocean, MathUtil.SmoothStep(0f, 0.14f, depth));
                        c = Rgba.Lerp(c, Palette.DeepOcean, MathUtil.SmoothStep(0.1f, 0.42f, depth));
                        c = Rgba.Lerp(c, Palette.Abyss, MathUtil.SmoothStep(0.42f, 1.1f, depth));
                        float current = detail.Fbm(p.x / 1100f, p.y / 180f, 3);
                        c = c.Scaled(1f + current * 0.1f);
                        // Luminous halo hugging the shore, plus faint wave lines.
                        float halo = MathUtil.Exp(-shore / 5f) * 0.3f + MathUtil.Exp(-shore / 26f) * 0.1f;
                        float waves = 0.5f + 0.5f * MathUtil.Sin(shore * 0.55f + detail.Sample(p.x / 80f, p.y / 80f) * 3f);
                        halo += waves * MathUtil.Exp(-shore / 14f) * 0.06f * MathUtil.SmoothStep(2f, 6f, shore);
                        c = Rgba.Lerp(c, Palette.CoastGlow, MathUtil.Clamp01(halo));
                    }
                    else
                    {
                        // Climate fields sampled at a warped position for organic borders.
                        var wp = new Vec2(
                            p.x + warp.Fbm(p.x / 160f, p.y / 160f, 3) * map.CellSize * 1.2f,
                            p.y + warp.Fbm(p.x / 160f + 9.1f, p.y / 160f - 3.7f, 3) * map.CellSize * 1.2f);
                        float m = map.SampleMoisture(wp);
                        float t = map.SampleTemperature(wp);
                        float forest;
                        c = LandColor(m, t, out forest);

                        float r = relief[i];
                        float mountain = MathUtil.SmoothStep(0.5f, 0.95f, r);
                        c = Rgba.Lerp(c, Palette.Rock, mountain * 0.75f);
                        float snowLine = 1.02f - (1f - t) * 0.22f;
                        float snow = MathUtil.SmoothStep(snowLine, snowLine + 0.12f, r + detail.Sample(p.x / 40f, p.y / 40f) * 0.04f);
                        snow = Math.Max(snow, MathUtil.SmoothStep(0.12f, 0.04f, t) * 0.9f);
                        c = Rgba.Lerp(c, Palette.Snow, snow);

                        // Relief lighting from the per-pixel gradient.
                        float ex = Relief(relief, width, height, px + 1, py) - Relief(relief, width, height, px - 1, py);
                        float ey = Relief(relief, width, height, px, py + 1) - Relief(relief, width, height, px, py - 1);
                        float nx = -ex * heightScale, ny = -ey * heightScale;
                        float len = MathUtil.Sqrt(nx * nx + ny * ny + 1f);
                        float shade = (nx * -0.6f + ny * 0.6f + 0.53f) / len;
                        float lit = 0.62f + shade * 0.68f;
                        c = c.Scaled(MathUtil.Clamp(lit, 0.32f, 1.45f));
                        if (shade < 0.38f) c = Rgba.Lerp(c, Palette.Ink, (0.38f - shade) * 0.5f);
                        if (shade > 0.75f) c = Rgba.Lerp(c, Palette.Moonlight, (shade - 0.75f) * 0.35f);

                        // Canopy stipple where it is forested.
                        if (forest > 0.15f)
                        {
                            float s = stipple.Sample(px / 1.6f, py / 1.6f);
                            float crown = MathUtil.SmoothStep(0.05f, 0.45f, s) * forest;
                            c = c.Scaled(1f - crown * 0.28f);
                            if (s < -0.4f) c = Rgba.Lerp(c, Palette.Moonlight, forest * 0.05f);
                        }

                        float variation = detail.Fbm(p.x / 240f, p.y / 240f, 4);
                        c = c.Scaled(1f + variation * 0.09f);

                        // Pale beach band and a thin ink coastline of constant pixel width.
                        c = Rgba.Lerp(c, Palette.Beach, MathUtil.SmoothStep(3.5f, 1f, cd) * 0.45f * (1f - snow));
                        c = Rgba.Lerp(c, Palette.PaleInk, MathUtil.Clamp01(1.4f - cd) * 0.6f);
                    }

                    // Moonlight falls from the upper left; the far corner sinks into shadow.
                    float u = px / (float)width, v = py / (float)height;
                    float light = 1.06f - ((1f - v) * 0.6f + u * 0.4f) * 0.22f;
                    c = c.Scaled(light);

                    c = c.Desaturate(0.2f);
                    c = new Rgba(c.r * grade.r * 1.07f, c.g * grade.g * 1.05f, c.b * grade.b * 1.03f, 1f);
                    float g = grain.Sample(px * 0.9f, py * 0.9f) * 0.022f + grain.Sample(px * 0.08f, py * 0.33f) * 0.018f;
                    img.Pixels[i] = new Rgba(c.r + g, c.g + g, c.b + g, 1f);
                }
            });

            DrawRivers(map, img, kmPerPx, baseElev);
            return img;
        }

        /// <summary>Smooth land colour from moisture and temperature (no hard biome blocks).</summary>
        private static Rgba LandColor(float m, float t, out float forest)
        {
            float hot = MathUtil.SmoothStep(0.55f, 0.78f, t);
            float cold = MathUtil.SmoothStep(0.36f, 0.16f, t);
            forest = MathUtil.SmoothStep(0.48f, 0.66f, m) * (1f - MathUtil.SmoothStep(0.25f, 0.1f, t));
            float dry = MathUtil.SmoothStep(0.42f, 0.18f, m);

            Rgba c = Rgba.Lerp(Palette.Grassland, Palette.Meadow, MathUtil.SmoothStep(0.32f, 0.5f, m));
            Rgba forestColor = Rgba.Lerp(Rgba.Lerp(Palette.Forest, Palette.Rainforest, hot), Palette.Taiga, cold);
            c = Rgba.Lerp(c, forestColor, forest);
            Rgba dryColor = Rgba.Lerp(Palette.Steppe, Rgba.Lerp(Palette.Savanna, Palette.Desert, MathUtil.SmoothStep(0.3f, 0.12f, m)), hot);
            c = Rgba.Lerp(c, dryColor, dry);
            c = Rgba.Lerp(c, Palette.Tundra, cold * (1f - forest * 0.6f));
            return c;
        }

        private static float Relief(float[] r, int w, int h, int x, int y)
        {
            x = x < 0 ? 0 : (x >= w ? w - 1 : x);
            y = y < 0 ? 0 : (y >= h ? h - 1 : y);
            return r[y * w + x];
        }

        /// <summary>Signed chamfer distance in pixels to the coastline (positive = land).</summary>
        public static float[] SignedCoastDistance(float[] elev, int w, int h, float seaLevel)
        {
            var land = new float[w * h];
            var water = new float[w * h];
            for (int i = 0; i < elev.Length; i++)
            {
                bool isLand = elev[i] > seaLevel;
                land[i] = isLand ? 1e6f : 0f;
                water[i] = isLand ? 0f : 1e6f;
            }
            Chamfer(land, w, h);
            Chamfer(water, w, h);
            var result = new float[w * h];
            for (int i = 0; i < result.Length; i++) result[i] = land[i] > 0f ? land[i] - 0.5f : -(water[i] - 0.5f);
            return result;
        }

        private static void Chamfer(float[] d, int w, int h)
        {
            const float diag = 1.4142f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (d[i] == 0f) continue;
                    float v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + 1f);
                    if (y > 0) v = Math.Min(v, d[i - w] + 1f);
                    if (x > 0 && y > 0) v = Math.Min(v, d[i - w - 1] + diag);
                    if (x < w - 1 && y > 0) v = Math.Min(v, d[i - w + 1] + diag);
                    d[i] = v;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    if (d[i] == 0f) continue;
                    float v = d[i];
                    if (x < w - 1) v = Math.Min(v, d[i + 1] + 1f);
                    if (y < h - 1) v = Math.Min(v, d[i + w] + 1f);
                    if (x < w - 1 && y < h - 1) v = Math.Min(v, d[i + w + 1] + diag);
                    if (x > 0 && y < h - 1) v = Math.Min(v, d[i + w - 1] + diag);
                    d[i] = v;
                }
        }

        private static void DrawRivers(WorldMap map, Image img, float kmPerPx, float[] elev)
        {
            var painter = new Painter(img);
            var pts = new List<Vec2>();
            float pxScale = Math.Max(0.55f, 2.6f / kmPerPx);
            foreach (River river in map.Rivers)
            {
                pts.Clear();
                foreach (Vec2 p in river.Points) pts.Add(new Vec2(p.x / kmPerPx, p.y / kmPerPx));
                RouteGeometry.Chaikin(pts, 2);
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        float t = i / (float)Math.Max(1, pts.Count - 1);
                        float w = (0.45f + t * 1.5f) * (0.6f + river.Strength * 0.7f) * pxScale;
                        float fadeIn = MathUtil.SmoothStep(0f, 0.15f, t);
                        if (pass == 0) painter.Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, w + 2.4f, Palette.Ink.WithAlpha(0.16f * fadeIn));
                        else painter.Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, w, Palette.River.WithAlpha(0.62f * fadeIn));
                    }
                }
            }
        }
    }
}
