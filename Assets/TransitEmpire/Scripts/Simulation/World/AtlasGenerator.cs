using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Builds the atlas: the home country (generated exactly like the original single world, so
    /// saves keep their stations, sites and lines) surrounded by further countries generated from
    /// derived seeds. All countries are stitched into one <see cref="WorldMap"/> grid; the home
    /// country keeps world coordinates (0,0)–(width,height) and its site and continent ids, and
    /// every other country's ids are appended after it in unlock order.
    /// </summary>
    public static class AtlasGenerator
    {
        public static WorldMap Generate(int seed, WorldConfig cfg, AtlasConfig atlas, IReadOnlyList<string> continentNames)
        {
            int cols = Math.Max(1, atlas.columns), rows = Math.Max(1, atlas.rows);
            int homeCol = MathUtil.Clamp(atlas.homeColumn, 0, cols - 1), homeRow = MathUtil.Clamp(atlas.homeRow, 0, rows - 1);
            List<(int col, int row)> order = UnlockOrder(seed, cols, rows, homeCol, homeRow);

            // Climate per country: rows away from home shift temperature, plus a seeded wetness.
            var temps = new float[order.Count];
            var moists = new float[order.Count];
            for (int id = 1; id < order.Count; id++)
            {
                var rng = new Rng(MathUtil.Hash(seed, 0xC11A, id));
                temps[id] = (order[id].row - homeRow) * atlas.temperaturePerRow + rng.Range(-0.05f, 0.05f);
                moists[id] = rng.Range(-0.12f, 0.12f);
            }

            // Continent names never repeat across the atlas.
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var maps = new WorldMap[order.Count];
            maps[0] = WorldGenerator.Generate(seed, cfg, continentNames);
            foreach (Continent c in maps[0].Continents) usedNames.Add(c.Name);
            var namePools = new List<string>[order.Count];
            var pool = new List<string>();
            foreach (string n in continentNames ?? Array.Empty<string>()) if (!usedNames.Contains(n)) pool.Add(n);
            new Rng(MathUtil.Hash(seed, 0x4A3E)).Shuffle(pool);
            int perRegion = Math.Max(1, cfg.continentCount);
            for (int id = 1; id < order.Count; id++)
            {
                namePools[id] = new List<string>();
                for (int k = 0; k < perRegion && pool.Count > 0; k++)
                {
                    namePools[id].Add(pool[pool.Count - 1]);
                    pool.RemoveAt(pool.Count - 1);
                }
            }
            if (order.Count > 1)
                Parallel.For(1, order.Count, id =>
                    maps[id] = WorldGenerator.Generate(RegionSeed(seed, id), cfg, namePools[id], temps[id], moists[id]));

            return Stitch(maps, order, cols, rows, homeCol, homeRow, atlas, usedNames, seed);
        }

        public static int RegionSeed(int seed, int regionId) => regionId == 0 ? seed : MathUtil.Hash(seed, 0xA71A5, regionId);

        /// <summary>Countries in the order they open: nearest to home first, seeded tie-breaks.</summary>
        public static List<(int col, int row)> UnlockOrder(int seed, int cols, int rows, int homeCol, int homeRow)
        {
            var cells = new List<(int col, int row, float key)>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    if (c == homeCol && r == homeRow) continue;
                    float dx = c - homeCol, dy = (r - homeRow) * 1.2f;
                    float d = MathUtil.Sqrt(dx * dx + dy * dy);
                    float jitter = (MathUtil.Hash(seed, 0x0DE5, c * 31 + r) & 1023) / 1023f * 0.3f;
                    cells.Add((c, r, d + jitter));
                }
            cells.Sort((a, b) => a.key.CompareTo(b.key));
            var result = new List<(int, int)> { (homeCol, homeRow) };
            foreach (var cell in cells) result.Add((cell.col, cell.row));
            return result;
        }

        private static WorldMap Stitch(WorldMap[] maps, List<(int col, int row)> order, int cols, int rows, int homeCol, int homeRow,
            AtlasConfig atlas, HashSet<string> usedNames, int seed)
        {
            WorldMap home = maps[0];
            int gw = home.GridWidth, gh = home.GridHeight;
            var map = new WorldMap
            {
                Seed = home.Seed,
                Width = home.Width * cols,
                Height = home.Height * rows,
                GridWidth = gw * cols,
                GridHeight = gh * rows,
                CellSize = home.CellSize,
                SeaLevel = home.SeaLevel,
                MinX = -home.Width * homeCol,
                MinY = -home.Height * homeRow,
                OriginCellX = gw * homeCol,
                OriginCellY = gh * homeRow,
            };
            int n = map.GridWidth * map.GridHeight;
            map.Elevation = new float[n];
            map.Moisture = new float[n];
            map.Temperature = new float[n];
            map.ContinentIds = new byte[n];
            map.Biomes = new Biome[n];
            map.CoastDistance = new float[n];
            map.Mainland = new bool[n];
            for (int i = 0; i < n; i++)
            {
                map.Elevation[i] = -0.6f;
                map.ContinentIds[i] = WorldMap.NoContinent;
                map.Biomes[i] = Biome.DeepOcean;
                map.Moisture[i] = 0.6f;
                map.Temperature[i] = 0.5f;
            }

            var names = new List<string>(atlas.regionNames ?? new List<string>());
            new Rng(MathUtil.Hash(seed, 0x2E61)).Shuffle(names);
            var nameRng = new Rng(MathUtil.Hash(seed, 0x2E62));

            for (int id = 0; id < maps.Length; id++)
            {
                WorldMap src = maps[id];
                (int col, int row) = order[id];
                float ox = (col - homeCol) * home.Width, oy = (row - homeRow) * home.Height;
                var offset = new Vec2(ox, oy);
                int cellX = col * gw, cellY = row * gh;

                for (int y = 0; y < gh; y++)
                {
                    int s0 = y * gw, d0 = (cellY + y) * map.GridWidth + cellX;
                    Array.Copy(src.Elevation, s0, map.Elevation, d0, gw);
                    Array.Copy(src.Moisture, s0, map.Moisture, d0, gw);
                    Array.Copy(src.Temperature, s0, map.Temperature, d0, gw);
                    Array.Copy(src.Biomes, s0, map.Biomes, d0, gw);
                    Array.Copy(src.CoastDistance, s0, map.CoastDistance, d0, gw);
                    if (src.Mainland != null) Array.Copy(src.Mainland, s0, map.Mainland, d0, gw);
                    int continentBase = map.Continents.Count;
                    for (int x = 0; x < gw; x++)
                    {
                        byte cid = src.ContinentIds[s0 + x];
                        map.ContinentIds[d0 + x] = cid == WorldMap.NoContinent ? WorldMap.NoContinent : (byte)Math.Min(254, continentBase + cid);
                    }
                }

                int firstContinent = map.Continents.Count, firstSite = map.Sites.Count;
                foreach (Continent c in src.Continents)
                {
                    string name = c.Name;
                    if (id > 0)
                    {
                        int guard = 0;
                        while (usedNames.Contains(name) && guard++ < 50) name = NameGenerator.ContinentName(nameRng);
                        usedNames.Add(name);
                    }
                    var copy = new Continent
                    {
                        Id = firstContinent + c.Id,
                        RegionId = id,
                        Name = name,
                        Climate = c.Climate,
                        Center = id == 0 ? c.Center : c.Center + offset,
                        Radius = c.Radius,
                        UnlockOrder = firstContinent + c.UnlockOrder,
                        MinX = c.MinX + ox, MinY = c.MinY + oy, MaxX = c.MaxX + ox, MaxY = c.MaxY + oy,
                    };
                    foreach (int s in c.SiteIds) copy.SiteIds.Add(firstSite + s);
                    map.Continents.Add(copy);
                }
                foreach (CitySite site in src.Sites)
                {
                    map.Sites.Add(new CitySite
                    {
                        Id = firstSite + site.Id,
                        ContinentId = firstContinent + site.ContinentId,
                        // The home country keeps its exact positions (no float re-rounding).
                        Position = id == 0 ? site.Position : site.Position + offset,
                        Features = site.Features,
                        Elevation = site.Elevation,
                        Biome = site.Biome,
                        CoastDistance = site.CoastDistance,
                    });
                }
                foreach (River river in src.Rivers)
                {
                    var copy = new River { ContinentId = firstContinent + river.ContinentId, Strength = river.Strength };
                    foreach (Vec2 p in river.Points) copy.Points.Add(id == 0 ? p : p + offset);
                    map.Rivers.Add(copy);
                }

                Region srcRegion = src.Regions.Count > 0 ? src.Regions[0] : null;
                map.Regions.Add(new Region
                {
                    Id = id,
                    Name = id < names.Count ? names[id] : NameGenerator.ContinentName(nameRng),
                    Column = col,
                    Row = row,
                    MinX = ox, MinY = oy, MaxX = ox + home.Width, MaxY = oy + home.Height,
                    FirstContinent = firstContinent,
                    ContinentCount = src.Continents.Count,
                    FirstSite = firstSite,
                    SiteCount = src.Sites.Count,
                    Wealth = 1f + atlas.wealthPerRegion * id,
                    Style = id == 0 ? 0 : 1 + (MathUtil.Hash(seed, 0x57E1, id) & 0x7fffffff) % 5,
                    TemperatureBias = srcRegion?.TemperatureBias ?? 0f,
                    MoistureBias = srcRegion?.MoistureBias ?? 0f,
                });
            }
            return map;
        }
    }
}
