namespace TransitEmpire.Game
{
    /// <summary>Sorting orders for every world-map renderer, back to front.</summary>
    public static class MapSorting
    {
        public const int Backdrop = -100;
        public const int Terrain = -60;
        /// <summary>Detail tiles: TerrainDetail + level (0…9), finer levels drawn on top.</summary>
        public const int TerrainDetail = -59;
        public const int RegionLabels = 63;
        public const int Water = -48;
        /// <summary>Boats, their wakes and lighthouse beams on the sea.</summary>
        public const int SeaLife = -47;
        public const int Grain = -45;
        public const int CloudShadows = -40;
        public const int RouteCasing = 10;
        public const int RouteCore = 11;
        public const int RouteGlow = 12;
        public const int Trains = 20;
        public const int StationGlow = 28;
        public const int Selection = 29;
        public const int Stations = 30;
        public const int Labels = 40;
        /// <summary>The beacon over a station holding an opportunity.</summary>
        public const int Opportunity = 45;
        public const int Fog = 60;
        public const int ContinentLabels = 62;
        public const int Clouds = 70;
        public const int Motes = 72;
        public const int Birds = 74;
        public const int Weather = 76;
        public const int NightTint = 80;
        public const int Vignette = 90;
    }
}
