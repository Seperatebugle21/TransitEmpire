using System;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Generates every sprite the game uses (map markers, trains, interface shapes and icons).
    /// The Unity layer converts these images to Textures/Sprites once at start-up and caches them.
    /// Any of them can be replaced by a hand-painted PNG through the override folder
    /// (see Docs/ASSETS.md) without code changes.
    /// </summary>
    public static class SpriteLibrary
    {
        // ------------------------------------------------------------------ map markers

        /// <summary>Station marker: soft halo, dark medallion, theme-coloured ring, pale emblem.</summary>
        public static Image StationMarker(string glyph, Rgba themeColor, int size = 160)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Glow(c, c, size * 0.5f, Palette.Moonlight, 0.28f);
            p.Circle(c, c - size * 0.025f, size * 0.33f, Palette.Ink.WithAlpha(0.6f), size * 0.04f); // drop shadow
            p.Circle(c, c, size * 0.3f, Rgba.Lerp(Palette.Ink, themeColor, 0.12f));
            p.Ring(c, c, size * 0.3f, size * 0.035f, themeColor);
            p.Ring(c, c, size * 0.245f, size * 0.008f, Palette.Moonlight.WithAlpha(0.35f));
            Glyphs.Draw(p, glyph, c, c, size * 0.34f, Palette.Moonlight);
            return img;
        }

        public static Image SelectionRing(int size = 256)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Glow(c, c, size * 0.5f, Palette.Moonlight, 0.25f);
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * MathF.PI * 2f / 12f, a1 = a0 + MathF.PI * 2f / 12f * 0.55f;
                p.Arc(c, c, size * 0.36f, size * 0.022f, a0, a1, Palette.Moonlight);
            }
            return img;
        }

        public static Image PulseRing(int size = 256)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Ring(c, c, size * 0.4f, size * 0.05f, Rgba.White, size * 0.03f);
            return img;
        }

        // ------------------------------------------------------------------ trains (top-down)

        /// <summary>Locomotive seen from above, nose pointing +x, with a lantern headlamp.</summary>
        public static Image Locomotive(int length = 96, int width = 32)
        {
            var img = new Image(length, width);
            var p = new Painter(img);
            float h = width * 0.5f;
            p.RoundedRect(2, h - width * 0.3f, length - 6, h + width * 0.3f, width * 0.3f, Palette.Ink);
            p.RoundedRect(length * 0.55f, h - width * 0.3f, length - 6, h + width * 0.3f, width * 0.3f, Rgba.Hex("#1B2A36"));
            p.RoundedRectOutline(2, h - width * 0.3f, length - 6, h + width * 0.3f, width * 0.3f, 1.6f, Palette.PaleInk);
            p.Line(length * 0.12f, h, length * 0.5f, h, 2f, Palette.PaleInk.WithAlpha(0.6f));
            p.Glow(length - 8, h, width * 0.48f, Palette.Lantern, 0.9f);
            p.Circle(length - 8, h, width * 0.08f, Palette.Lantern);
            return img;
        }

        /// <summary>A passenger carriage seen from above, with a row of warm windows.</summary>
        public static Image CarriageTop(int length = 80, int width = 32)
        {
            var img = new Image(length, width);
            var p = new Painter(img);
            float h = width * 0.5f;
            p.RoundedRect(3, h - width * 0.27f, length - 3, h + width * 0.27f, width * 0.12f, Palette.Ink);
            p.RoundedRectOutline(3, h - width * 0.27f, length - 3, h + width * 0.27f, width * 0.12f, 1.4f, Palette.PaleInk.WithAlpha(0.8f));
            for (int i = 0; i < 5; i++)
            {
                float x = length * 0.16f + i * length * 0.17f;
                p.RoundedRect(x - 3.5f, h - 2.2f, x + 3.5f, h + 2.2f, 1.2f, Palette.Lantern.WithAlpha(0.75f));
            }
            return img;
        }

        /// <summary>Far-zoom train: a small travelling light.</summary>
        public static Image TrainDot(int size = 48)
        {
            var img = new Image(size, size);
            var p = new Painter(img);
            float c = size * 0.5f;
            p.Glow(c, c, c, Palette.Lantern, 0.85f);
            p.Circle(c, c, size * 0.11f, Rgba.Lerp(Palette.Lantern, Rgba.White, 0.4f));
            return img;
        }

        // ------------------------------------------------------------------ interface shapes

        /// <summary>White rounded rectangle for 9-slicing (tinted in the UI). Border = radius.</summary>
        public static Image RoundedFill(int size, float radius)
        {
            var img = new Image(size, size);
            new Painter(img).RoundedRect(0, 0, size, size, radius, Rgba.White);
            return img;
        }

        /// <summary>White hairline outline matching <see cref="RoundedFill"/>.</summary>
        public static Image RoundedOutline(int size, float radius, float thickness)
        {
            var img = new Image(size, size);
            new Painter(img).RoundedRectOutline(0.5f, 0.5f, size - 0.5f, size - 0.5f, radius, thickness, Rgba.White);
            return img;
        }

        /// <summary>Soft drop shadow for panels (9-sliced). Content area starts at <paramref name="margin"/>.</summary>
        public static Image SoftShadow(int size, float radius, int margin)
        {
            var img = new Image(size, size);
            new Painter(img).RoundedRect(margin, margin, size - margin, size - margin, radius, Rgba.Black.WithAlpha(0.85f));
            Blur.Gaussian(img, margin * 0.6f);
            return img;
        }

        /// <summary>Top-lit sheen used over buttons for a subtle lacquered depth.</summary>
        public static Image Sheen(int size, float radius)
        {
            var img = new Image(size, size);
            for (int y = 0; y < size; y++)
            {
                float t = y / (float)(size - 1);
                float a = t > 0.5f ? (t - 0.5f) * 2f * 0.16f : 0f;
                for (int x = 0; x < size; x++) img.Pixels[y * size + x] = new Rgba(1f, 1f, 1f, a);
            }
            // Mask to the rounded shape.
            var mask = RoundedFill(size, radius);
            for (int i = 0; i < img.Pixels.Length; i++) img.Pixels[i].a *= mask.Pixels[i].a;
            return img;
        }

        public static Image Circle(int size)
        {
            var img = new Image(size, size);
            new Painter(img).Circle(size * 0.5f, size * 0.5f, size * 0.5f - 0.5f, Rgba.White);
            return img;
        }

        public static Image RingSprite(int size, float thickness)
        {
            var img = new Image(size, size);
            new Painter(img).Ring(size * 0.5f, size * 0.5f, size * 0.5f - thickness * 0.5f - 0.5f, thickness, Rgba.White);
            return img;
        }

        /// <summary>Vertical alpha gradient (transparent at the bottom → opaque at the top).</summary>
        public static Image GradientVertical(int height)
        {
            var img = new Image(4, height);
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                for (int x = 0; x < 4; x++) img.Pixels[y * 4 + x] = new Rgba(1f, 1f, 1f, t * t * (3f - 2f * t));
            }
            return img;
        }

        /// <summary>Horizontal hairline that fades out at both ends.</summary>
        public static Image LineFade(int width)
        {
            var img = new Image(width, 4);
            for (int x = 0; x < width; x++)
            {
                float t = x / (float)(width - 1);
                float a = MathF.Sin(t * MathF.PI);
                for (int y = 1; y < 3; y++) img.Pixels[y * width + x] = new Rgba(1f, 1f, 1f, a);
            }
            return img;
        }

        /// <summary>Fine grain tile to give flat panels a faint printed texture.</summary>
        public static Image Grain(int size, int seed)
        {
            var noise = new Simulation.Noise(seed);
            var img = new Image(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float n = noise.Sample(x * 0.8f, y * 0.8f) * 0.5f + 0.5f;
                    img.Pixels[y * size + x] = new Rgba(1f, 1f, 1f, n * 0.05f);
                }
            return img;
        }

        /// <summary>White interface icon on transparent background.</summary>
        public static Image Icon(string id, int size = 96)
        {
            var img = new Image(size, size);
            Glyphs.Draw(new Painter(img), id, size * 0.5f, size * 0.5f, size * 0.86f, Rgba.White);
            return img;
        }
    }
}
