using TransitEmpire.Simulation;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Lightweight service registry for the presentation layer. Systems are created once by
    /// <see cref="GameBootstrap"/> and registered here, which keeps references explicit without a
    /// heavyweight dependency-injection framework.
    /// </summary>
    public static class Game
    {
        public static GameData Data { get; internal set; }
        public static GameSession Session { get; internal set; }
        public static GameSimulation Sim => Session != null ? Session.Simulation : null;
        public static CameraController Camera { get; internal set; }
        public static WorldMapView Map { get; internal set; }
        public static StationSceneView StationScene { get; internal set; }
        public static ViewDirector Views { get; internal set; }
        public static UiRoot Ui { get; internal set; }
        public static AudioManager Audio { get; internal set; }
        public static SpriteFactory Sprites { get; internal set; }
        public static InputRouter Input { get; internal set; }
        public static SettingsData Settings { get; internal set; }
    }
}
