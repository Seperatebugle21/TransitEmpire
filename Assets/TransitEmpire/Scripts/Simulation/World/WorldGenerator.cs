using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Builds a fictional planet from a seed: several continents with irregular coastlines,
    /// separated by ocean, with mountain ranges, climate zones, biomes, rivers and a set of hidden
    /// city sites. Pure function of (seed, config) — never uses wall-clock time or System.Random.
    /// </summary>
    public static class WorldGenerator
    {
        private struct Lobe
        {
            public Vec2 Center;
            public float Radius;
            public float Stretch;
            public float CosA, SinA;
        }

        private sealed class ContinentShape
        {
            public Vec2 Center;
            public float Radius;
            public Lobe[] Lobes;
            public Climate Climate;
            public float Ruggedness;
        }

        /// <summary>
        /// Generates one region-sized world. The climate biases shift a whole country warmer/colder
        /// or wetter/drier; with both at zero the result is exactly the classic single world.
        /// </summary>
        public static WorldMap Generate(int seed, WorldConfig cfg, IReadOnlyList<string> continentNames,
            float temperatureBias = 0f, float moistureBias = 0f, TerrainStyle style = null)
        {
            var map = new WorldMap
            {
                Seed = seed,
                Width = cfg.width,
                Height = cfg.height,
                GridWidth = cfg.gridWidth,
                GridHeight = Math.Max(8, (int)Math.Round(cfg.gridWidth * cfg.height / cfg.width)),
                SeaLevel = cfg.seaLevel,
            };
            map.CellSize = cfg.width / map.GridWidth;
            int cellCount = map.GridWidth * map.GridHeight;
            map.Elevation = new float[cellCount];
            map.Moisture = new float[cellCount];
            map.Temperature = new float[cellCount];
            map.ContinentIds = new byte[cellCount];
            map.Biomes = new Biome[cellCount];
            map.CoastDistance = new float[cellCount];

            var rng = new Rng(MathUtil.Hash(seed, 0x51A7));
            List<ContinentShape> shapes = PlaceContinents(map, cfg, rng, style);
            List<Vec2> cones = style != null && style.Volcanoes > 0 ? PlaceCones(shapes, style.Volcanoes, seed) : null;
            ShapeTerrain(map, shapes, seed, style, cones);
            for (int pass = 0; pass < 4 && GrowSmallContinents(map, shapes); pass++) ShapeTerrain(map, shapes, seed, style, cones);
            ComputeCoastDistance(map);
            ComputeMainland(map);
            ComputeClimate(map, shapes, seed, temperatureBias, moistureBias);
            AssignBiomes(map);
            TraceRivers(map, new Rng(MathUtil.Hash(seed, 0x2177)));
            BuildContinents(map, shapes, continentNames, new Rng(MathUtil.Hash(seed, 0x0C0A)));
            PlaceSites(map, cfg, new Rng(MathUtil.Hash(seed, 0x5173)), style);
            map.Regions.Add(new Region
            {
                Id = 0,
                MinX = 0f, MinY = 0f, MaxX = map.Width, MaxY = map.Height,
                FirstContinent = 0, ContinentCount = map.Continents.Count,
                FirstSite = 0, SiteCount = map.Sites.Count,
                TemperatureBias = temperatureBias, MoistureBias = moistureBias,
            });
            return map;
        }

        // ------------------------------------------------------------------ continents

        private static List<ContinentShape> PlaceContinents(WorldMap map, WorldConfig cfg, Rng rng, TerrainStyle style)
        {
            int count = Math.Max(1, style != null ? style.ContinentCount : cfg.continentCount);
            float minDist = 0.62f * MathUtil.Sqrt(map.Width * map.Height / count);
            var centers = new List<Vec2>();
            int attempts = 0;
            while (centers.Count < count && attempts < 20000)
            {
                attempts++;
                if (attempts % 400 == 0) minDist *= 0.95f;
                var p = new Vec2(rng.Range(map.Width * 0.17f, map.Width * 0.83f), rng.Range(map.Height * 0.2f, map.Height * 0.8f));
                bool ok = true;
                foreach (Vec2 c in centers)
                {
                    if (Vec2.Distance(c, p) < minDist) { ok = false; break; }
                }
                if (ok) centers.Add(p);
            }

            // The starting continent is the one closest to the centre of the world; the others are
            // ordered by distance from it so expansion feels like a voyage outward.
            var worldCenter = new Vec2(map.Width * 0.5f, map.Height * 0.5f);
            int start = 0;
            for (int i = 1; i < centers.Count; i++)
                if (Vec2.Distance(centers[i], worldCenter) < Vec2.Distance(centers[start], worldCenter)) start = i;
            Vec2 startCenter = centers[start];
            centers.Sort((a, b) => Vec2.Distance(a, startCenter).CompareTo(Vec2.Distance(b, startCenter)));

            var climates = new List<Climate> { Climate.Temperate, Climate.Mediterranean, Climate.Arid, Climate.Tropical, Climate.Boreal };
            rng.Shuffle(climates);
            // Keep the starting continent welcoming: temperate or mediterranean.
            int welcoming = climates.IndexOf(Climate.Temperate);
            (climates[0], climates[welcoming]) = (climates[welcoming], climates[0]);

            var shapes = new List<ContinentShape>();
            for (int i = 0; i < centers.Count; i++)
            {
                float radius = minDist * rng.Range(0.5f, 0.6f);
                if (i == 0) radius = minDist * 0.64f;
                if (style != null) radius *= style.LandScale;
                int lobeCount = rng.Range(3, 6);
                var lobes = new Lobe[lobeCount + 1];
                lobes[0] = MakeLobe(centers[i], radius * 0.82f, rng);
                for (int l = 1; l <= lobeCount; l++)
                {
                    float angle = rng.NextFloat() * MathUtil.Tau;
                    float dist = radius * rng.Range(0.35f, 0.85f);
                    var offset = new Vec2(MathUtil.Cos(angle), MathUtil.Sin(angle)) * dist;
                    lobes[l] = MakeLobe(centers[i] + offset, radius * rng.Range(0.38f, 0.66f), rng);
                }
                shapes.Add(new ContinentShape
                {
                    Center = centers[i],
                    Radius = radius,
                    Lobes = lobes,
                    Climate = climates[i % climates.Count],
                    Ruggedness = rng.Range(0.7f, 1.25f),
                });
            }
            return shapes;
        }

        private static Lobe MakeLobe(Vec2 center, float radius, Rng rng)
        {
            float a = rng.NextFloat() * MathUtil.Pi;
            return new Lobe { Center = center, Radius = radius, Stretch = rng.Range(0.55f, 1.75f), CosA = MathUtil.Cos(a), SinA = MathUtil.Sin(a) };
        }

        private static float LobeValue(in Lobe lobe, Vec2 q)
        {
            float dx = q.x - lobe.Center.x;
            float dy = q.y - lobe.Center.y;
            float rx = (dx * lobe.CosA + dy * lobe.SinA) / lobe.Stretch;
            float ry = (-dx * lobe.SinA + dy * lobe.CosA) * lobe.Stretch;
            return 1f - MathUtil.Sqrt(rx * rx + ry * ry) / lobe.Radius;
        }

        /// <summary>Volcano positions: near the inner part of random continents.</summary>
        private static List<Vec2> PlaceCones(List<ContinentShape> shapes, int count, int seed)
        {
            var rng = new Rng(MathUtil.Hash(seed, 0x701C));
            var cones = new List<Vec2>();
            for (int i = 0; i < count && shapes.Count > 0; i++)
            {
                ContinentShape s = shapes[rng.Range(0, shapes.Count)];
                float a = rng.NextFloat() * MathUtil.Tau, d = s.Radius * rng.Range(0.05f, 0.55f);
                cones.Add(s.Center + new Vec2(MathUtil.Cos(a), MathUtil.Sin(a)) * d);
            }
            return cones;
        }

        private static void ShapeTerrain(WorldMap map, List<ContinentShape> shapes, int seed, TerrainStyle style = null, List<Vec2> cones = null)
        {
            var warp = new Noise(MathUtil.Hash(seed, 2));
            var detail = new Noise(MathUtil.Hash(seed, 3));
            var ridge = new Noise(MathUtil.Hash(seed, 4));
            var fineWarp = new Noise(MathUtil.Hash(seed, 7));
            var islands = new Noise(MathUtil.Hash(seed, 8));
            const float warpFrequency = 1f / 950f;
            const float warpAmount = 300f;
            var lakes = style != null && style.Lakes > 0f ? new Noise(MathUtil.Hash(seed, 0x1A4E)) : null;
            float coastScale = style != null ? 260f / Math.Max(1f, style.CoastWarp) : 260f;
            float coastAmount = style != null ? 95f * (0.5f + 0.5f * style.CoastWarp) : 95f;

            for (int gy = 0; gy < map.GridHeight; gy++)
            {
                for (int gx = 0; gx < map.GridWidth; gx++)
                {
                    var p = new Vec2((gx + 0.5f) * map.CellSize, (gy + 0.5f) * map.CellSize);
                    var q = new Vec2(
                        p.x + warp.Fbm(p.x * warpFrequency, p.y * warpFrequency, 4) * warpAmount,
                        p.y + warp.Fbm(p.x * warpFrequency + 41.3f, p.y * warpFrequency - 17.9f, 4) * warpAmount);
                    // A second, finer warp breaks coastlines into bays, capes and peninsulas.
                    if (style == null)
                        q = new Vec2(
                            q.x + fineWarp.Fbm(q.x / 260f, q.y / 260f, 3) * 95f,
                            q.y + fineWarp.Fbm(q.x / 260f + 13.7f, q.y / 260f + 5.1f, 3) * 95f);
                    else
                        q = new Vec2(
                            q.x + fineWarp.Fbm(q.x / coastScale, q.y / coastScale, 4) * coastAmount,
                            q.y + fineWarp.Fbm(q.x / coastScale + 13.7f, q.y / coastScale + 5.1f, 4) * coastAmount);

                    float best = -10f, second = -10f;
                    int bestId = -1;
                    for (int c = 0; c < shapes.Count; c++)
                    {
                        float v = -10f;
                        Lobe[] lobes = shapes[c].Lobes;
                        for (int l = 0; l < lobes.Length; l++) v = Math.Max(v, LobeValue(lobes[l], q));
                        if (v > best) { second = best; best = v; bestId = c; }
                        else if (v > second) second = v;
                    }

                    // Force an ocean channel where two continents meet so every continent is an island.
                    float channel = Math.Max(0f, 1f - (best - second) / 0.22f) * 0.75f;
                    float e = best * 0.6f + detail.Fbm(p.x / 520f, p.y / 520f, 6) * 0.3f - 0.04f - channel;
                    // Scattered islands on the continental shelves.
                    if (best > -0.55f && best < 0.12f)
                    {
                        float isl = islands.Fbm(p.x / 170f, p.y / 170f, 3) - (style != null ? 0.42f - style.Islands : 0.42f);
                        if (isl > 0f) e = Math.Max(e, isl * 1.6f - 0.04f - channel);
                    }

                    float edge = Math.Min(Math.Min(p.x / map.Width, 1f - p.x / map.Width), Math.Min(p.y / map.Height, 1f - p.y / map.Height));
                    if (edge < 0.09f) e -= (0.09f - edge) / 0.09f;

                    if (e > 0f && bestId >= 0)
                    {
                        float mask = MathUtil.SmoothStep(0.08f, 0.38f, e);
                        float r = ridge.Ridged(p.x / 760f, p.y / 760f, 4);
                        if (style == null) e += r * r * r * 0.95f * mask * shapes[bestId].Ruggedness;
                        else e += r * r * r * 0.95f * mask * shapes[bestId].Ruggedness * style.Ruggedness;
                    }
                    if (style != null) e = StyleRelief(e, p, best, style, lakes, cones);

                    int idx = map.Index(gx, gy);
                    map.Elevation[idx] = e;
                    map.ContinentIds[idx] = e > map.SeaLevel && bestId >= 0 ? (byte)bestId : WorldMap.NoContinent;
                }
            }
        }

        /// <summary>Style-only relief: inland lakes, stepped mesas and volcanic cones.</summary>
        private static float StyleRelief(float e, Vec2 p, float best, TerrainStyle style, Noise lakes, List<Vec2> cones)
        {
            if (lakes != null && e > 0.02f && best > 0.08f)
            {
                float lk = lakes.Fbm(p.x / 150f, p.y / 150f, 3) - (0.48f - style.Lakes);
                if (lk > 0f) e -= Math.Min(lk * 3.2f, e + 0.06f);
            }
            if (style.Terraces > 0f && e > 0.12f)
            {
                const float step = 0.16f;
                float k = e / step, f = k - (float)Math.Floor(k);
                // Flat tops, short steep risers.
                float stepped = ((float)Math.Floor(k) + MathUtil.SmoothStep(0.72f, 0.95f, f)) * step;
                e = MathUtil.Lerp(e, stepped, style.Terraces);
            }
            if (cones != null)
            {
                foreach (Vec2 c in cones)
                {
                    float d = Vec2.Distance(p, c);
                    if (d > 170f) continue;
                    float cone = 1f - d / 170f;
                    float crater = d < 18f ? (18f - d) / 18f * 0.35f : 0f;
                    e = Math.Max(e, e * 0.4f + cone * cone * 1.15f - crater);
                }
            }
            return e;
        }

        /// <summary>
        /// Continents squeezed by their neighbours or the map edge can end up tiny. Grows any
        /// continent with less than 55% of the average land area. Returns true if anything changed.
        /// </summary>
        private static bool GrowSmallContinents(WorldMap map, List<ContinentShape> shapes)
        {
            var land = new int[shapes.Count];
            for (int i = 0; i < map.ContinentIds.Length; i++)
            {
                byte id = map.ContinentIds[i];
                if (id != WorldMap.NoContinent) land[id]++;
            }
            float average = 0f;
            foreach (int l in land) average += l;
            average /= Math.Max(1, shapes.Count);
            bool changed = false;
            for (int c = 0; c < shapes.Count; c++)
            {
                if (land[c] >= average * 0.55f) continue;
                Lobe[] lobes = shapes[c].Lobes;
                for (int l = 0; l < lobes.Length; l++)
                {
                    lobes[l].Radius *= 1.18f;
                    // Pull outlying lobes towards the centre so growth stays compact.
                    lobes[l].Center = Vec2.Lerp(lobes[l].Center, shapes[c].Center, 0.15f);
                }
                changed = true;
            }
            return changed;
        }

        /// <summary>Marks, per continent, the largest connected land mass (islands stay decorative).</summary>
        private static void ComputeMainland(WorldMap map)
        {
            int w = map.GridWidth, h = map.GridHeight;
            var component = new int[w * h];
            for (int i = 0; i < component.Length; i++) component[i] = -1;
            var sizes = new List<int>();
            var owner = new List<byte>();
            var stack = new Stack<int>();
            for (int start = 0; start < component.Length; start++)
            {
                byte cid = map.ContinentIds[start];
                if (cid == WorldMap.NoContinent || component[start] >= 0) continue;
                int id = sizes.Count;
                int size = 0;
                stack.Push(start);
                component[start] = id;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    size++;
                    int x = i % w, y = i / w;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + Dx[k], ny = y + Dy[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (component[ni] >= 0 || map.ContinentIds[ni] != cid) continue;
                        component[ni] = id;
                        stack.Push(ni);
                    }
                }
                sizes.Add(size);
                owner.Add(cid);
            }
            var biggest = new Dictionary<byte, int>();
            for (int c = 0; c < sizes.Count; c++)
                if (!biggest.TryGetValue(owner[c], out int b) || sizes[c] > sizes[b]) biggest[owner[c]] = c;
            map.Mainland = new bool[w * h];
            for (int i = 0; i < component.Length; i++)
                map.Mainland[i] = component[i] >= 0 && biggest[owner[component[i]]] == component[i];
        }

        /// <summary>Two-pass chamfer distance transform: distance (in cells) from land to water.</summary>
        private static void ComputeCoastDistance(WorldMap map)
        {
            int w = map.GridWidth, h = map.GridHeight;
            float[] d = map.CoastDistance;
            const float diag = 1.4142f;
            for (int i = 0; i < d.Length; i++) d[i] = map.Elevation[i] > map.SeaLevel ? 1e6f : 0f;
            for (int y = 0; y < h; y++)
            {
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
            }
            for (int y = h - 1; y >= 0; y--)
            {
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
        }

        private static void ComputeClimate(WorldMap map, List<ContinentShape> shapes, int seed, float regionTemp, float regionMoist)
        {
            var moistNoise = new Noise(MathUtil.Hash(seed, 5));
            var tempNoise = new Noise(MathUtil.Hash(seed, 6));
            for (int gy = 0; gy < map.GridHeight; gy++)
            {
                float latitude = Math.Abs((gy + 0.5f) / map.GridHeight - 0.5f) * 2f;
                for (int gx = 0; gx < map.GridWidth; gx++)
                {
                    int i = map.Index(gx, gy);
                    var p = new Vec2((gx + 0.5f) * map.CellSize, (gy + 0.5f) * map.CellSize);
                    byte cid = map.ContinentIds[i];
                    float tempBias = 0f, moistBias = 0f;
                    if (cid != WorldMap.NoContinent)
                    {
                        switch (shapes[cid].Climate)
                        {
                            case Climate.Arid: tempBias = 0.16f; moistBias = -0.28f; break;
                            case Climate.Tropical: tempBias = 0.22f; moistBias = 0.22f; break;
                            case Climate.Boreal: tempBias = -0.17f; moistBias = 0.05f; break;
                            case Climate.Mediterranean: tempBias = 0.1f; moistBias = -0.1f; break;
                        }
                    }
                    float e = Math.Max(0f, map.Elevation[i]);
                    float t = 0.92f - latitude * 0.82f + tempBias + tempNoise.Fbm(p.x / 1300f, p.y / 1300f, 3) * 0.12f - e * 0.32f + regionTemp;
                    float coastal = MathUtil.Exp(-map.CoastDistance[i] / 5f) * 0.22f;
                    float m = 0.5f + moistNoise.Fbm(p.x / 820f, p.y / 820f, 4) * 0.5f + moistBias + coastal + regionMoist;
                    map.Temperature[i] = MathUtil.Clamp01(t);
                    map.Moisture[i] = MathUtil.Clamp01(m);
                }
            }
        }

        private static void AssignBiomes(WorldMap map)
        {
            for (int i = 0; i < map.Elevation.Length; i++)
            {
                float e = map.Elevation[i];
                float t = map.Temperature[i];
                float m = map.Moisture[i];
                Biome b;
                if (e <= map.SeaLevel)
                {
                    b = e < -0.38f ? Biome.DeepOcean : (e < -0.1f ? Biome.Ocean : Biome.Shallows);
                }
                else if (e > 1.02f || t < 0.06f) b = Biome.Snow;
                else if (e > 0.8f) b = Biome.Rock;
                else if (e < 0.03f && map.CoastDistance[i] < 1.6f && t > 0.35f) b = Biome.Beach;
                else if (t < 0.2f) b = Biome.Tundra;
                else if (t < 0.36f) b = m > 0.42f ? Biome.Taiga : Biome.Steppe;
                else if (e < 0.07f && m > 0.82f) b = Biome.Marsh;
                else if (t > 0.62f && m < 0.24f) b = Biome.Desert;
                else if (t > 0.66f && m < 0.46f) b = Biome.Savanna;
                else if (t > 0.7f && m > 0.68f) b = Biome.Rainforest;
                else if (m > 0.56f) b = Biome.Forest;
                else if (m > 0.4f) b = Biome.Meadow;
                else if (m < 0.22f && t > 0.5f) b = Biome.Desert;
                else b = Biome.Grassland;
                map.Biomes[i] = b;
            }
        }

        // ------------------------------------------------------------------ rivers

        private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

        private static void TraceRivers(WorldMap map, Rng rng)
        {
            int w = map.GridWidth, h = map.GridHeight;
            var riverCell = new int[w * h];
            for (int i = 0; i < riverCell.Length; i++) riverCell[i] = -1;

            var candidates = new List<int>();
            for (int i = 0; i < map.Elevation.Length; i++)
            {
                float e = map.Elevation[i];
                if (e > 0.3f && e < 0.95f && map.Moisture[i] > 0.38f && map.Biomes[i] != Biome.Desert) candidates.Add(i);
            }
            rng.Shuffle(candidates);
            int landCells = 0;
            for (int i = 0; i < map.Elevation.Length; i++) if (map.Elevation[i] > map.SeaLevel) landCells++;
            int targetRivers = Math.Max(6, landCells / 420);

            var path = new List<int>();
            var visited = new HashSet<int>();
            foreach (int source in candidates)
            {
                if (map.Rivers.Count >= targetRivers) break;
                if (riverCell[source] >= 0) continue;
                // Keep sources spread apart.
                bool crowded = false;
                foreach (River r in map.Rivers)
                {
                    Vec2 s = r.Points[0];
                    Vec2 c = CellCenter(map, source);
                    if (Vec2.Distance(s, c) < map.CellSize * 9f) { crowded = true; break; }
                }
                if (crowded) continue;

                path.Clear();
                visited.Clear();
                int current = source;
                bool reachedWater = false, merged = false;
                for (int step = 0; step < 400; step++)
                {
                    path.Add(current);
                    visited.Add(current);
                    int cx = current % w, cy = current / w;
                    int next = -1;
                    float bestE = float.MaxValue;
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = cx + Dx[k], ny = cy + Dy[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = ny * w + nx;
                        if (visited.Contains(ni)) continue;
                        float ne = map.Elevation[ni] + rng.NextFloat() * 0.012f;
                        if (ne < bestE) { bestE = ne; next = ni; }
                    }
                    if (next < 0) break;
                    if (LoopsBack(path, next, w)) break; // wandering in a pit: reject this river
                    if (map.Elevation[next] <= map.SeaLevel) { path.Add(next); reachedWater = true; break; }
                    if (riverCell[next] >= 0) { path.Add(next); merged = true; break; }
                    current = next;
                }

                if ((!reachedWater && !merged) || path.Count < 9) continue;
                var river = new River { ContinentId = map.ContinentIds[source] == WorldMap.NoContinent ? -1 : map.ContinentIds[source] };
                for (int i = 0; i < path.Count; i++)
                {
                    Vec2 c = CellCenter(map, path[i]);
                    if (i > 0 && i < path.Count - 1)
                        c += new Vec2(rng.Range(-0.3f, 0.3f), rng.Range(-0.3f, 0.3f)) * map.CellSize;
                    river.Points.Add(c);
                    if (i < path.Count - 1) riverCell[path[i]] = map.Rivers.Count;
                }
                river.Strength = MathUtil.Clamp01(path.Count / 55f);
                Meander(river, map, rng);
                map.Rivers.Add(river);
            }
        }

        /// <summary>True when <paramref name="next"/> comes back close to an earlier part of the path.</summary>
        private static bool LoopsBack(List<int> path, int next, int w)
        {
            int nx = next % w, ny = next / w;
            for (int i = 0; i < path.Count - 5; i++)
            {
                int dx = path[i] % w - nx, dy = path[i] / w - ny;
                if (dx * dx + dy * dy <= 4) return true;
            }
            return false;
        }

        /// <summary>Smooths the grid-stepped path and adds gentle, noise-driven meanders.</summary>
        private static void Meander(River river, WorldMap map, Rng rng)
        {
            List<Vec2> pts = river.Points;
            RouteGeometry.Chaikin(pts, 2);
            var noise = new Noise(rng.Range(0, int.MaxValue));
            float travelled = 0f;
            var result = new List<Vec2>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) travelled += Vec2.Distance(pts[i - 1], pts[i]);
                Vec2 dir = i < pts.Count - 1 ? (pts[i + 1] - pts[i]).Normalized : (pts[i] - pts[i - 1]).Normalized;
                float edgeFade = Math.Min(1f, Math.Min(i, pts.Count - 1 - i) / 3f);
                float offset = noise.Fbm(travelled / 55f, 0.5f, 2) * map.CellSize * 0.55f * edgeFade;
                result.Add(pts[i] + dir.Perp * offset);
            }
            pts.Clear();
            pts.AddRange(result);
        }

        private static Vec2 CellCenter(WorldMap map, int index)
        {
            int x = index % map.GridWidth, y = index / map.GridWidth;
            return new Vec2((x + 0.5f) * map.CellSize, (y + 0.5f) * map.CellSize);
        }

        // ------------------------------------------------------------------ continents & sites

        private static void BuildContinents(WorldMap map, List<ContinentShape> shapes, IReadOnlyList<string> names, Rng rng)
        {
            var pool = new List<string>(names ?? Array.Empty<string>());
            rng.Shuffle(pool);
            for (int c = 0; c < shapes.Count; c++)
            {
                map.Continents.Add(new Continent
                {
                    Id = c,
                    UnlockOrder = c,
                    Center = shapes[c].Center,
                    Radius = shapes[c].Radius,
                    Climate = shapes[c].Climate,
                    Name = c < pool.Count ? pool[c] : NameGenerator.ContinentName(rng),
                });
            }
            for (int gy = 0; gy < map.GridHeight; gy++)
            {
                for (int gx = 0; gx < map.GridWidth; gx++)
                {
                    byte id = map.ContinentIds[map.Index(gx, gy)];
                    if (id == WorldMap.NoContinent) continue;
                    Continent cont = map.Continents[id];
                    float x = (gx + 0.5f) * map.CellSize, y = (gy + 0.5f) * map.CellSize;
                    if (x < cont.MinX) cont.MinX = x;
                    if (y < cont.MinY) cont.MinY = y;
                    if (x > cont.MaxX) cont.MaxX = x;
                    if (y > cont.MaxY) cont.MaxY = y;
                }
            }
        }

        private static void PlaceSites(WorldMap map, WorldConfig cfg, Rng rng, TerrainStyle style = null)
        {
            float r = cfg.siteSpacing;
            float cell = r / 1.4142f;
            int hw = (int)Math.Ceiling(map.Width / cell) + 1;
            int hh = (int)Math.Ceiling(map.Height / cell) + 1;
            var hash = new int[hw * hh];
            for (int i = 0; i < hash.Length; i++) hash[i] = -1;

            int landCells = 0;
            for (int i = 0; i < map.Elevation.Length; i++) if (map.Elevation[i] > map.SeaLevel) landCells++;
            float landArea = landCells * map.CellSize * map.CellSize;
            int attempts = (int)(landArea / (r * r) * 40f) + 200;

            // Styled countries (frozen wastes, high country) also build towns in the snow and up the
            // valleys; the classic world keeps its original rules exactly.
            float maxElevation = style != null ? 0.9f : 0.78f;
            int extraPass = style != null ? 1 : 0;
            for (int pass = 0; pass <= extraPass; pass++)
            {
                // Second pass (styled only): top up continents that came out short of room.
                List<int> shortOf = null;
                if (pass == 1)
                {
                    shortOf = new List<int>();
                    for (int c = 0; c < map.Continents.Count; c++) if (map.Continents[c].SiteIds.Count < 8) shortOf.Add(c);
                    if (shortOf.Count == 0) break;
                }
                for (int a = 0; a < attempts; a++)
                {
                    Vec2 p;
                    if (pass == 0) p = new Vec2(rng.Range(0f, map.Width), rng.Range(0f, map.Height));
                    else
                    {
                        Continent target = map.Continents[shortOf[a % shortOf.Count]];
                        if (target.MaxX < target.MinX) continue;
                        p = new Vec2(rng.Range(target.MinX, target.MaxX), rng.Range(target.MinY, target.MaxY));
                    }
                    float e = map.SampleElevation(p);
                    if (e < (pass == 0 ? 0.035f : 0.02f) || e > (pass == 0 ? maxElevation : 1.15f)) continue;
                    int cid = map.ContinentAt(p);
                    if (cid < 0) continue;
                    if (pass == 1 && map.Continents[cid].SiteIds.Count >= 8) continue;
                    int gxm = MathUtil.Clamp((int)(p.x / map.CellSize), 0, map.GridWidth - 1);
                    int gym = MathUtil.Clamp((int)(p.y / map.CellSize), 0, map.GridHeight - 1);
                    if (!map.Mainland[map.Index(gxm, gym)]) continue;
                    Biome biome = map.BiomeAt(p);
                    if (pass == 0 && (biome == Biome.Rock || (biome == Biome.Snow && style == null))) continue;

                    int hx = (int)(p.x / cell), hy = (int)(p.y / cell);
                    bool tooClose = false;
                    for (int y = Math.Max(0, hy - 2); y <= Math.Min(hh - 1, hy + 2) && !tooClose; y++)
                    {
                        for (int x = Math.Max(0, hx - 2); x <= Math.Min(hw - 1, hx + 2); x++)
                        {
                            int s = hash[y * hw + x];
                            if (s >= 0 && Vec2.Distance(map.Sites[s].Position, p) < r) { tooClose = true; break; }
                        }
                    }
                    if (tooClose) continue;

                    var site = new CitySite
                    {
                        Id = map.Sites.Count,
                        ContinentId = cid,
                        Position = p,
                        Elevation = e,
                        Biome = biome,
                        CoastDistance = map.SampleCoastDistance(p) * map.CellSize,
                    };
                    site.Features = ComputeFeatures(map, site);
                    hash[hy * hw + hx] = site.Id;
                    map.Sites.Add(site);
                    map.Continents[cid].SiteIds.Add(site.Id);
                }
            }
        }

        private static bool HasMountainsNear(WorldMap map, Vec2 position, float rangeKm)
        {
            int radius = (int)Math.Ceiling(rangeKm / map.CellSize);
            int gx = (int)(position.x / map.CellSize), gy = (int)(position.y / map.CellSize);
            for (int y = Math.Max(0, gy - radius); y <= Math.Min(map.GridHeight - 1, gy + radius); y++)
                for (int x = Math.Max(0, gx - radius); x <= Math.Min(map.GridWidth - 1, gx + radius); x++)
                    if (map.Elevation[map.Index(x, y)] > 0.7f) return true;
            return false;
        }

        private static SiteFeature ComputeFeatures(WorldMap map, CitySite site)
        {
            SiteFeature f = SiteFeature.None;
            if (site.CoastDistance <= 42f) f |= SiteFeature.Coastal;
            if (site.Elevation > 0.42f) f |= SiteFeature.Highland;

            float best = float.MaxValue;
            foreach (River river in map.Rivers)
            {
                for (int i = 0; i < river.Points.Count - 1; i++)
                {
                    float d = MathUtil.DistanceToSegment(site.Position, river.Points[i], river.Points[i + 1]);
                    if (d < best) best = d;
                }
            }
            if (best < 24f) f |= SiteFeature.River;

            if (HasMountainsNear(map, site.Position, 80f)) f |= SiteFeature.Mountain;

            switch (site.Biome)
            {
                case Biome.Forest:
                case Biome.Rainforest:
                case Biome.Taiga: f |= SiteFeature.Forest; break;
                case Biome.Grassland:
                case Biome.Meadow:
                case Biome.Steppe:
                case Biome.Savanna: f |= SiteFeature.Plains; break;
                case Biome.Desert: f |= SiteFeature.Desert; break;
            }
            if (site.Biome == Biome.Tundra || site.Biome == Biome.Taiga || map.SampleTemperature(site.Position) < 0.25f) f |= SiteFeature.Cold;
            return f;
        }
    }
}
