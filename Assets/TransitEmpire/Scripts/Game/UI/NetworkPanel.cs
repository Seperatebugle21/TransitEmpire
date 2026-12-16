using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>Company-wide upgrades: the fleet (every train) and the network (every line).</summary>
    public sealed class NetworkPanel : SidePanel
    {
        public static NetworkPanel Create(Transform host)
        {
            NetworkPanel p = host.gameObject.AddComponent<NetworkPanel>();
            p.BuildShell("Company", "wrench");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            GameSimulation sim = Game.Sim;
            Subtitle.text = $"{sim.Network.Stations.Count} stations  ·  {sim.Network.Routes.Count} lines  ·  {sim.Trains.Trains.Count} trains";
            Section("Fleet · every train");
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (def.ParsedScope == UpgradeScope.Fleet) UpgradeRow.Create(Content, def, -1);
            Section("Network · every line");
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
                if (def.ParsedScope == UpgradeScope.Network) UpgradeRow.Create(Content, def, -1);
        }
    }
}
