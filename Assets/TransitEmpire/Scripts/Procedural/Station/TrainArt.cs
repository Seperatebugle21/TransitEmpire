using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Side views of every train class (nose to the right): steam engines with their real wheel
    /// arrangement, diesels, electrics, streamliners and maglevs, each in its railway's livery.
    /// Bodies get a soft top-lit shading and a moonlit roof edge so they sit in the dusk scenes.
    /// </summary>
    public static class TrainArt
    {
        public const int Height = 96;

        private static readonly Rgba Dark = Rgba.Hex("#0B1219");
        private static readonly Rgba Wheel = Rgba.Hex("#06090D");
        private static readonly Rgba Steel = Rgba.Hex("#3A454E");
        private static readonly Rgba Glass = Rgba.Hex("#9FB4C2");

        public static Rgba Colour(int rgb) => new Rgba(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        /// <summary>The locomotive or leading car. Its width depends on the design (tenders, long noses).</summary>
        public static Image Locomotive(TrainClass c)
        {
            var rng = new Rng(c.Seed);
            int length = LocomotiveLength(c);
            var img = new Image(length, Height);
            var p = new Painter(img);
            var k = new Kit(c, p, length, rng);
            switch (c.Generation)
            {
                case 0: Steam(k); break;
                case 1: Diesel(k); break;
                case 2: Electric(k); break;
                case 3: Streamliner(k); break;
                default: Maglev(k); break;
            }
            Shade(img, c.Generation >= 3 ? 0.22f : 0.3f);
            return img;
        }

        /// <summary>A carriage that matches the class (coach, unit car or streamlined section).</summary>
        public static Image Carriage(TrainClass c)
        {
            var rng = new Rng(MathUtil.Hash(c.Seed, 0xCA2));
            int length = 260;
            var img = new Image(length, Height);
            var p = new Painter(img);
            var k = new Kit(c, p, length, rng);
            Coach(k);
            Shade(img, c.Generation >= 3 ? 0.22f : 0.3f);
            return img;
        }

        public static int LocomotiveLength(TrainClass c)
        {
            switch (c.Generation)
            {
                case 0: return c.Family == 1 ? 230 : c.Family == 2 ? 380 : 350;
                case 1: return c.Family == 2 ? 270 : 260;
                case 2: return c.Family == 1 ? 300 : c.Family == 2 ? 270 : 250;
                case 3: return c.Family == 2 ? 330 : 300;
                default: return 310;
            }
        }

        // ------------------------------------------------------------------ shared

        private sealed class Kit
        {
            public readonly TrainClass C;
            public readonly Painter P;
            public readonly int L;
            public readonly Rng R;
            public readonly Rgba Body, Trim, Roof;
            public readonly float Rail = 6f;

            public Kit(TrainClass c, Painter p, int length, Rng rng)
            {
                C = c; P = p; L = length; R = rng;
                Body = Colour(c.Body);
                Trim = Colour(c.Trim);
                Roof = Colour(c.Roof);
            }

            public Rgba Lit(float a = 0.6f) => Palette.Lantern.WithAlpha(a);
        }

        /// <summary>Top-lit shading over everything painted (darker underneath), plus a moonlit edge on top.</summary>
        private static void Shade(Image img, float depth)
        {
            int w = img.Width, h = img.Height;
            for (int x = 0; x < w; x++)
            {
                bool edge = false;
                for (int y = h - 1; y >= 0; y--)
                {
                    int i = y * w + x;
                    Rgba c = img.Pixels[i];
                    if (c.a <= 0.01f) { edge = false; continue; }
                    float t = y / (float)(h - 1);
                    float k = 1f - depth + depth * 1.25f * t;
                    c.r *= k; c.g *= k; c.b *= k;
                    if (!edge && c.a > 0.5f)
                    {
                        // The first opaque pixel from above catches the moon.
                        c = Rgba.Lerp(c, Palette.Moonlight.WithAlpha(c.a), 0.35f);
                        edge = true;
                    }
                    img.Pixels[i] = c;
                }
            }
        }

        private static void WheelAt(Kit k, float x, float r, bool spokes)
        {
            float y = k.Rail + r;
            k.P.Circle(x, y, r, Wheel);
            k.P.Ring(x, y, r - 1.5f, 1.6f, Steel);
            if (spokes && r > 9f)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathUtil.Pi / 3f;
                    k.P.Line(x, y, x + MathUtil.Cos(a) * (r - 3f), y + MathUtil.Sin(a) * (r - 3f), 1.4f, Steel.WithAlpha(0.8f));
                }
            }
            k.P.Circle(x, y, Math.Max(2f, r * 0.22f), Steel);
        }

        private static void Bogie(Kit k, float cx, int axles, float r)
        {
            float span = (axles - 1) * r * 2.4f;
            k.P.RoundedRect(cx - span * 0.5f - r * 1.1f, k.Rail + r * 0.6f, cx + span * 0.5f + r * 1.1f, k.Rail + r * 1.7f, 3f, Dark);
            for (int i = 0; i < axles; i++) WheelAt(k, cx - span * 0.5f + i * r * 2.4f, r, false);
        }

        private static void Windows(Kit k, float x0, float x1, float y0, float y1, int count, float gapRatio, float litChance)
        {
            float step = (x1 - x0) / count, w = step * (1f - gapRatio);
            for (int i = 0; i < count; i++)
            {
                float x = x0 + i * step + (step - w) * 0.5f;
                bool lit = k.R.Chance(litChance);
                k.P.RoundedRect(x, y0, x + w, y1, 2.5f, lit ? k.Lit(k.R.Range(0.45f, 0.7f)) : Dark.WithAlpha(0.85f));
            }
        }

        /// <summary>
        /// Glass just under the body's top edge between x0 and x1, following whatever shape the nose
        /// has (scans the painted silhouette column by column).
        /// </summary>
        private static void Windscreen(Kit k, float x0, float x1, float inset, float depth, float floor)
        {
            Image img = k.P.Target;
            Rgba glass = Glass.WithAlpha(0.55f);
            for (int x = Math.Max(0, (int)x0); x <= Math.Min(img.Width - 1, (int)x1); x++)
            {
                int top = -1;
                for (int y = img.Height - 1; y >= 0; y--)
                    if (img.Pixels[y * img.Width + x].a > 0.6f) { top = y; break; }
                if (top < 0) continue;
                float hi = top - inset, lo = Math.Max(floor, hi - depth);
                // Fade the ends so the pane has soft corners.
                float edge = MathUtil.Clamp01(Math.Min(x - x0, x1 - x) / 4f);
                for (int y = (int)lo; y <= (int)hi; y++) img.Blend(x, y, glass, edge);
            }
        }

        private static void Headlamp(Kit k, float x, float y)
        {
            k.P.Glow(x, y, 34f, Palette.Lantern, 0.85f);
            k.P.Circle(x, y, 3.6f, Rgba.Lerp(Palette.Lantern, Rgba.White, 0.55f));
        }

        private static void Pantograph(Kit k, float x, float roof, bool singleArm)
        {
            float top = Height - 3f;
            k.P.Rect(x - 10, roof, x + 10, roof + 3, Dark);
            if (singleArm)
            {
                k.P.Line(x - 8, roof + 3, x + 6, roof + (top - roof) * 0.55f, 2f, Dark);
                k.P.Line(x + 6, roof + (top - roof) * 0.55f, x - 4, top - 4, 2f, Dark);
            }
            else
            {
                k.P.Line(x - 14, roof + 3, x, top - 6, 2f, Dark);
                k.P.Line(x + 14, roof + 3, x, top - 6, 2f, Dark);
                k.P.Line(x - 14, top - 10, x, roof + 8, 1.4f, Dark);
                k.P.Line(x + 14, top - 10, x, roof + 8, 1.4f, Dark);
            }
            k.P.Line(x - 16, top - 4, x + 16, top - 4, 2.6f, Dark);
        }

        // ------------------------------------------------------------------ steam

        private static void Steam(Kit k)
        {
            TrainClass c = k.C;
            bool tank = c.Family == 1, mountain = c.Family == 2;
            float L = k.L;
            float tenderLen = tank ? 0f : (mountain ? 118f : 110f);
            float e0 = tenderLen + (tank ? 4f : 10f), e1 = L - 6f;      // engine extent
            float driverR = tank ? 13f : mountain ? 11f : 17f;
            float smallR = 7.5f;
            float boilerY0 = k.Rail + (tank ? 34f : mountain ? 34f : 40f), boilerY1 = boilerY0 + (tank ? 30f : 32f);
            float runY = boilerY0 - 3f;
            float cabX0 = e0, cabX1 = e0 + (tank ? 46f : 52f);

            // Tender: coal heap, lined panels and its own wheels.
            if (!tank)
            {
                float t0 = 4f, t1 = tenderLen;
                k.P.RoundedRect(t0, k.Rail + 16f, t1, k.Rail + 58f, 4f, k.Body);
                k.P.RoundedRectOutline(t0 + 6f, k.Rail + 22f, t1 - 6f, k.Rail + 52f, 3f, 1.6f, k.Trim.WithAlpha(0.8f));
                for (int i = 0; i < 5; i++) k.P.Circle(t0 + 14f + i * (t1 - t0 - 28f) / 4f, k.Rail + 59f + k.R.Range(0f, 4f), k.R.Range(7f, 11f), Dark);
                int axles = mountain ? 4 : 3;
                for (int i = 0; i < axles; i++) WheelAt(k, t0 + 18f + i * (t1 - t0 - 36f) / (axles - 1), smallR + 1.5f, false);
                k.P.Rect(t0, k.Rail + 13f, t1, k.Rail + 17f, Dark);
            }

            // Frame and running board.
            k.P.Rect(e0, k.Rail + 12f, e1, k.Rail + 18f, Dark);
            k.P.Rect(cabX1 - 6f, runY, e1 - 4f, runY + 3f, Dark);
            k.P.Rect(cabX1 - 6f, runY - 1f, e1 - 4f, runY, k.Trim.WithAlpha(0.6f));

            // Boiler and smokebox.
            float smokeX0 = e1 - 34f;
            k.P.RoundedRect(cabX1 - 4f, boilerY0, smokeX0 + 2f, boilerY1, 12f, k.Body);
            k.P.RoundedRect(smokeX0, boilerY0 - 2f, e1 - 2f, boilerY1 + 1f, 8f, Dark);
            k.P.Circle(e1 - 2f, (boilerY0 + boilerY1) * 0.5f, 3f, Steel);
            // Boiler bands in the trim colour.
            int bands = 3 + k.R.Range(0, 2);
            for (int i = 1; i <= bands; i++)
            {
                float bx = cabX1 + (smokeX0 - cabX1) * i / (bands + 1f);
                k.P.Line(bx, boilerY0 + 1f, bx, boilerY1 - 1f, 1.6f, k.Trim.WithAlpha(0.8f));
            }
            // Chimney (tall and thin early, short and stout on the big engines), domes and whistle.
            float chimX = smokeX0 + 16f;
            float chimH = mountain ? 11f : k.R.Range(12f, 20f);
            k.P.Rect(chimX - 6f, boilerY1 - 2f, chimX + 6f, boilerY1 + chimH, Dark);
            k.P.Rect(chimX - 8.5f, boilerY1 + chimH - 3f, chimX + 8.5f, boilerY1 + chimH + 2f, Dark);
            int domes = k.R.Chance(0.5f) ? 2 : 1;
            for (int i = 0; i < domes; i++)
            {
                float dx = cabX1 + (smokeX0 - cabX1) * (domes == 1 ? 0.45f : 0.3f + i * 0.35f);
                k.P.RoundedRect(dx - 8f, boilerY1 - 2f, dx + 8f, boilerY1 + 9f, 6f, i == 0 && k.R.Chance(0.5f) ? Rgba.Hex("#8C7449") : k.Body);
            }
            k.P.Rect(cabX1 + 4f, boilerY1, cabX1 + 7f, boilerY1 + 8f, Rgba.Hex("#8C7449"));

            // Smoke deflectors on some express engines.
            if (c.Family == 0 && k.R.Chance(0.45f))
                k.P.Polygon(new[] { new Vec2(smokeX0 - 2f, runY), new Vec2(e1 - 6f, runY), new Vec2(e1 - 10f, boilerY1 + 4f), new Vec2(smokeX0 + 2f, boilerY1 + 6f) }, k.Body.Scaled(0.8f).WithAlpha(0.95f));

            // Side tanks and coal bunker on tank engines.
            if (tank)
            {
                k.P.RoundedRect(cabX1 - 2f, k.Rail + 18f, cabX1 + (smokeX0 - cabX1) * 0.75f, boilerY0 + 16f, 3f, k.Body);
                k.P.RoundedRectOutline(cabX1 + 4f, k.Rail + 22f, cabX1 + (smokeX0 - cabX1) * 0.75f - 6f, boilerY0 + 11f, 2f, 1.5f, k.Trim.WithAlpha(0.8f));
                k.P.RoundedRect(4f, k.Rail + 16f, cabX0 + 4f, k.Rail + 52f, 3f, k.Body);
                for (int i = 0; i < 3; i++) k.P.Circle(10f + i * 9f, k.Rail + 53f + k.R.Range(0f, 3f), 6f, Dark);
            }

            // Cab: windows (one lit by the firebox), lined panel, overhanging roof.
            float cabTop = k.Rail + 74f;
            k.P.Rect(cabX0, k.Rail + 16f, cabX1, cabTop, k.Body);
            k.P.Rect(cabX0 - 5f, cabTop, cabX1 + 4f, cabTop + 5f, k.Roof);
            k.P.RoundedRect(cabX0 + 8f, cabTop - 24f, cabX0 + 22f, cabTop - 8f, 3f, k.Lit(0.75f));
            k.P.RoundedRect(cabX1 - 18f, cabTop - 24f, cabX1 - 6f, cabTop - 8f, 3f, Glass.WithAlpha(0.35f));
            k.P.RoundedRectOutline(cabX0 + 5f, k.Rail + 22f, cabX1 - 5f, cabTop - 30f, 2f, 1.5f, k.Trim.WithAlpha(0.8f));
            k.P.Glow(cabX0 + 15f, cabTop - 16f, 26f, Palette.Lantern, 0.35f);

            // Wheels: leading truck, coupled drivers with their rods, trailing truck.
            int drivers = Math.Max(2, c.Driving / 2), leading = c.Leading / 2, trailing = c.Trailing / 2;
            float wheelEnd = e1 - 12f, wheelStart = cabX0 + 8f;
            float x = wheelEnd - smallR;
            var leadX = new List<float>();
            for (int i = 0; i < leading; i++) { leadX.Add(x); x -= smallR * 2.4f; }
            float driverZoneEnd = leading > 0 ? x - driverR * 0.3f : wheelEnd - driverR;
            float trailZone = trailing * smallR * 2.4f;
            float driverZoneStart = wheelStart + trailZone + driverR;
            float spacing = drivers > 1 ? Math.Min(driverR * 2.25f, (driverZoneEnd - driverZoneStart) / (drivers - 1)) : 0f;
            var drv = new List<float>();
            for (int i = 0; i < drivers; i++) drv.Add(driverZoneEnd - i * spacing);
            foreach (float lx in leadX) WheelAt(k, lx, smallR, false);
            for (int i = 0; i < trailing; i++) WheelAt(k, wheelStart + smallR + i * smallR * 2.4f, smallR, false);
            foreach (float dx in drv) WheelAt(k, dx, driverR, true);
            // Cylinder ahead of the drivers, connecting and coupling rods.
            float cylX = Math.Min(e1 - 16f, drv[0] + driverR + 14f);
            k.P.RoundedRect(cylX - 12f, k.Rail + 10f, cylX + 10f, k.Rail + 24f, 3f, Dark);
            float rodY = k.Rail + driverR - driverR * 0.35f;
            k.P.Line(drv[drv.Count - 1], rodY, drv[0], rodY, 3f, Steel);
            k.P.Line(cylX - 8f, k.Rail + 17f, drv[Math.Min(1, drv.Count - 1)], rodY, 2.6f, Steel);

            // Buffer beam, lamp and a red lining on the beam.
            k.P.Rect(e1 - 4f, k.Rail + 12f, e1 + 2f, k.Rail + 26f, Rgba.Hex("#6E2B26"));
            Headlamp(k, e1 - 4f, boilerY0 - 6f);
        }

        // ------------------------------------------------------------------ diesel

        private static void Diesel(Kit k)
        {
            float L = k.L, y0 = k.Rail + 18f;
            switch (k.C.Family)
            {
                case 0:
                {
                    // Hood unit: narrow long hood, cab set towards the rear, walkway and handrails.
                    float hoodTop = y0 + 40f, cabX0 = L * 0.18f, cabX1 = cabX0 + 46f;
                    k.P.Rect(6f, y0 - 3f, L - 6f, y0 + 2f, Dark);
                    k.P.RoundedRect(12f, y0, cabX0 + 2f, hoodTop - 6f, 4f, k.Body);
                    k.P.RoundedRect(cabX1 - 2f, y0, L - 14f, hoodTop, 5f, k.Body);
                    k.P.Rect(cabX0, y0, cabX1, y0 + 62f, k.Body);
                    k.P.Rect(cabX0 - 3f, y0 + 62f, cabX1 + 3f, y0 + 66f, k.Roof);
                    k.P.RoundedRect(cabX0 + 8f, y0 + 40f, cabX1 - 8f, y0 + 56f, 3f, k.Lit(0.6f));
                    for (int i = 0; i < 9; i++) k.P.Line(cabX1 + 14f + i * 6f, y0 + 10f, cabX1 + 14f + i * 6f, hoodTop - 8f, 1.4f, Dark.WithAlpha(0.6f));
                    k.P.Rect(6f, y0 + 8f, L - 8f, y0 + 11f, k.Trim);
                    k.P.Line(cabX1 + 4f, y0 + 6f, L - 18f, y0 + 6f, 1.2f, Steel);
                    for (int i = 0; i < 2; i++) k.P.Rect(L * 0.55f + i * 30f, hoodTop, L * 0.55f + i * 30f + 8f, hoodTop + 6f, Dark);
                    Bogie(k, L * 0.27f, 3, 9f);
                    Bogie(k, L * 0.75f, 3, 9f);
                    Headlamp(k, L - 14f, hoodTop - 8f);
                    break;
                }
                case 1:
                {
                    // Cab unit: full-width body and a rounded "bulldog" nose.
                    float top = y0 + 58f, noseX = L - 58f;
                    var body = new List<Vec2> { new Vec2(8f, y0), new Vec2(L - 6f, y0) };
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = i / 10f;
                        body.Add(new Vec2(L - 6f - (1f - MathUtil.Cos(t * MathUtil.Pi * 0.5f)) * 44f, y0 + MathUtil.Sin(t * MathUtil.Pi * 0.5f) * (top - y0)));
                    }
                    body.Add(new Vec2(8f, top));
                    k.P.Polygon(body, k.Body);
                    k.P.Polygon(new[] { new Vec2(noseX + 6f, top - 20f), new Vec2(noseX + 30f, top - 20f), new Vec2(noseX + 18f, top - 4f), new Vec2(noseX + 6f, top - 4f) }, Glass.WithAlpha(0.45f));
                    // A sweeping stripe that narrows into the nose.
                    k.P.Polygon(new[] { new Vec2(8f, y0 + 16f), new Vec2(noseX, y0 + 16f), new Vec2(L - 12f, y0 + 8f), new Vec2(L - 14f, y0 + 14f), new Vec2(noseX, y0 + 22f), new Vec2(8f, y0 + 22f) }, k.Trim);
                    for (int i = 0; i < 4; i++) k.P.Circle(40f + i * 34f, y0 + 38f, 6f, i == 1 ? k.Lit(0.55f) : Dark.WithAlpha(0.8f));
                    k.P.Rect(8f, top, noseX, top + 3f, k.Roof);
                    Bogie(k, L * 0.25f, 3, 9f);
                    Bogie(k, L * 0.72f, 3, 9f);
                    Headlamp(k, L - 22f, top - 30f);
                    break;
                }
                default:
                {
                    // Railcar: a passenger body with its own engine underneath.
                    float top = y0 + 56f;
                    k.P.RoundedRect(6f, y0, L - 6f, top, 10f, k.Body);
                    k.P.Rect(6f, y0 + 6f, L - 6f, y0 + 10f, k.Trim);
                    Windows(k, 24f, L - 56f, y0 + 28f, top - 10f, 7, 0.22f, 0.75f);
                    k.P.RoundedRect(L - 42f, y0 + 28f, L - 12f, top - 8f, 4f, Glass.WithAlpha(0.4f));
                    k.P.Rect(L * 0.42f, y0 - 8f, L * 0.62f, y0, Dark);
                    k.P.Rect(6f, top, L - 6f, top + 4f, k.Roof);
                    k.P.Rect(L * 0.3f, top + 4f, L * 0.3f + 10f, top + 12f, Dark);
                    Bogie(k, 46f, 2, 9f);
                    Bogie(k, L - 50f, 2, 9f);
                    Headlamp(k, L - 10f, y0 + 18f);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ electric

        private static void Electric(Kit k)
        {
            float L = k.L, y0 = k.Rail + 18f;
            bool singleArm = k.R.Chance(0.5f);
            switch (k.C.Family)
            {
                case 0:
                {
                    float top = y0 + 56f;
                    k.P.RoundedRect(8f, y0, L - 8f, top, 4f, k.Body);
                    k.P.Rect(8f, top, L - 8f, top + 4f, k.Roof);
                    k.P.RoundedRect(L - 34f, y0 + 32f, L - 14f, top - 8f, 3f, Glass.WithAlpha(0.45f));
                    k.P.RoundedRect(14f, y0 + 32f, 34f, top - 8f, 3f, k.Lit(0.55f));
                    for (int i = 0; i < 6; i++) k.P.Rect(52f + i * 26f, y0 + 34f, 66f + i * 26f, y0 + 46f, Dark.WithAlpha(0.7f));
                    for (int i = 0; i < 12; i++) k.P.Line(56f + i * 12f, y0 + 10f, 56f + i * 12f, y0 + 26f, 1.4f, Dark.WithAlpha(0.5f));
                    k.P.Rect(8f, y0 + 4f, L - 8f, y0 + 7f, k.Trim);
                    Pantograph(k, L * 0.25f, top + 4f, singleArm);
                    Pantograph(k, L * 0.75f, top + 4f, singleArm);
                    for (int i = 0; i < 3; i++) k.P.Circle(L * 0.4f + i * 18f, top + 7f, 3f, Steel);
                    Bogie(k, L * 0.25f, 2, 11f);
                    Bogie(k, L * 0.75f, 2, 11f);
                    Headlamp(k, L - 12f, y0 + 18f);
                    break;
                }
                case 1:
                {
                    // Articulated: a tall centre cab between long sloping hoods, jackshaft drive.
                    float cab0 = L * 0.38f, cab1 = L * 0.62f, cabTop = y0 + 58f, hoodTop = y0 + 34f;
                    k.P.Polygon(new[] { new Vec2(10f, y0), new Vec2(cab0, y0), new Vec2(cab0, hoodTop), new Vec2(26f, hoodTop - 2f), new Vec2(10f, hoodTop - 14f) }, k.Body);
                    k.P.Polygon(new[] { new Vec2(cab1, y0), new Vec2(L - 10f, y0), new Vec2(L - 10f, hoodTop - 14f), new Vec2(L - 26f, hoodTop - 2f), new Vec2(cab1, hoodTop) }, k.Body);
                    k.P.Rect(cab0 - 2f, y0, cab1 + 2f, cabTop, k.Body);
                    k.P.Rect(cab0 - 6f, cabTop, cab1 + 6f, cabTop + 4f, k.Roof);
                    Windows(k, cab0 + 6f, cab1 - 6f, y0 + 34f, cabTop - 8f, 3, 0.3f, 0.7f);
                    for (int i = 0; i < 6; i++) k.P.Line(24f + i * 10f, y0 + 8f, 24f + i * 10f, hoodTop - 8f, 1.3f, Dark.WithAlpha(0.6f));
                    k.P.Rect(10f, y0 + 4f, L - 10f, y0 + 7f, k.Trim);
                    Pantograph(k, L * 0.5f, cabTop + 4f, singleArm);
                    for (int i = 0; i < 3; i++) WheelAt(k, 28f + i * 26f, 10f, true);
                    for (int i = 0; i < 3; i++) WheelAt(k, L - 28f - i * 26f, 10f, true);
                    k.P.Line(28f, k.Rail + 7f, 80f, k.Rail + 7f, 3f, Steel);
                    k.P.Line(L - 80f, k.Rail + 7f, L - 28f, k.Rail + 7f, 3f, Steel);
                    Headlamp(k, L - 12f, hoodTop - 18f);
                    break;
                }
                default:
                {
                    // Multiple unit: flat front, big windscreen, doors picked out in the trim colour.
                    float top = y0 + 58f;
                    k.P.RoundedRect(6f, y0, L - 6f, top, 6f, k.Body);
                    k.P.Rect(6f, top, L - 6f, top + 4f, k.Roof);
                    k.P.RoundedRect(L - 36f, y0 + 26f, L - 10f, top - 6f, 4f, Glass.WithAlpha(0.45f));
                    k.P.Rect(L - 32f, top - 16f, L - 14f, top - 9f, k.Lit(0.85f));
                    Windows(k, 20f, L - 60f, y0 + 28f, top - 10f, 6, 0.25f, 0.75f);
                    for (int i = 0; i < 2; i++)
                    {
                        float dx = 54f + i * 110f;
                        k.P.Rect(dx, y0 + 4f, dx + 18f, top - 6f, k.Trim.WithAlpha(0.9f));
                        k.P.Rect(dx + 8.5f, y0 + 4f, dx + 9.5f, top - 6f, Dark);
                    }
                    Pantograph(k, L * 0.45f, top + 4f, true);
                    Bogie(k, 44f, 2, 9f);
                    Bogie(k, L - 48f, 2, 9f);
                    Headlamp(k, L - 10f, y0 + 14f);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ streamliners and maglevs

        private static void Streamliner(Kit k)
        {
            float L = k.L, y0 = k.Rail + 16f, top = y0 + 54f;
            float noseLen = k.C.Family == 2 ? 120f : k.C.Family == 1 ? 70f : 78f;
            float noseX = L - noseLen;
            // Outline: along the bottom, up the chin to the nose tip, then over the nose back to the roof.
            float tipY = k.C.Family == 1 ? y0 + 4f : k.C.Family == 2 ? y0 + (top - y0) * 0.12f : y0 + (top - y0) * 0.3f;
            var outline = new List<Vec2> { new Vec2(8f, y0), new Vec2(noseX + noseLen * 0.55f, y0), new Vec2(L - 4f, tipY) };
            for (int i = 16; i >= 0; i--)
            {
                float t = i / 16f;
                float x = noseX + t * (noseLen - 4f);
                float yy;
                switch (k.C.Family)
                {
                    case 1: yy = tipY + (top - tipY) * (1f - t); break;                              // straight wedge
                    case 2: yy = top - (top - tipY) * MathUtil.Pow(t, 1.6f); break;                  // long, low beak
                    default: yy = tipY + (top - tipY) * MathUtil.Cos(t * MathUtil.Pi * 0.5f); break; // round bullet
                }
                outline.Add(new Vec2(x, yy));
            }
            outline.Add(new Vec2(8f, top));
            k.P.Polygon(outline, k.Body);
            // Skirt over the wheels, a dark window band with lit windows, and the livery stripe.
            k.P.Rect(8f, y0 - 6f, noseX + noseLen * 0.4f, y0 + 4f, k.Roof);
            k.P.Rect(14f, y0 + 26f, noseX - 4f, top - 10f, Dark.WithAlpha(0.85f));
            Windows(k, 20f, noseX - 10f, y0 + 29f, top - 13f, 5, 0.3f, 0.85f);
            k.P.Rect(8f, y0 + 12f, noseX + noseLen * 0.55f, y0 + 17f, k.Trim);
            // Cab window following the curve of the nose.
            Windscreen(k, noseX - 4f, noseX + noseLen * (k.C.Family == 2 ? 0.5f : 0.38f), 4f, 11f, y0 + 18f);
            for (int i = 0; i < 2; i++) WheelAt(k, 40f + i * 30f, 8f, false);
            for (int i = 0; i < 2; i++) WheelAt(k, noseX - 40f + i * 30f, 8f, false);
            k.P.Rect(8f, k.Rail + 6f, noseX + noseLen * 0.4f, k.Rail + 12f, k.Roof);
            Headlamp(k, L - 10f - (k.C.Family == 2 ? 0f : noseLen * 0.08f), y0 + (k.C.Family == 2 ? 8f : 14f));
        }

        private static void Maglev(Kit k)
        {
            float L = k.L, y0 = k.Rail + 22f, top = y0 + 48f;
            float noseLen = k.C.Family == 1 ? 70f : k.C.Family == 2 ? 110f : 130f;
            float noseX = L - noseLen;
            var outline = new List<Vec2> { new Vec2(10f, y0 + 6f), new Vec2(16f, y0) };
            switch (k.C.Family)
            {
                case 1:
                    outline.Add(new Vec2(noseX, y0));
                    for (int i = 0; i <= 16; i++)
                    {
                        float a = -MathUtil.Pi * 0.5f + i / 16f * MathUtil.Pi;
                        outline.Add(new Vec2(noseX + MathUtil.Cos(a) * (noseLen - 6f), (y0 + top) * 0.5f + MathUtil.Sin(a) * (top - y0) * 0.5f));
                    }
                    break;
                case 2:
                    outline.Add(new Vec2(L - 6f, y0 + 4f));
                    outline.Add(new Vec2(L - 10f, y0 + 10f));
                    outline.Add(new Vec2(noseX, top));
                    break;
                default:
                    outline.Add(new Vec2(L - 4f, y0 + 8f));
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i / 12f;
                        outline.Add(new Vec2(L - 4f - t * noseLen, y0 + 8f + (top - y0 - 8f) * MathUtil.Pow(t, 0.55f)));
                    }
                    break;
            }
            outline.Add(new Vec2(16f, top));
            outline.Add(new Vec2(10f, top - 6f));
            k.P.Polygon(outline, k.Body);
            k.P.Rect(18f, y0 + 20f, noseX - 6f, top - 10f, Dark.WithAlpha(0.8f));
            k.P.Rect(18f, y0 + 22f, noseX - 6f, top - 12f, Palette.Moonlight.WithAlpha(0.3f));
            Windows(k, 24f, noseX - 12f, y0 + 23f, top - 13f, 8, 0.15f, 0.9f);
            k.P.Rect(14f, y0 + 6f, L - 30f, y0 + 9f, k.Trim);
            k.P.Rect(14f, y0 - 2f, L - 40f, y0 + 1f, Palette.Moonlight.WithAlpha(0.85f));
            Windscreen(k, noseX - 4f, noseX + noseLen * 0.4f, 4f, 10f, y0 + 14f);
            // Floating: a cold glow in the gap above the guideway instead of wheels.
            k.P.Glow(L * 0.45f, y0 - 6f, L * 0.4f, Palette.Moonlight, 0.35f);
            k.P.Rect(6f, k.Rail, L - 6f, k.Rail + 6f, Dark.WithAlpha(0.6f));
            Headlamp(k, L - 8f, y0 + 9f);
        }

        // ------------------------------------------------------------------ carriages

        private static void Coach(Kit k)
        {
            float L = k.L;
            TrainClass c = k.C;
            switch (c.Generation)
            {
                case 0:
                {
                    // Panelled coach with lining, small windows and (on some railways) a clerestory roof.
                    float y0 = k.Rail + 18f, top = y0 + 52f;
                    k.P.RoundedRect(8f, y0, L - 8f, top, 4f, k.Body);
                    k.P.RoundedRect(4f, top, L - 4f, top + 6f, 3f, k.Roof);
                    if (k.R.Chance(0.5f)) k.P.Rect(L * 0.2f, top + 5f, L * 0.8f, top + 11f, k.Roof);
                    int panels = 6;
                    float pw = (L - 32f) / panels;
                    for (int i = 0; i < panels; i++)
                    {
                        float x = 16f + i * pw;
                        k.P.RoundedRectOutline(x + 3f, y0 + 6f, x + pw - 3f, top - 6f, 2f, 1.3f, k.Trim.WithAlpha(0.75f));
                        k.P.RoundedRect(x + 8f, y0 + 26f, x + pw - 8f, top - 10f, 4f, k.R.Chance(0.7f) ? k.Lit(k.R.Range(0.45f, 0.7f)) : Dark.WithAlpha(0.85f));
                    }
                    Bogie(k, 42f, 2, 8f);
                    Bogie(k, L - 42f, 2, 8f);
                    break;
                }
                case 1:
                case 2:
                {
                    bool unit = c.Family == 2;
                    float y0 = k.Rail + 18f, top = y0 + (unit ? 58f : 54f);
                    k.P.RoundedRect(6f, y0, L - 6f, top, unit ? 6f : 8f, k.Body);
                    k.P.Rect(6f, top, L - 6f, top + 4f, k.Roof);
                    k.P.Rect(6f, y0 + 6f, L - 6f, y0 + 10f, k.Trim);
                    Windows(k, 22f, L - 22f, y0 + 28f, top - 10f, 7, 0.24f, 0.75f);
                    if (unit)
                        for (int i = 0; i < 2; i++)
                        {
                            float dx = 46f + i * (L - 110f);
                            k.P.Rect(dx, y0 + 4f, dx + 18f, top - 6f, k.Trim.WithAlpha(0.9f));
                            k.P.Rect(dx + 8.5f, y0 + 4f, dx + 9.5f, top - 6f, Dark);
                        }
                    Bogie(k, 40f, 2, 8.5f);
                    Bogie(k, L - 40f, 2, 8.5f);
                    break;
                }
                case 3:
                {
                    float y0 = k.Rail + 16f, top = y0 + 54f;
                    k.P.RoundedRect(4f, y0, L - 4f, top, 14f, k.Body);
                    k.P.Rect(4f, y0 - 6f, L - 4f, y0 + 4f, k.Roof);
                    k.P.Rect(10f, y0 + 26f, L - 10f, top - 10f, Dark.WithAlpha(0.85f));
                    Windows(k, 16f, L - 16f, y0 + 29f, top - 13f, 6, 0.28f, 0.85f);
                    k.P.Rect(4f, y0 + 12f, L - 4f, y0 + 17f, k.Trim);
                    for (int i = 0; i < 2; i++) WheelAt(k, 34f + i * 26f, 8f, false);
                    for (int i = 0; i < 2; i++) WheelAt(k, L - 60f + i * 26f, 8f, false);
                    k.P.Rect(4f, k.Rail + 6f, L - 4f, k.Rail + 12f, k.Roof);
                    break;
                }
                default:
                {
                    float y0 = k.Rail + 22f, top = y0 + 48f;
                    k.P.RoundedRect(6f, y0, L - 6f, top, 16f, k.Body);
                    k.P.Rect(12f, y0 + 20f, L - 12f, top - 10f, Dark.WithAlpha(0.8f));
                    k.P.Rect(12f, y0 + 22f, L - 12f, top - 12f, Palette.Moonlight.WithAlpha(0.3f));
                    Windows(k, 16f, L - 16f, y0 + 23f, top - 13f, 9, 0.14f, 0.9f);
                    k.P.Rect(10f, y0 + 6f, L - 10f, y0 + 9f, k.Trim);
                    k.P.Rect(10f, y0 - 2f, L - 10f, y0 + 1f, Palette.Moonlight.WithAlpha(0.85f));
                    k.P.Glow(L * 0.5f, y0 - 6f, L * 0.45f, Palette.Moonlight, 0.3f);
                    k.P.Rect(4f, k.Rail, L - 4f, k.Rail + 6f, Dark.WithAlpha(0.6f));
                    break;
                }
            }
        }
    }
}
