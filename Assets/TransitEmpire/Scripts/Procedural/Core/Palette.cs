namespace TransitEmpire.Procedural
{
    /// <summary>
    /// "Dusk Atlas" — the art direction's single source of colour truth. A melancholic, muted,
    /// cold palette: abyssal oceans, desaturated slate and moss lands, pale luminous highlights,
    /// with warm lantern-amber reserved for money, VIPs and the most important actions.
    /// The UI layer reads the same values, so the world and interface always match.
    /// </summary>
    public static class Palette
    {
        // Ocean, from the abyss up to the shallows.
        public static readonly Rgba Abyss = Rgba.Hex("#05090F");
        public static readonly Rgba DeepOcean = Rgba.Hex("#0A1520");
        public static readonly Rgba Ocean = Rgba.Hex("#10202E");
        public static readonly Rgba Shallows = Rgba.Hex("#1B3445");
        public static readonly Rgba CoastGlow = Rgba.Hex("#9CC4D4");

        // Land biomes: desaturated, a little blue in the shadows.
        public static readonly Rgba Grassland = Rgba.Hex("#4C5A50");
        public static readonly Rgba Meadow = Rgba.Hex("#56655A");
        public static readonly Rgba Forest = Rgba.Hex("#2E3D3B");
        public static readonly Rgba Rainforest = Rgba.Hex("#26383A");
        public static readonly Rgba Taiga = Rgba.Hex("#2F3B40");
        public static readonly Rgba Savanna = Rgba.Hex("#6A6650");
        public static readonly Rgba Desert = Rgba.Hex("#76705F");
        public static readonly Rgba Steppe = Rgba.Hex("#5E625A");
        public static readonly Rgba Tundra = Rgba.Hex("#626D73");
        public static readonly Rgba Snow = Rgba.Hex("#AEBBC4");
        public static readonly Rgba Rock = Rgba.Hex("#474C55");
        public static readonly Rgba Marsh = Rgba.Hex("#3A4744");
        public static readonly Rgba Beach = Rgba.Hex("#6F6C62");
        public static readonly Rgba River = Rgba.Hex("#6E97A8");

        // Light and ink.
        public static readonly Rgba Moonlight = Rgba.Hex("#D6E7EF");
        public static readonly Rgba PaleInk = Rgba.Hex("#A9BFCA");
        public static readonly Rgba Ink = Rgba.Hex("#0B1118");
        public static readonly Rgba Mist = Rgba.Hex("#1A2733");
        public static readonly Rgba FogDeep = Rgba.Hex("#070C12");
        public static readonly Rgba Lantern = Rgba.Hex("#E3B66C");
        public static readonly Rgba LanternDeep = Rgba.Hex("#B9843F");
        public static readonly Rgba Ember = Rgba.Hex("#C9735E");

        // Interface.
        public static readonly Rgba Panel = Rgba.Hex("#0C141CE6");
        public static readonly Rgba PanelRaised = Rgba.Hex("#14202BF0");
        public static readonly Rgba Hairline = Rgba.Hex("#A9BFCA40");
        public static readonly Rgba TextPrimary = Rgba.Hex("#DCE6EB");
        public static readonly Rgba TextSecondary = Rgba.Hex("#8496A2");
        public static readonly Rgba TextMuted = Rgba.Hex("#55656F");
        public static readonly Rgba Positive = Rgba.Hex("#8FBFA2");
        public static readonly Rgba Negative = Rgba.Hex("#C67A70");

        public static Rgba ForBiome(Simulation.Biome b)
        {
            switch (b)
            {
                case Simulation.Biome.DeepOcean: return DeepOcean;
                case Simulation.Biome.Ocean: return Ocean;
                case Simulation.Biome.Shallows: return Shallows;
                case Simulation.Biome.Beach: return Beach;
                case Simulation.Biome.Grassland: return Grassland;
                case Simulation.Biome.Meadow: return Meadow;
                case Simulation.Biome.Forest: return Forest;
                case Simulation.Biome.Rainforest: return Rainforest;
                case Simulation.Biome.Savanna: return Savanna;
                case Simulation.Biome.Desert: return Desert;
                case Simulation.Biome.Steppe: return Steppe;
                case Simulation.Biome.Taiga: return Taiga;
                case Simulation.Biome.Tundra: return Tundra;
                case Simulation.Biome.Snow: return Snow;
                case Simulation.Biome.Rock: return Rock;
                case Simulation.Biome.Marsh: return Marsh;
                default: return Grassland;
            }
        }
    }
}
