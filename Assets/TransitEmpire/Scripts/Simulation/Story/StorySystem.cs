using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Tracks which chapters of the story have been told and which one is due next. The presentation
    /// layer asks for <see cref="NextDue"/> when it has a quiet moment, plays the chapter and then
    /// calls <see cref="MarkTold"/>. Chapters are told in the order of the story file.
    /// </summary>
    public sealed class StorySystem
    {
        private readonly StoryDefinition _story;
        private readonly HashSet<string> _told = new HashSet<string>();

        public StorySystem(GameData data)
        {
            _story = data.Story ?? new StoryDefinition();
        }

        public string Title => _story.title;
        public IReadOnlyList<StoryChapter> Chapters => _story.chapters;
        public IReadOnlyList<StoryCastMember> Cast => _story.cast;
        public bool IsTold(string id) => id != null && _told.Contains(id);
        public int ToldCount => _told.Count;

        /// <summary>Chapters unlocked silently when an older save first met the story (shown in the journal).</summary>
        public int CaughtUp { get; private set; }

        /// <summary>The first untold chapter (in story order) whose trigger is met, or null.</summary>
        public StoryChapter NextDue(GameSimulation sim)
        {
            foreach (StoryChapter c in _story.chapters)
                if (!_told.Contains(c.id) && TriggerMet(c, sim)) return c;
            return null;
        }

        public static bool TriggerMet(StoryChapter c, GameSimulation sim)
        {
            switch (c.trigger)
            {
                case "start": return true;
                case "stations": return sim.Network.Stations.Count >= c.value;
                case "continents": return sim.Exploration.UnlockedCount >= c.value;
                case "regions": return sim.Exploration.UnlockedRegionCount >= c.value;
                case "research": return sim.Research.IsDone(c.key);
                case "earned": return sim.TotalEarned >= c.value;
                case "upgrades": return sim.UpgradesBought >= c.value;
                case "lines": return sim.LinesBuilt >= c.value;
                case "wonders": return sim.Works.WondersBuilt >= c.value;
                default: return false;
            }
        }

        /// <summary>What it takes to reach a chapter, for the journal's "next chapter" line.</summary>
        public static string Hint(StoryChapter c, GameData data)
        {
            int v = (int)Math.Round(c.value);
            switch (c.trigger)
            {
                case "start": return "Begin the railway";
                case "stations": return $"Grow the railway to {v} stations";
                case "continents": return v <= 2 ? "Send an expedition to a second continent" : $"Open {v} continents";
                case "regions": return v <= 2 ? "Cross the border into a foreign country" : $"Open {v - 1} foreign countries";
                case "research":
                    ResearchDefinition r = data.ResearchNode(c.key);
                    return r != null ? $"Complete the research \u201C{r.name}\u201D" : "Complete more research";
                case "earned": return $"Earn {NumberFormat.Money(c.value)} in total";
                case "upgrades": return $"Buy {v} upgrades";
                case "lines": return v <= 1 ? "Build a line of your own" : $"Build {v} lines of your own";
                case "wonders": return v <= 1 ? "Raise a national wonder" : $"Raise {v} national wonders";
                default: return "Keep building";
            }
        }

        /// <summary>Marks a chapter told and returns the gift that comes with it (already paid).</summary>
        public double MarkTold(StoryChapter c, GameSimulation sim)
        {
            if (c == null || !_told.Add(c.id)) return 0;
            if (c.rewardMinutesOfIncome <= 0) return 0;
            double gift = Pricing.RoundNicely(Math.Max(sim.Income.PerSecond * 60.0 * c.rewardMinutesOfIncome, 500.0 * c.rewardMinutesOfIncome));
            sim.GrantMoney(gift);
            return gift;
        }

        public List<string> Save() => new List<string>(_told);

        /// <summary>
        /// Restores told chapters. A save from before the story existed (null) is caught up: every
        /// chapter it has already earned except the prologue goes straight to the journal, so the
        /// player sees the opening and then continues from where the railway stands.
        /// </summary>
        public void Load(List<string> told, GameSimulation sim)
        {
            _told.Clear();
            CaughtUp = 0;
            if (told != null)
            {
                foreach (string id in told) if (!string.IsNullOrEmpty(id)) _told.Add(id);
                return;
            }
            foreach (StoryChapter c in _story.chapters)
            {
                if (c.trigger == "start" || !TriggerMet(c, sim)) continue;
                _told.Add(c.id);
                CaughtUp++;
            }
        }
    }
}
