using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public enum Biome : byte
    {
        DeepOcean, Ocean, Shallows, Beach, Grassland, Meadow, Forest, Rainforest,
        Savanna, Desert, Steppe, Taiga, Tundra, Snow, Rock, Marsh,
    }

    public enum Climate { Temperate, Arid, Tropical, Boreal, Mediterranean }

    [Flags]
    public enum SiteFeature
    {
        None = 0,
        Coastal = 1 << 0,
        River = 1 << 1,
        Mountain = 1 << 2,
        Forest = 1 << 3,
        Plains = 1 << 4,
        Desert = 1 << 5,
        Cold = 1 << 6,
        Highland = 1 << 7,
    }

    /// <summary>
    /// A country of the atlas: a full generated sub-world with its own continents and sites.
    /// Region 0 is the home country (the original world, unchanged); the others are opened
    /// one by one in <see cref="Id"/> order once the player has progressed far enough.
    /// </summary>
    public sealed class Region
    {
        public int Id;
        public string Name;
        public int Column, Row;
        public float MinX, MinY, MaxX, MaxY;
        public int FirstContinent, ContinentCount;
        public int FirstSite, SiteCount;
        /// <summary>Fare and station-upgrade price multiplier (1 at home, higher further out).</summary>
        public float Wealth = 1f;
        /// <summary>Architecture style used by station dioramas (0 = home style).</summary>
        public int Style;
        public float TemperatureBias, MoistureBias;
        /// <summary>Landscape character (null: the classic generator, used at home and for countries
        /// opened by older versions).</summary>
        public TerrainStyle Terrain;
        /// <summary>False until the country's land has been generated (countries far from anything
        /// the player has opened are generated later, when they come into view).</summary>
        public bool Generated;

        public Vec2 Center => new Vec2((MinX + MaxX) * 0.5f, (MinY + MaxY) * 0.5f);
        public bool Contains(Vec2 p) => p.x >= MinX && p.x < MaxX && p.y >= MinY && p.y < MaxY;
        public bool OwnsContinent(int id) => id >= FirstContinent && id < FirstContinent + ContinentCount;
    }

    public sealed class Continent
    {
        public int Id;
        public int RegionId;
        public string Name;
        public Climate Climate;
        public Vec2 Center;
        public float Radius;
        /// <summary>Order in which continents become reachable (0 = starting continent).</summary>
        public int UnlockOrder;
        public readonly List<int> SiteIds = new List<int>();
        public float MinX = float.MaxValue, MinY = float.MaxValue, MaxX = float.MinValue, MaxY = float.MinValue;
    }

    /// <summary>A predefined, initially hidden location where a city can be discovered.</summary>
    public sealed class CitySite
    {
        public int Id;
        public int ContinentId;
        public Vec2 Position;
        public SiteFeature Features;
        public float Elevation;
        public Biome Biome;
        /// <summary>Distance to the nearest ocean cell, in km.</summary>
        public float CoastDistance;

        public bool Has(SiteFeature feature) => (Features & feature) != 0;
    }

    public sealed class River
    {
        public readonly List<Vec2> Points = new List<Vec2>();
        public int ContinentId;
        /// <summary>Relative size 0..1, grows with length.</summary>
        public float Strength;
    }

    /// <summary>The terrain grid of one country of the atlas (see <see cref="WorldMap.Chunks"/>).</summary>
    public sealed class GridChunk
    {
        public float[] Elevation, Moisture, Temperature, CoastDistance;
        public byte[] ContinentIds;
        public Biome[] Biomes;
        /// <summary>Global id of the chunk's local continent 0.</summary>
        public int ContinentBase;
    }

    /// <summary>
    /// The generated planet. Terrain is stored on a coarse grid (one cell ≈ 20 km) that drives
    /// gameplay queries (land/water, continent membership, features) and is upsampled with extra
    /// detail by the procedural renderer. Everything is derived deterministically from the seed,
    /// so a save only needs to store the seed to rebuild the identical world.
    /// </summary>
    public sealed class WorldMap
    {
        public int Seed;
        /// <summary>Total size of the map in km (all regions).</summary>
        public float Width;
        public float Height;
        /// <summary>World position of the grid's first cell corner. The home region always starts
        /// at (0, 0); further regions extend into negative coordinates as well.</summary>
        public float MinX, MinY;
        /// <summary>Cell offset of world (0, 0) inside the grid (see <see cref="MinX"/>).</summary>
        public int OriginCellX, OriginCellY;
        public int GridWidth;
        public int GridHeight;
        public float CellSize;
        public float SeaLevel;

        // Single-world storage (one generated country; also what WorldGenerator produces).
        public float[] Elevation;
        public float[] Moisture;
        public float[] Temperature;
        public byte[] ContinentIds;
        public Biome[] Biomes;
        /// <summary>Distance from each cell to the nearest ocean (land cells) in cells.</summary>
        public float[] CoastDistance;
        /// <summary>True for land cells that belong to their continent's main landmass (sites only go there).</summary>
        public bool[] Mainland;

        // Atlas storage: one chunk per country cell, row-major; null = not generated yet (open sea).
        // When set, the single-world arrays above are unused and GridWidth/GridHeight are virtual.
        public GridChunk[] Chunks;
        public int ChunkCols, ChunkRows, ChunkW, ChunkH;
        /// <summary>Generation state for countries not generated yet (null for a single world).</summary>
        public AtlasState Atlas;
        /// <summary>Countries generated so far: always ids 0 … GeneratedRegions-1.</summary>
        public int GeneratedRegions;
        private Region[] _regionGrid;

        public readonly List<Continent> Continents = new List<Continent>();
        public readonly List<CitySite> Sites = new List<CitySite>();
        public readonly List<River> Rivers = new List<River>();
        public readonly List<Region> Regions = new List<Region>();

        public float MaxX => MinX + Width;
        public float MaxY => MinY + Height;

        public Region RegionOfContinent(int continentId) =>
            continentId >= 0 && continentId < Continents.Count && Continents[continentId].RegionId < Regions.Count
                ? Regions[Continents[continentId].RegionId] : (Regions.Count > 0 ? Regions[0] : null);

        public Region RegionAt(Vec2 p)
        {
            if (_regionGrid != null && Chunks != null)
            {
                float cw = ChunkW * CellSize, ch = ChunkH * CellSize;
                int col = (int)Math.Floor((p.x - MinX) / cw), row = (int)Math.Floor((p.y - MinY) / ch);
                if (col < 0 || row < 0 || col >= ChunkCols || row >= ChunkRows) return null;
                return _regionGrid[row * ChunkCols + col];
            }
            foreach (Region r in Regions) if (r.Contains(p)) return r;
            return null;
        }

        /// <summary>Indexes the regions by grid cell for constant-time <see cref="RegionAt"/>.</summary>
        public void IndexRegions()
        {
            if (Chunks == null) return;
            _regionGrid = new Region[ChunkCols * ChunkRows];
            foreach (Region r in Regions)
                if (r.Column >= 0 && r.Row >= 0 && r.Column < ChunkCols && r.Row < ChunkRows) _regionGrid[r.Row * ChunkCols + r.Column] = r;
        }

        /// <summary>Fare and price multiplier of the country a continent belongs to.</summary>
        public float WealthOf(int continentId) => RegionOfContinent(continentId)?.Wealth ?? 1f;

        public const byte NoContinent = 255;

        public int Index(int gx, int gy) => gy * GridWidth + gx;

        public bool InBounds(Vec2 p) => p.x >= MinX && p.y >= MinY && p.x <= MinX + Width && p.y <= MinY + Height;

        /// <summary>Bicubic (Catmull-Rom) elevation: smooth coastlines without grid artefacts.
        /// The renderer uses this exact function, so painted coasts match gameplay land checks.</summary>
        public float SampleElevation(Vec2 p) => SampleBicubic(FieldElevation, p);
        public float SampleMoisture(Vec2 p) => SampleGrid(FieldMoisture, p);
        public float SampleTemperature(Vec2 p) => SampleGrid(FieldTemperature, p);
        /// <summary>Distance to the sea in grid cells (bilinear).</summary>
        public float SampleCoastDistance(Vec2 p) => SampleGrid(FieldCoast, p);

        public bool IsLand(Vec2 p) => InBounds(p) && SampleElevation(p) > SeaLevel;

        public int ContinentAt(Vec2 p)
        {
            int gx = MathUtil.Clamp((int)Math.Floor(p.x / CellSize) + OriginCellX, 0, GridWidth - 1);
            int gy = MathUtil.Clamp((int)Math.Floor(p.y / CellSize) + OriginCellY, 0, GridHeight - 1);
            if (Chunks == null)
            {
                byte id = ContinentIds[Index(gx, gy)];
                return id == NoContinent ? -1 : id;
            }
            GridChunk c = ChunkAt(gx, gy, out int local);
            if (c == null) return -1;
            byte lid = c.ContinentIds[local];
            return lid == NoContinent ? -1 : c.ContinentBase + lid;
        }

        public Biome BiomeAt(Vec2 p)
        {
            int gx = MathUtil.Clamp((int)Math.Floor(p.x / CellSize) + OriginCellX, 0, GridWidth - 1);
            int gy = MathUtil.Clamp((int)Math.Floor(p.y / CellSize) + OriginCellY, 0, GridHeight - 1);
            if (Chunks == null) return Biomes[Index(gx, gy)];
            GridChunk c = ChunkAt(gx, gy, out int local);
            return c == null ? Biome.DeepOcean : c.Biomes[local];
        }

        /// <summary>The chunk holding a (clamped) grid cell, and the cell's index inside it.</summary>
        private GridChunk ChunkAt(int gx, int gy, out int local)
        {
            int cx = gx / ChunkW, cy = gy / ChunkH;
            local = (gy - cy * ChunkH) * ChunkW + gx - cx * ChunkW;
            return Chunks[cy * ChunkCols + cx];
        }

        // Fields: 0 elevation, 1 moisture, 2 temperature, 3 coast distance. Values of a country not generated yet.
        private const int FieldElevation = 0, FieldMoisture = 1, FieldTemperature = 2, FieldCoast = 3;
        private static readonly float[] FieldDefault = { -0.6f, 0.6f, 0.5f, 0f };

        private float[] FlatField(int f) =>
            f == FieldElevation ? Elevation : (f == FieldMoisture ? Moisture : (f == FieldTemperature ? Temperature : CoastDistance));
        private static float[] ChunkField(GridChunk c, int f) =>
            f == FieldElevation ? c.Elevation : (f == FieldMoisture ? c.Moisture : (f == FieldTemperature ? c.Temperature : c.CoastDistance));

        /// <summary>A field's value at a grid cell that is already clamped into the grid.</summary>
        private float CellValue(int f, int gx, int gy)
        {
            if (Chunks == null) return FlatField(f)[gy * GridWidth + gx];
            GridChunk c = ChunkAt(gx, gy, out int local);
            return c == null ? FieldDefault[f] : ChunkField(c, f)[local];
        }

        /// <summary>Bilinear sample of a grid field at a world position (km).</summary>
        private float SampleGrid(int f, Vec2 p)
        {
            float fx = p.x / CellSize - 0.5f;
            float fy = p.y / CellSize - 0.5f;
            int x0 = (int)Math.Floor(fx);
            int y0 = (int)Math.Floor(fy);
            float tx = fx - x0;
            float ty = fy - y0;
            // Offset after the fraction is taken so the home region samples bit-identically.
            x0 += OriginCellX;
            y0 += OriginCellY;
            int x1 = MathUtil.Clamp(x0 + 1, 0, GridWidth - 1);
            int y1 = MathUtil.Clamp(y0 + 1, 0, GridHeight - 1);
            x0 = MathUtil.Clamp(x0, 0, GridWidth - 1);
            y0 = MathUtil.Clamp(y0, 0, GridHeight - 1);
            float a = CellValue(f, x0, y0);
            float b = CellValue(f, x1, y0);
            float c = CellValue(f, x0, y1);
            float d = CellValue(f, x1, y1);
            return MathUtil.Lerp(MathUtil.Lerp(a, b, tx), MathUtil.Lerp(c, d, tx), ty);
        }

        private float SampleBicubic(int f, Vec2 p)
        {
            float fx = p.x / CellSize - 0.5f;
            float fy = p.y / CellSize - 0.5f;
            int xi = (int)Math.Floor(fx);
            int yi = (int)Math.Floor(fy);
            float tx = fx - xi, ty = fy - yi;
            xi += OriginCellX;
            yi += OriginCellY;
            int xa = MathUtil.Clamp(xi - 1, 0, GridWidth - 1), xb = MathUtil.Clamp(xi + 2, 0, GridWidth - 1);
            int ya = MathUtil.Clamp(yi - 1, 0, GridHeight - 1), yb = MathUtil.Clamp(yi + 2, 0, GridHeight - 1);

            // Fast path: the 4×4 footprint lies in one array (always true for a single world).
            float[] field = null;
            int stride = GridWidth, baseX = 0, baseY = 0;
            if (Chunks == null) field = FlatField(f);
            else
            {
                int cx = xa / ChunkW, cy = ya / ChunkH;
                if (xb / ChunkW == cx && yb / ChunkH == cy)
                {
                    GridChunk chunk = Chunks[cy * ChunkCols + cx];
                    if (chunk == null) return FieldDefault[f];
                    field = ChunkField(chunk, f);
                    stride = ChunkW;
                    baseX = cx * ChunkW;
                    baseY = cy * ChunkH;
                }
            }

            float result = 0f;
            for (int j = -1; j <= 2; j++)
            {
                int y = MathUtil.Clamp(yi + j, 0, GridHeight - 1);
                int x0 = MathUtil.Clamp(xi - 1, 0, GridWidth - 1), x1 = MathUtil.Clamp(xi, 0, GridWidth - 1);
                int x2 = MathUtil.Clamp(xi + 1, 0, GridWidth - 1), x3 = MathUtil.Clamp(xi + 2, 0, GridWidth - 1);
                float r0, r1, r2, r3;
                if (field != null)
                {
                    int row = (y - baseY) * stride - baseX;
                    r0 = field[row + x0];
                    r1 = field[row + x1];
                    r2 = field[row + x2];
                    r3 = field[row + x3];
                }
                else
                {
                    r0 = CellValue(f, x0, y);
                    r1 = CellValue(f, x1, y);
                    r2 = CellValue(f, x2, y);
                    r3 = CellValue(f, x3, y);
                }
                float v = CatmullRom(r0, r1, r2, r3, tx);
                result += v * CatmullRomWeight(j, ty);
            }
            return result;
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static float CatmullRomWeight(int j, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            switch (j)
            {
                case -1: return 0.5f * (-t + 2f * t2 - t3);
                case 0: return 0.5f * (2f - 5f * t2 + 3f * t3);
                case 1: return 0.5f * (t + 4f * t2 - 3f * t3);
                default: return 0.5f * (-t2 + t3);
            }
        }

        /// <summary>Length of water along the straight segment a→b, in km (sampled every few km).</summary>
        public float WaterAlong(Vec2 a, Vec2 b, out float longestRun)
        {
            float length = Vec2.Distance(a, b);
            int steps = Math.Max(2, (int)(length / 4f));
            float step = length / steps;
            float water = 0f, run = 0f;
            longestRun = 0f;
            for (int i = 0; i <= steps; i++)
            {
                Vec2 p = Vec2.Lerp(a, b, i / (float)steps);
                if (!IsLand(p))
                {
                    water += step;
                    run += step;
                    if (run > longestRun) longestRun = run;
                }
                else run = 0f;
            }
            return water;
        }
    }
}
