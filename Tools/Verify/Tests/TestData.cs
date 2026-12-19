using System.IO;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    public static class TestData
    {
        private static GameData _cached;

        /// <summary>Loads the real JSON files shipped in Resources/Data.</summary>
        public static GameData Load()
        {
            if (_cached != null) return _cached;
            string dir = Path.Combine(Program.RepoRoot, "Assets", "TransitEmpire", "Resources", "Data");
            _cached = GameData.FromText(
                File.ReadAllText(Path.Combine(dir, "balance.json")),
                File.ReadAllText(Path.Combine(dir, "themes.json")),
                File.ReadAllText(Path.Combine(dir, "events.json")),
                File.ReadAllText(Path.Combine(dir, "upgrades.json")),
                File.ReadAllText(Path.Combine(dir, "city_names.txt")),
                File.ReadAllText(Path.Combine(dir, "research.json")),
                File.ReadAllText(Path.Combine(dir, "achievements.json")),
                File.ReadAllText(Path.Combine(dir, "decisions.json")),
                File.ReadAllText(Path.Combine(dir, "country_works.json")),
                File.ReadAllText(Path.Combine(dir, "story.json")));
            return _cached;
        }
    }
}
