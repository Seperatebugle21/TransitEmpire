using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>The layered side-view scene shown in the station management view.</summary>
    public sealed class DioramaLayers
    {
        public Image Sky;
        /// <summary>Horizontally tileable distant range.</summary>
        public Image Far;
        /// <summary>Horizontally tileable middle landscape (forest, dunes, sea...).</summary>
        public Image Mid;
        /// <summary>The city skyline with the theme landmark and lit windows.</summary>
        public Image City;
        /// <summary>Iron train shed silhouette framing the platforms.</summary>
        public Image Shed;
        /// <summary>Platform slabs and rails in the foreground.</summary>
        public Image Platform;
        /// <summary>Normalised heights (0..1 of the image) of each track's rail top, nearest last.</summary>
        public float[] TrackHeights;
        public float[] TrackScales;
        /// <summary>Normalised height of each platform's walking surface (where travellers stand).</summary>
        public float[] PlatformTops;
        /// <summary>Normalised positions of the shed's hanging lamps (for live light halos).</summary>
        public Vec2[] Lamps = Array.Empty<Vec2>();
        /// <summary>Normalised centres of unlit windows in the city layer that light up at dusk.</summary>
        public Vec2[] Windows = Array.Empty<Vec2>();
        /// <summary>Normalised position of the moon in the sky layer.</summary>
        public Vec2 Moon;
    }

    /// <summary>
    /// Paints a melancholic, layered side-view of a station and its city: atmospheric perspective
    /// pushes distant layers into the haze, fog pools between layers, and warm windows punctuate
    /// the cold dusk. Every city gets its own composition from its theme, geography and seed.
    /// </summary>
    public static class DioramaRenderer
    {
        private static readonly Rgba SkyTop = Rgba.Hex("#060B12");
        private static readonly Rgba SkyHorizon = Rgba.Hex("#2A3F50");
        private static readonly Rgba FarColor = Rgba.Hex("#22323F");
        private static readonly Rgba MidColor = Rgba.Hex("#16212B");
        private static readonly Rgba CityColor = Rgba.Hex("#0D151D");
        private static readonly Rgba ShedColor = Rgba.Hex("#070B10");
        private static readonly Rgba Haze = Rgba.Hex("#3A5163");

        public static DioramaLayers Render(string theme, SiteFeature features, int platforms, int seed, int width = 2048, int height = 768)
        {
            var rng = new Rng(seed);
            var lamps = new List<Vec2>();
            var windows = new List<Vec2>();
            var layers = new DioramaLayers
            {
                Sky = RenderSky(width, height, rng, out Vec2 moon),
                Far = RenderFar(width, height, features, new Rng(MathUtil.Hash(seed, 1))),
                Mid = RenderMid(width, height, features, new Rng(MathUtil.Hash(seed, 2))),
                City = RenderCity(width, height, theme, features, new Rng(MathUtil.Hash(seed, 3)), windows),
                Shed = RenderShed(width, height, new Rng(MathUtil.Hash(seed, 4)), lamps),
            };
            layers.Moon = new Vec2(moon.x / width, moon.y / height);
            layers.Windows = new Vec2[windows.Count];
            for (int i = 0; i < windows.Count; i++) layers.Windows[i] = new Vec2(windows[i].x / width, windows[i].y / height);
            layers.Lamps = new Vec2[lamps.Count];
            for (int i = 0; i < lamps.Count; i++) layers.Lamps[i] = new Vec2(lamps[i].x / width, lamps[i].y / height);
            layers.Platform = RenderPlatform(width, height, Math.Max(1, Math.Min(3, platforms)), out layers.TrackHeights, out layers.TrackScales, out layers.PlatformTops);
            return layers;
        }

        // ------------------------------------------------------------------ sky

        private static Image RenderSky(int w, int h, Rng rng, out Vec2 moon)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1);
                Rgba c = Rgba.Lerp(SkyHorizon, SkyTop, MathUtil.SmoothStep(0.15f, 0.95f, t));
                for (int x = 0; x < w; x++) img.Pixels[y * w + x] = c;
            }
            // A pale, cold moon.
            float mx = w * rng.Range(0.62f, 0.85f), my = h * rng.Range(0.68f, 0.82f);
            moon = new Vec2(mx, my);
            p.Glow(mx, my, h * 0.45f, Palette.Moonlight, 0.18f);
            p.Glow(mx, my, h * 0.13f, Palette.Moonlight, 0.45f);
            p.Circle(mx, my, h * 0.045f, Rgba.Lerp(Palette.Moonlight, Rgba.White, 0.3f));
            p.Circle(mx + h * 0.012f, my + h * 0.01f, h * 0.01f, Palette.PaleInk.WithAlpha(0.5f));
            // Faint specks of stars high up.
            for (int i = 0; i < 260; i++)
            {
                float sx = rng.Range(0f, w), sy = h * rng.Range(0.45f, 1f);
                p.Circle(sx, sy, rng.Range(0.6f, 1.4f), Palette.Moonlight.WithAlpha(rng.Range(0.08f, 0.45f)));
            }
            // Long, low cloud streaks catching the moonlight.
            var streaks = new Image(w, h);
            var sp = new Painter(streaks);
            for (int i = 0; i < 9; i++)
            {
                float y = h * rng.Range(0.45f, 0.85f), x = rng.Range(0f, w), len = w * rng.Range(0.15f, 0.4f);
                sp.Line(x, y, x + len, y + rng.Range(-6f, 6f), h * rng.Range(0.012f, 0.03f), Haze.WithAlpha(rng.Range(0.25f, 0.5f)));
            }
            Blur.Gaussian(streaks, 10f);
            img.Draw(streaks, 0, 0);
            return img;
        }

        // ------------------------------------------------------------------ distant range & middle ground

        private static float Periodic(Noise n, float x, float width, float scale, int octaves)
        {
            float a = x / width * MathUtil.Tau;
            return n.Fbm(MathUtil.Cos(a) * scale, MathUtil.Sin(a) * scale, octaves);
        }

        private static Image RenderFar(int w, int h, SiteFeature f, Rng rng)
        {
            var img = new Image(w, h);
            var noise = new Noise(rng.Range(0, int.MaxValue));
            bool mountains = (f & (SiteFeature.Mountain | SiteFeature.Highland | SiteFeature.Cold)) != 0;
            float baseY = h * (mountains ? 0.44f : 0.38f), amp = h * (mountains ? 0.2f : 0.07f);
            for (int x = 0; x < w; x++)
            {
                float ridge = mountains
                    ? (1f - Math.Abs(Periodic(noise, x, w, 3.2f, 5))) * 1.2f - 0.25f
                    : Periodic(noise, x, w, 2.2f, 4);
                int top = (int)(baseY + ridge * amp);
                for (int y = 0; y <= Math.Min(h - 1, top); y++)
                {
                    float depth = (top - y) / (float)Math.Max(1, top);
                    Rgba c = Rgba.Lerp(Rgba.Lerp(FarColor, Haze, 0.35f), FarColor, MathUtil.SmoothStep(0f, 0.25f, depth));
                    if (mountains)
                    {
                        float peak = MathUtil.SmoothStep(baseY + amp * 0.25f, baseY + amp * 0.8f, top);
                        float cap = MathUtil.SmoothStep(amp * 0.3f, 0f, top - y);
                        c = Rgba.Lerp(c, Palette.Snow, 0.32f * peak * cap);
                    }
                    img.Pixels[y * w + x] = c;
                }
            }
            AddFogBand(img, h * 0.2f, h * 0.32f, Haze, 0.55f);
            return img;
        }

        private static Image RenderMid(int w, int h, SiteFeature f, Rng rng)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            var noise = new Noise(rng.Range(0, int.MaxValue));
            bool coastal = (f & SiteFeature.Coastal) != 0;
            bool desert = (f & SiteFeature.Desert) != 0;
            bool forest = (f & (SiteFeature.Forest | SiteFeature.Cold)) != 0;
            float baseY = h * 0.3f;

            if (coastal)
            {
                // A still, dark sea with moonlit ripples.
                for (int y = 0; y < (int)baseY; y++)
                    for (int x = 0; x < w; x++)
                        img.Pixels[y * w + x] = Rgba.Lerp(Rgba.Hex("#0B141C"), Rgba.Hex("#1A2B38"), y / baseY);
                for (int i = 0; i < 140; i++)
                {
                    float y = rng.Range(baseY * 0.25f, baseY - 3f), x = rng.Range(0f, w);
                    float len = rng.Range(10f, 60f) * (y / baseY);
                    p.Line(x, y, x + len, y, 1.4f, Palette.Moonlight.WithAlpha(rng.Range(0.05f, 0.22f)));
                }
                AddFogBand(img, baseY - h * 0.03f, baseY + h * 0.05f, Haze, 0.35f);
                return img;
            }

            for (int x = 0; x < w; x++)
            {
                float hill = desert ? (Periodic(noise, x, w, 1.6f, 2) * 0.6f + 0.2f) : Periodic(noise, x, w, 2.6f, 4);
                int top = (int)(baseY + hill * h * (desert ? 0.08f : 0.05f));
                for (int y = 0; y <= top; y++) img.Pixels[y * w + x] = Rgba.Lerp(MidColor, Rgba.Lerp(MidColor, Haze, 0.25f), (float)y / top * 0.3f);
            }

            if (forest || !desert)
            {
                int trees = forest ? 230 : 60;
                for (int i = 0; i < trees; i++)
                {
                    float x = rng.Range(0f, w);
                    float hill = Periodic(noise, x, w, 2.6f, 4);
                    float ground = baseY + hill * h * 0.05f - 2f;
                    float th = h * rng.Range(0.05f, forest ? 0.13f : 0.08f);
                    Rgba tc = Rgba.Lerp(MidColor, Palette.Ink, rng.Range(0f, 0.4f));
                    if (forest || rng.Chance(0.5f)) Pine(p, x, ground, th, tc);
                    else p.Circle(x, ground + th * 0.5f, th * 0.45f, tc);
                    if (x < th) Pine(p, x + w, ground, th, tc); // wrap for tiling
                    if (x > w - th) Pine(p, x - w, ground, th, tc);
                }
            }
            AddFogBand(img, baseY - h * 0.05f, baseY + h * 0.04f, Haze, 0.3f);
            return img;
        }

        private static void Pine(Painter p, float x, float ground, float height, Rgba c)
        {
            float wdt = height * 0.36f;
            p.Triangle(x - wdt, ground + height * 0.15f, x + wdt, ground + height * 0.15f, x, ground + height, c);
            p.Triangle(x - wdt * 0.8f, ground + height * 0.42f, x + wdt * 0.8f, ground + height * 0.42f, x, ground + height * 1.08f, c);
            p.Line(x, ground, x, ground + height * 0.2f, Math.Max(1f, height * 0.06f), c);
        }

        private static void AddFogBand(Image img, float y0, float y1, Rgba color, float strength)
        {
            for (int y = Math.Max(0, (int)y0); y < Math.Min(img.Height, (int)y1); y++)
            {
                float t = (y - y0) / Math.Max(1f, y1 - y0);
                float a = MathUtil.Sin(t * MathUtil.Pi) * strength;
                for (int x = 0; x < img.Width; x++)
                {
                    int i = y * img.Width + x;
                    if (img.Pixels[i].a > 0f) img.Pixels[i] = Rgba.Lerp(img.Pixels[i], color.WithAlpha(img.Pixels[i].a), a);
                }
            }
        }

        // ------------------------------------------------------------------ city

        private static Image RenderCity(int w, int h, string theme, SiteFeature f, Rng rng, List<Vec2> windows)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            var lights = new Image(w, h);
            var lp = new Painter(lights);
            float ground = h * 0.27f;
            float landmarkX = w * rng.Range(0.55f, 0.7f);

            float x = rng.Range(-20f, 10f);
            while (x < w)
            {
                float bw, bh;
                Style(theme, rng, h, out bw, out bh);
                if (Math.Abs(x + bw * 0.5f - landmarkX) < w * 0.07f) { x += bw * 0.6f; continue; }
                Rgba c = Rgba.Lerp(CityColor, Haze, rng.Range(0f, 0.12f));
                Building(p, lp, theme, x, ground, bw, bh, c, rng, windows);
                x += bw + rng.Range(-bw * 0.1f, bw * 0.35f);
            }
            Landmark(p, lp, theme, landmarkX, ground, h, rng);
            // Ground plane under the buildings.
            p.Rect(0, 0, w, ground + 1, CityColor);
            Blur.Gaussian(lights, 6f);
            img.Draw(lights, 0, 0, BlendMode.Add, 0.9f);
            AddFogBand(img, ground - h * 0.02f, ground + h * 0.08f, Haze, 0.32f);
            return img;
        }

        private static void Style(string theme, Rng rng, int h, out float bw, out float bh)
        {
            switch (theme)
            {
                case "industrial": bw = rng.Range(90f, 220f); bh = h * rng.Range(0.06f, 0.16f); break;
                case "coastal": bw = rng.Range(40f, 80f); bh = h * rng.Range(0.05f, 0.11f); break;
                case "technology": bw = rng.Range(45f, 90f); bh = h * rng.Range(0.14f, 0.42f); break;
                case "cultural": bw = rng.Range(50f, 110f); bh = h * rng.Range(0.07f, 0.16f); break;
                case "rural": bw = rng.Range(50f, 120f); bh = h * rng.Range(0.04f, 0.08f); break;
                case "commercial": bw = rng.Range(45f, 95f); bh = h * rng.Range(0.12f, 0.34f); break;
                case "capital": bw = rng.Range(60f, 120f); bh = h * rng.Range(0.09f, 0.22f); break;
                default: bw = rng.Range(40f, 90f); bh = h * rng.Range(0.04f, 0.09f); break;
            }
        }

        private static void Building(Painter p, Painter lights, string theme, float x, float ground, float bw, float bh, Rgba c, Rng rng, List<Vec2> windows)
        {
            float top = ground + bh;
            switch (theme)
            {
                case "industrial":
                    p.Rect(x, ground, x + bw, top, c);
                    int teeth = Math.Max(2, (int)(bw / 40f));
                    for (int i = 0; i < teeth; i++)
                    {
                        float tx = x + i * bw / teeth;
                        p.Triangle(tx, top, tx, top + bh * 0.3f, tx + bw / teeth, top, c);
                    }
                    if (rng.Chance(0.6f))
                    {
                        float cx = x + bw * rng.Range(0.2f, 0.8f);
                        float ch = bh * rng.Range(1.2f, 2.2f);
                        p.Rect(cx - 6f, top, cx + 6f, top + ch, c);
                        lights.Glow(cx, top + ch, 10f, Palette.Ember, 0.35f);
                    }
                    break;
                case "coastal":
                case "rural":
                case "frontier":
                    p.Rect(x, ground, x + bw, top, c);
                    p.Triangle(x - 4f, top, x + bw + 4f, top, x + bw * 0.5f, top + bh * 0.55f, c);
                    break;
                case "cultural":
                    p.Rect(x, ground, x + bw, top, c);
                    if (rng.Chance(0.4f)) p.Circle(x + bw * 0.5f, top, bw * 0.3f, c);
                    else if (rng.Chance(0.5f)) p.Triangle(x + bw * 0.35f, top, x + bw * 0.65f, top, x + bw * 0.5f, top + bh * 0.9f, c);
                    break;
                default:
                    p.Rect(x, ground, x + bw, top, c);
                    if (rng.Chance(0.3f)) p.Line(x + bw * 0.5f, top, x + bw * 0.5f, top + bh * 0.25f, 2f, c);
                    break;
            }
            // Windows: a few warm lights in the cold dusk.
            float litChance = theme == "rural" || theme == "frontier" ? 0.12f : (theme == "commercial" || theme == "technology" ? 0.32f : 0.2f);
            Rgba warm = theme == "technology" ? Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.25f) : Palette.Lantern;
            float ww = 5f, wh = 7f;
            for (float wy = ground + 10f; wy < top - 10f; wy += 18f)
                for (float wx = x + 8f; wx < x + bw - 10f; wx += 15f)
                    if (rng.Chance(litChance))
                    {
                        Rgba lc = warm.WithAlpha(rng.Range(0.45f, 0.95f));
                        p.Rect(wx, wy, wx + ww, wy + wh, lc);
                        lights.Rect(wx - 2, wy - 2, wx + ww + 2, wy + wh + 2, lc.WithAlpha(0.5f));
                    }
                    else if (windows != null && windows.Count < 320 && rng.Chance(0.3f))
                    {
                        // Dark now; switched on live as evening falls.
                        p.Rect(wx, wy, wx + ww, wy + wh, Rgba.Hex("#141E27"));
                        windows.Add(new Vec2(wx + ww * 0.5f, wy + wh * 0.5f));
                    }
        }

        private static void Landmark(Painter p, Painter lights, string theme, float x, float ground, int h, Rng rng)
        {
            Rgba c = CityColor;
            switch (theme)
            {
                case "industrial":
                    for (int i = 0; i < 3; i++)
                    {
                        float cx = x - 60f + i * 55f, ch = h * (0.3f + i * 0.05f);
                        p.Polygon(new[] { new Vec2(cx - 14f, ground), new Vec2(cx + 14f, ground), new Vec2(cx + 9f, ground + ch), new Vec2(cx - 9f, ground + ch) }, c);
                        lights.Glow(cx, ground + ch, 16f, Palette.Ember, 0.5f);
                    }
                    break;
                case "coastal":
                    p.Polygon(new[] { new Vec2(x - 22f, ground), new Vec2(x + 22f, ground), new Vec2(x + 12f, ground + h * 0.34f), new Vec2(x - 12f, ground + h * 0.34f) }, c);
                    p.Rect(x - 16f, ground + h * 0.34f, x + 16f, ground + h * 0.39f, c);
                    p.Triangle(x - 18f, ground + h * 0.39f, x + 18f, ground + h * 0.39f, x, ground + h * 0.45f, c);
                    lights.Glow(x, ground + h * 0.365f, h * 0.18f, Palette.Moonlight, 0.7f);
                    lights.Triangle(x, ground + h * 0.365f, x - h * 0.9f, ground + h * 0.42f, x - h * 0.9f, ground + h * 0.3f, Palette.Moonlight.WithAlpha(0.18f));
                    break;
                case "technology":
                    p.Rect(x - 20f, ground, x + 20f, ground + h * 0.55f, c);
                    p.Line(x, ground + h * 0.55f, x, ground + h * 0.68f, 3f, c);
                    lights.Glow(x, ground + h * 0.68f, 14f, Palette.Moonlight, 0.9f);
                    p.Circle(x + 70f, ground + h * 0.18f, h * 0.08f, c);
                    p.Rect(x + 50f, ground, x + 90f, ground + h * 0.18f, c);
                    break;
                case "cultural":
                    p.Rect(x - 70f, ground, x + 70f, ground + h * 0.18f, c);
                    p.Circle(x, ground + h * 0.18f, 62f, c);
                    p.Line(x, ground + h * 0.18f + 60f, x, ground + h * 0.18f + 105f, 3f, c);
                    p.Triangle(x - 95f, ground, x - 75f, ground, x - 85f, ground + h * 0.4f, c);
                    p.Triangle(x + 75f, ground, x + 95f, ground, x + 85f, ground + h * 0.4f, c);
                    lights.Glow(x, ground + h * 0.1f, 50f, Palette.Lantern, 0.35f);
                    break;
                case "rural":
                    p.Polygon(new[] { new Vec2(x - 14f, ground), new Vec2(x + 14f, ground), new Vec2(x + 7f, ground + h * 0.17f), new Vec2(x - 7f, ground + h * 0.17f) }, c);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = 0.4f + i * MathUtil.Pi * 0.5f;
                        p.Line(x, ground + h * 0.17f, x + MathUtil.Cos(a) * h * 0.12f, ground + h * 0.17f + MathUtil.Sin(a) * h * 0.12f, 5f, c);
                    }
                    p.Rect(x + 40f, ground, x + 62f, ground + h * 0.12f, c);
                    p.Circle(x + 51f, ground + h * 0.12f, 11f, c);
                    break;
                case "commercial":
                    for (int i = 0; i < 3; i++)
                    {
                        float tx = x - 60f + i * 50f, th = h * (0.38f + (i == 1 ? 0.14f : 0f));
                        p.Rect(tx - 20f, ground, tx + 20f, ground + th, c);
                        for (float wy = ground + 12f; wy < ground + th - 8f; wy += 14f)
                            if (rng.Chance(0.55f)) p.Rect(tx - 12f, wy, tx + 12f, wy + 4f, Palette.Lantern.WithAlpha(0.55f));
                    }
                    break;
                case "capital":
                    p.Rect(x - 120f, ground, x + 120f, ground + h * 0.14f, c);
                    p.Triangle(x - 60f, ground + h * 0.14f, x + 60f, ground + h * 0.14f, x, ground + h * 0.21f, c);
                    p.Rect(x - 34f, ground + h * 0.14f, x + 34f, ground + h * 0.24f, c);
                    p.Circle(x, ground + h * 0.24f, 36f, c);
                    p.Line(x, ground + h * 0.24f + 34f, x, ground + h * 0.24f + 70f, 3f, c);
                    p.Polygon(new[] { new Vec2(x + 2f, ground + h * 0.24f + 70f), new Vec2(x + 26f, ground + h * 0.24f + 63f), new Vec2(x + 2f, ground + h * 0.24f + 56f) }, Palette.Ember.WithAlpha(0.6f));
                    for (int i = 0; i < 8; i++) lights.Rect(x - 100f + i * 27f, ground + 14f, x - 92f + i * 27f, ground + 40f, Palette.Lantern.WithAlpha(0.4f));
                    break;
                default: // frontier: mine headframe
                    p.Line(x - 30f, ground, x, ground + h * 0.28f, 4f, c);
                    p.Line(x + 30f, ground, x, ground + h * 0.28f, 4f, c);
                    p.Line(x - 20f, ground + h * 0.09f, x + 20f, ground + h * 0.09f, 3f, c);
                    p.Line(x - 12f, ground + h * 0.18f, x + 12f, ground + h * 0.18f, 3f, c);
                    p.Circle(x, ground + h * 0.28f, 12f, c);
                    p.Rect(x + 50f, ground, x + 64f, ground + h * 0.14f, c);
                    p.Rect(x + 42f, ground + h * 0.14f, x + 72f, ground + h * 0.2f, c);
                    lights.Glow(x - 60f, ground + 10f, 26f, Palette.Lantern, 0.6f);
                    break;
            }
        }

        // ------------------------------------------------------------------ station shed & platforms

        private static Image RenderShed(int w, int h, Rng rng, List<Vec2> lamps)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            var lights = new Image(w, h);
            var lp = new Painter(lights);
            float baseY = h * 0.2f, cx = w * rng.Range(0.3f, 0.42f), span = w * 0.5f, rise = h * 0.42f;
            // Arched roof ribs.
            for (int rib = 0; rib < 2; rib++)
            {
                float inset = rib * 18f;
                var pts = new List<Vec2>();
                for (int i = 0; i <= 48; i++)
                {
                    float t = i / 48f;
                    float x = cx - span * 0.5f + inset + t * (span - inset * 2f);
                    float y = baseY + rise - inset + MathUtil.Sin(t * MathUtil.Pi) * h * 0.1f - (1f - MathUtil.Sin(t * MathUtil.Pi)) * h * 0.08f;
                    pts.Add(new Vec2(x, y));
                }
                p.Polyline(pts, rib == 0 ? 9f : 4f, ShedColor);
            }
            // Columns and truss diagonals.
            int columns = 7;
            for (int i = 0; i <= columns; i++)
            {
                float x = cx - span * 0.5f + i * span / columns;
                p.Rect(x - 5f, baseY, x + 5f, baseY + rise * 0.86f, ShedColor);
                p.Rect(x - 9f, baseY + rise * 0.82f, x + 9f, baseY + rise * 0.86f, ShedColor);
                if (i < columns)
                {
                    float nx = x + span / columns;
                    p.Line(x, baseY + rise * 0.86f, nx, baseY + rise * 1.02f, 3f, ShedColor);
                    p.Line(x, baseY + rise * 1.02f, nx, baseY + rise * 0.86f, 3f, ShedColor);
                    // Hanging lamps.
                    float lx = x + span / columns * 0.5f;
                    p.Line(lx, baseY + rise * 0.86f, lx, baseY + rise * 0.7f, 1.5f, ShedColor);
                    p.Circle(lx, baseY + rise * 0.69f, 6f, ShedColor);
                    lp.Glow(lx, baseY + rise * 0.68f, 60f, Palette.Lantern, 0.55f);
                    lp.Circle(lx, baseY + rise * 0.68f, 4f, Palette.Lantern);
                    lamps.Add(new Vec2(lx, baseY + rise * 0.68f));
                }
            }
            // Station clock.
            float clockX = cx, clockY = baseY + rise * 0.98f;
            p.Circle(clockX, clockY, 30f, ShedColor);
            p.Circle(clockX, clockY, 24f, Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.3f).WithAlpha(0.85f));
            p.Line(clockX, clockY, clockX, clockY + 17f, 3f, ShedColor);
            p.Line(clockX, clockY, clockX + 12f, clockY - 5f, 3f, ShedColor);
            lp.Glow(clockX, clockY, 70f, Palette.Moonlight, 0.3f);
            // Rim light on the roof line.
            Blur.Gaussian(lights, 4f);
            img.Draw(lights, 0, 0, BlendMode.Add, 1f);
            return img;
        }

        private static Image RenderPlatform(int w, int h, int tracks, out float[] heights, out float[] scales, out float[] tops)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            heights = new float[tracks];
            scales = new float[tracks];
            tops = new float[tracks];
            for (int t = 0; t < tracks; t++)
            {
                // Far tracks first; the nearest track is the last and largest.
                int depth = tracks - 1 - t;
                float scale = 1f - depth * 0.2f;
                float railY = h * (0.07f + depth * 0.075f);
                heights[t] = railY / h;
                scales[t] = scale;
                Rgba railColor = Rgba.Lerp(Palette.PaleInk, Palette.Ink, depth * 0.35f).WithAlpha(0.75f);
                // Sleepers and rails.
                for (float x = 0; x < w; x += 26f * scale)
                    p.Rect(x, railY - 6f * scale, x + 12f * scale, railY - 1f * scale, Rgba.Lerp(Palette.Ink, Rgba.Black, 0.3f).WithAlpha(0.9f));
                p.Rect(0, railY - 1f * scale, w, railY + 2.5f * scale, railColor);
                // Platform slab in front of the track.
                float slabTop = railY - 10f * scale, slabBottom = slabTop - h * 0.05f * scale;
                tops[t] = slabTop / h;
                p.Rect(0, slabBottom, w, slabTop, Rgba.Lerp(Rgba.Hex("#0E151C"), Rgba.Black, depth * 0.2f));
                p.Rect(0, slabTop - 3f * scale, w, slabTop, Palette.PaleInk.WithAlpha(0.35f - depth * 0.08f));
            }
            return img;
        }

        // ------------------------------------------------------------------ actors

        /// <summary>
        /// Side-view locomotive (nose to the right) for a fleet generation: 0 the first engines,
        /// 1 diesel (exhaust stack, grille), 2 electric (pantograph), 3 the streamlined Silver
        /// Arrow and 4 the wheel-less maglev with a glow beneath it.
        /// </summary>
        public static Image LocomotiveSide(int model = 0, int length = 300, int height = 96)
        {
            var img = new Image(length, height);
            var p = new Painter(img);
            float body0 = height * 0.18f, body1 = height * 0.82f, mid = body0 + (body1 - body0) * 0.5f;
            Rgba dark = Rgba.Hex("#0B1219"), silver = Rgba.Hex("#55636E"), wheel = Rgba.Hex("#06090D");
            switch (model)
            {
                case 3:
                {
                    // Long streamlined nose and a silver body with a dark window band.
                    var pts = new List<Vec2> { new Vec2(4, body0), new Vec2(length - 70, body0) };
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i / 12f;
                        float x = length - 70 + t * 66f;
                        pts.Add(new Vec2(x, body0 + (float)Math.Sin(t * Math.PI * 0.5) * (body1 - body0) * 0.55f));
                    }
                    pts.Add(new Vec2(length - 90, body1 - 4));
                    pts.Add(new Vec2(4, body1 - 4));
                    p.Polygon(pts, silver);
                    p.Rect(4, body0 + 6, length - 60, body0 + 10, Palette.Lantern.WithAlpha(0.55f));
                    p.Rect(10, mid, length - 110, body1 - 16, dark.WithAlpha(0.9f));
                    for (int i = 0; i < 5; i++) p.RoundedRect(18 + i * 34, mid + 4, 42 + i * 34, body1 - 20, 3, Palette.Lantern.WithAlpha(0.55f));
                    p.Polygon(new[] { new Vec2(length - 104, mid + 2), new Vec2(length - 62, mid + 2), new Vec2(length - 84, body1 - 12), new Vec2(length - 104, body1 - 12) }, Palette.Moonlight.WithAlpha(0.45f));
                    for (int i = 0; i < 3; i++) p.Circle(34 + i * 70, body0 - 2, 10, wheel);
                    break;
                }
                case 4:
                {
                    // Floating maglev: low, smooth, a continuous window band and no wheels.
                    float b0 = body0 + 6;
                    var pts = new List<Vec2> { new Vec2(6, b0) };
                    for (int i = 0; i <= 14; i++)
                    {
                        float t = i / 14f;
                        pts.Add(new Vec2(length - 90 + t * 86f, b0 + (float)Math.Sin(t * Math.PI * 0.5) * (body1 - b0) * 0.5f));
                    }
                    pts.Add(new Vec2(length - 110, body1 - 6));
                    pts.Add(new Vec2(14, body1 - 6));
                    pts.Add(new Vec2(6, body1 - 14));
                    p.Polygon(pts, Rgba.Hex("#6E7E8A"));
                    p.Rect(14, mid + 2, length - 120, body1 - 16, Palette.Moonlight.WithAlpha(0.5f));
                    p.Rect(6, b0, length - 40, b0 + 4, Palette.Moonlight.WithAlpha(0.8f));
                    p.Glow(length * 0.45f, b0 - 4, length * 0.35f, Palette.Moonlight, 0.35f);
                    break;
                }
                default:
                {
                    p.Polygon(new[]
                    {
                        new Vec2(4, body0), new Vec2(length - 30, body0), new Vec2(length - 4, body0 + (body1 - body0) * 0.35f),
                        new Vec2(length - 46, body1), new Vec2(4, body1),
                    }, model == 2 ? Rgba.Hex("#14202A") : dark);
                    p.Line(4, body1 - 3, length - 48, body1 - 3, 2f, Palette.PaleInk.WithAlpha(0.45f));
                    Rgba stripe = model == 1 ? Rgba.Hex("#7A3E2E") : (model == 2 ? Rgba.Hex("#3F6A84") : Palette.PaleInk.WithAlpha(0.25f));
                    p.Rect(length * 0.1f, body0 + 10, length - 60, body0 + 14, stripe);
                    for (int i = 0; i < 4; i++) p.RoundedRect(24 + i * 36, mid, 48 + i * 36, body1 - 14, 3, Palette.Lantern.WithAlpha(0.5f));
                    p.Polygon(new[] { new Vec2(length - 60, mid), new Vec2(length - 30, mid), new Vec2(length - 48, body1 - 10), new Vec2(length - 60, body1 - 10) }, Palette.Moonlight.WithAlpha(0.35f));
                    for (int i = 0; i < 4; i++) p.Circle(30 + i * ((length - 90) / 3f), body0 - 2, 11, wheel);
                    if (model == 0)
                    {
                        // A short chimney: the first engines still breathe steam.
                        p.Rect(length * 0.62f, body1, length * 0.62f + 14, body1 + 12, dark);
                        p.Rect(length * 0.62f - 3, body1 + 10, length * 0.62f + 17, body1 + 15, dark);
                    }
                    else if (model == 1)
                    {
                        p.Rect(length * 0.55f, body1, length * 0.55f + 10, body1 + 8, dark);
                        for (int i = 0; i < 4; i++) p.Line(length * 0.18f + i * 9, body0 + 20, length * 0.18f + i * 9, mid - 4, 2f, Palette.PaleInk.WithAlpha(0.3f));
                    }
                    else if (model == 2)
                    {
                        // Pantograph: a diamond of thin struts up to the wire.
                        float px = length * 0.42f, top = height - 3f;
                        p.Line(px - 22, body1, px, top - 6, 2f, dark);
                        p.Line(px + 22, body1, px, top - 6, 2f, dark);
                        p.Line(px - 26, top - 4, px + 26, top - 4, 3f, dark);
                    }
                    break;
                }
            }
            p.Glow(length - 8, body0 + 14, 40, Palette.Lantern, 0.9f);
            p.Circle(length - 8, body0 + 14, 4, Rgba.Lerp(Palette.Lantern, Rgba.White, 0.5f));
            return img;
        }

        public static Image CarriageSide(int model = 0, int length = 260, int height = 96)
        {
            var img = new Image(length, height);
            var p = new Painter(img);
            bool modern = model >= 3, maglev = model >= 4;
            float body0 = height * (maglev ? 0.24f : 0.18f), body1 = height * 0.78f;
            Rgba body = maglev ? Rgba.Hex("#6E7E8A") : (modern ? Rgba.Hex("#55636E") : Rgba.Hex("#0B1219"));
            p.RoundedRect(6, body0, length - 6, body1, modern ? 12 : 8, body);
            p.Line(10, body1 - 3, length - 10, body1 - 3, 2f, Palette.PaleInk.WithAlpha(0.4f));
            if (modern)
            {
                p.Rect(10, body0 + (body1 - body0) * 0.4f, length - 10, body1 - 10, Rgba.Hex("#0B1219").WithAlpha(0.85f));
                p.Rect(6, body0 + 4, length - 6, body0 + 8, (maglev ? Palette.Moonlight : Palette.Lantern).WithAlpha(0.6f));
            }
            for (int i = 0; i < 6; i++)
            {
                float x = 22 + i * ((length - 44) / 6f);
                p.RoundedRect(x, body0 + (body1 - body0) * 0.42f, x + 26, body1 - 12, 3, Palette.Lantern.WithAlpha(0.35f + (i % 3) * 0.12f));
            }
            if (maglev) p.Glow(length * 0.5f, body0 - 4, length * 0.45f, Palette.Moonlight, 0.3f);
            else
            {
                Rgba wheel = Rgba.Hex("#06090D");
                p.Circle(36, body0 - 2, 10, wheel);
                p.Circle(70, body0 - 2, 10, wheel);
                p.Circle(length - 70, body0 - 2, 10, wheel);
                p.Circle(length - 36, body0 - 2, 10, wheel);
            }
            return img;
        }

        /// <summary>Small standing traveller silhouette; variant picks hat/suitcase; VIPs glow gold.</summary>
        public static Image Traveller(int variant, bool vip, int height = 64)
        {
            int width = height / 2;
            var img = new Image(width, height);
            var p = new Painter(img);
            float cx = width * 0.5f;
            Rgba body = Rgba.Hex("#18232D");
            if (vip) p.Glow(cx, height * 0.55f, height * 0.5f, Palette.Lantern, 0.6f);
            p.Line(cx - 3, 3, cx - 2, height * 0.38f, 4f, body);
            p.Line(cx + 3, 3, cx + 2, height * 0.38f, 4f, body);
            p.Polygon(new[] { new Vec2(cx - 8, height * 0.36f), new Vec2(cx + 8, height * 0.36f), new Vec2(cx + 6, height * 0.72f), new Vec2(cx - 6, height * 0.72f) }, body);
            p.Circle(cx, height * 0.8f, height * 0.085f, body);
            if (variant % 3 == 1) { p.Rect(cx - 8, height * 0.86f, cx + 8, height * 0.88f, body); p.Rect(cx - 5, height * 0.88f, cx + 5, height * 0.96f, body); }
            if (variant % 3 == 2) p.RoundedRect(cx + 7, 4, cx + 15, height * 0.22f, 2, body);
            // Moonlit rim on the left edge.
            Rgba rim = (vip ? Palette.Lantern : Palette.PaleInk).WithAlpha(0.85f);
            p.Line(cx - 7, height * 0.4f, cx - 5, height * 0.7f, 1.6f, rim);
            p.Circle(cx - height * 0.03f, height * 0.82f, height * 0.04f, rim.WithAlpha(0.5f));
            return img;
        }
    }
}
