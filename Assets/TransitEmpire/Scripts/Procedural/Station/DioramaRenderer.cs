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
        /// <summary>Which station hall was drawn (see DioramaRenderer.Arch*).</summary>
        public int Architecture;
        /// <summary>Station clock faces, painted without hands (the game draws live ones).</summary>
        public Dial[] Clocks = Array.Empty<Dial>();
        /// <summary>Normalised chimney tops in the city layer, where smoke curls up.</summary>
        public Vec2[] Smoke = Array.Empty<Vec2>();
    }

    /// <summary>A clock face: normalised centre and radius as a fraction of the image height.</summary>
    public struct Dial
    {
        public float X, Y, R;
        public Dial(float x, float y, float r) { X = x; Y = y; R = r; }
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

        /// <summary>Station hall architectures.</summary>
        public const int ArchIron = 0, ArchCanopy = 1, ArchGothic = 2, ArchHalt = 3, ArchGlass = 4, ArchCount = 5;

        /// <param name="level">City level: the distant skyline grows with it.</param>
        /// <param name="style">Country style (0 = home): shapes of the distant city.</param>
        /// <param name="architecture">Station hall type, or -1 to choose from theme, level and seed.</param>
        /// <param name="station">The station building (architecture, national manner and grade); when given it replaces <paramref name="architecture"/>.</param>
        public static DioramaLayers Render(string theme, SiteFeature features, int platforms, int seed, int width = 2048, int height = 768,
            int level = 2, int style = 0, int architecture = -1, StationType station = null)
        {
            var rng = new Rng(seed);
            var lamps = new List<Vec2>();
            var windows = new List<Vec2>();
            var clocks = new List<Dial>();
            var smoke = new List<Vec2>();
            if (architecture < 0) architecture = ChooseArchitecture(theme, level, style, seed);
            var layers = new DioramaLayers
            {
                Sky = RenderSky(width, height, rng, out Vec2 moon),
                Far = RenderFar(width, height, features, new Rng(MathUtil.Hash(seed, 1))),
                Mid = RenderMid(width, height, features, new Rng(MathUtil.Hash(seed, 2))),
                City = RenderCity(width, height, theme, features, new Rng(MathUtil.Hash(seed, 3)), windows, smoke),
                Shed = station != null
                    ? RenderStation(width, height, new Rng(MathUtil.Hash(seed, 4)), lamps, station, clocks)
                    : RenderShed(width, height, new Rng(MathUtil.Hash(seed, 4)), lamps, architecture),
            };
            PaintSkyline(layers.Far, width, height, level, style, theme, new Rng(MathUtil.Hash(seed, 5)));
            layers.Architecture = architecture;
            layers.Moon = new Vec2(moon.x / width, moon.y / height);
            layers.Windows = new Vec2[windows.Count];
            for (int i = 0; i < windows.Count; i++) layers.Windows[i] = new Vec2(windows[i].x / width, windows[i].y / height);
            layers.Clocks = new Dial[clocks.Count];
            for (int i = 0; i < clocks.Count; i++) layers.Clocks[i] = new Dial(clocks[i].X / width, clocks[i].Y / height, clocks[i].R / height);
            layers.Smoke = new Vec2[smoke.Count];
            for (int i = 0; i < smoke.Count; i++) layers.Smoke[i] = new Vec2(smoke[i].x / width, smoke[i].y / height);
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

        private static Image RenderCity(int w, int h, string theme, SiteFeature f, Rng rng, List<Vec2> windows, List<Vec2> smoke)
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
                Building(p, lp, theme, x, ground, bw, bh, c, rng, windows, smoke);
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

        private static void Building(Painter p, Painter lights, string theme, float x, float ground, float bw, float bh, Rgba c, Rng rng, List<Vec2> windows, List<Vec2> smoke)
        {
            float top = ground + bh;
            bool smoking = smoke != null && smoke.Count < 9 && x > 0f && x + bw < p.Target.Width;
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
                        if (smoking) smoke.Add(new Vec2(cx, top + ch));
                    }
                    break;
                case "coastal":
                case "rural":
                case "frontier":
                    p.Rect(x, ground, x + bw, top, c);
                    p.Triangle(x - 4f, top, x + bw + 4f, top, x + bw * 0.5f, top + bh * 0.55f, c);
                    if (rng.Chance(0.4f))
                    {
                        // A chimney stack through the slope of the roof.
                        float cx = x + bw * rng.Range(0.62f, 0.8f);
                        float roofY = top + bh * 0.55f * (1f - Math.Abs(cx - (x + bw * 0.5f)) / (bw * 0.5f + 4f));
                        p.Rect(cx - 4f, roofY - 6f, cx + 4f, roofY + bh * 0.18f, c);
                        p.Rect(cx - 5f, roofY + bh * 0.18f, cx + 5f, roofY + bh * 0.18f + 3f, c);
                        if (smoking) smoke.Add(new Vec2(cx, roofY + bh * 0.18f + 3f));
                    }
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

        // ------------------------------------------------------------------ distant skyline

        /// <summary>
        /// A hazy city on the horizon behind the station's own street: bigger cities have taller,
        /// denser skylines; each country builds in its own style. Drawn into the (tileable) far layer.
        /// </summary>
        private static void PaintSkyline(Image far, int w, int h, int level, int style, string theme, Rng rng)
        {
            if (theme == "rural" || theme == "frontier") level -= 3;
            if (level < 1) return;
            var p = new Painter(far);
            var lights = new Image(w, h);
            var lp = new Painter(lights);
            float ground = h * 0.3f;
            float maxH = h * Math.Min(0.36f, 0.05f + level * 0.024f);
            Rgba c = Rgba.Lerp(FarColor, Haze, 0.3f);
            int count = Math.Min(70, 8 + level * 4);
            float center = w * rng.Range(0.35f, 0.65f), spread = w * Math.Min(0.42f, 0.14f + level * 0.025f);
            for (int i = 0; i < count; i++)
            {
                float x = center + (rng.NextFloat() + rng.NextFloat() - 1f) * spread;
                if (x < 80f || x > w - 80f) continue;
                float falloff = 1f - Math.Abs(x - center) / (spread * 1.1f);
                float bh = maxH * rng.Range(0.25f, 1f) * (0.35f + 0.65f * Math.Max(0f, falloff));
                float bw = rng.Range(16f, 38f);
                Rgba bc = Rgba.Lerp(c, Haze, rng.Range(0f, 0.25f));
                SkylineBuilding(p, lp, style, x, ground, bw, bh, bc, rng);
            }
            Blur.Gaussian(lights, 2f);
            far.Draw(lights, 0, 0, BlendMode.Add, 0.8f);
        }

        private static void SkylineBuilding(Painter p, Painter lp, int style, float x, float ground, float bw, float bh, Rgba c, Rng rng)
        {
            float top = ground + bh;
            switch (style)
            {
                case 1: // northern: steep gables and spires
                    p.Rect(x - bw * 0.5f, ground, x + bw * 0.5f, top, c);
                    p.Triangle(x - bw * 0.55f, top, x + bw * 0.55f, top, x, top + bw * 0.9f, c);
                    if (rng.Chance(0.15f)) p.Triangle(x - 5f, top, x + 5f, top, x, top + bh * 0.8f, c);
                    break;
                case 2: // southern: flat roofs, domes and slender towers
                    p.Rect(x - bw * 0.5f, ground, x + bw * 0.5f, top, c);
                    if (rng.Chance(0.25f)) p.Circle(x, top, bw * 0.45f, c);
                    if (rng.Chance(0.12f)) { p.Rect(x + bw * 0.4f, ground, x + bw * 0.4f + 6f, top + bh * 0.6f, c); p.Circle(x + bw * 0.4f + 3f, top + bh * 0.6f, 5f, c); }
                    break;
                case 3: // eastern: tiered roofs
                    {
                        int tiers = 1 + rng.Range(0, 4);
                        float y = ground, tw = bw;
                        for (int t = 0; t < tiers; t++)
                        {
                            float th = bh / tiers;
                            p.Rect(x - tw * 0.4f, y, x + tw * 0.4f, y + th, c);
                            p.Polygon(new[] { new Vec2(x - tw * 0.7f, y + th), new Vec2(x + tw * 0.7f, y + th), new Vec2(x + tw * 0.45f, y + th + 8f), new Vec2(x - tw * 0.45f, y + th + 8f) }, c);
                            y += th + 6f;
                            tw *= 0.82f;
                        }
                    }
                    break;
                case 4: // modern: glass towers with setbacks and antennas
                    p.Rect(x - bw * 0.5f, ground, x + bw * 0.5f, top, c);
                    p.Rect(x - bw * 0.35f, top, x + bw * 0.35f, top + bh * 0.15f, c);
                    if (rng.Chance(0.4f)) p.Line(x, top + bh * 0.15f, x, top + bh * 0.3f, 2f, c);
                    for (float wy = ground + 6f; wy < top - 4f; wy += 9f)
                        if (rng.Chance(0.35f)) lp.Rect(x - bw * 0.4f, wy, x + bw * 0.4f, wy + 2f, Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.3f).WithAlpha(0.35f));
                    break;
                case 5: // canal city: narrow stepped gables
                    p.Rect(x - bw * 0.3f, ground, x + bw * 0.3f, top, c);
                    for (int s = 0; s < 3; s++) p.Rect(x - bw * (0.3f - s * 0.08f), top + s * 6f, x + bw * (0.3f - s * 0.08f), top + s * 6f + 6f, c);
                    break;
                default: // home: towers, a few spires and domes
                    p.Rect(x - bw * 0.5f, ground, x + bw * 0.5f, top, c);
                    if (rng.Chance(0.12f)) p.Triangle(x - bw * 0.3f, top, x + bw * 0.3f, top, x, top + bh * 0.5f, c);
                    else if (rng.Chance(0.08f)) p.Circle(x, top, bw * 0.4f, c);
                    break;
            }
            // Sparse warm windows and the odd red warning light on tall towers.
            for (float wy = ground + 8f; wy < top - 6f; wy += 11f)
                for (float wx = x - bw * 0.4f; wx < x + bw * 0.4f - 3f; wx += 8f)
                    if (rng.Chance(0.08f)) lp.Rect(wx, wy, wx + 3f, wy + 4f, Palette.Lantern.WithAlpha(rng.Range(0.3f, 0.7f)));
            if (bh > 140f && rng.Chance(0.5f)) lp.Glow(x, top + 4f, 7f, Palette.Ember, 0.9f);
        }

        // ------------------------------------------------------------------ station shed & platforms

        private static int ChooseArchitecture(string theme, int level, int style, int seed)
        {
            int roll = (MathUtil.Hash(seed, 0xA4C) & 0x7fffffff) % 100;
            if ((theme == "rural" || theme == "frontier") && level < 5) return roll < 75 ? ArchHalt : ArchIron;
            if (theme == "technology" || style == 4) return roll < 55 ? ArchGlass : ArchCanopy;
            if (theme == "cultural" || theme == "capital") return roll < 50 ? ArchGothic : (roll < 80 ? ArchIron : ArchGlass);
            if (level >= 8) return roll < 40 ? ArchGlass : (roll < 70 ? ArchGothic : ArchIron);
            return roll < 45 ? ArchIron : (roll < 65 ? ArchGothic : (roll < 85 ? ArchCanopy : ArchGlass));
        }

        private static Image RenderShed(int w, int h, Rng rng, List<Vec2> lamps, int architecture)
        {
            var img = new Image(w, h);
            var p = new Painter(img);
            var lights = new Image(w, h);
            var lp = new Painter(lights);
            switch (architecture)
            {
                case ArchCanopy: ShedCanopy(p, lp, w, h, rng, lamps); break;
                case ArchGothic: ShedGothic(p, lp, w, h, rng, lamps); break;
                case ArchHalt: ShedHalt(p, lp, w, h, rng, lamps); break;
                case ArchGlass: ShedGlass(p, lp, w, h, rng, lamps); break;
                default: ShedIron(p, lp, w, h, rng, lamps); break;
            }
            Blur.Gaussian(lights, 4f);
            img.Draw(lights, 0, 0, BlendMode.Add, 1f);
            return img;
        }

        private static Image RenderStation(int w, int h, Rng rng, List<Vec2> lamps, StationType station, List<Dial> clocks)
        {
            var img = new Image(w, h);
            var lights = new Image(w, h);
            StationArchitecture.Draw(new Painter(img), new Painter(lights), w, h, station, rng, lamps, clocks);
            Blur.Gaussian(lights, 4f);
            img.Draw(lights, 0, 0, BlendMode.Add, 1f);
            return img;
        }

        private static void Lamp(Painter p, Painter lp, float x, float y, List<Vec2> lamps, Rgba color, float glow = 60f)
        {
            p.Circle(x, y + 1f, 6f, ShedColor);
            lp.Glow(x, y, glow, color, 0.55f);
            lp.Circle(x, y, 4f, color);
            lamps.Add(new Vec2(x, y));
        }

        private static void Clock(Painter p, Painter lp, float x, float y, float r)
        {
            p.Circle(x, y, r * 1.25f, ShedColor);
            p.Circle(x, y, r, Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.3f).WithAlpha(0.85f));
            p.Line(x, y, x, y + r * 0.7f, 3f, ShedColor);
            p.Line(x, y, x + r * 0.5f, y - r * 0.2f, 3f, ShedColor);
            lp.Glow(x, y, r * 3f, Palette.Moonlight, 0.3f);
        }

        /// <summary>Modern platform canopies: butterfly roofs on Y-shaped columns, cool strip lights.</summary>
        private static void ShedCanopy(Painter p, Painter lp, int w, int h, Rng rng, List<Vec2> lamps)
        {
            float baseY = h * 0.2f, roofY = h * 0.5f, x0 = w * rng.Range(0.08f, 0.16f), x1 = w * rng.Range(0.72f, 0.86f);
            Rgba cool = Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.15f);
            // Butterfly roof: two slabs dipping to a central gutter.
            float mid = (x0 + x1) * 0.5f;
            p.Polygon(new[] { new Vec2(x0, roofY + 34f), new Vec2(mid, roofY + 4f), new Vec2(mid, roofY + 18f), new Vec2(x0, roofY + 50f) }, ShedColor);
            p.Polygon(new[] { new Vec2(mid, roofY + 4f), new Vec2(x1, roofY + 34f), new Vec2(x1, roofY + 50f), new Vec2(mid, roofY + 18f) }, ShedColor);
            int columns = 6;
            for (int i = 0; i <= columns; i++)
            {
                float x = x0 + 40f + i * (x1 - x0 - 80f) / columns;
                float top = roofY + 4f + Math.Abs(x - mid) / (x1 - x0) * 60f;
                p.Rect(x - 6f, baseY, x + 6f, top - 40f, ShedColor);
                p.Line(x, top - 40f, x - 26f, top + 6f, 6f, ShedColor);
                p.Line(x, top - 40f, x + 26f, top + 6f, 6f, ShedColor);
                if (i < columns)
                {
                    float lx = x + (x1 - x0 - 80f) / columns * 0.5f;
                    float ly = roofY + Math.Abs(lx - mid) / (x1 - x0) * 60f - 2f;
                    // A strip light under the canopy, with a glowing lamp point for the live halo.
                    lp.Rect(lx - 50f, ly - 2f, lx + 50f, ly + 2f, cool.WithAlpha(0.8f));
                    Lamp(p, lp, lx, ly - 6f, lamps, cool, 70f);
                }
            }
            // Departure board hanging from the canopy.
            float bx = mid + rng.Range(-160f, 160f);
            p.Rect(bx - 70f, roofY - 70f, bx + 70f, roofY - 22f, ShedColor);
            for (int r = 0; r < 3; r++) lp.Rect(bx - 60f, roofY - 64f + r * 14f, bx + rng.Range(10f, 60f), roofY - 58f + r * 14f, Palette.Lantern.WithAlpha(0.7f));
            p.Line(bx - 50f, roofY - 22f, bx - 50f, roofY + 8f, 2f, ShedColor);
            p.Line(bx + 50f, roofY - 22f, bx + 50f, roofY + 8f, 2f, ShedColor);
        }

        /// <summary>A Gothic brick terminus: pointed-arch facade with lit tracery and a clock tower.</summary>
        private static void ShedGothic(Painter p, Painter lp, int w, int h, Rng rng, List<Vec2> lamps)
        {
            float baseY = h * 0.2f, cx = w * rng.Range(0.34f, 0.46f), span = w * 0.52f, wallTop = h * 0.62f;
            bool towerLeft = rng.Chance(0.5f);
            // Pointed roof arch across the hall.
            var arch = new List<Vec2>();
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                float x = cx - span * 0.5f + t * span;
                float k = 1f - Math.Abs(t - 0.5f) * 2f; // 0 at the sides, 1 in the middle
                arch.Add(new Vec2(x, baseY + h * 0.38f + (float)Math.Sqrt(k) * h * 0.2f));
            }
            p.Polyline(arch, 12f, ShedColor);
            // Side walls as heavy piers with pointed windows.
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = cx + side * span * 0.5f;
                p.Rect(wx - 34f, baseY, wx + 34f, baseY + h * 0.4f, ShedColor);
                p.Triangle(wx - 34f, baseY + h * 0.4f, wx + 34f, baseY + h * 0.4f, wx, baseY + h * 0.47f, ShedColor);
            }
            // Ribs between the piers with hanging lanterns.
            int bays = 5;
            for (int i = 1; i < bays; i++)
            {
                float x = cx - span * 0.5f + i * span / bays;
                float k = 1f - Math.Abs(i / (float)bays - 0.5f) * 2f;
                float y = baseY + h * 0.38f + (float)Math.Sqrt(k) * h * 0.2f;
                p.Line(x, y, x - 30f, baseY + h * 0.36f, 4f, ShedColor);
                p.Line(x, y, x + 30f, baseY + h * 0.36f, 4f, ShedColor);
                p.Line(x, y, x, y - h * 0.16f, 1.5f, ShedColor);
                Lamp(p, lp, x, y - h * 0.17f, lamps, Palette.Lantern);
            }
            // Clock tower with a lit rose window.
            float tx = towerLeft ? cx - span * 0.5f - 60f : cx + span * 0.5f + 60f;
            p.Rect(tx - 46f, baseY, tx + 46f, wallTop + h * 0.12f, ShedColor);
            p.Triangle(tx - 54f, wallTop + h * 0.12f, tx + 54f, wallTop + h * 0.12f, tx, wallTop + h * 0.28f, ShedColor);
            Clock(p, lp, tx, wallTop + h * 0.04f, 22f);
            for (int r = 0; r < 3; r++)
            {
                float wy = baseY + 40f + r * 70f;
                p.Rect(tx - 12f, wy, tx + 12f, wy + 40f, Palette.Lantern.WithAlpha(0.55f));
                p.Triangle(tx - 12f, wy + 40f, tx + 12f, wy + 40f, tx, wy + 54f, Palette.Lantern.WithAlpha(0.55f));
                lp.Glow(tx, wy + 26f, 34f, Palette.Lantern, 0.3f);
            }
        }

        /// <summary>A country halt: a short timber canopy with brackets and two lamp posts.</summary>
        private static void ShedHalt(Painter p, Painter lp, int w, int h, Rng rng, List<Vec2> lamps)
        {
            float baseY = h * 0.2f, x0 = w * rng.Range(0.18f, 0.3f), len = w * rng.Range(0.24f, 0.32f), roofY = h * 0.44f;
            p.Polygon(new[] { new Vec2(x0 - 30f, roofY), new Vec2(x0 + len + 30f, roofY), new Vec2(x0 + len, roofY + 46f), new Vec2(x0, roofY + 46f) }, ShedColor);
            // Fretted valance along the canopy edge.
            for (float x = x0 - 28f; x < x0 + len + 28f; x += 14f) p.Triangle(x, roofY, x + 14f, roofY, x + 7f, roofY - 10f, ShedColor);
            int posts = 4;
            for (int i = 0; i <= posts; i++)
            {
                float x = x0 + i * len / posts;
                p.Rect(x - 5f, baseY, x + 5f, roofY, ShedColor);
                p.Line(x, roofY - 30f, x - 22f, roofY, 3f, ShedColor);
                p.Line(x, roofY - 30f, x + 22f, roofY, 3f, ShedColor);
            }
            // A little waiting room with a warm window.
            p.Rect(x0 + len * 0.3f, baseY, x0 + len * 0.62f, roofY - 6f, ShedColor);
            p.Rect(x0 + len * 0.38f, baseY + 60f, x0 + len * 0.47f, baseY + 110f, Palette.Lantern.WithAlpha(0.7f));
            lp.Glow(x0 + len * 0.425f, baseY + 85f, 50f, Palette.Lantern, 0.4f);
            // Lamp posts beyond the canopy.
            for (int side = 0; side < 2; side++)
            {
                float lx = side == 0 ? x0 - w * 0.08f : x0 + len + w * 0.08f;
                p.Rect(lx - 3f, baseY, lx + 3f, baseY + h * 0.3f, ShedColor);
                p.Line(lx, baseY + h * 0.3f, lx + 18f, baseY + h * 0.3f, 3f, ShedColor);
                Lamp(p, lp, lx + 18f, baseY + h * 0.3f - 8f, lamps, Palette.Lantern, 55f);
            }
            // Name board.
            float nx = x0 + len * 0.8f;
            p.Rect(nx - 60f, roofY + 56f, nx + 60f, roofY + 80f, ShedColor);
            p.Line(nx - 40f, roofY + 46f, nx - 40f, roofY + 56f, 2f, ShedColor);
            p.Line(nx + 40f, roofY + 46f, nx + 40f, roofY + 56f, 2f, ShedColor);
        }

        /// <summary>A glass vault: a broad barrel roof of panes catching the moon, on slender columns.</summary>
        private static void ShedGlass(Painter p, Painter lp, int w, int h, Rng rng, List<Vec2> lamps)
        {
            float baseY = h * 0.2f, cx = w * rng.Range(0.32f, 0.45f), span = w * 0.62f, spring = h * 0.42f, rise = h * 0.2f;
            Vec2 At(float t) => new Vec2(cx - span * 0.5f + t * span, baseY + spring + MathUtil.Sin(t * MathUtil.Pi) * rise);
            // Panes: faint moonlit glass between the ribs.
            for (int i = 0; i < 24; i++)
            {
                Vec2 a = At(i / 24f), b = At((i + 1) / 24f);
                Rgba glass = Palette.Moonlight.WithAlpha(0.05f + (i % 3 == 0 ? 0.04f : 0f));
                p.Polygon(new[] { new Vec2(a.x, a.y - 3f), new Vec2(b.x, b.y - 3f), new Vec2(b.x, b.y - 28f), new Vec2(a.x, a.y - 28f) }, glass);
            }
            var rib = new List<Vec2>();
            for (int i = 0; i <= 48; i++) rib.Add(At(i / 48f));
            p.Polyline(rib, 6f, ShedColor);
            for (int i = 0; i <= 24; i++)
            {
                Vec2 a = At(i / 24f);
                p.Line(a.x, a.y, a.x, a.y - 30f, 2f, ShedColor);
            }
            var lower = new List<Vec2>();
            for (int i = 0; i <= 48; i++) { Vec2 a = At(i / 48f); lower.Add(new Vec2(a.x, a.y - 30f)); }
            p.Polyline(lower, 3f, ShedColor);
            int columns = 8;
            for (int i = 0; i <= columns; i++)
            {
                float t = i / (float)columns;
                Vec2 top = At(t);
                p.Rect(top.x - 3f, baseY, top.x + 3f, top.y - 30f, ShedColor);
                if (i < columns && i % 2 == 0)
                {
                    Vec2 m = At(t + 0.5f / columns);
                    p.Line(m.x, m.y - 30f, m.x, m.y - 110f, 1.5f, ShedColor);
                    Lamp(p, lp, m.x, m.y - 116f, lamps, Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.5f), 65f);
                }
            }
            Clock(p, lp, cx, baseY + spring + rise - 60f, 20f);
        }

        /// <summary>The classic arched iron shed (ribs, trusses, hanging lamps and a clock).</summary>
        private static void ShedIron(Painter p, Painter lp, int w, int h, Rng rng, List<Vec2> lamps)
        {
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
    }
}
