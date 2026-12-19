using System.Collections.Generic;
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
            int hidden = 0;
            Section("Fleet · every train");
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
            {
                if (def.ParsedScope != UpgradeScope.Fleet) continue;
                if (!sim.CountryRequirementMet(def)) { hidden++; continue; }
                UpgradeRow.Create(Content, def, -1);
            }
            Section("Network · every line");
            foreach (UpgradeDefinition def in sim.Data.Upgrades)
            {
                if (def.ParsedScope != UpgradeScope.Network) continue;
                if (!sim.CountryRequirementMet(def)) { hidden++; continue; }
                UpgradeRow.Create(Content, def, -1);
            }
            if (hidden > 0) Teaser("The company's grandest plans need countries beyond the mist.");

            // National works: newest country first, home last. Countries not reached stay hidden.
            var open = new List<int>(sim.Exploration.UnlockedRegions);
            open.Sort((a, b) => b.CompareTo(a));
            foreach (int id in open)
            {
                Region r = sim.World.Regions[id];
                bool any = false;
                foreach (CountryWork w in sim.Works.OfRegion(id)) { any = true; break; }
                if (!any) continue;
                string landscape = r.Terrain != null ? r.Terrain.Name : (id == 0 ? "Home" : "Old country");
                Section(id == 0 ? $"{r.Name} · home works" : $"{r.Name} · {landscape} · fares ×{r.Wealth.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}");
                foreach (CountryWork w in sim.Works.OfRegion(id)) UpgradeRow.CreateWork(Content, w);
            }
            if (sim.Exploration.UnlockedRegionCount < sim.World.Regions.Count)
                Teaser("Every country beyond the mist has works of its own: its people, its landscape, a wonder.");
        }
    }
}
