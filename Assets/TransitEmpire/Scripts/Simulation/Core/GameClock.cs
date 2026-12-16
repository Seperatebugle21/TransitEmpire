using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>In-game time of day, driving demand curves and the visual day/night cycle.</summary>
    public sealed class GameClock
    {
        private readonly TimeConfig _cfg;

        /// <summary>Normalised time of day in [0, 1): 0 = midnight, 0.5 = noon.</summary>
        public float TimeOfDay { get; private set; }
        public int Day { get; private set; } = 1;

        public GameClock(TimeConfig cfg)
        {
            _cfg = cfg;
            TimeOfDay = cfg.startHour / 24f;
        }

        public float Hour => TimeOfDay * 24f;

        public void Restore(float timeOfDay, int day)
        {
            TimeOfDay = timeOfDay - (float)Math.Floor(timeOfDay);
            Day = Math.Max(1, day);
        }

        public void Advance(float dt)
        {
            TimeOfDay += dt / Math.Max(1f, _cfg.dayLengthSeconds);
            while (TimeOfDay >= 1f)
            {
                TimeOfDay -= 1f;
                Day++;
            }
        }

        /// <summary>Demand multiplier for the current hour, linearly interpolated.</summary>
        public float DemandMultiplier
        {
            get
            {
                List<float> curve = _cfg.hourlyDemand;
                if (curve == null || curve.Count == 0) return 1f;
                float h = Hour / 24f * curve.Count;
                int i0 = (int)h % curve.Count;
                int i1 = (i0 + 1) % curve.Count;
                return MathUtil.Lerp(curve[i0], curve[i1], h - (float)Math.Floor(h));
            }
        }

        /// <summary>0 at midnight, 1 at noon; smooth curve for lighting.</summary>
        public float Daylight
        {
            get
            {
                float d = MathUtil.Cos((TimeOfDay - 0.5f) * MathUtil.Tau) * 0.5f + 0.5f;
                return MathUtil.SmoothStep(0.15f, 0.85f, d);
            }
        }

        public string Label
        {
            get
            {
                int minutes = (int)(TimeOfDay * 24f * 60f);
                return $"{minutes / 60:00}:{minutes % 60 / 10 * 10:00}";
            }
        }
    }
}
