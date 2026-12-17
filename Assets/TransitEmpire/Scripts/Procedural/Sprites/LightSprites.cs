using System;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Light and life: soft light shapes (headlight cones, lamp pools, shafts, glints) meant
    /// for additive blending, plus small moving things (ferries, birds, rain, snow, steam).
    /// White light shapes are tinted at runtime.
    /// </summary>
    public static class LightSprites
    {
        private static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }

        /// <summary>A forward light cone with its apex at the left-centre, pointing right.</summary>
        public static Image HeadlightCone(int width = 256, int height = 128)
        {
            var img = new Image(width, height);
            float cy = height * 0.5f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;                 // 0 at the lamp, 1 at the far end
                float v = Math.Abs(y + 0.5f - cy) / cy;       // 0 on the axis, 1 at the edge
                float spread = 0.12f + u * 0.88f;             // cone widens with distance
                float angular = Smooth(1f - v / spread);
                float falloff = (1f - Smooth(u)) * Smooth(u * 12f);
                float a = angular * falloff;
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a * a * 0.9f);
            }
            return img;
        }

        /// <summary>A pool of lamplight: flat bright centre, long soft edge.</summary>
        public static Image LightPool(int size = 128)
        {
            var img = new Image(size, size);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - c) / c, dy = (y + 0.5f - c) / c;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                float a = (float)Math.Pow(Math.Max(0f, 1f - d), 2.2f);
                img.Pixels[y * size + x] = new Rgba(1f, 1f, 1f, a);
            }
            return img;
        }

        /// <summary>A vertical shaft of light, brightest at the top, fading down and to the sides.</summary>
        public static Image LightShaft(int width = 128, int height = 512)
        {
            var img = new Image(width, height);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width - 0.5f;
                float v = (y + 0.5f) / height;                // 0 bottom, 1 top
                float across = (float)Math.Exp(-u * u * 18f);
                float along = Smooth(v) * Smooth((1f - v) * 6f + 0.3f);
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, across * along);
            }
            return img;
        }

        /// <summary>Top-down ferry (bow to the right) with a pale wake and warm cabin lights.</summary>
        public static Image Ferry(int length = 96, int width = 40)
        {
            var img = new Image(length, width);
            var p = new Painter(img);
            float cy = width * 0.5f, hw = width * 0.26f;
            p.Polygon(new[] { new Vec2(4, cy - hw * 0.6f), new Vec2(length * 0.18f, cy), new Vec2(4, cy + hw * 0.6f) }, Palette.PaleInk.WithAlpha(0.35f), 2f);
            p.Polygon(new[]
            {
                new Vec2(length * 0.14f, cy - hw), new Vec2(length * 0.72f, cy - hw), new Vec2(length - 4, cy),
                new Vec2(length * 0.72f, cy + hw), new Vec2(length * 0.14f, cy + hw),
            }, Rgba.Hex("#0E161E"));
            p.RoundedRect(length * 0.3f, cy - hw * 0.55f, length * 0.6f, cy + hw * 0.55f, 3f, Rgba.Hex("#1B2833"));
            for (int i = 0; i < 4; i++) p.Circle(length * (0.34f + i * 0.07f), cy, 1.6f, Palette.Lantern.WithAlpha(0.9f));
            p.Glow(length - 6, cy, 10f, Palette.Lantern, 0.7f);
            return img;
        }

        /// <summary>A small bird silhouette; frame 0 wings up, frame 1 wings down.</summary>
        public static Image Bird(int size, int frame)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f, w = size * 0.42f, lift = frame == 0 ? size * 0.22f : -size * 0.08f;
            Rgba ink = Rgba.Hex("#0B1118").WithAlpha(0.9f);
            p.Line(c - w, c + lift, c, c, size * 0.07f, ink);
            p.Line(c, c, c + w, c + lift, size * 0.07f, ink);
            p.Circle(c, c - size * 0.02f, size * 0.05f, ink);
            return img;
        }

        /// <summary>A falling rain streak (vertical, soft ends).</summary>
        public static Image RainStreak(int width = 4, int height = 48)
        {
            var img = new Image(width, height);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float v = (y + 0.5f) / height, u = Math.Abs((x + 0.5f) / width - 0.5f) * 2f;
                float a = Smooth(v * 3f) * Smooth((1f - v) * 1.5f) * (1f - u);
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a);
            }
            return img;
        }

        /// <summary>A soft snowflake or light speck.</summary>
        public static Image Flake(int size = 16)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            p.Glow(size * 0.5f, size * 0.5f, size * 0.5f, Rgba.White, 0.8f);
            p.Circle(size * 0.5f, size * 0.5f, size * 0.16f, Rgba.White);
            return img;
        }

        /// <summary>A billowy puff of steam or exhaust (white, tint at runtime).</summary>
        public static Image Puff(int size, int seed)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            var rng = new Rng(seed);
            float c = size * 0.5f;
            for (int i = 0; i < 7; i++)
            {
                float a = rng.Range(0f, 6.283f), r = rng.Range(0f, size * 0.18f);
                p.Glow(c + (float)Math.Cos(a) * r, c + (float)Math.Sin(a) * r, size * rng.Range(0.22f, 0.32f), Rgba.White, 0.55f);
            }
            return img;
        }

        /// <summary>A four-pointed twinkle for stars and specular glints.</summary>
        public static Image Twinkle(int size = 32)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Glow(c, c, c * 0.6f, Rgba.White, 0.8f);
            p.Line(c, 2, c, size - 2, 1.2f, Rgba.White.WithAlpha(0.6f), 2f);
            p.Line(2, c, size - 2, c, 1.2f, Rgba.White.WithAlpha(0.6f), 2f);
            p.Circle(c, c, 1.8f, Rgba.White);
            return img;
        }

        /// <summary>
        /// A town seen from above at night: a cluster of warm points thickest at the centre,
        /// with a few strung out along roads, over a faint glow (white; tint at runtime).
        /// </summary>
        public static Image CityLights(int size, int seed)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            var rng = new Rng(seed);
            float c = size * 0.5f;
            p.Glow(c, c, size * 0.42f, Rgba.White, 0.35f);
            for (int i = 0; i < 70; i++)
            {
                float r = (float)Math.Pow(rng.Range(0f, 1f), 1.8f) * size * 0.4f, a = rng.Range(0f, 6.283f);
                p.Circle(c + (float)Math.Cos(a) * r, c + (float)Math.Sin(a) * r, rng.Range(0.7f, 1.6f), Rgba.White.WithAlpha(rng.Range(0.5f, 1f)));
            }
            for (int road = 0; road < 3; road++)
            {
                float a = rng.Range(0f, 6.283f);
                for (int k = 0; k < 9; k++)
                {
                    float r = size * (0.12f + k * 0.04f);
                    p.Circle(c + (float)Math.Cos(a) * r, c + (float)Math.Sin(a) * r, 0.9f, Rgba.White.WithAlpha(0.7f));
                }
            }
            return img;
        }

        /// <summary>Alpha mask of open water (fades out near coasts) for the water-glint shader.</summary>
        public static Image SeaMask(WorldMap map, int width)
        {
            int height = Math.Max(1, (int)(width * map.Height / map.Width));
            var img = new Image(width, height);
            float kmPerPx = map.Width / width;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var p = new Vec2((x + 0.5f) * kmPerPx, (y + 0.5f) * kmPerPx);
                float depth = map.SeaLevel - map.SampleElevation(p);
                float a = Smooth(depth / 0.12f);
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a);
            }
            return img;
        }
    }
}
