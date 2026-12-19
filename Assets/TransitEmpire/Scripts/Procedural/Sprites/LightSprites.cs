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

        /// <summary>
        /// Multiplies alpha so it reaches exactly zero at every border (margin = fraction of each
        /// side). Light sprites are stretched and blended additively, so any non-zero edge pixel
        /// shows up as a hard rectangular cut.
        /// </summary>
        public static Image FadeEdges(Image img, float margin = 0.12f)
        {
            int w = img.Width, h = img.Height;
            float mx = Math.Max(1f, w * margin), my = Math.Max(1f, h * margin);
            for (int y = 0; y < h; y++)
            {
                float fy = Smooth(Math.Min(y, h - 1 - y) / my);
                for (int x = 0; x < w; x++)
                {
                    float f = fy * Smooth(Math.Min(x, w - 1 - x) / mx);
                    int i = y * w + x;
                    Rgba c = img.Pixels[i];
                    img.Pixels[i] = new Rgba(c.r, c.g, c.b, c.a * f);
                }
            }
            return img;
        }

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
            return FadeEdges(img, 0.06f);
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
            return FadeEdges(img, 0.05f);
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
                // Rises from nothing at the very top (under the lamp) so the shaft never starts with a cut.
                float along = Smooth(v * 1.15f) * Smooth((1f - v) * 7f);
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, across * along);
            }
            return FadeEdges(img, 0.1f);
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

        /// <summary>
        /// A small vessel seen from above, bow to the right: 0 a sailing boat (hull, boom and a
        /// furled-light sail), 1 a coastal steamer with its funnel, 2 a fishing smack with a
        /// wheelhouse aft. Dark hulls with a pale deck edge, as if moonlit.
        /// </summary>
        public static Image Boat(int variant, int length = 64, int width = 24)
        {
            var img = new Image(length, width);
            var p = new Painter(img);
            float cy = width * 0.5f;
            Rgba hull = Rgba.Hex("#121B23"), deck = Rgba.Hex("#2A3540"), edge = Palette.PaleInk.WithAlpha(0.55f);
            float len = variant == 1 ? length - 4f : variant == 2 ? length * 0.7f : length * 0.82f;
            float x0 = (length - len) * 0.5f, x1 = x0 + len, hw = width * (variant == 1 ? 0.3f : 0.26f);
            var outline = new[]
            {
                new Vec2(x0, cy - hw * 0.8f), new Vec2(x0 + len * 0.62f, cy - hw), new Vec2(x1, cy),
                new Vec2(x0 + len * 0.62f, cy + hw), new Vec2(x0, cy + hw * 0.8f),
            };
            p.Polygon(outline, hull);
            // Deck edge catching the light on one side.
            p.Line(x0 + 1f, cy + hw * 0.8f - 0.6f, x0 + len * 0.62f, cy + hw - 0.6f, 1f, edge);
            p.Line(x0 + len * 0.62f, cy + hw - 0.6f, x1 - 1f, cy, 1f, edge);
            switch (variant)
            {
                case 0:
                    p.Circle(x0 + len * 0.55f, cy, 1.6f, deck);
                    p.Line(x0 + len * 0.55f, cy, x0 + len * 0.12f, cy + hw * 1.15f, 1.2f, deck);
                    p.Polygon(new[] { new Vec2(x0 + len * 0.55f, cy), new Vec2(x0 + len * 0.14f, cy + hw * 1.2f), new Vec2(x0 + len * 0.3f, cy + hw * 0.25f) }, Rgba.Hex("#8C99A2").WithAlpha(0.75f));
                    break;
                case 1:
                    p.RoundedRect(x0 + len * 0.22f, cy - hw * 0.55f, x0 + len * 0.66f, cy + hw * 0.55f, 2f, deck);
                    p.Circle(x0 + len * 0.42f, cy, hw * 0.42f, Rgba.Hex("#5B2E28"));
                    p.Circle(x0 + len * 0.42f, cy, hw * 0.24f, Rgba.Hex("#0A0F14"));
                    break;
                default:
                    p.RoundedRect(x0 + len * 0.08f, cy - hw * 0.5f, x0 + len * 0.36f, cy + hw * 0.5f, 1.5f, deck);
                    p.Line(x0 + len * 0.55f, cy, x0 + len * 0.95f, cy + hw * 1.3f, 0.9f, deck.WithAlpha(0.8f));
                    break;
            }
            return img;
        }

        /// <summary>The wake behind a boat: a soft V of churned water fading astern (bow at the right edge).</summary>
        public static Image Wake(int length = 128, int width = 48)
        {
            var img = new Image(length, width);
            for (int y = 0; y < width; y++)
            for (int x = 0; x < length; x++)
            {
                float u = 1f - (x + 0.5f) / length; // 0 at the boat, 1 far astern
                float v = Math.Abs((y + 0.5f) / width - 0.5f) * 2f;
                float arm = u * 0.95f + 0.05f;
                float d = Math.Abs(v - arm);
                float a = Math.Max(0f, 1f - d * 7f) * (1f - u) * 0.8f + Math.Max(0f, 1f - v * 5f) * (1f - u) * (1f - u) * 0.5f;
                img.Pixels[y * length + x] = new Rgba(1f, 1f, 1f, Math.Min(1f, a));
            }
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
            return FadeEdges(img, 0.1f);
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
                p.Glow(c + (float)Math.Cos(a) * r, c + (float)Math.Sin(a) * r, size * rng.Range(0.2f, 0.28f), Rgba.White, 0.55f);
            }
            return FadeEdges(img, 0.15f);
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
            return FadeEdges(img, 0.3f);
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
            return FadeEdges(img, 0.1f);
        }

        /// <summary>Alpha mask of open water (fades out near coasts) for the water-glint shader.</summary>
        public static Image SeaMask(WorldMap map, int width) => SeaMask(map, map.MinX, map.MinY, map.Width, map.Height, width);

        /// <summary>Sea mask for a world rectangle (one country of the atlas).</summary>
        public static Image SeaMask(WorldMap map, float x0, float y0, float widthKm, float heightKm, int width)
        {
            int height = Math.Max(1, (int)(width * heightKm / widthKm));
            var img = new Image(width, height);
            float kmPerPx = widthKm / width;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var p = new Vec2(x0 + (x + 0.5f) * kmPerPx, y0 + (y + 0.5f) * kmPerPx);
                float depth = map.SeaLevel - map.SampleElevation(p);
                float a = Smooth(depth / 0.12f);
                img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a);
            }
            return img;
        }
    }
}
