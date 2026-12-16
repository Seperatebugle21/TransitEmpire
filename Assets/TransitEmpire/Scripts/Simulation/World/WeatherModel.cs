using System;

namespace TransitEmpire.Simulation
{
    /// <summary>Local weather at one place and time; every value is 0..1.</summary>
    public struct WeatherSample
    {
        public float Cloud;
        public float Rain;
        public float Snow;
        public float Fog;

        public float Precipitation => Math.Max(Rain, Snow);
    }

    /// <summary>
    /// Deterministic, drifting weather. Fronts are large noise fields that move east with game
    /// time; whether they bring rain or snow depends on the local climate, and morning fog pools
    /// in humid places. Being a pure function of (seed, place, time), it needs no saving and is
    /// identical on every device.
    /// </summary>
    public sealed class WeatherModel
    {
        private readonly WorldMap _world;
        private readonly Noise _fronts, _detail;

        public WeatherModel(WorldMap world)
        {
            _world = world;
            _fronts = new Noise(MathUtil.Hash(world.Seed, 0x3EA7));
            _detail = new Noise(MathUtil.Hash(world.Seed, 0x3EA8));
        }

        /// <param name="hours">Continuous game time in hours ((day - 1) * 24 + hour).</param>
        public WeatherSample Sample(Vec2 p, float hours, float hourOfDay)
        {
            float drift = hours * 38f; // fronts travel ~38 km per game hour
            float front = _fronts.Fbm((p.x - drift) / 1400f, p.y / 1400f + hours * 0.004f, 3) * 0.5f + 0.5f;
            float detail = _detail.Fbm((p.x - drift * 1.3f) / 380f, p.y / 380f, 2) * 0.5f + 0.5f;
            float moisture = _world.InBounds(p) ? _world.SampleMoisture(p) : 0.6f;
            float temperature = _world.InBounds(p) ? _world.SampleTemperature(p) : 0.5f;

            var w = new WeatherSample();
            float wetness = front * 0.75f + detail * 0.25f + (moisture - 0.5f) * 0.35f;
            w.Cloud = MathUtil.SmoothStep(0.42f, 0.7f, wetness);
            float precip = MathUtil.SmoothStep(0.58f, 0.8f, wetness);
            float cold = MathUtil.SmoothStep(0.32f, 0.18f, temperature);
            w.Snow = precip * cold;
            w.Rain = precip * (1f - cold);

            // Fog: humid air at dawn, thinning by mid-morning.
            float dawn = MathUtil.SmoothStep(3.5f, 5.5f, hourOfDay) * MathUtil.SmoothStep(10f, 7f, hourOfDay);
            w.Fog = MathUtil.Clamp01(dawn * MathUtil.SmoothStep(0.45f, 0.8f, moisture + detail * 0.25f) + precip * 0.25f);
            return w;
        }

        public WeatherSample Sample(Vec2 p, GameClock clock) => Sample(p, (clock.Day - 1) * 24f + clock.Hour, clock.Hour);
    }
}
