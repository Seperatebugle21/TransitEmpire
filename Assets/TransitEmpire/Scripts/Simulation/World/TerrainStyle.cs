using System;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// The character of a country's landscape. The home country (and any country opened by an
    /// older version of the game) is generated with no style at all, exactly as before; every other
    /// country gets one of these, so a voyage abroad lands somewhere that looks different.
    /// </summary>
    public sealed class TerrainStyle
    {
        public int Id;
        public string Name;
        /// <summary>A short line for the arrival card ("a coast cut by deep fjords").</summary>
        public string Description;
        public int ContinentCount = 5;
        /// <summary>Continent radius multiplier.</summary>
        public float LandScale = 1f;
        /// <summary>Mountain ridge strength multiplier.</summary>
        public float Ruggedness = 1f;
        /// <summary>Extra scattered islands on the shelves (0 = classic).</summary>
        public float Islands;
        /// <summary>Coastline break-up multiplier (fjords, rias).</summary>
        public float CoastWarp = 1f;
        /// <summary>Inland lakes (0 = none, 0.3 = many).</summary>
        public float Lakes;
        /// <summary>Stepped mesas and plateaus (0..1).</summary>
        public float Terraces;
        /// <summary>Number of volcanic cones.</summary>
        public int Volcanoes;
        public float TemperatureBias;
        public float MoistureBias;
        /// <summary>Rows (relative to home: -2 far north … +2 far south) this style suits.</summary>
        public int MinRow = -2, MaxRow = 2;

        public static readonly TerrainStyle[] All =
        {
            new TerrainStyle { Id = 0, Name = "Shires", Description = "rolling shires and old woods", MinRow = -1, MaxRow = 1 },
            new TerrainStyle { Id = 1, Name = "Archipelago", Description = "a scatter of islands on a grey sea", ContinentCount = 7, LandScale = 0.7f, Islands = 0.14f, CoastWarp = 1.3f, MoistureBias = 0.06f, MinRow = -1, MaxRow = 2 },
            new TerrainStyle { Id = 2, Name = "Highlands", Description = "high country of ridges and passes", Ruggedness = 1.85f, LandScale = 1.05f, TemperatureBias = -0.04f },
            new TerrainStyle { Id = 3, Name = "Drylands", Description = "dry mesas, salt flats and red stone", Terraces = 0.75f, Ruggedness = 0.8f, TemperatureBias = 0.1f, MoistureBias = -0.36f, MinRow = 0, MaxRow = 2 },
            new TerrainStyle { Id = 4, Name = "Fjordland", Description = "a coast cut by deep fjords", CoastWarp = 2.4f, Ruggedness = 1.45f, TemperatureBias = -0.08f, MoistureBias = 0.08f, MinRow = -2, MaxRow = 0 },
            new TerrainStyle { Id = 5, Name = "Great Plains", Description = "wide plains under a heavy sky", ContinentCount = 4, LandScale = 1.16f, Ruggedness = 0.42f, MoistureBias = -0.06f },
            new TerrainStyle { Id = 6, Name = "Rain Coast", Description = "a drowned green coast of endless rain", TemperatureBias = 0.17f, MoistureBias = 0.3f, CoastWarp = 1.2f, MinRow = 0, MaxRow = 2 },
            new TerrainStyle { Id = 7, Name = "Lake Country", Description = "a thousand still lakes", Lakes = 0.26f, MoistureBias = 0.18f, Ruggedness = 0.8f, MinRow = -2, MaxRow = 1 },
            new TerrainStyle { Id = 8, Name = "Frozen North", Description = "white wastes and frozen harbours", TemperatureBias = -0.17f, Ruggedness = 1.15f, MinRow = -2, MaxRow = -1 },
            new TerrainStyle { Id = 9, Name = "Ash Isles", Description = "black sand and sleeping volcanoes", ContinentCount = 6, LandScale = 0.82f, Volcanoes = 9, Islands = 0.08f, TemperatureBias = 0.06f, MinRow = -1, MaxRow = 2 },
        };

        /// <summary>Picks a style that suits the country's row, seeded per country.</summary>
        public static TerrainStyle For(int seed, int regionId, int rowFromHome)
        {
            var pool = new System.Collections.Generic.List<TerrainStyle>();
            foreach (TerrainStyle s in All) if (rowFromHome >= s.MinRow && rowFromHome <= s.MaxRow) pool.Add(s);
            if (pool.Count == 0) return All[0];
            int h = MathUtil.Hash(seed, 0x7E44, regionId) & 0x7fffffff;
            return pool[h % pool.Count];
        }
    }
}
