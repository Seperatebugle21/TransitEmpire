using System;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>Small reusable textures for the atmosphere layers: mist, clouds, motes, backdrop, vignette.</summary>
    public static class AtmosphereTextures
    {
        /// <summary>Seamlessly tileable white mist (detail in alpha). Used by the fog shader and drifting mist layers.</summary>
        public static Image MistTile(int size, int seed)
        {
            var noise = new Noise(seed);
            var img = new Image(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Sample on a torus so the texture wraps perfectly in both directions.
                    float u = x / (float)size * MathUtil.Tau, v = y / (float)size * MathUtil.Tau;
                    float n = TorusFbm(noise, u, v, 1.4f, 5);
                    float a = MathUtil.Clamp01(n * 0.5f + 0.5f);
                    img.Pixels[y * size + x] = new Rgba(1f, 1f, 1f, a);
                }
            }
            return img;
        }

        /// <summary>A horizontally tileable mist band whose alpha fades to exactly zero at the top
        /// and bottom rows, so a stretched band never shows a hard horizontal edge.</summary>
        public static Image MistBand(int width, int height, int seed)
        {
            var noise = new Noise(seed);
            var img = new Image(width, height);
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                // Soft bell: zero at both edges, densest slightly below the middle.
                float bell = MathUtil.SmoothStep(0f, 0.45f, v) * MathUtil.SmoothStep(1f, 0.6f, v);
                if (y == 0 || y == height - 1) bell = 0f;
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width * MathUtil.Tau;
                    float n = TorusFbm(noise, u, v * 2.2f, 1.4f, 5);
                    float a = MathUtil.Clamp01(n * 0.5f + 0.5f) * bell;
                    img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a);
                }
            }
            return img;
        }

        private static float TorusFbm(Noise noise, float u, float v, float radius, int octaves)
        {
            // Map the 2D torus into 2D noise space via two circles offset on separate axes.
            float sum = 0f, amp = 1f, norm = 0f, r = radius;
            for (int o = 0; o < octaves; o++)
            {
                float a = noise.Sample(MathUtil.Cos(u) * r + 31f * o, MathUtil.Sin(u) * r + MathUtil.Cos(v) * r * 0.5f);
                float b = noise.Sample(MathUtil.Sin(v) * r - 17f * o, MathUtil.Cos(v) * r + MathUtil.Sin(u) * r * 0.5f);
                sum += (a + b) * 0.5f * amp;
                norm += amp;
                amp *= 0.5f;
                r *= 2f;
            }
            return sum / norm * 1.6f;
        }

        /// <summary>A soft, wind-torn cloud bank (white, alpha only).</summary>
        public static Image Cloud(int width, int height, int seed)
        {
            var noise = new Noise(seed);
            var img = new Image(width, height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float)width - 0.5f) * 2f, ny = (y / (float)height - 0.5f) * 2f;
                    float falloff = 1f - MathUtil.Clamp01(nx * nx * 0.9f + ny * ny * 1.4f);
                    float n = noise.Fbm(x / 90f, y / 60f, 5) * 0.5f + 0.5f;
                    float a = MathUtil.SmoothStep(0.42f, 0.8f, n * falloff * 1.35f);
                    img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a * 0.9f);
                }
            }
            Blur.Gaussian(img, 3f);
            return img;
        }

        /// <summary>A glowing mote of dust or a drifting spore.</summary>
        public static Image Mote(int size)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Glow(c, c, c, Palette.Moonlight, 0.9f);
            p.Circle(c, c, size * 0.07f, Palette.Moonlight);
            return img;
        }

        /// <summary>Radial soft glow (white), used for station halos, lamps and highlights.</summary>
        public static Image SoftGlow(int size)
        {
            var img = new Image(size, size);
            new Painter(img).Glow(size * 0.5f, size * 0.5f, size * 0.5f, Rgba.White, 1f);
            return img;
        }

        /// <summary>The abyss that surrounds the world, seen far below the map.</summary>
        public static Image Backdrop(int size, int seed)
        {
            var noise = new Noise(seed);
            var img = new Image(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = noise.Fbm(x / 70f, y / 70f, 4);
                    Rgba c = Rgba.Lerp(Palette.Abyss, Palette.DeepOcean, 0.35f + n * 0.35f);
                    img.Pixels[y * size + x] = c;
                }
            }
            return img;
        }

        /// <summary>Screen vignette: transparent centre, deep ink edges.</summary>
        public static Image Vignette(int size)
        {
            var img = new Image(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f, ny = (y + 0.5f) / size * 2f - 1f;
                    float d = MathUtil.Sqrt(nx * nx + ny * ny) / 1.4142f;
                    float a = MathUtil.SmoothStep(0.45f, 1f, d);
                    img.Pixels[y * size + x] = Palette.Ink.WithAlpha(a * a * 0.95f);
                }
            }
            return img;
        }
    }
}
