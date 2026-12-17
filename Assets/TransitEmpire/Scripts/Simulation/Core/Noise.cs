using System;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// Seeded 2D gradient noise (Perlin-style, quintic fade) with fractal and domain-warp helpers.
    /// Deterministic across platforms. Output of <see cref="Sample"/> is roughly in [-1, 1].
    /// </summary>
    public sealed class Noise
    {
        private readonly int[] _perm = new int[512];
        private static readonly float[] GradX = { 1f, -1f, 1f, -1f, 1f, -1f, 0f, 0f, 0.7071f, -0.7071f, 0.7071f, -0.7071f };
        private static readonly float[] GradY = { 0f, 0f, 1f, -1f, 0.7071f, 0.7071f, 1f, -1f, -0.7071f, -0.7071f, 0.7071f, 0.7071f };

        public Noise(int seed)
        {
            var rng = new Rng(seed);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }
            for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private float Grad(int hash, float x, float y)
        {
            int h = hash % 12;
            return GradX[h] * x + GradY[h] * y;
        }

        public float Sample(float x, float y)
        {
            int xi = (int)Math.Floor(x);
            int yi = (int)Math.Floor(y);
            float xf = x - xi;
            float yf = y - yi;
            xi &= 255;
            yi &= 255;

            int aa = _perm[_perm[xi] + yi];
            int ab = _perm[_perm[xi] + yi + 1];
            int ba = _perm[_perm[xi + 1] + yi];
            int bb = _perm[_perm[xi + 1] + yi + 1];

            float u = Fade(xf);
            float v = Fade(yf);

            float x1 = MathUtil.Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = MathUtil.Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return MathUtil.Lerp(x1, x2, v) * 1.414f;
        }

        /// <summary>Fractal Brownian motion, normalised to roughly [-1, 1].</summary>
        public float Fbm(float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Sample(x * freq + i * 17.31f, y * freq - i * 9.77f) * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return sum / norm;
        }

        /// <summary>Ridged multifractal, in [0, 1]; good for mountain ranges.</summary>
        public float Ridged(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - Math.Abs(Sample(x * freq + i * 31.7f, y * freq + i * 11.3f));
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.1f;
            }
            return sum / norm;
        }

        /// <summary>
        /// Ridged noise whose creases are rounded by <paramref name="softness"/> (0 = identical to
        /// <see cref="Ridged"/>). Seen up close, sharp creases read as folds in paper; rounded ones as hills.
        /// </summary>
        public float RidgedSoft(float x, float y, int octaves, float softness)
        {
            if (softness <= 0f) return Ridged(x, y, octaves);
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f, k2 = softness * softness;
            for (int i = 0; i < octaves; i++)
            {
                float s = Sample(x * freq + i * 31.7f, y * freq + i * 11.3f);
                float n = 1f - ((float)Math.Sqrt(s * s + k2) - softness);
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2.1f;
            }
            return sum / norm;
        }
    }
}
