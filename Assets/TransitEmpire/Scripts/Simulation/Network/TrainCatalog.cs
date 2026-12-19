using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// One class of train: a design built by one country's railway for one fleet generation. Its
    /// id is stable (country × 100 + generation × 10 + family) so the logbook survives updates.
    /// </summary>
    public sealed class TrainClass
    {
        public int Id;
        public int Region;
        /// <summary>0 steam, 1 diesel, 2 electric, 3 streamliner, 4 maglev (the research fleet levels).</summary>
        public int Generation;
        /// <summary>Body archetype within the generation (see <see cref="TrainCatalog.Kinds"/>).</summary>
        public int Family;
        public string Code;
        public string Name;
        public string Kind;
        public string Railway;
        public string Description;
        public int TopSpeed;
        public int SeatsPerCar;
        /// <summary>Usual carriages behind the engine (railcars and multiple units count their own cars).</summary>
        public int Cars;
        /// <summary>Steam wheel arrangement (leading, driving, trailing), e.g. 4-6-2; zero for other traction.</summary>
        public int Leading, Driving, Trailing;
        /// <summary>Livery as 0xRRGGBB: body, trim (stripes, lining) and roof.</summary>
        public int Body, Trim, Roof;
        /// <summary>Seed for the small details of the drawing (domes, grilles, windows, pantographs).</summary>
        public int Seed;

        public string FullName => $"{Code} \u201C{Name}\u201D";
        public string WheelArrangement => Generation == 0 ? $"{Leading}-{Driving}-{Trailing}" + (Family == 1 ? "T" : "") : "";
    }

    /// <summary>
    /// Every train class in the atlas. Each country's railway builds its own designs for each fleet
    /// generation, named and painted in its own manner; the home company (yours) builds three
    /// families per generation. The trains on a line are drawn from the classes of the country the
    /// line starts in, so a foreign country's trains are only ever seen once it has been opened.
    /// </summary>
    public sealed class TrainCatalog
    {
        public const int Generations = 5;

        public static readonly string[,] Kinds =
        {
            { "Express engine", "Tank engine", "Mountain engine" },
            { "Road diesel", "Express diesel", "Diesel railcar" },
            { "Box-cab electric", "Articulated electric", "Electric multiple unit" },
            { "Streamliner", "Wedge-nose express", "Long-nose express" },
            { "Needle maglev", "Capsule maglev", "Blade maglev" },
        };

        private static readonly string[] TractionLetter = { "", "D", "E", "S", "M" };

        private static readonly string[][] NamePools =
        {
            new[]
            {
                "Kestrel", "Heron", "Curlew", "Merlin", "Plover", "Lapwing", "Nightjar", "Osprey", "Bittern", "Kittiwake", "Fieldfare",
                "Redwing", "Dunlin", "Ptarmigan", "Shrike", "Rook", "Jackdaw", "Starling", "Peregrine", "Harrier", "Goshawk", "Tawny",
                "Barn Owl", "Woodcock", "Snipe", "Godwit", "Whimbrel", "Sandpiper", "Turnstone", "Oystercatcher", "Gannet", "Cormorant",
                "Shearwater", "Petrel", "Fulmar", "Skua", "Tern", "Avocet", "Stonechat", "Wheatear", "Dipper", "Kingfisher", "Nuthatch",
                "Treecreeper", "Bunting", "Linnet", "Siskin", "Crossbill",
            },
            new[]
            {
                "Anvil", "Badger", "Bison", "Bulwark", "Carthorse", "Drover", "Ox", "Ploughman", "Quarryman", "Ram", "Stag", "Tinker",
                "Yeoman", "Bastion", "Boulder", "Cooper", "Farrier", "Forge", "Hauler", "Ironside", "Mason", "Millstone", "Navvy",
                "Packhorse", "Pilgrim", "Ranger", "Sentinel", "Shepherd", "Tanner", "Thresher", "Wainwright", "Warden", "Weaver",
                "Wheelwright", "Wolfhound", "Bear", "Boar", "Elk", "Moose", "Mule", "Lynx", "Otter", "Beaver", "Mastiff", "Collie",
                "Ferryman", "Lamplighter", "Signalman",
            },
            new[]
            {
                "Spark", "Lumen", "Arc", "Filament", "Aurora", "Corona", "Halo", "Glimmer", "Gleam", "Beacon", "Lantern", "Meteor",
                "Comet", "Flare", "Flicker", "Kindling", "Signal", "Telegraph", "Current", "Dynamo", "Magnet", "Coil", "Relay", "Circuit",
                "Static", "Thunder", "Lightning", "Squall", "Gale", "Tempest", "Storm", "Cyclone", "Monsoon", "Torch", "Candle",
                "Wick", "Ember", "Cinder", "Brazier", "Glowworm", "Firefly", "Lodestone", "Compass", "Dial", "Gauge", "Switch",
                "Insulator", "Pylon",
            },
            new[]
            {
                "Mistral", "Sirocco", "Zephyr", "Chinook", "Bora", "Levant", "Pampero", "Harmattan", "Williwaw", "Etesian", "Tramontane",
                "Gregale", "Simoom", "Khamsin", "Buran", "Haboob", "Westerly", "Easterly", "Arrow", "Javelin", "Lance", "Dart", "Bolt",
                "Quarrel", "Swallow", "Swiftlet", "Falcon", "Silver Arrow", "Bluebird", "Greyhound", "Whippet", "Gazelle", "Cheetah",
                "Pronghorn", "Marlin", "Sailfish", "Barracuda", "Mako", "Courier", "Herald", "Envoy", "Messenger", "Express", "Flyer",
                "Glider", "Comet Tail", "Slipstream", "Crosswind",
            },
            new[]
            {
                "Vega", "Altair", "Deneb", "Rigel", "Sirius", "Polaris", "Capella", "Arcturus", "Antares", "Aldebaran", "Spica", "Procyon",
                "Castor", "Pollux", "Regulus", "Lyra", "Orion", "Cygnus", "Draco", "Perseus", "Andromeda", "Cassiopeia", "Pleiades",
                "Equinox", "Solstice", "Zenith", "Nadir", "Apogee", "Parallax", "Eclipse", "Nova", "Pulsar", "Nebula", "Halcyon",
                "Daybreak", "Morning Star", "Lodestar", "Gloaming", "Twilight", "Aphelion", "Corvus", "Aquila", "Carina", "Vela",
                "Lucida", "Albireo", "Mizar", "Alcor",
            },
        };

        // Liveries by architecture culture (0 home, 1 Northern, 2 Southern, 3 Eastern, 4 Modern, 5 Canal): muted, dusk-worn colours.
        private static readonly int[][] BodyColours =
        {
            new[] { 0x2F4A3E, 0x5A2E2E, 0x23344A, 0x1B2026, 0x3B3A2C },
            new[] { 0x33475B, 0x2E4237, 0x6B3A2F, 0x2A2F36, 0x4A5560 },
            new[] { 0x7A4A35, 0x8A6A3A, 0x4E5638, 0x5C3A32, 0x6E5B46 },
            new[] { 0x6E2B2B, 0x2D5352, 0x4A3446, 0x2B2B33, 0x5E4A2A },
            new[] { 0x3A4047, 0x8796A0, 0x8E5434, 0x2C3E50, 0x5D6670 },
            new[] { 0x2E4E66, 0x2F4D3A, 0x50334A, 0x3E4A52, 0x6A3C34 },
        };

        private static readonly int[][] TrimColours =
        {
            new[] { 0xB08D57, 0xCDBF9E, 0x8C2F2A },
            new[] { 0xA7B1B6, 0xC9C2A6, 0x8E4A35 },
            new[] { 0xD2C3A0, 0x9B3B2E, 0xC5A15A },
            new[] { 0xB89A5A, 0xD6CBB0, 0x9A3A30 },
            new[] { 0xD5D9DB, 0xC9A43E, 0x9E5A3A },
            new[] { 0xCDBF9E, 0xA0423A, 0xB8A06A },
        };

        private static readonly string[][] RailwayForms =
        {
            new[] { "{0} State Railways", "Royal {0} Railways", "{0} Northern Lines" },
            new[] { "{0} Railway Company", "{0} Coastal Lines", "{0} Iron Road" },
            new[] { "{0} Imperial Railways", "{0} Lantern Lines", "{0} Grand Railway" },
            new[] { "{0} Rail Union", "{0} Federal Railways", "{0} Electric Lines" },
            new[] { "{0} Canal & Rail", "{0} Waterways Railway", "{0} Lowland Lines" },
        };

        private readonly List<TrainClass> _all = new List<TrainClass>();
        private readonly Dictionary<int, TrainClass> _byId = new Dictionary<int, TrainClass>();
        private readonly List<TrainClass>[] _byRegion;

        public IReadOnlyList<TrainClass> All => _all;

        public TrainCatalog(WorldMap world, int seed)
        {
            _byRegion = new List<TrainClass>[world.Regions.Count];
            foreach (Region r in world.Regions) Build(r, seed);
        }

        public TrainClass Get(int id) => _byId.TryGetValue(id, out TrainClass c) ? c : null;

        public IReadOnlyList<TrainClass> OfRegion(int region) =>
            region >= 0 && region < _byRegion.Length && _byRegion[region] != null ? _byRegion[region] : (IReadOnlyList<TrainClass>)Array.Empty<TrainClass>();

        /// <summary>
        /// The class a train runs as: one of its country's designs for the current fleet generation,
        /// with about one train in five a heritage design from an earlier generation.
        /// </summary>
        public TrainClass ClassFor(int trainId, int region, int generation)
        {
            IReadOnlyList<TrainClass> own = OfRegion(region);
            if (own.Count == 0) own = OfRegion(0);
            if (own.Count == 0) return null;
            generation = Math.Max(0, Math.Min(Generations - 1, generation));
            uint h = (uint)MathUtil.Hash(trainId, 0x7A1C);
            bool heritage = generation > 0 && h % 5 == 0;
            int count = 0;
            foreach (TrainClass c in own) if (heritage ? c.Generation < generation : c.Generation == generation) count++;
            if (count == 0) return own[0];
            int pick = (int)((h / 5) % (uint)count);
            foreach (TrainClass c in own)
            {
                if (!(heritage ? c.Generation < generation : c.Generation == generation)) continue;
                if (pick-- == 0) return c;
            }
            return own[0];
        }

        // ------------------------------------------------------------------ generation

        private void Build(Region r, int seed)
        {
            var list = new List<TrainClass>();
            _byRegion[r.Id] = list;
            var rng = new Rng(MathUtil.Hash(seed, 0x7C1A, r.Id));
            int style = Math.Max(0, Math.Min(BodyColours.Length - 1, r.Style));
            string railway = r.Id == 0 ? "Wren & Company" : string.Format(RailwayForms[(style + 4) % 5][rng.Range(0, 3)], r.Name);
            string initials = r.Id == 0 ? "WC" : Initials(railway);
            int numberBase = 10 + rng.Range(0, 30);

            // Names are dealt from shuffled pools so no name repeats inside one country.
            var pools = new List<string>[Generations];
            for (int g = 0; g < Generations; g++)
            {
                pools[g] = new List<string>(NamePools[g]);
                Shuffle(pools[g], rng);
            }

            for (int g = 0; g < Generations; g++)
            {
                // Abroad, each railway builds two of the three families of a generation; at home, all three.
                int skip = r.Id == 0 ? -1 : rng.Range(0, 3);
                for (int f = 0; f < 3; f++)
                {
                    if (f == skip) continue;
                    var c = new TrainClass
                    {
                        Id = r.Id * 100 + g * 10 + f,
                        Region = r.Id,
                        Generation = g,
                        Family = f,
                        Kind = Kinds[g, f],
                        Railway = railway,
                        Name = pools[g][f],
                        Seed = MathUtil.Hash(seed, 0x7C1B, r.Id * 100 + g * 10 + f),
                    };
                    int number = numberBase + g * 20 + f * 7 + rng.Range(0, 6);
                    c.Code = g == 0 ? $"{initials} Class {number}" : $"{initials} {TractionLetter[g]}{number}";
                    Specify(c, rng, style);
                    c.Description = Describe(c, r);
                    list.Add(c);
                    _all.Add(c);
                    _byId[c.Id] = c;
                }
            }
        }

        private static void Specify(TrainClass c, Rng rng, int style)
        {
            int[] bodies = BodyColours[style], trims = TrimColours[style];
            c.Body = bodies[rng.Range(0, bodies.Length)];
            c.Trim = trims[rng.Range(0, trims.Length)];
            c.Roof = Mix(c.Body, 0x101418, 0.55f);
            // Later generations wear lighter, metallic paint.
            if (c.Generation >= 3) c.Body = Mix(c.Body, 0x9AA6AE, c.Generation == 3 ? 0.45f : 0.6f);
            switch (c.Generation)
            {
                case 0:
                    if (c.Family == 0) { c.Leading = rng.Chance(0.6f) ? 4 : 2; c.Driving = rng.Chance(0.55f) ? 6 : 4; c.Trailing = rng.Chance(0.5f) ? 2 : 0; }
                    else if (c.Family == 1) { c.Leading = rng.Chance(0.5f) ? 0 : 2; c.Driving = rng.Chance(0.5f) ? 6 : 4; c.Trailing = rng.Chance(0.5f) ? 2 : 4; }
                    else { c.Leading = 2; c.Driving = rng.Chance(0.5f) ? 8 : 10; c.Trailing = 0; }
                    c.TopSpeed = c.Family == 0 ? 110 + rng.Range(0, 5) * 8 : c.Family == 1 ? 70 + rng.Range(0, 4) * 5 : 60 + rng.Range(0, 4) * 5;
                    break;
                case 1: c.TopSpeed = c.Family == 1 ? 140 + rng.Range(0, 4) * 10 : 100 + rng.Range(0, 4) * 10; break;
                case 2: c.TopSpeed = c.Family == 2 ? 120 + rng.Range(0, 4) * 10 : 150 + rng.Range(0, 6) * 10; break;
                case 3: c.TopSpeed = 220 + rng.Range(0, 8) * 15; break;
                default: c.TopSpeed = 420 + rng.Range(0, 8) * 25; break;
            }
            bool unit = (c.Generation == 1 || c.Generation == 2) && c.Family == 2;
            c.Cars = unit ? 2 + rng.Range(0, 3) : 3 + rng.Range(0, 5);
            c.SeatsPerCar = 44 + rng.Range(0, 7) * 8;
        }

        private static string Describe(TrainClass c, Region r)
        {
            string land = Landscape(r);
            string where = r.Id == 0 ? "the home lines" : r.Name;
            switch (c.Generation * 10 + c.Family)
            {
                case 0: return $"A {c.WheelArrangement} express engine with tall driving wheels and a long tender, built for the main lines of {where}.";
                case 1: return $"A {c.WheelArrangement} tank engine that carries its own coal and water: at home on short runs through {land}.";
                case 2: return $"A {c.WheelArrangement} heavy engine for steep grades, slow and patient, made for {land}.";
                case 10: return $"A hood-unit diesel with the cab set back, as happy with mail vans as with passengers in {land}.";
                case 11: return $"A blunt-nosed express diesel. The first trains of {where} that did not need water every hour.";
                case 12: return $"A diesel railcar with seats right up to the driver's window, for the quiet branch lines of {land}.";
                case 20: return $"A square box-cab electric with a pantograph at each end, drawing power from the wire over {land}.";
                case 21: return $"An articulated electric with long hoods either side of the cab, built to haul heavy trains over {land}.";
                case 22: return $"An electric multiple unit: no locomotive at all, motors under every car, quick off the mark between towns.";
                case 30: return $"A streamliner with a rounded nose and skirted wheels, the pride of {where}.";
                case 31: return $"A wedge-nosed express that cuts through crosswinds on the open stretches of {land}.";
                case 32: return $"A long, low nose shaped against the air pressure of tunnels, built for {where}'s fastest services.";
                case 40: return $"A needle-nosed maglev floating a hand's width above its guideway across {land}.";
                case 41: return $"A capsule maglev with a wide panoramic window, quiet enough to hear the rain on the roof.";
                default: return $"A blade-nosed maglev, the fastest thing {where} has ever built.";
            }
        }

        private static string Landscape(Region r)
        {
            switch (r.Terrain?.Name)
            {
                case "Archipelago": return "the islands";
                case "Highlands": return "the high passes";
                case "Drylands": return "the dry plains";
                case "Fjordland": return "the fjords";
                case "Great Plains": return "the great plains";
                case "Rain Coast": return "the rain-soaked coast";
                case "Lake Country": return "the lake country";
                case "Frozen North": return "the frozen north";
                case "Ash Isles": return "the volcanic isles";
                case "Shires": return "the shires";
                default: return r.Id == 0 ? "the home country" : "the country";
            }
        }

        private static string Initials(string railway)
        {
            var sb = new System.Text.StringBuilder();
            foreach (string word in railway.Split(' ', '&'))
                if (word.Length > 0 && char.IsUpper(word[0])) sb.Append(word[0]);
            return sb.Length >= 2 ? sb.ToString() : railway.Substring(0, Math.Min(3, railway.Length)).ToUpperInvariant();
        }

        private static void Shuffle(List<string> list, Rng rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public static int Mix(int a, int b, float t)
        {
            int Ch(int v, int shift) => (v >> shift) & 0xFF;
            int L(int shift) => (int)Math.Round(Ch(a, shift) + (Ch(b, shift) - Ch(a, shift)) * t);
            return (L(16) << 16) | (L(8) << 8) | L(0);
        }
    }
}
