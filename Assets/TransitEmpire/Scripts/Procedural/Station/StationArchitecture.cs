using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Paints a station building in the foreground silhouette layer of the diorama: one of twelve
    /// architectures, built in one of six national manners (roofs, windows, ornaments and lamp
    /// light differ), at a grade that sets its size: a wayside halt is a shelter at one end of the
    /// platform, a grand terminus fills the scene. Lit windows and lamps go to a separate light
    /// layer that is blurred and added on top.
    /// </summary>
    public static class StationArchitecture
    {
        private static readonly Rgba Ink = Rgba.Hex("#070B10");
        private static readonly Rgba Edge = Rgba.Hex("#1B2833");

        private sealed class Ctx
        {
            public Painter P, Lp;
            public int W, H;
            public float Base;
            public StationType T;
            public Rng R;
            public List<Vec2> Lamps;
            /// <summary>When set, clock faces are painted without hands and recorded here.</summary>
            public List<Dial> Clocks;
            public int Culture => T.Culture;
            public int Grade => T.Grade;
            /// <summary>Size factor for the grade: 0.7 wayside … 1.15 grand.</summary>
            public float S => 0.7f + T.Grade * 0.15f;
            public Rgba LampColour =>
                Culture == 3 ? Rgba.Hex("#E9A15E") : Culture == 4 ? Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.2f) : Palette.Lantern;
        }

        public static void Draw(Painter p, Painter lp, int w, int h, StationType type, Rng rng, List<Vec2> lamps, List<Dial> clocks = null)
        {
            var c = new Ctx { P = p, Lp = lp, W = w, H = h, Base = h * 0.2f, T = type, R = rng, Lamps = lamps, Clocks = clocks };
            switch (type.Archetype)
            {
                case StationCatalog.Halt: Halt(c); break;
                case StationCatalog.TimberDepot: Depot(c, true); break;
                case StationCatalog.BrickStation: Depot(c, false); break;
                case StationCatalog.IronShed: IronShed(c); break;
                case StationCatalog.GothicHall: Gothic(c); break;
                case StationCatalog.GlassArcade: GlassVault(c); break;
                case StationCatalog.ClockTower: ClockTower(c); break;
                case StationCatalog.Rotunda: Rotunda(c); break;
                case StationCatalog.Harbour: Harbour(c); break;
                case StationCatalog.Chalet: Chalet(c); break;
                case StationCatalog.Arcade: Arcade(c); break;
                default: Concrete(c); break;
            }
        }

        // ------------------------------------------------------------------ national manners

        /// <summary>A roof over x0..x1 starting at y (eaves), in the culture's manner.</summary>
        private static void Roof(Ctx c, float x0, float x1, float y, float rise, bool tiers = false)
        {
            Painter p = c.P;
            float mid = (x0 + x1) * 0.5f, over = 14f * c.S;
            switch (c.Culture)
            {
                case 1: // Northern: steep slate gable, ridge cresting and a dormer.
                    p.Triangle(x0 - over, y, x1 + over, y, mid, y + rise * 1.35f, Ink);
                    // An iron finial on the apex.
                    p.Line(mid, y + rise * 1.35f, mid, y + rise * 1.35f + 16f, 2f, Ink);
                    p.Circle(mid, y + rise * 1.35f + 18f, 3f, Ink);
                    if (x1 - x0 > 160f)
                    {
                        float dx = mid - (x1 - x0) * 0.22f;
                        p.Rect(dx - 16f, y + rise * 0.3f, dx + 16f, y + rise * 0.65f, Ink);
                        p.Triangle(dx - 22f, y + rise * 0.65f, dx + 22f, y + rise * 0.65f, dx, y + rise * 0.9f, Ink);
                        Window(c, dx - 8f, y + rise * 0.36f, 16f, rise * 0.22f, 0.7f);
                    }
                    break;
                case 2: // Southern: low hipped tile roof with a scalloped eave line.
                    p.Polygon(new[] { new Vec2(x0 - over, y), new Vec2(x1 + over, y), new Vec2(x1 - (x1 - x0) * 0.18f, y + rise * 0.6f), new Vec2(x0 + (x1 - x0) * 0.18f, y + rise * 0.6f) }, Ink);
                    for (float x = x0 - over; x < x1 + over; x += 10f) p.Circle(x + 5f, y - 1f, 5f, Ink);
                    break;
                case 3: // Eastern: sweeping roof with upturned eaves; grand buildings stack tiers.
                {
                    int count = tiers ? 1 + Math.Max(1, c.Grade) : 1;
                    float tierY = y, half = (x1 - x0) * 0.5f + over * 2f;
                    for (int t = 0; t < count; t++)
                    {
                        var pts = new List<Vec2>();
                        for (int i = 0; i <= 20; i++)
                        {
                            float u = i / 20f * 2f - 1f;
                            float curve = (float)Math.Pow(Math.Abs(u), 3) * rise * 0.28f;
                            pts.Add(new Vec2(mid + u * half, tierY + curve));
                        }
                        pts.Add(new Vec2(mid + half * 0.55f, tierY + rise * 0.55f));
                        pts.Add(new Vec2(mid - half * 0.55f, tierY + rise * 0.55f));
                        p.Polygon(pts, Ink);
                        // Lanterns hang from the upturned corners.
                        for (int s = -1; s <= 1; s += 2) Lantern(c, mid + s * half * 0.96f, tierY + rise * 0.18f, true);
                        tierY += rise * 0.75f;
                        half *= 0.72f;
                        if (t < count - 1) p.Rect(mid - half * 0.7f, tierY - rise * 0.25f, mid + half * 0.7f, tierY, Ink);
                    }
                    p.Rect(mid - 3f, tierY - rise * 0.25f, mid + 3f, tierY + rise * 0.3f, Ink);
                    break;
                }
                case 4: // Modern: flat roof, a thin overhanging slab and a parapet light strip.
                    p.Rect(x0 - over * 2f, y, x1 + over * 2f, y + 10f * c.S, Ink);
                    c.Lp.Rect(x0, y - 4f, x1, y - 1f, c.LampColour.WithAlpha(0.6f));
                    break;
                case 5: // Canal: stepped gable facing the platform.
                {
                    int steps = 4;
                    float stepW = (x1 - x0) / (steps * 2f), stepH = rise * 1.25f / steps;
                    for (int i = 0; i < steps; i++)
                        p.Rect(x0 + i * stepW, y + i * stepH - 1f, x1 - i * stepW, y + (i + 1) * stepH, Ink);
                    p.Rect(mid - stepW * 0.5f, y + steps * stepH - 1f, mid + stepW * 0.5f, y + steps * stepH + stepH * 0.7f, Ink);
                    // White trim on the steps catches the light.
                    for (int i = 0; i < steps; i++)
                    {
                        p.Line(x0 + i * stepW, y + (i + 1) * stepH, x0 + (i + 1) * stepW, y + (i + 1) * stepH, 2f, Edge);
                        p.Line(x1 - (i + 1) * stepW, y + (i + 1) * stepH, x1 - i * stepW, y + (i + 1) * stepH, 2f, Edge);
                    }
                    break;
                }
                default: // Home: plain gable with a chimney.
                    p.Triangle(x0 - over, y, x1 + over, y, mid, y + rise, Ink);
                    p.Rect(x1 - (x1 - x0) * 0.22f, y + rise * 0.3f, x1 - (x1 - x0) * 0.22f + 14f, y + rise * 0.85f, Ink);
                    break;
            }
        }

        /// <summary>A window in the culture's manner; <paramref name="lit"/> is the chance it is lit.</summary>
        private static void Window(Ctx c, float x, float y, float w, float h, float lit)
        {
            bool on = c.R.Chance(lit);
            Rgba glass = on ? Palette.Lantern.WithAlpha(c.R.Range(0.45f, 0.7f)) : Rgba.Hex("#121B24");
            Painter p = c.P;
            switch (c.Culture)
            {
                case 2: // round-headed
                    p.Rect(x, y, x + w, y + h - w * 0.5f, glass);
                    p.Circle(x + w * 0.5f, y + h - w * 0.5f, w * 0.5f, glass);
                    break;
                case 3: // round moon window or a lattice
                    if (w > h * 0.8f) p.Circle(x + w * 0.5f, y + h * 0.5f, Math.Min(w, h) * 0.5f, glass);
                    else
                    {
                        p.Rect(x, y, x + w, y + h, glass);
                        for (float yy = y + h / 4f; yy < y + h; yy += h / 4f) p.Line(x, yy, x + w, yy, 1.5f, Ink);
                        p.Line(x + w * 0.5f, y, x + w * 0.5f, y + h, 1.5f, Ink);
                    }
                    break;
                case 4: // horizontal strip
                    p.Rect(x - w * 0.3f, y + h * 0.3f, x + w * 1.3f, y + h * 0.7f, glass);
                    break;
                case 1: // tall with small panes and a pointed head
                    p.Rect(x, y, x + w, y + h, glass);
                    p.Triangle(x, y + h, x + w, y + h, x + w * 0.5f, y + h + w * 0.6f, glass);
                    p.Line(x + w * 0.5f, y, x + w * 0.5f, y + h, 1.2f, Ink);
                    break;
                case 5: // tall sash with a pale frame
                    p.Rect(x - 2f, y - 2f, x + w + 2f, y + h + 2f, Edge);
                    p.Rect(x, y, x + w, y + h, glass);
                    p.Line(x, y + h * 0.5f, x + w, y + h * 0.5f, 1.5f, Edge);
                    break;
                default:
                    p.Rect(x, y, x + w, y + h, glass);
                    p.Line(x + w * 0.5f, y, x + w * 0.5f, y + h, 1.5f, Ink);
                    break;
            }
            if (on) c.Lp.Glow(x + w * 0.5f, y + h * 0.5f, Math.Max(w, h) * 1.4f, Palette.Lantern, 0.3f);
        }

        /// <summary>A building block: walls with rows of windows and a roof in the culture's manner.</summary>
        private static void House(Ctx c, float x0, float x1, float wallH, float rise, int floors, bool tiers = false)
        {
            float y0 = c.Base, y1 = c.Base + wallH;
            c.P.Rect(x0, y0, x1, y1, Ink);
            c.P.Line(x0, y1, x1, y1, 2f, Edge);
            float fh = wallH / floors;
            int bays = Math.Max(1, (int)((x1 - x0) / (60f * c.S)));
            float bw = (x1 - x0) / bays;
            for (int f = 0; f < floors; f++)
                for (int b = 0; b < bays; b++)
                {
                    float ww = Math.Min(bw * 0.45f, 30f * c.S), wh = fh * 0.5f;
                    Window(c, x0 + b * bw + (bw - ww) * 0.5f, y0 + f * fh + fh * 0.28f, ww, wh, 0.6f);
                }
            Roof(c, x0, x1, y1, rise, tiers);
        }

        private static void Lamp(Ctx c, float x, float y, float glow = 60f)
        {
            Rgba col = c.LampColour;
            c.P.Circle(x, y + 1f, 6f, Ink);
            c.Lp.Glow(x, y, glow, col, 0.55f);
            c.Lp.Circle(x, y, 4f, col);
            c.Lamps.Add(new Vec2(x, y));
        }

        private static void LampPost(Ctx c, float x, float height)
        {
            c.P.Rect(x - 3f, c.Base, x + 3f, c.Base + height, Ink);
            c.P.Rect(x - 7f, c.Base, x + 7f, c.Base + 10f, Ink);
            if (c.Culture == 3) { c.P.Line(x, c.Base + height, x + 16f, c.Base + height, 3f, Ink); Lantern(c, x + 16f, c.Base + height - 4f, false); return; }
            if (c.Culture == 4) { c.P.Rect(x - 18f, c.Base + height - 3f, x + 18f, c.Base + height, Ink); c.Lp.Rect(x - 16f, c.Base + height - 6f, x + 16f, c.Base + height - 3f, c.LampColour.WithAlpha(0.8f)); Lamp(c, x, c.Base + height - 8f, 50f); return; }
            c.P.Line(x, c.Base + height, x + 18f, c.Base + height, 3f, Ink);
            Lamp(c, x + 18f, c.Base + height - 8f, 55f);
        }

        /// <summary>A paper-style lantern (eastern) or a small hanging lamp.</summary>
        private static void Lantern(Ctx c, float x, float y, bool hang)
        {
            if (hang) c.P.Line(x, y, x, y - 12f, 1.5f, Ink);
            float ly = hang ? y - 20f : y;
            if (c.Culture == 3)
            {
                c.P.RoundedRect(x - 6f, ly - 8f, x + 6f, ly + 8f, 5f, Rgba.Hex("#7A2E24"));
                c.Lp.Glow(x, ly, 34f, c.LampColour, 0.55f);
                c.Lp.RoundedRect(x - 4f, ly - 6f, x + 4f, ly + 6f, 3f, c.LampColour.WithAlpha(0.8f));
                c.Lamps.Add(new Vec2(x, ly));
            }
            else Lamp(c, x, ly, 40f);
        }

        private static void Clock(Ctx c, float x, float y, float r)
        {
            c.P.Circle(x, y, r * 1.25f, Ink);
            c.P.Circle(x, y, r, Rgba.Lerp(Palette.Moonlight, Palette.Lantern, 0.3f).WithAlpha(0.85f));
            // Hour marks round the rim.
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * MathUtil.Tau;
                float inner = i % 3 == 0 ? 0.72f : 0.82f;
                c.P.Line(x + MathUtil.Sin(a) * r * inner, y + MathUtil.Cos(a) * r * inner, x + MathUtil.Sin(a) * r * 0.92f, y + MathUtil.Cos(a) * r * 0.92f, i % 3 == 0 ? 2f : 1.2f, Ink.WithAlpha(0.8f));
            }
            if (c.Clocks != null) c.Clocks.Add(new Dial(x, y, r));
            else
            {
                c.P.Line(x, y, x, y + r * 0.7f, 3f, Ink);
                c.P.Line(x, y, x + r * 0.5f, y - r * 0.2f, 3f, Ink);
            }
            c.P.Circle(x, y, Math.Max(1.5f, r * 0.08f), Ink);
            c.Lp.Glow(x, y, r * 3f, Palette.Moonlight, 0.3f);
        }

        /// <summary>A platform canopy over x0..x1 on posts, edged in the culture's manner.</summary>
        private static void Canopy(Ctx c, float x0, float x1, float y, bool timber)
        {
            Painter p = c.P;
            float depth = 34f * c.S;
            if (c.Culture == 3)
            {
                var pts = new List<Vec2>();
                for (int i = 0; i <= 16; i++) { float u = i / 16f * 2f - 1f; pts.Add(new Vec2((x0 + x1) * 0.5f + u * ((x1 - x0) * 0.5f + 24f), y + (float)Math.Pow(Math.Abs(u), 3) * 22f)); }
                pts.Add(new Vec2(x1, y + depth)); pts.Add(new Vec2(x0, y + depth));
                p.Polygon(pts, Ink);
            }
            else if (c.Culture == 4) p.Rect(x0 - 40f, y + depth * 0.6f, x1 + 40f, y + depth, Ink);
            else p.Polygon(new[] { new Vec2(x0 - 24f, y), new Vec2(x1 + 24f, y), new Vec2(x1, y + depth), new Vec2(x0, y + depth) }, Ink);
            // Valance: fretwork on timber canopies, a plain fascia on iron ones.
            if (timber && c.Culture != 4) for (float x = x0 - 22f; x < x1 + 22f; x += 14f) p.Triangle(x, y, x + 14f, y, x + 7f, y - 10f, Ink);
            int posts = Math.Max(2, (int)((x1 - x0) / (130f * c.S)));
            for (int i = 0; i <= posts; i++)
            {
                float x = x0 + i * (x1 - x0) / posts;
                p.Rect(x - (timber ? 5f : 4f), c.Base, x + (timber ? 5f : 4f), y, Ink);
                if (c.Culture == 4) { p.Line(x, y - 30f, x - 24f, y + depth * 0.6f, 5f, Ink); p.Line(x, y - 30f, x + 24f, y + depth * 0.6f, 5f, Ink); }
                else { p.Line(x, y - 28f, x - 20f, y, 3f, Ink); p.Line(x, y - 28f, x + 20f, y, 3f, Ink); }
                if (i < posts && i % 2 == 0)
                {
                    float lx = x + (x1 - x0) / posts * 0.5f;
                    c.P.Line(lx, y, lx, y - 26f, 1.5f, Ink);
                    if (c.Culture == 3) Lantern(c, lx, y, true); else Lamp(c, lx, y - 32f, 55f);
                }
            }
        }

        // ------------------------------------------------------------------ architectures

        private static void Halt(Ctx c)
        {
            float x0 = c.W * c.R.Range(0.2f, 0.3f), len = c.W * (0.18f + c.Grade * 0.05f), roofY = c.Base + c.H * 0.24f;
            Canopy(c, x0, x0 + len, roofY, true);
            // A little waiting room with a warm window.
            float r0 = x0 + len * 0.3f, r1 = x0 + len * 0.62f;
            c.P.Rect(r0, c.Base, r1, roofY - 6f, Ink);
            Window(c, r0 + (r1 - r0) * 0.3f, c.Base + 60f, (r1 - r0) * 0.3f, 50f, 0.9f);
            LampPost(c, x0 - c.W * 0.07f, c.H * 0.3f);
            LampPost(c, x0 + len + c.W * 0.06f, c.H * 0.3f);
            // Name board on two posts.
            float nx = x0 + len * 0.82f, ny = roofY + 52f;
            c.P.Rect(nx - 60f, ny, nx + 60f, ny + 24f, Ink);
            c.P.Line(nx - 40f, roofY + 34f * c.S, nx - 40f, ny, 2f, Ink);
            c.P.Line(nx + 40f, roofY + 34f * c.S, nx + 40f, ny, 2f, Ink);
        }

        private static void Depot(Ctx c, bool timber)
        {
            float x0 = c.W * c.R.Range(0.14f, 0.22f), houseW = c.W * (0.14f + c.Grade * 0.04f), wallH = c.H * (0.2f + c.Grade * 0.05f);
            int floors = 1 + (c.Grade >= 2 ? 1 : 0);
            House(c, x0, x0 + houseW, wallH, c.H * 0.13f * c.S, floors);
            if (timber)
                for (float y = c.Base + 12f; y < c.Base + wallH; y += 14f) c.P.Line(x0, y, x0 + houseW, y, 1f, Edge.WithAlpha(0.6f));
            float canopyY = c.Base + c.H * 0.24f;
            Canopy(c, x0 + houseW - 10f, x0 + houseW + c.W * (0.22f + c.Grade * 0.08f), canopyY, timber);
            if (!timber && c.Grade >= 1)
            {
                // A second wing on the far side for the bigger brick stations.
                float x2 = x0 + houseW + c.W * (0.22f + c.Grade * 0.08f) + 10f;
                House(c, x2, x2 + houseW * 0.7f, wallH * 0.8f, c.H * 0.1f * c.S, 1);
            }
            LampPost(c, x0 - 50f, c.H * 0.28f);
        }

        private static void IronShed(Ctx c)
        {
            float cx = c.W * c.R.Range(0.32f, 0.42f), span = c.W * (0.34f + c.Grade * 0.08f), rise = c.H * (0.32f + c.Grade * 0.04f);
            for (int rib = 0; rib < 2; rib++)
            {
                float inset = rib * 18f;
                var pts = new List<Vec2>();
                for (int i = 0; i <= 48; i++)
                {
                    float t = i / 48f, s = MathUtil.Sin(t * MathUtil.Pi);
                    pts.Add(new Vec2(cx - span * 0.5f + inset + t * (span - inset * 2f), c.Base + rise - inset + s * c.H * 0.1f - (1f - s) * c.H * 0.08f));
                }
                c.P.Polyline(pts, rib == 0 ? 9f : 4f, Ink);
            }
            int columns = 4 + c.Grade * 2;
            for (int i = 0; i <= columns; i++)
            {
                float x = cx - span * 0.5f + i * span / columns;
                c.P.Rect(x - 5f, c.Base, x + 5f, c.Base + rise * 0.86f, Ink);
                if (i >= columns) continue;
                float nx = x + span / columns;
                c.P.Line(x, c.Base + rise * 0.86f, nx, c.Base + rise * 1.02f, 3f, Ink);
                c.P.Line(x, c.Base + rise * 1.02f, nx, c.Base + rise * 0.86f, 3f, Ink);
                float lx = x + span / columns * 0.5f;
                c.P.Line(lx, c.Base + rise * 0.86f, lx, c.Base + rise * 0.7f, 1.5f, Ink);
                if (c.Culture == 3) Lantern(c, lx, c.Base + rise * 0.72f, false); else Lamp(c, lx, c.Base + rise * 0.68f);
            }
            Clock(c, cx, c.Base + rise * 0.98f, 24f);
            // From town grade up, a booking hall faces the end of the shed.
            if (c.Grade >= 1)
            {
                float hx = cx + span * 0.5f + 20f;
                House(c, hx, hx + c.W * (0.1f + c.Grade * 0.03f), c.H * (0.26f + c.Grade * 0.04f), c.H * 0.12f, 1 + c.Grade / 2);
            }
        }

        private static void Gothic(Ctx c)
        {
            float cx = c.W * c.R.Range(0.36f, 0.46f), span = c.W * (0.34f + c.Grade * 0.07f);
            var arch = new List<Vec2>();
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f, k = 1f - Math.Abs(t - 0.5f) * 2f;
                arch.Add(new Vec2(cx - span * 0.5f + t * span, c.Base + c.H * 0.36f + (float)Math.Sqrt(k) * c.H * (0.14f + c.Grade * 0.03f)));
            }
            c.P.Polyline(arch, 12f, Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                float wx = cx + side * span * 0.5f;
                c.P.Rect(wx - 30f, c.Base, wx + 30f, c.Base + c.H * 0.38f, Ink);
                c.P.Triangle(wx - 30f, c.Base + c.H * 0.38f, wx + 30f, c.Base + c.H * 0.38f, wx, c.Base + c.H * 0.46f, Ink);
            }
            int bays = 3 + c.Grade;
            for (int i = 1; i < bays; i++)
            {
                float x = cx - span * 0.5f + i * span / bays;
                float k = 1f - Math.Abs(i / (float)bays - 0.5f) * 2f;
                float y = c.Base + c.H * 0.36f + (float)Math.Sqrt(k) * c.H * (0.14f + c.Grade * 0.03f);
                c.P.Line(x, y, x - 28f, c.Base + c.H * 0.34f, 4f, Ink);
                c.P.Line(x, y, x + 28f, c.Base + c.H * 0.34f, 4f, Ink);
                c.P.Line(x, y, x, y - c.H * 0.15f, 1.5f, Ink);
                if (c.Culture == 3) Lantern(c, x, y - c.H * 0.13f, false); else Lamp(c, x, y - c.H * 0.16f);
            }
            // A tower with tall lit windows; its cap follows the national manner.
            float tx = cx + (c.R.Chance(0.5f) ? -1 : 1) * (span * 0.5f + 56f), top = c.Base + c.H * (0.42f + c.Grade * 0.04f);
            c.P.Rect(tx - 42f, c.Base, tx + 42f, top, Ink);
            for (int r = 0; r < 2 + c.Grade; r++) Window(c, tx - 10f, c.Base + 40f + r * 64f, 20f, 40f, 0.8f);
            Clock(c, tx, top - 36f, 20f);
            TowerCap(c, tx, top, 92f);
        }

        /// <summary>The top of a tower: spire, campanile, pagoda, slab, stepped belfry or pyramid.</summary>
        private static void TowerCap(Ctx c, float x, float y, float width)
        {
            Painter p = c.P;
            float half = width * 0.5f;
            switch (c.Culture)
            {
                case 1: p.Triangle(x - half - 6f, y, x + half + 6f, y, x, y + width * 1.6f, Ink); p.Line(x, y + width * 1.6f, x, y + width * 1.6f + 18f, 2f, Ink); break;
                case 2:
                    p.Rect(x - half, y, x + half, y + width * 0.55f, Ink);
                    for (int i = 0; i < 2; i++) Window(c, x - half * 0.6f + i * half * 0.7f, y + 8f, half * 0.5f, width * 0.4f, 0.4f);
                    p.Polygon(new[] { new Vec2(x - half - 6f, y + width * 0.55f), new Vec2(x + half + 6f, y + width * 0.55f), new Vec2(x, y + width * 0.85f) }, Ink);
                    break;
                case 3: Roof(c, x - half, x + half, y, width * 0.5f, true); break;
                case 4: p.Rect(x - half * 0.8f, y, x + half * 0.8f, y + width * 0.7f, Ink); c.Lp.Rect(x - half * 0.6f, y + width * 0.45f, x + half * 0.6f, y + width * 0.5f, c.LampColour.WithAlpha(0.8f)); break;
                case 5: Roof(c, x - half, x + half, y, width * 0.6f); break;
                default: p.Triangle(x - half - 4f, y, x + half + 4f, y, x, y + width * 0.7f, Ink); break;
            }
        }

        private static void GlassVault(Ctx c)
        {
            float cx = c.W * c.R.Range(0.34f, 0.45f), span = c.W * (0.4f + c.Grade * 0.08f), spring = c.H * 0.4f, rise = c.H * (0.14f + c.Grade * 0.03f);
            Vec2 At(float t) => new Vec2(cx - span * 0.5f + t * span, c.Base + spring + MathUtil.Sin(t * MathUtil.Pi) * rise);
            for (int i = 0; i < 24; i++)
            {
                Vec2 a = At(i / 24f), b = At((i + 1) / 24f);
                c.P.Polygon(new[] { new Vec2(a.x, a.y - 3f), new Vec2(b.x, b.y - 3f), new Vec2(b.x, b.y - 28f), new Vec2(a.x, a.y - 28f) }, Palette.Moonlight.WithAlpha(0.05f + (i % 3 == 0 ? 0.04f : 0f)));
            }
            var rib = new List<Vec2>();
            var lower = new List<Vec2>();
            for (int i = 0; i <= 48; i++) { Vec2 a = At(i / 48f); rib.Add(a); lower.Add(new Vec2(a.x, a.y - 30f)); }
            c.P.Polyline(rib, 6f, Ink);
            c.P.Polyline(lower, 3f, Ink);
            for (int i = 0; i <= 24; i++) { Vec2 a = At(i / 24f); c.P.Line(a.x, a.y, a.x, a.y - 30f, 2f, Ink); }
            int columns = 6 + c.Grade * 2;
            for (int i = 0; i <= columns; i++)
            {
                Vec2 top = At(i / (float)columns);
                c.P.Rect(top.x - 3f, c.Base, top.x + 3f, top.y - 30f, Ink);
                if (i < columns && i % 2 == 0)
                {
                    Vec2 m = At((i + 0.5f) / columns);
                    c.P.Line(m.x, m.y - 30f, m.x, m.y - 110f, 1.5f, Ink);
                    if (c.Culture == 3) Lantern(c, m.x, m.y - 110f, true); else Lamp(c, m.x, m.y - 116f, 65f);
                }
            }
            Clock(c, cx, c.Base + spring + rise - 60f, 20f);
        }

        private static void ClockTower(Ctx c)
        {
            float cx = c.W * c.R.Range(0.38f, 0.5f), wing = c.W * (0.1f + c.Grade * 0.05f), wallH = c.H * (0.22f + c.Grade * 0.035f);
            int floors = 1 + (c.Grade + 1) / 2;
            House(c, cx - wing - 60f, cx - 50f, wallH, c.H * 0.1f, floors);
            House(c, cx + 50f, cx + wing + 60f, wallH, c.H * 0.1f, floors);
            // Kept low enough that even a pagoda or spire cap stays inside the picture.
            float top = c.Base + wallH + c.H * (0.12f + c.Grade * 0.035f);
            c.P.Rect(cx - 50f, c.Base, cx + 50f, top, Ink);
            // A tall arched entrance glowing at the foot of the tower.
            c.P.Rect(cx - 22f, c.Base, cx + 22f, c.Base + 70f, Palette.Lantern.WithAlpha(0.55f));
            c.P.Circle(cx, c.Base + 70f, 22f, Palette.Lantern.WithAlpha(0.55f));
            c.Lp.Glow(cx, c.Base + 50f, 90f, Palette.Lantern, 0.4f);
            Clock(c, cx, top - 40f, 26f + c.Grade * 3f);
            TowerCap(c, cx, top, 100f);
            LampPost(c, cx - wing - 120f, c.H * 0.3f);
            LampPost(c, cx + wing + 110f, c.H * 0.3f);
            Canopy(c, cx + wing + 60f, Math.Min(c.W - 40f, cx + wing + 60f + c.W * 0.18f), c.Base + c.H * 0.24f, false);
        }

        private static void Rotunda(Ctx c)
        {
            float cx = c.W * c.R.Range(0.38f, 0.48f), r = c.W * (0.07f + c.Grade * 0.02f), drumH = c.H * (0.24f + c.Grade * 0.04f);
            // Colonnade drum.
            c.P.Rect(cx - r, c.Base, cx + r, c.Base + drumH, Ink);
            int cols = 6 + c.Grade * 2;
            for (int i = 0; i < cols; i++)
            {
                float x = cx - r + (i + 0.5f) * (2f * r / cols);
                Window(c, x - r / cols * 0.4f, c.Base + 24f, r / cols * 0.8f, drumH * 0.55f, 0.75f);
            }
            float domeY = c.Base + drumH;
            switch (c.Culture)
            {
                case 3: Roof(c, cx - r, cx + r, domeY, r * 0.6f, true); break;
                case 4: c.P.Rect(cx - r * 1.4f, domeY, cx + r * 1.4f, domeY + 12f, Ink); c.P.Rect(cx - r * 0.5f, domeY + 12f, cx + r * 0.5f, domeY + r * 0.35f, Ink); break;
                default:
                {
                    var dome = new List<Vec2>();
                    float tall = c.Culture == 1 ? 1.25f : c.Culture == 2 ? 0.75f : 1f;
                    for (int i = 0; i <= 24; i++) { float a = i / 24f * MathUtil.Pi; dome.Add(new Vec2(cx + MathUtil.Cos(a) * r * 1.05f, domeY + MathUtil.Sin(a) * r * tall)); }
                    c.P.Polygon(dome, Ink);
                    for (int i = 1; i < 6; i++) { float a = i / 6f * MathUtil.Pi; c.P.Line(cx + MathUtil.Cos(a) * r, domeY + MathUtil.Sin(a) * r * tall - 4f, cx, domeY + r * tall, 1.5f, Edge); }
                    // A lit lantern on the crown of the dome.
                    c.P.Rect(cx - 12f, domeY + r * tall - 4f, cx + 12f, domeY + r * tall + 26f, Ink);
                    c.P.Rect(cx - 6f, domeY + r * tall + 4f, cx + 6f, domeY + r * tall + 18f, Palette.Lantern.WithAlpha(0.7f));
                    c.Lp.Glow(cx, domeY + r * tall + 11f, 50f, Palette.Lantern, 0.4f);
                    break;
                }
            }
            // Low wings with colonnades either side.
            for (int s = -1; s <= 1; s += 2)
            {
                float a = cx + s * r, b = cx + s * (r + c.W * (0.08f + c.Grade * 0.03f));
                House(c, Math.Min(a, b), Math.Max(a, b), drumH * 0.6f, c.H * 0.06f, 1);
            }
            Canopy(c, cx + r + c.W * (0.1f + c.Grade * 0.03f), Math.Min(c.W - 40f, cx + r + c.W * 0.3f), c.Base + c.H * 0.22f, false);
        }

        private static void Harbour(Ctx c)
        {
            float x0 = c.W * c.R.Range(0.08f, 0.14f);
            int sheds = 2 + c.Grade;
            float shedW = c.W * 0.11f, shedH = c.H * (0.18f + c.Grade * 0.03f);
            for (int i = 0; i < sheds; i++)
            {
                float a = x0 + i * (shedW + 12f), b = a + shedW;
                c.P.Rect(a, c.Base, b, c.Base + shedH, Ink);
                // Sawtooth roof, lit clerestory glass on the steep faces.
                int teeth = 3;
                for (int t = 0; t < teeth; t++)
                {
                    float ta = a + t * shedW / teeth, tb = ta + shedW / teeth;
                    c.P.Triangle(ta, c.Base + shedH, tb, c.Base + shedH, tb, c.Base + shedH + 34f * c.S, Ink);
                    if (c.R.Chance(0.6f)) c.P.Line(tb - 2f, c.Base + shedH + 2f, tb - 2f, c.Base + shedH + 30f * c.S, 3f, Palette.Lantern.WithAlpha(0.5f));
                }
                Window(c, a + shedW * 0.35f, c.Base + 10f, shedW * 0.3f, shedH * 0.55f, 0.5f);
            }
            // A dockside crane with a lattice jib, and a lamp at the end of the pier.
            float crane = x0 + sheds * (shedW + 12f) + 60f;
            c.P.Rect(crane - 10f, c.Base, crane + 10f, c.Base + c.H * 0.36f, Ink);
            float jx = crane + c.W * 0.12f, jy = c.Base + c.H * 0.46f;
            c.P.Line(crane, c.Base + c.H * 0.36f, jx, jy, 6f, Ink);
            c.P.Line(crane, c.Base + c.H * 0.3f, jx, jy, 3f, Ink);
            for (int i = 1; i < 8; i++) { float t = i / 8f; c.P.Line(crane + (jx - crane) * t, c.Base + c.H * (0.36f + 0.1f * t), crane + (jx - crane) * t, c.Base + c.H * (0.3f + 0.16f * t), 1.5f, Ink); }
            c.P.Line(jx, jy, jx, c.Base + c.H * 0.2f, 1.5f, Ink);
            c.P.Rect(jx - 10f, c.Base + c.H * 0.16f, jx + 10f, c.Base + c.H * 0.2f, Ink);
            // Masts of a moored ship behind.
            float mx = jx + c.W * 0.08f;
            for (int m = 0; m < 2; m++) c.P.Line(mx + m * 70f, c.Base, mx + m * 70f, c.Base + c.H * (0.42f - m * 0.06f), 3f, Ink);
            c.P.Line(mx, c.Base + c.H * 0.36f, mx + 70f, c.Base + c.H * 0.3f, 1.2f, Ink);
            Lantern(c, mx + 70f, c.Base + c.H * 0.36f, false);
            LampPost(c, x0 - 40f, c.H * 0.28f);
        }

        private static void Chalet(Ctx c)
        {
            float x0 = c.W * c.R.Range(0.18f, 0.28f), w = c.W * (0.13f + c.Grade * 0.04f), wallH = c.H * (0.18f + c.Grade * 0.04f);
            float y1 = c.Base + wallH, mid = x0 + w * 0.5f, over = w * 0.22f, rise = w * 0.5f;
            c.P.Rect(x0, c.Base, x0 + w, y1, Ink);
            // Balcony with a lit door, carved brackets under deep eaves.
            int floors = 1 + (c.Grade >= 2 ? 1 : 0);
            for (int f = 0; f < floors; f++)
                for (int b = 0; b < 3; b++) Window(c, x0 + w * (0.15f + b * 0.28f), c.Base + 20f + f * wallH / floors, w * 0.14f, wallH / floors * 0.45f, 0.7f);
            c.P.Rect(x0 - 10f, y1 - wallH * 0.45f, x0 + w + 10f, y1 - wallH * 0.42f, Ink);
            for (float x = x0 - 8f; x < x0 + w + 8f; x += 12f) c.P.Line(x, y1 - wallH * 0.45f, x, y1 - wallH * 0.6f, 2f, Ink);
            c.P.Triangle(x0 - over, y1, x0 + w + over, y1, mid, y1 + rise, Ink);
            // Snow along the roof line.
            c.P.Line(x0 - over, y1 + 2f, mid, y1 + rise + 2f, 5f, Palette.Moonlight.WithAlpha(0.55f));
            c.P.Line(mid, y1 + rise + 2f, x0 + w + over, y1 + 2f, 5f, Palette.Moonlight.WithAlpha(0.55f));
            for (int s = -1; s <= 1; s += 2) c.P.Line(mid + s * w * 0.5f, y1, mid + s * (w * 0.5f + over * 0.7f), y1 - 26f, 4f, Ink);
            // A woodpile and a covered platform.
            for (int i = 0; i < 5; i++) for (int j = 0; j < 3 - i % 2; j++) c.P.Circle(x0 + w + 30f + j * 14f + (i % 2) * 7f, c.Base + 7f + i * 11f, 6f, Ink);
            Canopy(c, x0 + w + 80f, x0 + w + 80f + c.W * (0.16f + c.Grade * 0.06f), c.Base + c.H * 0.23f, true);
            LampPost(c, x0 - 60f, c.H * 0.27f);
        }

        private static void Arcade(Ctx c)
        {
            float x0 = c.W * c.R.Range(0.1f, 0.16f), x1 = Math.Min(c.W - 60f, x0 + c.W * (0.42f + c.Grade * 0.1f));
            float archH = c.H * (0.2f + c.Grade * 0.03f), upper = c.H * (0.1f + c.Grade * 0.05f);
            float top = c.Base + archH + upper;
            c.P.Rect(x0, c.Base + archH * 0.55f, x1, top, Ink);
            int arches = 5 + c.Grade * 2;
            float aw = (x1 - x0) / arches;
            for (int i = 0; i < arches; i++)
            {
                float a = x0 + i * aw;
                c.P.Rect(a, c.Base, a + aw * 0.18f, c.Base + archH, Ink);
                // Arch heads: pointed, round, moon gate, square, segmental, by manner.
                float cxA = a + aw * 0.59f, half = aw * 0.41f, spring = c.Base + archH * 0.6f;
                switch (c.Culture)
                {
                    case 1: c.P.Polygon(new[] { new Vec2(a + aw * 0.18f, spring), new Vec2(a + aw * 0.18f, c.Base + archH + 2f), new Vec2(a + aw, c.Base + archH + 2f), new Vec2(a + aw, spring), new Vec2(cxA, spring + half * 1.3f) }, Ink); break;
                    case 4: c.P.Rect(a + aw * 0.18f, spring + half * 0.3f, a + aw, c.Base + archH + 2f, Ink); break;
                    default:
                    {
                        float rise = c.Culture == 5 ? 0.45f : 1f;
                        var pts = new List<Vec2> { new Vec2(a + aw * 0.18f, c.Base + archH + 2f), new Vec2(a + aw * 0.18f, spring) };
                        for (int k = 0; k <= 12; k++) { float t = MathUtil.Pi * (1f - k / 12f); pts.Add(new Vec2(cxA + MathUtil.Cos(t) * half, spring + MathUtil.Sin(t) * half * rise)); }
                        pts.Add(new Vec2(a + aw, c.Base + archH + 2f));
                        c.P.Polygon(pts, Ink);
                        break;
                    }
                }
                if (i % 2 == 1) Lantern(c, cxA, spring + half * 0.5f, true);
                Window(c, cxA - aw * 0.15f, c.Base + archH + upper * 0.25f, aw * 0.3f, upper * 0.5f, 0.6f);
            }
            c.P.Rect(x1 - aw * 0.18f, c.Base, x1, c.Base + archH, Ink);
            c.P.Rect(x0 - 8f, top, x1 + 8f, top + 10f, Ink);
            Roof(c, x0, x1, top + 10f, c.H * 0.08f);
            if (c.Grade >= 2) { float cx = (x0 + x1) * 0.5f; c.P.Rect(cx - 40f, top, cx + 40f, top + c.H * 0.12f, Ink); Clock(c, cx, top + c.H * 0.07f, 20f); }
        }

        private static void Concrete(Ctx c)
        {
            float x0 = c.W * c.R.Range(0.08f, 0.14f), x1 = x0 + c.W * (0.4f + c.Grade * 0.1f), roofY = c.Base + c.H * (0.3f + c.Grade * 0.02f);
            float mid = (x0 + x1) * 0.5f;
            c.P.Polygon(new[] { new Vec2(x0, roofY + 34f), new Vec2(mid, roofY + 4f), new Vec2(mid, roofY + 18f), new Vec2(x0, roofY + 50f) }, Ink);
            c.P.Polygon(new[] { new Vec2(mid, roofY + 4f), new Vec2(x1, roofY + 34f), new Vec2(x1, roofY + 50f), new Vec2(mid, roofY + 18f) }, Ink);
            int columns = 4 + c.Grade * 2;
            Rgba cool = Rgba.Lerp(Palette.Moonlight, Palette.Lantern, c.Culture == 3 ? 0.6f : 0.15f);
            for (int i = 0; i <= columns; i++)
            {
                float x = x0 + 40f + i * (x1 - x0 - 80f) / columns;
                float top = roofY + 4f + Math.Abs(x - mid) / (x1 - x0) * 60f;
                c.P.Rect(x - 6f, c.Base, x + 6f, top - 40f, Ink);
                c.P.Line(x, top - 40f, x - 26f, top + 6f, 6f, Ink);
                c.P.Line(x, top - 40f, x + 26f, top + 6f, 6f, Ink);
                if (i < columns)
                {
                    float lx = x + (x1 - x0 - 80f) / columns * 0.5f, ly = roofY + Math.Abs(lx - mid) / (x1 - x0) * 60f - 2f;
                    c.Lp.Rect(lx - 40f, ly - 2f, lx + 40f, ly + 2f, cool.WithAlpha(0.8f));
                    Lamp(c, lx, ly - 6f, 60f);
                }
            }
            // The bigger ones get a concourse block with tall glass fins.
            if (c.Grade >= 1)
            {
                float bx = x1 + 40f, bw = c.W * (0.08f + c.Grade * 0.03f), bh = c.H * (0.3f + c.Grade * 0.08f);
                c.P.Rect(bx, c.Base, bx + bw, c.Base + bh, Ink);
                for (float x = bx + 10f; x < bx + bw - 10f; x += 22f)
                    c.P.Rect(x, c.Base + 20f, x + 10f, c.Base + bh - 16f, c.R.Chance(0.6f) ? Palette.Lantern.WithAlpha(0.35f) : Rgba.Hex("#121B24"));
                Roof(c, bx, bx + bw, c.Base + bh, c.H * 0.06f);
            }
            float board = mid + c.R.Range(-120f, 120f);
            c.P.Rect(board - 70f, roofY - 70f, board + 70f, roofY - 22f, Ink);
            for (int r = 0; r < 3; r++) c.Lp.Rect(board - 60f, roofY - 64f + r * 14f, board + c.R.Range(10f, 60f), roofY - 58f + r * 14f, Palette.Lantern.WithAlpha(0.7f));
        }
    }
}
