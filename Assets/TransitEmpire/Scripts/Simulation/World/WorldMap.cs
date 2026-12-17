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

        public float[] Elevation;
        public float[] Moisture;
        public float[] Temperature;
        public byte[] ContinentIds;
        public Biome[] Biomes;
        /// <summary>Distance from each cell to the nearest ocean (land cells) in cells.</summary>
        public float[] CoastDistance;
        /// <summary>True for land cells that belong to their continent's main landmass (sites only go there).</summary>
        public bool[] Mainland;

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
            foreach (Region r in Regions) if (r.Contains(p)) return r;
            return null;
        }

        /// <summary>Fare and price multiplier of the country a continent belongs to.</summary>
        public float WealthOf(int continentId) => RegionOfContinent(continentId)?.Wealth ?? 1f;

        public const byte NoContinent = 255;

        public int Index(int gx, int gy) => gy * GridWidth + gx;

        public bool InBounds(Vec2 p) => p.x >= MinX && p.y >= MinY && p.x <= MinX + Width && p.y <= MinY + Height;

        /// <summary>Bicubic (Catmull-Rom) elevation: smooth coastlines without grid artefacts.
        /// The renderer uses this exact function, so painted coasts match gameplay land checks.</summary>
        public float SampleElevation(Vec2 p) => SampleBicubic(Elevation, p);
        public float SampleMoisture(Vec2 p) => SampleGrid(Moisture, p);
        public float SampleTemperature(Vec2 p) => SampleGrid(Temperature, p);

        public bool IsLand(Vec2 p) => InBounds(p) && SampleElevation(p) > SeaLevel;

        public int ContinentAt(Vec2 p)
        {
            int gx = MathUtil.Clamp((int)Math.Floor(p.x / CellSize) + OriginCellX, 0, GridWidth - 1);
            int gy = MathUtil.Clamp((int)Math.Floor(p.y / CellSize) + OriginCellY, 0, GridHeight - 1);
            byte id = ContinentIds[Index(gx, gy)];
            return id == NoContinent ? -1 : id;
        }

        public Biome BiomeAt(Vec2 p)
        {
            int gx = MathUtil.Clamp((int)Math.Floor(p.x / CellSize) + OriginCellX, 0, GridWidth - 1);
            int gy = MathUtil.Clamp((int)Math.Floor(p.y / CellSize) + OriginCellY, 0, GridHeight - 1);
            return Biomes[Index(gx, gy)];
        }

        /// <summary>Bilinear sample of a grid field at a world position (km).</summary>
        public float SampleGrid(float[] field, Vec2 p)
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
            float a = field[y0 * GridWidth + x0];
            float b = field[y0 * GridWidth + x1];
            float c = field[y1 * GridWidth + x0];
            float d = field[y1 * GridWidth + x1];
            return MathUtil.Lerp(MathUtil.Lerp(a, b, tx), MathUtil.Lerp(c, d, tx), ty);
        }

        public float SampleBicubic(float[] field, Vec2 p)
        {
            float fx = p.x / CellSize - 0.5f;
            float fy = p.y / CellSize - 0.5f;
            int xi = (int)Math.Floor(fx);
            int yi = (int)Math.Floor(fy);
            float tx = fx - xi, ty = fy - yi;
            xi += OriginCellX;
            yi += OriginCellY;
            float result = 0f;
            for (int j = -1; j <= 2; j++)
            {
                int y = MathUtil.Clamp(yi + j, 0, GridHeight - 1);
                int row = y * GridWidth;
                float r0 = field[row + MathUtil.Clamp(xi - 1, 0, GridWidth - 1)];
                float r1 = field[row + MathUtil.Clamp(xi, 0, GridWidth - 1)];
                float r2 = field[row + MathUtil.Clamp(xi + 1, 0, GridWidth - 1)];
                float r3 = field[row + MathUtil.Clamp(xi + 2, 0, GridWidth - 1)];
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
