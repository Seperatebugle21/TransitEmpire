namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Single entry point for "what is the current value of stat X at station Y": combines
    /// upgrade effects and active events. Theme effects are applied by the systems that own the
    /// stat because they are expressed as dedicated theme fields.
    /// </summary>
    public sealed class Modifiers
    {
        private readonly UpgradeSystem _upgrades;
        private readonly EventSystem _events;

        public Modifiers(UpgradeSystem upgrades, EventSystem events)
        {
            _upgrades = upgrades;
            _events = events;
        }

        public float Evaluate(string stat, Station station, float baseValue)
        {
            float mult = 1f, add = 0f;
            _upgrades.Accumulate(stat, station, ref mult, ref add);
            _events.Accumulate(stat, station, ref mult, ref add);
            return baseValue * mult + add;
        }

        /// <summary>Same as Evaluate but excluding events (for "permanent" upgrade previews).</summary>
        public float EvaluateUpgradesOnly(string stat, Station station, float baseValue)
        {
            float mult = 1f, add = 0f;
            _upgrades.Accumulate(stat, station, ref mult, ref add);
            return baseValue * mult + add;
        }

        public float EventMultiplier(string stat, Station station)
        {
            float mult = 1f, add = 0f;
            _events.Accumulate(stat, station, ref mult, ref add);
            return mult;
        }
    }
}
