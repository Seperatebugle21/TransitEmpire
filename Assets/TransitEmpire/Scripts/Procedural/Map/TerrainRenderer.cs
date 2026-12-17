using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>A discovered city as the terrain sees it: streets and roofs are painted around it.</summary>
    public struct TownSpot
    {
        public Vec2 Position;
        public int Level;
        public int Seed;
        /// <summary>Direction of the main line through town (radians): the station yard and streets follow it.</summary>
        public float Angle;
    }

    /// <summary>Per-world shared state for terrain painting (noise fields and river bounds).</summary>
    public sealed class TerrainContext
    {
        public readonly WorldMap Map;
        internal readonly Noise Detail, Grain, Stipple, Warp, Ridges, Light, Fine, Fields;
        internal readonly float[] RiverBounds; // minX, minY, maxX, maxY per river

        public TerrainContext(WorldMap map)
        {
            Map = map;
            Detail = new Noise(MathUtil.Hash(map.Seed, 101));
            Grain = new Noise(MathUtil.Hash(map.Seed, 102));
            Stipple = new Noise(MathUtil.Hash(map.Seed, 103));
            Warp = new Noise(MathUtil.Hash(map.Seed, 104));
            Ridges = new Noise(MathUtil.Hash(map.Seed, 105));
            Light = new Noise(MathUtil.Hash(map.Seed, 106));
            Fine = new Noise(MathUtil.Hash(map.Seed, 107));
            Fields = new Noise(MathUtil.Hash(map.Seed, 108));
            RiverBounds = new float[map.Rivers.Count * 4];
            for (int r = 0; r < map.Rivers.Count; r++)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (Vec2 p in map.Rivers[r].Points)
                {
                    x0 = Math.Min(x0, p.x); y0 = Math.Min(y0, p.y);
                    x1 = Math.Max(x1, p.x); y1 = Math.Max(y1, p.y);
                }
                RiverBounds[r * 4] = x0; RiverBounds[r * 4 + 1] = y0; RiverBounds[r * 4 + 2] = x1; RiverBounds[r * 4 + 3] = y1;
            }
        }
    }

    /// <summary>
    /// Paints the world map in the "Dusk Atlas" style: smooth climate-driven land colour, relief
    /// lit by a cold moon from the upper left, ridged mountains with snow, forest canopy, depth-graded
    /// abyssal water, a thin pale coastline with a luminous halo, rivers, and a cool desaturated grade.
    /// <para>
    /// Two entry points share one shading model so they blend seamlessly: <see cref="Render(TerrainContext,float,float,float,float,int)"/>
    /// paints a whole country (the always-present base layer), and <see cref="RenderTile"/> paints a
    /// small square at any zoom with extra detail (fields, hedgerows, tree crowns, town streets and
    /// roofs) that only exists when the camera is close. Everything runs on worker threads.
    /// </para>
    /// </summary>
    public static class TerrainRenderer
    {
        private static readonly Rgba Grade = Rgba.Hex("#CCD9E6");
        private static readonly Rgba Roof = Rgba.Hex("#2A3138");
        private static readonly Rgba RoofLit = Rgba.Hex("#56606A");
        private static readonly Rgba Brick = Rgba.Hex("#4A3A36");
        private static readonly Rgba Street = Rgba.Hex("#1C2329");
        private static readonly Rgba Plaza = Rgba.Hex("#3C444A");
        private static readonly Rgba Hedge = Rgba.Hex("#26302C");

        /// <summary>Whole map (used by previews and tests).</summary>
        public static Image Render(WorldMap map, int width) => Render(map, map.MinX, map.MinY, map.Width, map.Height, width);

        public static Image Render(WorldMap map, float x0, float y0, float widthKm, float heightKm, int width) =>
            Render(new TerrainContext(map), x0, y0, widthKm, heightKm, width);

        /// <summary>Paints the world rectangle (x0, y0, widthKm × heightKm) into an image <paramref name="width"/> pixels wide.</summary>
        public static Image Render(TerrainContext ctx, float x0, float y0, float widthKm, float heightKm, int width)
        {
            WorldMap map = ctx.Map;
            int height = Math.Max(1, (int)Math.Round(width * heightKm / widthKm));
            float kmPerPx = widthKm / width;
            int n = width * height;

            // Pass 1: base elevation (identical to gameplay) and render-only relief detail.
            var baseElev = new float[n];
            var relief = new float[n];
            Parallel.For(0, height, py =>
            {
                for (int px = 0; px < width; px++)
                {
                    var p = new Vec2(x0 + (px + 0.5f) * kmPerPx, y0 + (py + 0.5f) * kmPerPx);
                    float e = map.SampleElevation(p);
                    baseElev[py * width + px] = e;
                    relief[py * width + px] = Relief(ctx, p, e, kmPerPx);
                }
            });

            // Pass 2: signed distance to the coastline in pixels (positive on land).
            float[] coast = SignedCoastDistance(baseElev, width, height, map.SeaLevel);

            // Pass 3: colour.
            var img = new Image(width, height);
            float inv2 = 1f / (2f * kmPerPx);
            Parallel.For(0, height, py =>
            {
                for (int px = 0; px < width; px++)
                {
                    int i = py * width + px;
                    var p = new Vec2(x0 + (px + 0.5f) * kmPerPx, y0 + (py + 0.5f) * kmPerPx);
                    float dx = (At(relief, width, height, px + 1, py) - At(relief, width, height, px - 1, py)) * inv2;
                    float dy = (At(relief, width, height, px, py + 1) - At(relief, width, height, px, py - 1)) * inv2;
                    img.Pixels[i] = Shade(ctx, p, baseElev[i], coast[i] * kmPerPx, relief[i], dx, dy, kmPerPx, px, py, 0f);
                }
            });

            DrawRivers(ctx, img, x0, y0, kmPerPx);
            return img;
        }

        /// <summary>
        /// Paints a square detail tile of <paramref name="sizeKm"/> at (x0, y0) with <paramref name="px"/>
        /// pixels per side. Close-up detail fades in below ~1.5 km per pixel.
        /// </summary>
        public static Image RenderTile(TerrainContext ctx, float x0, float y0, float sizeKm, int px, IReadOnlyList<TownSpot> towns)
        {
            WorldMap map = ctx.Map;
            float kmPerPx = sizeKm / px;
            float detail = MathUtil.SmoothStep(1.6f, 0.35f, kmPerPx);
            int g = px + 2; // one pixel of border so gradients are seamless across tiles
            var elev = new float[g * g];
            var relief = new float[g * g];
            Parallel.For(0, g, gy =>
            {
                for (int gx = 0; gx < g; gx++)
                {
                    var p = new Vec2(x0 + (gx - 0.5f) * kmPerPx, y0 + (gy - 0.5f) * kmPerPx);
                    float e = map.SampleElevation(p);
                    // Coast detail that only exists close up (gameplay keeps the smooth coast).
                    if (detail > 0f)
                        e += detail * (ctx.Fine.Fbm(p.x / 9f, p.y / 9f, 3) * 0.012f + ctx.Fine.Sample(p.x / 1.6f, p.y / 1.6f) * 0.004f);
                    elev[gy * g + gx] = e;
                    relief[gy * g + gx] = Relief(ctx, p, e, kmPerPx);
                }
            });

            // Towns that touch this tile.
            var local = new List<TownSpot>();
            if (towns != null)
                foreach (TownSpot t in towns)
                {
                    float r = TownRadius(t.Level) + 1f;
                    if (t.Position.x + r < x0 || t.Position.x - r > x0 + sizeKm || t.Position.y + r < y0 || t.Position.y - r > y0 + sizeKm) continue;
                    local.Add(t);
                }
            TownSpot[] townArr = local.ToArray();

            var img = new Image(px, px);
            float inv2 = 1f / (2f * kmPerPx);
            Parallel.For(0, px, py =>
            {
                for (int x = 0; x < px; x++)
                {
                    int gi = (py + 1) * g + (x + 1);
                    var p = new Vec2(x0 + (x + 0.5f) * kmPerPx, y0 + (py + 0.5f) * kmPerPx);
                    float e = elev[gi];
                    float ex = (elev[gi + 1] - elev[gi - 1]) * inv2, ey = (elev[gi + g] - elev[gi - g]) * inv2;
                    float grad = MathUtil.Sqrt(ex * ex + ey * ey);
                    float cdKm = MathUtil.Clamp((e - map.SeaLevel) / Math.Max(grad, 1e-5f), -60f, 60f);
                    float dx = (relief[gi + 1] - relief[gi - 1]) * inv2, dy = (relief[gi + g] - relief[gi - g]) * inv2;
                    Rgba c = Shade(ctx, p, e, cdKm, relief[gi], dx, dy, kmPerPx, x, py, detail);
                    if (townArr.Length > 0 && cdKm > 0.05f) c = PaintTowns(ctx, c, p, townArr, kmPerPx);
                    img.Pixels[py * px + x] = c;
                }
            });
            DrawRivers(ctx, img, x0, y0, kmPerPx);
            return img;
        }

        public static float TownRadius(int level) => 1.6f + Math.Max(0, level) * 0.75f;

        // ------------------------------------------------------------------ shading

        private static float Relief(TerrainContext ctx, Vec2 p, float e, float kmPerPx)
        {
            float landMask = MathUtil.SmoothStep(0.01f, 0.18f, e);
            float mountainMask = MathUtil.SmoothStep(0.3f, 0.85f, e);
            // Round the ridge creases as the camera comes close (they would read as paper folds).
            float soft = MathUtil.SmoothStep(1.2f, 0.05f, kmPerPx) * 0.12f;
            float r = ctx.Ridges.RidgedSoft(p.x / 95f, p.y / 95f, 4, soft);
            float hills = ctx.Detail.Fbm(p.x / 60f, p.y / 60f, 3);
            float result = e + landMask * (hills * 0.035f + r * r * 0.12f) + mountainMask * r * r * r * 0.35f;
            if (kmPerPx < 2.5f && landMask > 0f)
            {
                // Smaller hills and gullies appear as the camera comes closer.
                float w = MathUtil.SmoothStep(2.5f, 0.6f, kmPerPx);
                float small = ctx.Ridges.RidgedSoft(p.x / 14f, p.y / 14f, 3, soft * 1.5f);
                result += landMask * w * (small * small * 0.013f * (0.4f + mountainMask * 2.6f) + ctx.Fine.Fbm(p.x / 4f, p.y / 4f, 2) * 0.004f);
                if (kmPerPx < 0.6f)
                {
                    // Micro relief: banks, hollows and hummocks a few hundred metres across.
                    float m = MathUtil.SmoothStep(0.6f, 0.12f, kmPerPx);
                    result += landMask * m * (ctx.Fine.Fbm(p.x / 1.2f, p.y / 1.2f, 2) * 0.0013f + ctx.Fine.Sample(p.x / 0.33f, p.y / 0.33f) * 0.00035f);
                }
            }
            return result;
        }

        /// <summary>The shared colour model. cdKm = signed distance to the coast (positive on land).</summary>
        private static Rgba Shade(TerrainContext ctx, Vec2 p, float e, float cdKm, float r, float dRdx, float dRdy,
            float kmPerPx, int px, int py, float detail)
        {
            WorldMap map = ctx.Map;
            float band = Math.Max(kmPerPx, 0.35f);
            Rgba c;
            if (cdKm <= 0f)
            {
                float depth = map.SeaLevel - e;
                float shore = -cdKm / band;
                c = Rgba.Lerp(Palette.Shallows, Palette.Ocean, MathUtil.SmoothStep(0f, 0.14f, depth));
                c = Rgba.Lerp(c, Palette.DeepOcean, MathUtil.SmoothStep(0.1f, 0.42f, depth));
                c = Rgba.Lerp(c, Palette.Abyss, MathUtil.SmoothStep(0.42f, 1.1f, depth));
                float current = ctx.Detail.Fbm(p.x / 1100f, p.y / 180f, 3);
                c = c.Scaled(1f + current * 0.1f);
                float halo = MathUtil.Exp(-shore / 5f) * 0.3f + MathUtil.Exp(-shore / 26f) * 0.1f;
                float waves = 0.5f + 0.5f * MathUtil.Sin(shore * 0.55f + ctx.Detail.Sample(p.x / 80f, p.y / 80f) * 3f);
                halo += waves * MathUtil.Exp(-shore / 14f) * 0.06f * MathUtil.SmoothStep(2f, 6f, shore);
                c = Rgba.Lerp(c, Palette.CoastGlow, MathUtil.Clamp01(halo));
                if (detail > 0f)
                {
                    // Close up: slow swell lines on the open water.
                    float swell = ctx.Fine.Sample(p.x / 3f + ctx.Fine.Sample(p.x / 20f, p.y / 20f) * 2f, p.y / 0.9f);
                    c = c.Scaled(1f + swell * 0.04f * detail);
                }
            }
            else
            {
                var wp = new Vec2(
                    p.x + ctx.Warp.Fbm(p.x / 160f, p.y / 160f, 3) * map.CellSize * 1.2f,
                    p.y + ctx.Warp.Fbm(p.x / 160f + 9.1f, p.y / 160f - 3.7f, 3) * map.CellSize * 1.2f);
                float m = map.SampleMoisture(wp);
                float t = map.SampleTemperature(wp);
                c = LandColor(m, t, out float forest);

                float mountain = MathUtil.SmoothStep(0.5f, 0.95f, r);
                c = Rgba.Lerp(c, Palette.Rock, mountain * 0.75f);
                float snowLine = 1.02f - (1f - t) * 0.22f;
                float snow = MathUtil.SmoothStep(snowLine, snowLine + 0.12f, r + ctx.Detail.Sample(p.x / 40f, p.y / 40f) * 0.04f);
                snow = Math.Max(snow, MathUtil.SmoothStep(0.12f, 0.04f, t) * 0.9f);

                // Fields and hedgerows on open, low, temperate land (close up only).
                if (detail > 0f)
                {
                    float open = (1f - forest) * (1f - mountain) * (1f - snow) * MathUtil.SmoothStep(0.14f, 0.3f, m) * MathUtil.SmoothStep(0.2f, 0.35f, t);
                    open *= MathUtil.SmoothStep(0.32f, 0.1f, kmPerPx); // fields appear once a field spans several pixels
                    if (open > 0.02f) c = Fields(ctx, c, p, kmPerPx, open * detail);
                }
                c = Rgba.Lerp(c, Palette.Snow, snow);

                // Relief lighting (slope in elevation units per km; one formula at every zoom).
                float nx = -dRdx * 294.4f, ny = -dRdy * 294.4f;
                float len = MathUtil.Sqrt(nx * nx + ny * ny + 1f);
                float shade = (nx * -0.6f + ny * 0.6f + 0.53f) / len;
                float lit = 0.62f + shade * 0.68f;
                lit = MathUtil.Lerp(lit, 1f, detail * 0.3f); // gentler relief light close up
                c = c.Scaled(MathUtil.Clamp(lit, 0.32f, 1.45f));
                if (shade < 0.38f) c = Rgba.Lerp(c, Palette.Ink, (0.38f - shade) * 0.5f);
                if (shade > 0.75f) c = Rgba.Lerp(c, Palette.Moonlight, (shade - 0.75f) * 0.35f);

                // Canopy at a world scale that follows the zoom down to single tree crowns (~40 m).
                if (forest > 0.15f)
                {
                    float treeKm = Math.Max(kmPerPx * 1.6f, 0.045f);
                    float s = ctx.Stipple.Sample(p.x / treeKm, p.y / treeKm);
                    float crown = MathUtil.SmoothStep(0.05f, 0.45f, s) * forest;
                    c = c.Scaled(1f - crown * (0.28f + detail * 0.12f));
                    if (s < -0.4f) c = Rgba.Lerp(c, Palette.Moonlight, forest * (0.05f + detail * 0.04f));
                    if (detail > 0f)
                    {
                        // Lit upper-left rim on each crown.
                        float sx = ctx.Stipple.Sample((p.x + treeKm * 0.3f) / treeKm, (p.y + treeKm * 0.3f) / treeKm);
                        if (s > 0.25f && sx < s - 0.12f) c = Rgba.Lerp(c, Palette.Moonlight, 0.07f * detail * forest);
                    }
                }

                float variation = ctx.Detail.Fbm(p.x / 240f, p.y / 240f, 4);
                c = c.Scaled(1f + variation * 0.09f);

                // Pale beach band and a thin ink coastline of constant pixel width.
                c = Rgba.Lerp(c, Palette.Beach, MathUtil.SmoothStep(3.5f, 1f, cdKm / band) * 0.45f * (1f - snow));
                c = Rgba.Lerp(c, Palette.PaleInk, MathUtil.Clamp01(1.4f - cdKm / kmPerPx) * 0.6f);
            }

            // Moonlight varies slowly across the world (continuous, so countries join seamlessly).
            float light = 0.985f + ctx.Light.Fbm(p.x / 5200f, p.y / 5200f, 2) * 0.07f;
            c = c.Scaled(light);

            c = c.Desaturate(0.2f);
            c = new Rgba(c.r * Grade.r * 1.07f, c.g * Grade.g * 1.05f, c.b * Grade.b * 1.03f, 1f);
            float gr = ctx.Grain.Sample(px * 0.9f, py * 0.9f) * 0.022f + ctx.Grain.Sample(px * 0.08f, py * 0.33f) * 0.018f;
            return new Rgba(c.r + gr, c.g + gr, c.b + gr, 1f);
        }

        private static Rgba Fields(TerrainContext ctx, Rgba c, Vec2 p, float kmPerPx, float weight)
        {
            const float size = 1.3f;
            float wx = p.x + ctx.Fields.Sample(p.x / 6f, p.y / 6f) * 1.4f + ctx.Fields.Sample(p.x / 1.9f, p.y / 1.9f) * 0.25f;
            float wy = p.y + ctx.Fields.Sample(p.x / 6f + 5.3f, p.y / 6f - 1.7f) * 1.4f + ctx.Fields.Sample(p.x / 1.9f - 3.1f, p.y / 1.9f) * 0.25f;
            float fx = wx / size, fy = wy / (size * 0.72f);
            int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
            int h = MathUtil.Hash(ix, iy, 0xF1E1D);
            float tint = ((h & 255) / 255f - 0.5f) * 0.16f;
            bool fallow = ((h >> 8) & 7) == 0;
            Rgba f = c.Scaled(1f + tint);
            if (fallow) f = Rgba.Lerp(f, Palette.Steppe, 0.35f);
            // Furrow streaks in some fields.
            if (((h >> 12) & 3) == 0)
            {
                float stripe = MathUtil.Sin((((h >> 16) & 1) == 0 ? wx : wy) / 0.05f);
                f = f.Scaled(1f + stripe * 0.03f * MathUtil.SmoothStep(0.12f, 0.03f, kmPerPx));
            }
            // Hedgerows at the field borders.
            float bx = Math.Min(fx - ix, 1f - (fx - ix)) * size, by = Math.Min(fy - iy, 1f - (fy - iy)) * size * 0.72f;
            float edge = Math.Min(bx, by);
            float hedgeW = Math.Max(kmPerPx * 0.9f, 0.018f);
            float hedged = ((h >> 20) & 3) == 0 ? 0.55f : 0.18f; // only some fields are hedged
            f = Rgba.Lerp(f, Hedge, MathUtil.SmoothStep(hedgeW, hedgeW * 0.3f, edge) * hedged);
            return Rgba.Lerp(c, f, weight);
        }

        private static readonly Rgba[] RoofTones =
        {
            Rgba.Hex("#2B3239"), Rgba.Hex("#323940"), Rgba.Hex("#262C31"), Rgba.Hex("#463B38"), Rgba.Hex("#3A3433"), Rgba.Hex("#3B4A46"),
        };
        private static readonly Rgba Ballast = Rgba.Hex("#24272A");
        private static readonly Rgba RailSteel = Rgba.Hex("#8C9CA6");
        private static readonly Rgba Park = Rgba.Hex("#33433D");

        /// <summary>
        /// A city seen from above: a station yard on the main line, streets that bend like an old
        /// town's, blocks split into lots, gabled roofs lit from the upper left with cast shadows,
        /// courtyards and the odd park. Density falls off irregularly towards the edge of town.
        /// </summary>
        private static Rgba PaintTowns(TerrainContext ctx, Rgba c, Vec2 p, TownSpot[] towns, float kmPerPx)
        {
            float close = MathUtil.SmoothStep(0.024f, 0.007f, kmPerPx); // fine features appear close up
            foreach (TownSpot t in towns)
            {
                float radius = TownRadius(t.Level);
                float d = Vec2.Distance(p, t.Position);
                if (d > radius) continue;
                float ca = MathUtil.Cos(t.Angle), sa = MathUtil.Sin(t.Angle);
                float u = (p.x - t.Position.x) * ca + (p.y - t.Position.y) * sa;
                float v = -(p.x - t.Position.x) * sa + (p.y - t.Position.y) * ca;

                // Station yard along the main line: fanned tracks, platforms and a long canopy.
                float yardLen = 0.42f + t.Level * 0.03f;
                if (Math.Abs(u) < yardLen && Math.Abs(v) < 0.075f)
                {
                    float taper = MathUtil.SmoothStep(yardLen, yardLen * 0.6f, Math.Abs(u));
                    if (Math.Abs(v) > 0.075f * taper + 0.012f) { /* ballast shoulder */ return Rgba.Lerp(c, Ballast, 0.6f); }
                    Rgba y = Ballast;
                    float lane = (v / 0.026f) + 0.5f;
                    float frac = lane - (float)Math.Floor(lane);
                    if (Math.Abs(frac - 0.32f) < 0.06f || Math.Abs(frac - 0.68f) < 0.06f) y = Rgba.Lerp(Ballast, RailSteel, 0.35f + close * 0.4f);
                    if (Math.Abs(u) < yardLen * 0.55f && (Math.Abs(v - 0.013f) < 0.006f || Math.Abs(v + 0.039f) < 0.006f)) y = Plaza; // platforms
                    if (Math.Abs(u) < yardLen * 0.4f && Math.Abs(v + 0.013f) < 0.03f)
                        y = Rgba.Lerp(Roof, RoofLit, v < -0.013f ? 0.15f : 0.55f); // the train shed roof
                    return y;
                }

                float density = MathUtil.SmoothStep(radius, radius * 0.2f,
                    d + ctx.Fields.Sample(p.x / 1.3f + t.Seed, p.y / 1.3f) * radius * 0.22f);
                if (density <= 0.01f) continue;
                // Streets bend gently, like a town that grew rather than was planned.
                float wu = u + MathUtil.Sin(v * 1.7f + t.Seed) * 0.07f + MathUtil.Sin(v * 5.1f) * 0.012f;
                float wv = v + MathUtil.Sin(u * 1.3f + t.Seed * 0.7f) * 0.07f;
                const float bw = 0.19f, bh = 0.26f, street = 0.028f;
                float bu = wu / bw, bv = wv / bh;
                int iu = (int)Math.Floor(bu), iv = (int)Math.Floor(bv);
                float lu = (bu - iu) * bw, lv = (bv - iv) * bh;
                float streetW = (iu % 4 == 0 || iv % 3 == 0) ? street * 1.7f : street; // avenues
                if (lu < streetW || lv < street)
                {
                    c = Rgba.Lerp(c, Street, Math.Min(1f, density * 1.6f) * (0.28f + close * 0.6f));
                    continue;
                }
                int h = MathUtil.Hash(iu, iv, t.Seed);
                if ((h & 1023) / 1023f > density * 1.25f) continue; // empty plot at the edge of town
                float ix = lu - streetW, iy = lv - street, w = bw - streetW, hgt = bh - street;
                if (((h >> 20) & 15) == 0)
                {
                    // A park: lawn and tree crowns.
                    Rgba park = Rgba.Lerp(c, Park, 0.7f);
                    float crown = ctx.Stipple.Sample(p.x / 0.03f, p.y / 0.03f);
                    if (crown > 0.25f) park = park.Scaled(0.72f);
                    c = park;
                    continue;
                }
                // Lots along the block; each house has its own gap, depth and roof tone.
                int lots = 2 + ((h >> 4) & 1) + (t.Level > 6 ? 1 : 0);
                float lotW = w / lots;
                int lot = Math.Min(lots - 1, (int)(ix / lotW));
                int hl = MathUtil.Hash(h, lot, 0x4C07);
                float lx = ix - lot * lotW;
                float gap = 0.004f + (hl & 7) * 0.0015f;
                // Perimeter blocks: a row of houses on the front and the back street, courtyards between.
                float depth = hgt * (0.26f + ((hl >> 3) & 7) / 7f * 0.16f);
                float back = hgt * (0.24f + ((hl >> 13) & 7) / 7f * 0.14f);
                bool frontRow = iy < depth, backRow = iy > hgt - back;
                bool inHouse = lx > gap && lx < lotW - gap && (frontRow || backRow);
                if (!inHouse)
                {
                    // Yards, with the house's shadow falling to the lower right.
                    bool shadow = lx > gap - 0.01f && lx < lotW - gap + 0.006f && ((iy < depth + 0.01f && iy > 0.004f) || (iy > hgt - back - 0.004f && iy < hgt - back + 0.006f));
                    Rgba yard = Rgba.Lerp(c, Park, 0.25f);
                    c = Rgba.Lerp(c, shadow ? yard.Scaled(0.62f) : yard, density);
                    continue;
                }
                Rgba roof = RoofTones[((hl >> 6) & 0x7fffff) % RoofTones.Length];
                roof = roof.Scaled(0.9f + ((hl >> 10) & 15) / 15f * 0.22f);
                // Gable: the ridge runs along the lot's depth; the upper-left slope catches the moon.
                float across = (lx - gap) / Math.Max(0.001f, lotW - 2f * gap);
                float ridge = Math.Abs(across - 0.5f);
                Rgba b = across < 0.5f ? Rgba.Lerp(roof, RoofLit, 0.28f) : roof.Scaled(0.82f);
                if (ridge < 0.04f) b = Rgba.Lerp(b, RoofLit, 0.35f * close);
                c = Rgba.Lerp(c, b, MathUtil.Clamp01(density * 1.5f) * (0.7f + close * 0.3f));
            }
            return c;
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

        private static float At(float[] r, int w, int h, int x, int y)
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

        private static void DrawRivers(TerrainContext ctx, Image img, float x0, float y0, float kmPerPx)
        {
            WorldMap map = ctx.Map;
            var painter = new Painter(img);
            var pts = new List<Vec2>();
            float x1 = x0 + img.Width * kmPerPx, y1 = y0 + img.Height * kmPerPx;
            float pxScale = Math.Max(0.55f, 2.6f / kmPerPx);
            bool close = kmPerPx < 1.2f;
            for (int r = 0; r < map.Rivers.Count; r++)
            {
                const float m = 30f;
                if (ctx.RiverBounds[r * 4 + 2] < x0 - m || ctx.RiverBounds[r * 4] > x1 + m ||
                    ctx.RiverBounds[r * 4 + 3] < y0 - m || ctx.RiverBounds[r * 4 + 1] > y1 + m) continue;
                River river = map.Rivers[r];
                pts.Clear();
                foreach (Vec2 p in river.Points) pts.Add(new Vec2((p.x - x0) / kmPerPx, (p.y - y0) / kmPerPx));
                RouteGeometry.Chaikin(pts, close ? 4 : 2);
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Vec2 a = pts[i], b = pts[i + 1];
                        if ((a.x < -8 && b.x < -8) || (a.y < -8 && b.y < -8) || (a.x > img.Width + 8 && b.x > img.Width + 8) || (a.y > img.Height + 8 && b.y > img.Height + 8)) continue;
                        float t = i / (float)Math.Max(1, pts.Count - 1);
                        float w;
                        if (close)
                        {
                            // Real width in km, never thinner than a pixel.
                            float km = (0.06f + t * 0.45f) * (0.6f + river.Strength * 0.8f);
                            w = Math.Max(0.9f, km / kmPerPx);
                        }
                        else w = (0.45f + t * 1.5f) * (0.6f + river.Strength * 0.7f) * pxScale;
                        float fadeIn = MathUtil.SmoothStep(0f, 0.15f, t);
                        if (pass == 0) painter.Line(a.x, a.y, b.x, b.y, w + 2.4f, Palette.Ink.WithAlpha(0.16f * fadeIn));
                        else painter.Line(a.x, a.y, b.x, b.y, w, Palette.River.WithAlpha(0.62f * fadeIn));
                    }
                }
            }
        }
    }
}
