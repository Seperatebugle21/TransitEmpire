using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// What is needed to generate the countries of an atlas that are not generated yet. The
    /// per-country inputs are fixed up front, so a country comes out the same whenever (and on
    /// whichever thread) it is generated.
    /// </summary>
    public sealed class AtlasState
    {
        public int Seed;
        public WorldConfig World;
        public AtlasConfig Config;
        public List<(int col, int row)> Order;
        public int HomeColumn, HomeRow;
        public float[] Temperature, Moisture;
        public TerrainStyle[] Styles;
        public IReadOnlyList<string> ContinentNames;
        /// <summary>Continent names dealt to each foreign country (filled once home is generated).</summary>
        public List<string>[] NamePools;
        // Main-thread state, advanced as countries are attached in id order.
        public HashSet<string> UsedNames;
        public Rng NameRng;
    }

    /// <summary>
    /// Builds the atlas: the home country (generated exactly like the original single world, so
    /// saves keep their stations, sites and lines) surrounded by further countries generated from
    /// derived seeds. Each country keeps its own terrain grid (<see cref="WorldMap.Chunks"/>); the
    /// home country keeps world coordinates (0,0)–(width,height) and its site and continent ids, and
    /// every other country's ids are appended after it in unlock order.
    ///
    /// Countries are generated lazily, always in id order: those the player has opened, their
    /// neighbours (visible through the edge of the mist) and the next one to open. Boot time and
    /// memory stay small although the atlas is huge.
    ///
    /// Compatibility: the inner 5×3 block keeps exactly the countries and unlock order of the first
    /// atlas, and countries opened by that version (the "legacy" set, recorded in the save) are
    /// generated without a terrain style, exactly as they were.
    /// </summary>
    public static class AtlasGenerator
    {
        /// <summary>Creates the atlas and generates every country it needs straight away.</summary>
        public static WorldMap Generate(int seed, WorldConfig cfg, AtlasConfig atlas, IReadOnlyList<string> continentNames,
            ICollection<int> legacyRegions = null, ICollection<int> openedRegions = null)
        {
            WorldMap map = CreateShell(seed, cfg, atlas, continentNames, legacyRegions);
            EnsureThrough(map, RequiredThrough(map, openedRegions ?? new[] { 0 }));
            return map;
        }

        public static int RegionSeed(int seed, int regionId) => regionId == 0 ? seed : MathUtil.Hash(seed, 0xA71A5, regionId);

        // ------------------------------------------------------------------ layout

        /// <summary>
        /// Countries in the order they open. The inner block is ordered exactly like the first atlas
        /// (nearest to home first, seeded tie-breaks); the outer ring follows, again nearest first.
        /// </summary>
        public static List<(int col, int row)> UnlockOrder(int seed, AtlasConfig a)
        {
            int cols = Math.Max(1, a.columns), rows = Math.Max(1, a.rows);
            int homeCol = MathUtil.Clamp(a.homeColumn, 0, cols - 1), homeRow = MathUtil.Clamp(a.homeRow, 0, rows - 1);
            int lc = MathUtil.Clamp(a.legacyColumns, 1, cols), lr = MathUtil.Clamp(a.legacyRows, 1, rows);
            int lhc = MathUtil.Clamp(a.legacyHomeColumn, 0, lc - 1), lhr = MathUtil.Clamp(a.legacyHomeRow, 0, lr - 1);
            int bx = homeCol - lhc, by = homeRow - lhr;
            if (bx < 0 || by < 0 || bx + lc > cols || by + lr > rows)
                return LegacyOrder(seed, cols, rows, homeCol, homeRow);

            var result = new List<(int col, int row)>();
            var inner = new HashSet<int>();
            foreach ((int c, int r) in LegacyOrder(seed, lc, lr, lhc, lhr))
            {
                result.Add((c + bx, r + by));
                inner.Add((r + by) * cols + c + bx);
            }
            var outer = new List<(int col, int row, float key)>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    if (inner.Contains(r * cols + c)) continue;
                    float dx = c - homeCol, dy = (r - homeRow) * 1.2f;
                    float jitter = (MathUtil.Hash(seed, 0x0DE6, c * 61 + r) & 1023) / 1023f * 0.3f;
                    outer.Add((c, r, MathUtil.Sqrt(dx * dx + dy * dy) + jitter));
                }
            outer.Sort((x, y) => x.key.CompareTo(y.key));
            foreach (var cell in outer) result.Add((cell.col, cell.row));
            return result;
        }

        /// <summary>The first atlas's order (kept bit-for-bit: it decides which country is which).</summary>
        public static List<(int col, int row)> LegacyOrder(int seed, int cols, int rows, int homeCol, int homeRow)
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

        /// <summary>
        /// The highest country id that must exist for these opened countries: the next one to open
        /// and every neighbour of an opened one (they show through the edge of the mist).
        /// </summary>
        public static int RequiredThrough(WorldMap map, IEnumerable<int> openedRegions)
        {
            int count = map.Regions.Count;
            if (count == 0) return -1;
            var opened = new HashSet<int>(openedRegions) { 0 };
            int need = count - 1;
            for (int i = 0; i < count; i++) if (!opened.Contains(i)) { need = i; break; }
            foreach (int id in opened)
            {
                if (id < 0 || id >= count) continue;
                need = Math.Max(need, id);
                Region r = map.Regions[id];
                foreach (Region n in map.Regions)
                    if (Math.Abs(n.Column - r.Column) <= 1 && Math.Abs(n.Row - r.Row) <= 1) need = Math.Max(need, n.Id);
            }
            return Math.Min(need, count - 1);
        }

        // ------------------------------------------------------------------ creation

        /// <summary>Creates the atlas with every country's outline, name and character, but no land yet.</summary>
        public static WorldMap CreateShell(int seed, WorldConfig cfg, AtlasConfig atlas, IReadOnlyList<string> continentNames,
            ICollection<int> legacyRegions)
        {
            int cols = Math.Max(1, atlas.columns), rows = Math.Max(1, atlas.rows);
            int homeCol = MathUtil.Clamp(atlas.homeColumn, 0, cols - 1), homeRow = MathUtil.Clamp(atlas.homeRow, 0, rows - 1);
            List<(int col, int row)> order = UnlockOrder(seed, atlas);
            var legacy = new HashSet<int>(legacyRegions ?? Array.Empty<int>());

            int gw = cfg.gridWidth;
            int gh = Math.Max(8, (int)Math.Round(cfg.gridWidth * cfg.height / cfg.width));
            var state = new AtlasState
            {
                Seed = seed, World = cfg, Config = atlas, Order = order, HomeColumn = homeCol, HomeRow = homeRow,
                Temperature = new float[order.Count], Moisture = new float[order.Count],
                Styles = new TerrainStyle[order.Count], NamePools = new List<string>[order.Count],
                ContinentNames = continentNames ?? Array.Empty<string>(),
                UsedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                NameRng = new Rng(MathUtil.Hash(seed, 0x2E62)),
            };

            // Climate per country: rows away from home shift temperature, plus a seeded wetness,
            // plus the landscape's own character (not for legacy countries).
            for (int id = 1; id < order.Count; id++)
            {
                var rng = new Rng(MathUtil.Hash(seed, 0xC11A, id));
                state.Temperature[id] = (order[id].row - homeRow) * atlas.temperaturePerRow + rng.Range(-0.05f, 0.05f);
                state.Moisture[id] = rng.Range(-0.12f, 0.12f);
                if (!legacy.Contains(id))
                {
                    TerrainStyle style = TerrainStyle.For(seed, id, order[id].row - homeRow);
                    state.Styles[id] = style;
                    state.Temperature[id] += style.TemperatureBias;
                    state.Moisture[id] += style.MoistureBias;
                }
            }

            // Country names: the first atlas's list in its shuffled order, then the extra list.
            var names = new List<string>(atlas.regionNames ?? new List<string>());
            new Rng(MathUtil.Hash(seed, 0x2E61)).Shuffle(names);
            var extra = new List<string>(atlas.regionNamesExtra ?? new List<string>());
            new Rng(MathUtil.Hash(seed, 0x2E63)).Shuffle(extra);
            var usedRegionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Math.Min(names.Count, order.Count); i++) usedRegionNames.Add(names[i]);

            var map = new WorldMap
            {
                Seed = seed,
                Width = cfg.width * cols,
                Height = cfg.height * rows,
                GridWidth = gw * cols,
                GridHeight = gh * rows,
                CellSize = cfg.width / gw,
                SeaLevel = cfg.seaLevel,
                MinX = -cfg.width * homeCol,
                MinY = -cfg.height * homeRow,
                OriginCellX = gw * homeCol,
                OriginCellY = gh * homeRow,
                Chunks = new GridChunk[cols * rows],
                ChunkCols = cols, ChunkRows = rows, ChunkW = gw, ChunkH = gh,
                Atlas = state,
            };
            var extraRng = new Rng(MathUtil.Hash(seed, 0x2E64));
            int extraIndex = 0;
            for (int id = 0; id < order.Count; id++)
            {
                (int col, int row) = order[id];
                float ox = (col - homeCol) * cfg.width, oy = (row - homeRow) * cfg.height;
                string name = id < names.Count ? names[id] : null;
                while (name == null && extraIndex < extra.Count)
                {
                    string candidate = extra[extraIndex++];
                    if (usedRegionNames.Add(candidate)) name = candidate;
                }
                for (int guard = 0; name == null && guard < 60; guard++)
                {
                    string candidate = NameGenerator.ContinentName(extraRng);
                    if (usedRegionNames.Add(candidate)) name = candidate;
                }
                map.Regions.Add(new Region
                {
                    Id = id,
                    Name = name ?? "Terra " + id,
                    Column = col,
                    Row = row,
                    MinX = ox, MinY = oy, MaxX = ox + cfg.width, MaxY = oy + cfg.height,
                    Wealth = 1f + atlas.wealthPerRegion * id,
                    Style = id == 0 ? 0 : 1 + (MathUtil.Hash(seed, 0x57E1, id) & 0x7fffffff) % 5,
                    TemperatureBias = state.Temperature[id],
                    MoistureBias = state.Moisture[id],
                    Terrain = state.Styles[id],
                    FirstContinent = -1,
                    FirstSite = -1,
                });
            }
            map.IndexRegions();
            return map;
        }

        // ------------------------------------------------------------------ generation

        /// <summary>Generates (in parallel) and attaches every missing country up to <paramref name="through"/>.</summary>
        public static void EnsureThrough(WorldMap map, int through)
        {
            if (map.Atlas == null) return;
            through = Math.Min(through, map.Regions.Count - 1);
            int from = map.GeneratedRegions;
            if (from > through) return;
            WorldMap[] data = GenerateData(map, from, through);
            for (int id = from; id <= through; id++) Attach(map, id, data[id - from]);
        }

        /// <summary>
        /// Generates the land of countries <paramref name="from"/>…<paramref name="to"/> without changing
        /// the atlas (safe on a worker thread once home exists). Pass the results to
        /// <see cref="Attach"/> in id order on the thread that owns the atlas.
        /// </summary>
        public static WorldMap[] GenerateData(WorldMap map, int from, int to)
        {
            AtlasState st = map.Atlas;
            to = Math.Min(to, st.Order.Count - 1);
            if (to < from) return Array.Empty<WorldMap>();
            var result = new WorldMap[to - from + 1];
            int start = from;
            if (from == 0)
            {
                result[0] = WorldGenerator.Generate(st.Seed, st.World, st.ContinentNames);
                DealNamePools(st, result[0]);
                start = 1;
            }
            else if (st.Order.Count > 1 && st.NamePools[1] == null)
                throw new InvalidOperationException("The home country must be generated before any other.");
            if (to >= start)
                Parallel.For(start, to + 1, id =>
                    result[id - from] = WorldGenerator.Generate(RegionSeed(st.Seed, id), st.World, st.NamePools[id],
                        st.Temperature[id], st.Moisture[id], st.Styles[id]));
            return result;
        }

        /// <summary>Deals the other countries' continent names (home's own names excluded), exactly as the first atlas did.</summary>
        private static void DealNamePools(AtlasState st, WorldMap home)
        {
            if (st.Order.Count > 1 && st.NamePools[1] != null) return;
            var homeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Continent c in home.Continents) homeNames.Add(c.Name);
            var pool = new List<string>();
            foreach (string n in st.ContinentNames) if (!homeNames.Contains(n)) pool.Add(n);
            new Rng(MathUtil.Hash(st.Seed, 0x4A3E)).Shuffle(pool);
            int perRegion = Math.Max(1, st.World.continentCount);
            for (int id = 1; id < st.Order.Count; id++)
            {
                var list = new List<string>();
                for (int k = 0; k < perRegion && pool.Count > 0; k++)
                {
                    list.Add(pool[pool.Count - 1]);
                    pool.RemoveAt(pool.Count - 1);
                }
                st.NamePools[id] = list;
            }
        }

        /// <summary>Adds a generated country to the atlas. Countries must be attached in id order.</summary>
        public static void Attach(WorldMap map, int id, WorldMap src)
        {
            if (id != map.GeneratedRegions) throw new InvalidOperationException($"Country {id} attached out of order (next is {map.GeneratedRegions}).");
            AtlasState st = map.Atlas;
            Region region = map.Regions[id];
            float ox = region.MinX, oy = region.MinY;
            var offset = new Vec2(ox, oy);

            int firstContinent = map.Continents.Count, firstSite = map.Sites.Count;
            map.Chunks[region.Row * map.ChunkCols + region.Column] = new GridChunk
            {
                Elevation = src.Elevation,
                Moisture = src.Moisture,
                Temperature = src.Temperature,
                CoastDistance = src.CoastDistance,
                ContinentIds = src.ContinentIds,
                Biomes = src.Biomes,
                ContinentBase = firstContinent,
            };

            if (id == 0) foreach (Continent c in src.Continents) st.UsedNames.Add(c.Name);
            foreach (Continent c in src.Continents)
            {
                string name = c.Name;
                if (id > 0)
                {
                    int guard = 0;
                    while (st.UsedNames.Contains(name) && guard++ < 50) name = NameGenerator.ContinentName(st.NameRng);
                    st.UsedNames.Add(name);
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

            region.FirstContinent = firstContinent;
            region.ContinentCount = src.Continents.Count;
            region.FirstSite = firstSite;
            region.SiteCount = src.Sites.Count;
            region.Generated = true;
            map.GeneratedRegions = id + 1;
        }
    }
}
