using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// A kind of station building: an architecture (halt, iron shed, clock-tower terminus …) built in
    /// one country's manner at one grade. The grade follows the city, so a station is rebuilt as a
    /// grander type when its city grows. Ids are stable: culture × 1000 + archetype × 10 + grade.
    /// </summary>
    public sealed class StationType
    {
        public int Id;
        public int Culture;
        public int Archetype;
        public int Grade;
        public string Name;
        public string Description;
    }

    public static class StationCatalog
    {
        public const int Cultures = 6, Archetypes = 12, Grades = 4;

        public const int Halt = 0, TimberDepot = 1, BrickStation = 2, IronShed = 3, GothicHall = 4, GlassArcade = 5,
            ClockTower = 6, Rotunda = 7, Harbour = 8, Chalet = 9, Arcade = 10, Concrete = 11;

        public static readonly string[] ArchetypeNames =
        {
            "Halt", "Timber Depot", "Brick Station", "Iron Train Shed", "Gothic Hall", "Glass Arcade",
            "Clock-Tower Terminus", "Domed Rotunda", "Harbour Terminal", "Mountain Chalet", "Arcaded Exchange", "Concrete Concourse",
        };

        public static readonly string[] CultureNames = { "Home", "Northern", "Southern", "Eastern", "Modern", "Canal" };
        public static readonly string[] GradeNames = { "Wayside", "Town", "City", "Grand" };

        private static readonly string[] ArchetypeLines =
        {
            "An open shelter, a bench and a lamp on a post.",
            "Weatherboarded walls and a deep canopy on timber brackets.",
            "A brick station house with a canopy on slender iron columns.",
            "A great arched roof of riveted iron ribs over the tracks.",
            "Pointed arches, tracery windows and a roof like a church nave.",
            "A vault of glass panes on a lattice of iron, lit from within.",
            "A grand facade under a clock tower that can be seen across town.",
            "A domed concourse, round as a lantern, at the head of the tracks.",
            "Long sheds by the water, with cranes and a pier for the ferries.",
            "A steep-roofed chalet with deep eaves, built for heavy snow.",
            "A long loggia of round arches where traders meet the trains.",
            "Cantilevered concrete canopies and fins of glass.",
        };

        private static readonly string[] CultureLines =
        {
            "Built by your own company, in plain brick and green-painted iron.",
            "Slate roofs, dark timber and steep gables, in the northern manner.",
            "Terracotta tiles, warm stucco and round arches, in the southern manner.",
            "Upturned eaves, lacquered columns and paper lanterns, in the eastern manner.",
            "Flat roofs, exposed concrete and tall glass, in the modern manner.",
            "Stepped gables, dark brick and white trim, in the manner of the canal towns.",
        };

        /// <summary>Grade for a city level: 1–2 wayside, 3–4 town, 5–7 city, 8+ grand.</summary>
        public static int GradeFor(int cityLevel) => cityLevel >= 8 ? 3 : cityLevel >= 5 ? 2 : cityLevel >= 3 ? 1 : 0;

        public static StationType Create(int culture, int archetype, int grade)
        {
            culture = Math.Max(0, Math.Min(Cultures - 1, culture));
            archetype = Math.Max(0, Math.Min(Archetypes - 1, archetype));
            grade = Math.Max(0, Math.Min(Grades - 1, grade));
            string arch = ArchetypeNames[archetype];
            string name = culture == 0 ? $"{GradeNames[grade]} {arch}" : $"{GradeNames[grade]} {CultureNames[culture]} {arch}";
            return new StationType
            {
                Id = Key(culture, archetype, grade),
                Culture = culture,
                Archetype = archetype,
                Grade = grade,
                Name = name,
                Description = ArchetypeLines[archetype] + " " + CultureLines[culture],
            };
        }

        /// <summary>Stable key: culture × 1000 + archetype × 10 + grade (archetypes go past 9).</summary>
        public static int Key(int culture, int archetype, int grade) => culture * 1000 + archetype * 10 + grade;

        public static StationType FromKey(int key)
        {
            int culture = key / 1000, archetype = key / 10 % 100, grade = key % 10;
            if (key < 0 || culture >= Cultures || archetype >= Archetypes || grade >= Grades) return null;
            return Create(culture, archetype, grade);
        }

        /// <summary>Every station type, in catalogue order (culture, archetype, grade).</summary>
        public static IEnumerable<StationType> All()
        {
            for (int c = 0; c < Cultures; c++)
                for (int a = 0; a < Archetypes; a++)
                    for (int g = 0; g < Grades; g++)
                        yield return Create(c, a, g);
        }

        public static int Count => Cultures * Archetypes * Grades;

        /// <summary>
        /// The architecture a city's station is built in: chosen once from the city's character
        /// (theme and landscape) and its seed, so it never changes; only the grade grows.
        /// </summary>
        public static int ArchetypeFor(string theme, SiteFeature features, int seed)
        {
            int[] options;
            switch (theme)
            {
                case "rural": options = new[] { Halt, TimberDepot, BrickStation, Chalet, Halt }; break;
                case "coastal": options = new[] { Harbour, BrickStation, GlassArcade, TimberDepot, Harbour }; break;
                case "industrial": options = new[] { IronShed, BrickStation, Concrete, IronShed }; break;
                case "cultural": options = new[] { GothicHall, Rotunda, Arcade, ClockTower }; break;
                case "capital": options = new[] { ClockTower, Rotunda, GlassArcade, GothicHall }; break;
                case "commercial": options = new[] { Arcade, GlassArcade, IronShed, ClockTower }; break;
                case "technology": options = new[] { Concrete, GlassArcade, Concrete, IronShed }; break;
                case "frontier": options = new[] { TimberDepot, Halt, Chalet, TimberDepot }; break;
                default: options = new[] { BrickStation, IronShed, TimberDepot, GlassArcade }; break;
            }
            uint h = (uint)MathUtil.Hash(seed, 0x57A7);
            int pick = options[h % (uint)options.Length];
            // The landscape has the last word for the buildings that only make sense in it.
            if ((features & (SiteFeature.Mountain | SiteFeature.Cold | SiteFeature.Highland)) != 0 && h % 3 == 0) pick = Chalet;
            if ((features & SiteFeature.Coastal) != 0 && h % 4 == 1 && theme != "technology") pick = Harbour;
            if (pick == Harbour && (features & (SiteFeature.Coastal | SiteFeature.River)) == 0) pick = BrickStation;
            if (pick == Chalet && (features & (SiteFeature.Mountain | SiteFeature.Cold | SiteFeature.Highland | SiteFeature.Forest)) == 0) pick = TimberDepot;
            return pick;
        }
    }
}
