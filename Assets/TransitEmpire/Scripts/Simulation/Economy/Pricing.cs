using System;

namespace TransitEmpire.Simulation
{
    /// <summary>Configurable formulas for ticket prices, exploration and upgrade costs.</summary>
    public static class Pricing
    {
        /// <summary>Base ticket price before passenger type and modifiers: base + perKm · km^exp.</summary>
        public static double BaseFare(EconomyConfig cfg, float tripKm)
        {
            return cfg.fareBase + cfg.farePerKm * Math.Pow(Math.Max(0f, tripKm), cfg.fareDistanceExponent);
        }

        /// <summary>
        /// Cost to discover city number <paramref name="cityNumber"/> (2 = first discovery).
        /// cost(n) = base · Π g(i) for i in [0, n-2), with g decaying from initialGrowth towards
        /// minimumGrowth: early cities ramp up fast (5k, 15k, 40k, ~90k), late game grows steadily.
        /// </summary>
        public static double ExplorationCost(ExplorationConfig cfg, int cityNumber)
        {
            int k = Math.Max(0, cityNumber - 2);
            double cost = cfg.baseCost;
            for (int i = 0; i < k; i++)
            {
                double g = cfg.minimumGrowth + (cfg.initialGrowth - cfg.minimumGrowth) * Math.Exp(-i / Math.Max(0.01, cfg.growthDecay));
                // Far into the atlas the curve flattens, or the outer countries could never be afforded.
                if (cfg.lateFrom > 0 && i + 2 >= cfg.lateFrom) g = Math.Min(g, cfg.lateGrowth);
                cost *= g;
            }
            return RoundNicely(cost);
        }

        public static double UpgradeCost(UpgradeDefinition def, int currentLevel, float themeMultiplier)
        {
            return RoundNicely(def.baseCost * Math.Pow(def.costGrowth, currentLevel) * themeMultiplier);
        }

        /// <summary>Rounds to 2–3 significant digits so prices read like prices (€15,000 not €14,873).</summary>
        public static double RoundNicely(double value)
        {
            if (value < 100) return Math.Round(value);
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)) - 1);
            return Math.Round(value / magnitude) * magnitude;
        }
    }
}
