using System;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// A city seen from above, as the deepest map zoom shows it. An organic old town of irregular
    /// blocks sits inside a tree-lined ring boulevard; beyond it the streets settle into a gently
    /// bent grid with continuous avenues, and the edge of town thins out into detached houses in
    /// gardens. Blocks are perimeter rows of houses with two-slope roofs lit by the moon from the
    /// upper left, ridges, party walls, chimneys and dormers, casting shadows across pavements
    /// and courtyards. Streets have kerbs and pavements; avenues carry rows of trees and a centre
    /// line. Every town has a station square with a fountain, a main avenue leading away from it,
    /// parks with paths and ponds, paved squares with statues and a church on its own plaza.
    /// Each country builds in its own manner (slate, terracotta, green tile, flat modern roofs,
    /// canals with bridges). Detail is faded to block averages when a pixel covers more than a
    /// few metres, so coarser zoom levels read as town texture instead of aliasing.
    /// </summary>
    internal static class TownPainter
    {
        private sealed class Look
        {
            public Rgba[] Roofs;
            public Rgba Street, Walk, Yard, Tree, Plaza, Lit;
            /// <summary>Contrast between the lit and the shaded slope (steeper roofs: more).</summary>
            public float Pitch;
            public float TreeChance, ParkChance, SquareChance;
            public bool Flat, Canals, Organic;
            /// <summary>Old-town plan: 0 rings and radial avenues, 1 a dense grid (castrum or chessboard city).</summary>
            public int CorePlan;
            /// <summary>Old-town grid block size (km) when <see cref="CorePlan"/> is 1.</summary>
            public float CoreBlock;

            /// <summary>The average roof: what a block reads as from afar (lit and shaded slopes together).</summary>
            public Rgba RoofMean;

            public Look Finish()
            {
                float r = 0f, g = 0f, b = 0f;
                foreach (Rgba x in Roofs) { r += x.r; g += x.g; b += x.b; }
                RoofMean = Rgba.Lerp(new Rgba(r / Roofs.Length, g / Roofs.Length, b / Roofs.Length, 1f), Lit, Flat ? 0.12f : 0.1f);
                return this;
            }
        }

        private static Rgba[] Hexes(params string[] hex)
        {
            var r = new Rgba[hex.Length];
            for (int i = 0; i < hex.Length; i++) r[i] = Rgba.Hex(hex[i]);
            return r;
        }

        // 0 home, 1 northern, 2 southern, 3 eastern, 4 modern, 5 canal country.
        private static readonly Look[] Looks =
        {
            new Look { Roofs = Hexes("#343C44", "#3C434A", "#50403B", "#46403E", "#3E4A52", "#38403F"), Street = Rgba.Hex("#3B444B"), Walk = Rgba.Hex("#4F585F"),
                Yard = Rgba.Hex("#323D37"), Tree = Rgba.Hex("#2E3D34"), Plaza = Rgba.Hex("#566067"), Lit = Rgba.Hex("#7E8A93"), Pitch = 0.55f,
                TreeChance = 0.32f, ParkChance = 0.07f, SquareChance = 0.07f, Organic = true }.Finish(),
            new Look { Roofs = Hexes("#2C343B", "#30383F", "#3A3A3C", "#283035", "#343A3E"), Street = Rgba.Hex("#383F45"), Walk = Rgba.Hex("#4A5258"),
                Yard = Rgba.Hex("#2E3A34"), Tree = Rgba.Hex("#24332C"), Plaza = Rgba.Hex("#4F575D"), Lit = Rgba.Hex("#7A8892"), Pitch = 0.75f,
                TreeChance = 0.45f, ParkChance = 0.08f, SquareChance = 0.04f, Organic = true }.Finish(),
            new Look { Roofs = Hexes("#5E443B", "#66493E", "#57413A", "#6B5244", "#4E3E38", "#5F4A40"), Street = Rgba.Hex("#4A4843"), Walk = Rgba.Hex("#5D5953"),
                Yard = Rgba.Hex("#3E4236"), Tree = Rgba.Hex("#33402F"), Plaza = Rgba.Hex("#67625A"), Lit = Rgba.Hex("#9A877A"), Pitch = 0.4f,
                TreeChance = 0.16f, ParkChance = 0.05f, SquareChance = 0.13f, Organic = true, CorePlan = 1, CoreBlock = 0.068f }.Finish(),
            new Look { Roofs = Hexes("#2F3A38", "#34403D", "#3A3F3F", "#423A35", "#2C3634"), Street = Rgba.Hex("#3D4446"), Walk = Rgba.Hex("#4F5658"),
                Yard = Rgba.Hex("#2F3D35"), Tree = Rgba.Hex("#2A3D30"), Plaza = Rgba.Hex("#555B5C"), Lit = Rgba.Hex("#77877F"), Pitch = 0.65f,
                TreeChance = 0.5f, ParkChance = 0.1f, SquareChance = 0.05f, Organic = true, CorePlan = 1, CoreBlock = 0.105f }.Finish(),
            new Look { Roofs = Hexes("#4A5157", "#545B60", "#3F474D", "#5B6166", "#484E52"), Street = Rgba.Hex("#33393E"), Walk = Rgba.Hex("#4B5359"),
                Yard = Rgba.Hex("#34403A"), Tree = Rgba.Hex("#2E3D35"), Plaza = Rgba.Hex("#5A6267"), Lit = Rgba.Hex("#848E95"), Pitch = 0f,
                TreeChance = 0.22f, ParkChance = 0.11f, SquareChance = 0.06f, Flat = true }.Finish(),
            new Look { Roofs = Hexes("#4E3A35", "#563F38", "#3F3634", "#36393C", "#4A3B37"), Street = Rgba.Hex("#3E4549"), Walk = Rgba.Hex("#50585D"),
                Yard = Rgba.Hex("#333E37"), Tree = Rgba.Hex("#2D3C33"), Plaza = Rgba.Hex("#586064"), Lit = Rgba.Hex("#8A7E78"), Pitch = 0.6f,
                TreeChance = 0.3f, ParkChance = 0.05f, SquareChance = 0.05f, Canals = true, Organic = true }.Finish(),
        };

        private static readonly Rgba Ballast = Rgba.Hex("#24272A");
        private static readonly Rgba RailSteel = Rgba.Hex("#8C9CA6");
        private static readonly Rgba ShedRoof = Rgba.Hex("#2A3138");
        private static readonly Rgba ShedLit = Rgba.Hex("#56606A");
        private static readonly Rgba Water = Rgba.Hex("#18272F");
        private static readonly Rgba Quay = Rgba.Hex("#5A6166");
        private static readonly Rgba Chimney = Rgba.Hex("#1D2227");
        private static readonly Rgba Marking = Rgba.Hex("#727A80");
        private static readonly Rgba Lawn = Rgba.Hex("#37473C");
        private static readonly Rgba ChurchRoof = Rgba.Hex("#3A454C");

        // Moonlight from the upper left (y up).
        private const float Lx = -0.7071f, Ly = 0.7071f;

        public static Rgba Paint(TerrainContext ctx, Rgba c, Vec2 p, TownSpot[] towns, float px)
        {
            foreach (TownSpot t in towns)
            {
                float radius = TerrainRenderer.TownRadius(t.Level);
                float dx = p.x - t.Position.x, dy = p.y - t.Position.y;
                float d = MathUtil.Sqrt(dx * dx + dy * dy);
                if (d > radius) continue;
                float ca = MathUtil.Cos(t.Angle), sa = MathUtil.Sin(t.Angle);
                float u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                float lu = Lx * ca + Ly * sa, lv = -Lx * sa + Ly * ca;

                float yardLen = 0.42f + t.Level * 0.03f;
                if (Math.Abs(u) < yardLen && Math.Abs(v) < 0.075f) return Yard(c, u, v, yardLen, px);

                int so = t.Seed & 1023;
                float density = MathUtil.SmoothStep(radius, radius * 0.2f, d + ctx.Fields.Sample(p.x / 1.3f + so, p.y / 1.3f) * radius * 0.22f);
                if (density <= 0.01f) continue;
                Look look = Looks[Math.Max(0, Math.Min(Looks.Length - 1, t.Style))];
                c = Town(ctx, c, t, look, u, v, d, radius, density, px, lu, lv);
            }
            return c;
        }

        /// <summary>The station yard on the main line: fanned tracks, platforms and the train shed.</summary>
        private static Rgba Yard(Rgba c, float u, float v, float yardLen, float px)
        {
            float close = MathUtil.SmoothStep(0.024f, 0.007f, px);
            float taper = MathUtil.SmoothStep(yardLen, yardLen * 0.6f, Math.Abs(u));
            if (Math.Abs(v) > 0.075f * taper + 0.012f) return Rgba.Lerp(c, Ballast, 0.6f);
            Rgba y = Ballast;
            float lane = v / 0.026f + 0.5f;
            float frac = lane - (float)Math.Floor(lane);
            if (Math.Abs(frac - 0.32f) < 0.06f || Math.Abs(frac - 0.68f) < 0.06f) y = Rgba.Lerp(Ballast, RailSteel, 0.35f + close * 0.4f);
            if (Math.Abs(u) < yardLen * 0.55f && (Math.Abs(v - 0.013f) < 0.006f || Math.Abs(v + 0.039f) < 0.006f)) y = Rgba.Hex("#4E565C"); // platforms
            if (Math.Abs(u) < yardLen * 0.4f && Math.Abs(v + 0.013f) < 0.03f)
            {
                // The train shed: two lit and shaded roof halves with a glazed ridge.
                y = Rgba.Lerp(ShedRoof, ShedLit, v < -0.013f ? 0.15f : 0.55f);
                if (Math.Abs(v + 0.013f) < 0.003f) y = Rgba.Lerp(y, Rgba.Hex("#8FA2AE"), 0.45f * close);
                float rib = u / 0.012f;
                if (close > 0f && rib - (float)Math.Floor(rib) < 0.12f) y = y.Scaled(1f - 0.18f * close);
            }
            return y;
        }

        // ------------------------------------------------------------------ the town

        private static Rgba Town(TerrainContext ctx, Rgba ground, TownSpot t, Look look, float u, float v, float d, float radius,
            float density, float px, float lu, float lv)
        {
            int seed = t.Seed, so = seed & 1023;
            float ringR = Math.Max(0.4f, Math.Min(radius * 0.36f, 0.45f + t.Level * 0.06f));
            bool core = look.Organic && d < ringR;

            // Streets bend a little, like a town that grew rather than was planned.
            float wamp = core ? 0.03f : 0.055f;
            float wu = u + ctx.Warp.Sample(u * 1.7f + so, v * 1.7f) * wamp;
            float wv = v + ctx.Warp.Sample(u * 1.7f, v * 1.7f + so + 37) * wamp;
            if (core)
            {
                // Old streets wander at the scale of a few houses, too.
                wu += ctx.Warp.Sample(u * 7f + so + 11, v * 7f) * 0.011f;
                wv += ctx.Warp.Sample(u * 7f, v * 7f + so + 53) * 0.011f;
            }

            int lseed = MathUtil.Hash(seed, core ? 1 : look.Flat ? 2 : 3);
            Lattice(wu, wv, core, look, lseed, out int ia, out int ja, out float eb, out float nu, out float nv, out float along,
                out bool avenue, out bool canal, out int eh);
            float hw = avenue ? 0.0105f : canal ? 0.0105f : core ? 0.0045f : 0.006f;
            float e = eb - hw;                              // > 0 inside the block (from the kerb)
            float tu = -nv, tv = nu;                        // along the street
            float ax = 0f, ay = 0f;                         // a point inside the block (for monuments and ponds)
            BlockCentre(wu, wv, core, look, lseed, ia, ja, out ax, out ay);
            int kind = canal ? 3 : avenue ? 1 : 0;           // 0 street, 1 avenue, 2 boulevard/main, 3 canal

            // The ring boulevard where the old walls stood, and the main avenue from the station.
            if (look.Organic)
            {
                float sb = Math.Abs(d - ringR) - 0.014f;
                if (sb < e)
                {
                    e = sb; hw = 0.014f; kind = 2;
                    float s = d < ringR ? 1f : -1f;
                    nu = u / Math.Max(d, 1e-4f) * s; nv = v / Math.Max(d, 1e-4f) * s;
                    tu = -nv; tv = nu;
                    along = MathUtil.Atan2(v, u) * ringR;
                    eh = MathUtil.Hash(seed, 0xB0, d < ringR ? 1 : 2) & 0x7fffffff;
                }
            }
            if (Math.Abs(v) > 0.075f)
            {
                float sm = Math.Abs(u) - 0.013f;
                if (sm < e)
                {
                    e = sm; hw = 0.013f; kind = 2;
                    nu = u > 0f ? -1f : 1f; nv = 0f;
                    tu = 0f; tv = nu;
                    along = v;
                    eh = MathUtil.Hash(seed, 0xA1, u > 0f ? 1 : 2) & 0x7fffffff;
                }
            }

            float fine = MathUtil.SmoothStep(0.022f, 0.008f, px);
            const float walk = 0.0028f;
            float slen = look.Flat ? 0.02f : 0.011f;
            float dn = nu * lu + nv * lv;                   // how much the street side faces the moon
            int bh = MathUtil.Hash(ia, ja, lseed + 3) & 0x7fffffff;
            float bf = (bh & 1023) / 1023f;
            bool empty = bf > density * 1.25f;              // the edge of town: open plots
            bool villa = !core && !look.Flat && density < 0.5f && (bh >> 10) % 3 != 0;
            bool park = !core && ((bh >> 12) % 1000) < look.ParkChance * 1000f;
            bool square = core && ((bh >> 12) % 1000) < look.SquareChance * 1000f;

            // Landmarks that override the blocks: the station square and the church plaza.
            float squareU = u, squareV = v - 0.122f;
            bool stationSquare = Math.Abs(u) < 0.085f && v > 0.075f && v < 0.17f;
            float cu = -ringR * 0.42f, cv = ringR * 0.5f;
            float chu = u - cu, chv = v - cv;
            bool churchPlaza = look.Organic && chu * chu + chv * chv < 0.055f * 0.055f;

            Rgba detailed = default, coarse;
            float alpha = MathUtil.Clamp01(density * 1.7f);

            // ---- coarse: the block as an average, streets as faint lines
            Rgba roofAvg = look.RoofMean;
            Rgba block = park ? Rgba.Lerp(look.Yard, look.Tree, 0.5f)
                : square || stationSquare || churchPlaza ? look.Plaza
                : villa ? Rgba.Lerp(Lawn, roofAvg, 0.28f)
                : Rgba.Lerp(roofAvg.Scaled(0.96f + (bh % 9) * 0.01f), look.Yard, look.Flat ? 0.12f : 0.22f);
            if (empty && !stationSquare && !churchPlaza) block = ground;
            Rgba lineC = kind == 3 ? Water : look.Street;
            float lineCov = MathUtil.Clamp01(0.5f - e / px) * Math.Min(1f, 2f * hw / px + 0.15f);
            coarse = Rgba.Lerp(block, lineC, lineCov * (empty ? density : 1f) * 0.85f);
            coarse = coarse.Scaled(1f + ctx.Fields.Sample(u / 0.35f + so, v / 0.35f) * 0.05f);

            if (fine > 0f)
            {
                if (stationSquare) detailed = StationSquare(ctx, look, squareU, squareV, u, v, px, lu, lv, seed);
                else if (churchPlaza) detailed = Church(ctx, look, chu, chv, px, lu, lv, seed);
                else if (e < 0f)
                {
                    detailed = Street(ctx, look, kind, e, hw, along, tu, tv, nu, nv, dn, walk, slen, px, lu, lv, wu, wv);
                    if (empty) detailed = Rgba.Lerp(ground, detailed, density);
                }
                else if (empty) detailed = Rgba.Lerp(ground, Rgba.Lerp(ground, look.Walk, 0.2f), MathUtil.Clamp01(0.5f - (e - walk) / px));
                else if (e < walk)
                {
                    // Pavement, a lighter kerb, and the shadow of the houses behind it.
                    detailed = look.Walk.Scaled(1f + ctx.Stipple.Sample(wu / 0.003f, wv / 0.003f) * 0.03f);
                    if (e < 0.0007f) detailed = Rgba.Lerp(detailed, look.Lit, 0.22f);
                    if (-dn > 0f && walk - e < slen * -dn) detailed = detailed.Scaled(0.72f);
                    detailed = Rgba.Lerp(look.Street, detailed, MathUtil.Clamp01(0.5f + e / px));
                }
                else if (park) detailed = Park(ctx, look, wu, wv, ax, ay, e, bh, px, lu, lv, lseed);
                else if (square) detailed = Square(ctx, look, wu, wv, ax, ay, e, along, px, lu, lv, lseed);
                else if (villa) detailed = Villa(ctx, look, e - walk, along, wu, wv, dn, nu, nv, px, lu, lv, eh, lseed);
                else detailed = Block(ctx, look, e - walk, along, wu, wv, dn, core, px, lu, lv, eh, bh, lseed);
            }

            Rgba town = fine >= 1f ? detailed : fine <= 0f ? coarse : Rgba.Lerp(coarse, detailed, fine);
            return Rgba.Lerp(ground, town, alpha);
        }

        // ------------------------------------------------------------------ streets

        private static Rgba Street(TerrainContext ctx, Look look, int kind, float e, float hw, float along, float tu, float tv, float nu, float nv,
            float dn, float walk, float slen, float px, float lu, float lv, float wu, float wv)
        {
            float q = -e;                 // distance in from the kerb
            float fromCentre = hw - q;    // distance from the centre line
            Rgba c;
            if (kind == 3)
            {
                // A canal between stone quays, crossed by a bridge every so often.
                float span = along / 0.085f;
                bool bridge = Math.Abs(span - (float)Math.Round(span)) * 0.085f < 0.0045f;
                if (bridge) c = Rgba.Lerp(look.Street, look.Lit, 0.1f);
                else if (q < 0.0016f) c = Quay;
                else
                {
                    c = Water.Scaled(1f + ctx.Fine.Sample(wu / 0.006f, wv / 0.02f) * 0.08f);
                    if (q < 0.0028f) c = c.Scaled(0.75f); // the quay's shadow on the water
                }
                return c;
            }

            c = look.Street.Scaled(1f + ctx.Stipple.Sample(wu / 0.0025f, wv / 0.0025f) * 0.035f);
            // Shadows of the houses on either side, cast to the lower right.
            float shade = 0f;
            if (-dn > 0f) shade = Math.Max(shade, MathUtil.Clamp01((slen * -dn - (q + walk)) / 0.002f + 0.5f));
            if (dn > 0f) shade = Math.Max(shade, MathUtil.Clamp01((slen * dn - (2f * hw - q + walk)) / 0.002f + 0.5f));
            c = c.Scaled(1f - 0.3f * shade);

            float tLu = lu * tu + lv * tv, tLn = lu * nu + lv * nv;
            if (kind == 1 || kind == 2)
            {
                // Dashed centre line on avenues; a planted median on the boulevards.
                if (kind == 2 && fromCentre < 0.0035f)
                {
                    c = Rgba.Lerp(look.Yard, Lawn, 0.4f);
                    c = Crowns(c, look, along, fromCentre, 0.0105f, 0.0036f, tLu, tLn, px, 0f);
                    return c;
                }
                float dash = along / 0.009f;
                if (kind == 1 && fromCentre < 0.0005f + px * 0.25f && dash - (float)Math.Floor(dash) < 0.5f)
                    c = Rgba.Lerp(c, Marking, 0.55f);
                // Rows of trees along the kerbs.
                c = Crowns(c, look, along, q - 0.0032f, 0.0115f, 0.0034f, tLu, tLn, px, 0.4f);
            }
            return c;
        }

        /// <summary>A row of tree crowns at regular spacing along a street, centred <paramref name="off"/> across it.</summary>
        private static Rgba Crowns(Rgba c, Look look, float along, float off, float spacing, float r, float tLu, float tLn, float px, float phase)
        {
            float k = along / spacing + phase;
            float da = (k - (float)Math.Round(k)) * spacing;
            float dist = MathUtil.Sqrt(da * da + off * off);
            // Shadow first (offset away from the moon), then the crown over it.
            float sa = da + tLu * r * 0.9f, sn = off + tLn * r * 0.9f;
            if (MathUtil.Sqrt(sa * sa + sn * sn) < r) c = c.Scaled(0.7f);
            if (dist < r + px)
            {
                float lit = (da * tLu + off * tLn) / r;
                Rgba crown = look.Tree.Scaled(0.85f + 0.35f * lit);
                if (dist < r * 0.45f && lit > 0.1f) crown = Rgba.Lerp(crown, look.Lit, 0.12f);
                c = Rgba.Lerp(c, crown, MathUtil.Clamp01((r - dist) / px + 0.5f));
            }
            return c;
        }

        // ------------------------------------------------------------------ blocks

        /// <summary>A perimeter block: a row of houses along each street, gardens and courtyards behind.</summary>
        private static Rgba Block(TerrainContext ctx, Look look, float inner, float along, float wu, float wv, float dn, bool core,
            float px, float lu, float lv, int eh, int bh, int seed)
        {
            float depth = (core ? 0.016f : look.Flat ? 0.032f : 0.018f) * (0.85f + ((bh >> 3) & 15) / 15f * 0.3f);
            float lotW = core ? 0.009f + ((bh >> 7) & 7) * 0.0007f : look.Flat ? 0.032f : 0.012f + ((bh >> 7) & 7) * 0.0009f;
            float la = along / lotW;
            int li = (int)Math.Floor(la);
            float lf = la - li;
            int hl = MathUtil.Hash(li, eh, seed) & 0x7fffffff;
            float ldepth = depth * (0.8f + ((hl >> 4) & 15) / 15f * 0.45f);
            bool passage = hl % 11 == 0 && lf > 0.38f && lf < 0.62f;

            if (inner < ldepth && !passage)
            {
                Rgba roof = look.Roofs[(hl >> 8) % look.Roofs.Length].Scaled(0.9f + ((hl >> 12) & 15) / 15f * 0.2f);
                Rgba col = look.Flat ? FlatRoof(look, roof, inner / ldepth, lf, hl, lu, lv) : PitchedRoof(look, roof, inner / ldepth, lf, dn, hl);
                return Rgba.Lerp(look.Walk, col, MathUtil.Clamp01(0.5f + inner / px));
            }

            // Courtyard: garden green, a path or two, trees, and the houses' shadow.
            float yard = inner - ldepth;
            Rgba c = look.Yard.Scaled(1f + ctx.Stipple.Sample(wu / 0.006f, wv / 0.006f) * 0.08f);
            if (ctx.Fields.Sample(wu / 0.02f, wv / 0.02f) > 0.35f) c = Rgba.Lerp(c, look.Walk, 0.35f); // yards paved over
            if (dn > 0f && yard < ShadowLength(look) * dn) c = c.Scaled(0.68f);
            c = Trees(c, look, wu, wv, 0.012f, look.TreeChance * 0.6f, seed + 11, px, lu, lv);
            return c;
        }

        private static float ShadowLength(Look look) => look.Flat ? 0.02f : 0.011f;

        /// <summary>A two-slope roof with its ridge along the street; <paramref name="tr"/> runs 0 (street) to 1 (yard).</summary>
        private static Rgba PitchedRoof(Look look, Rgba roof, float tr, float lf, float dn, int hl)
        {
            // The slope towards the street faces the street; the other faces the yard.
            float k = (tr < 0.5f ? dn : -dn) * look.Pitch;
            Rgba col = k > 0f ? Rgba.Lerp(roof, look.Lit, k * 0.85f) : roof.Scaled(1f + k * 0.7f);
            if (Math.Abs(tr - 0.5f) < 0.045f) col = Rgba.Lerp(col, look.Lit, 0.22f);       // ridge
            if (tr < 0.04f || tr > 0.96f) col = col.Scaled(0.85f);                           // eaves
            if (lf < 0.035f || lf > 0.965f) col = col.Scaled(0.74f);                         // party walls
            if ((hl & 7) == 1 && Math.Abs(tr - 0.3f) < 0.07f && Math.Abs(lf - 0.72f) < 0.07f) col = Chimney;
            else if ((hl & 7) == 2 && tr > 0.14f && tr < 0.36f && Math.Abs(lf - 0.5f) < 0.13f) col = Rgba.Lerp(col, look.Lit, 0.18f); // dormer
            return col;
        }

        /// <summary>A flat roof with a lit parapet and plant on top (modern towns).</summary>
        private static Rgba FlatRoof(Look look, Rgba roof, float tr, float lf, int hl, float lu, float lv)
        {
            Rgba col = roof;
            if (tr < 0.05f || tr > 0.95f || lf < 0.03f || lf > 0.97f) col = Rgba.Lerp(col, look.Lit, 0.3f);
            if ((hl & 3) == 0 && tr > 0.3f && tr < 0.55f && lf > 0.25f && lf < 0.45f) col = Chimney;
            else if ((hl & 3) == 1 && tr > 0.55f && tr < 0.8f && lf > 0.5f && lf < 0.7f) col = Rgba.Lerp(col, look.Lit, 0.4f);
            if ((hl & 5) == 4 && tr > 0.2f && tr < 0.8f && Math.Abs(lf - 0.15f) < 0.05f) col = col.Scaled(0.8f); // skylight strip
            return col;
        }

        /// <summary>Detached houses in gardens at the edge of town, with hedges between the plots.</summary>
        private static Rgba Villa(TerrainContext ctx, Look look, float inner, float along, float wu, float wv, float dn, float nu, float nv,
            float px, float lu, float lv, int eh, int seed)
        {
            const float lotW = 0.024f, setback = 0.0055f;
            float la = along / lotW;
            int li = (int)Math.Floor(la);
            float lf = la - li;
            int hl = MathUtil.Hash(li, eh, seed + 5) & 0x7fffffff;
            float hd = 0.0085f + ((hl >> 4) & 7) * 0.0006f;
            float w0 = 0.22f + ((hl >> 8) & 7) * 0.012f, w1 = 0.78f - ((hl >> 11) & 7) * 0.012f;
            float ti = (inner - setback) / hd;
            if (ti >= 0f && ti <= 1f && lf > w0 && lf < w1)
            {
                Rgba roof = look.Roofs[(hl >> 14) % look.Roofs.Length];
                float across = (lf - w0) / (w1 - w0);
                Rgba col = PitchedRoof(look, roof, ti, across, dn, hl);
                return col;
            }
            Rgba c = Lawn.Scaled(1f + ctx.Stipple.Sample(wu / 0.005f, wv / 0.005f) * 0.07f);
            if (inner < setback && Math.Abs(lf - (w0 + w1) * 0.5f) < 0.05f) c = Rgba.Lerp(c, look.Walk, 0.6f); // the drive
            if (lf < 0.025f || lf > 0.975f) c = Rgba.Lerp(c, look.Tree, 0.7f);                             // hedge
            // The house's shadow on the lawn behind it.
            if (dn > 0f && ti > 1f && (ti - 1f) * hd < 0.009f * dn && lf > w0 && lf < w1 + 0.06f) c = c.Scaled(0.7f);
            return Trees(c, look, wu, wv, 0.012f, look.TreeChance + 0.15f, seed + 23, px, lu, lv);
        }

        /// <summary>A park: lawns, a winding path, clumps of trees and sometimes a pond.</summary>
        private static Rgba Park(TerrainContext ctx, Look look, float wu, float wv, float ax, float ay, float e, int bh, float px, float lu, float lv, int seed)
        {
            Rgba c = Lawn.Scaled(1f + ctx.Stipple.Sample(wu / 0.007f, wv / 0.007f) * 0.06f);
            float dx = wu - ax, dy = wv - ay;
            float pd = MathUtil.Sqrt(dx * dx + dy * dy);
            if (bh % 3 == 0)
            {
                float rim = 0.024f + ctx.Warp.Sample(wu / 0.02f, wv / 0.02f) * 0.007f;
                if (pd < rim)
                {
                    Rgba w = Water.Scaled(1f + ctx.Fine.Sample(wu / 0.004f, wv / 0.01f) * 0.06f);
                    if (rim - pd < 0.0015f) w = Rgba.Lerp(w, look.Walk, 0.5f);
                    return w;
                }
            }
            if (Math.Abs(ctx.Warp.Sample(wu / 0.035f + 3.1f, wv / 0.035f)) < 0.05f || e < 0.0025f) c = Rgba.Lerp(c, look.Walk, 0.75f);
            return Trees(c, look, wu, wv, 0.0105f, 0.55f, seed + 31, px, lu, lv);
        }

        /// <summary>A paved square with a statue on a plinth, trees round the edge.</summary>
        private static Rgba Square(TerrainContext ctx, Look look, float wu, float wv, float ax, float ay, float e, float along, float px, float lu, float lv, int seed)
        {
            Rgba c = Paving(ctx, look, wu, wv, px);
            float dx = wu - ax, dy = wv - ay;
            c = Monument(c, look, dx, dy, 0.006f, lu, lv, px, false);
            if (e > 0.004f && e < 0.0085f)
            {
                float k = along / 0.012f;
                float da = (k - (float)Math.Round(k)) * 0.012f, dd = e - 0.006f;
                float r = 0.0032f, dist = MathUtil.Sqrt(da * da + dd * dd);
                if (dist < r) c = Rgba.Lerp(c, look.Tree.Scaled(0.9f + 0.3f * ((da + dd) * 0.5f / r)), MathUtil.Clamp01((r - dist) / px + 0.5f));
            }
            return c;
        }

        private static Rgba Paving(TerrainContext ctx, Look look, float x, float y, float px)
        {
            Rgba c = look.Plaza.Scaled(1f + ctx.Stipple.Sample(x / 0.002f, y / 0.002f) * 0.03f);
            float gx = x / 0.006f, gy = y / 0.006f;
            if (px < 0.008f && (gx - (float)Math.Floor(gx) < 0.08f || gy - (float)Math.Floor(gy) < 0.08f)) c = c.Scaled(0.92f);
            return c;
        }

        /// <summary>A round plinth with a statue, or a fountain basin; its shadow falls to the lower right.</summary>
        private static Rgba Monument(Rgba c, Look look, float dx, float dy, float r, float lu, float lv, float px, bool fountain)
        {
            float d = MathUtil.Sqrt(dx * dx + dy * dy);
            float sx = dx + lu * r * 0.8f, sy = dy + lv * r * 0.8f;
            if (MathUtil.Sqrt(sx * sx + sy * sy) < r) c = c.Scaled(0.72f);
            if (d < r)
            {
                if (fountain)
                {
                    c = d > r * 0.82f ? Rgba.Lerp(look.Plaza, look.Lit, 0.35f) : Water.Scaled(1.1f + 0.15f * MathUtil.Sin(d / r * 18f));
                    if (d < r * 0.18f) c = Rgba.Lerp(look.Lit, Rgba.White, 0.2f);
                }
                else
                {
                    float lit = (dx * lu + dy * lv) / r;
                    c = Rgba.Lerp(look.Plaza, look.Lit, 0.15f + 0.25f * lit);
                    if (d < r * 0.4f) c = Chimney;
                }
            }
            return c;
        }

        private static Rgba StationSquare(TerrainContext ctx, Look look, float su, float sv, float u, float v, float px, float lu, float lv, int seed)
        {
            Rgba c = Paving(ctx, look, u, v, px);
            c = Monument(c, look, su, sv, 0.0105f, lu, lv, px, true);
            // Trees round the square; the frontage towards the station stays open.
            if (Math.Abs(u) > 0.074f || v > 0.158f)
            {
                float alongS = Math.Abs(u) > 0.074f ? v : u;
                float off = Math.Abs(u) > 0.074f ? Math.Abs(u) - 0.079f : v - 0.163f;
                c = Crowns(c, look, alongS, off, 0.012f, 0.0034f, lu, lv, px, 0.25f);
            }
            return c;
        }

        /// <summary>A cross-shaped church with an apse and a west tower on its own plaza.</summary>
        private static Rgba Church(TerrainContext ctx, Look look, float x, float y, float px, float lu, float lv, int seed)
        {
            Rgba c = Paving(ctx, look, x, y, px);
            float r = MathUtil.Sqrt(x * x + y * y);
            if (r > 0.047f) c = Crowns(c, look, MathUtil.Atan2(y, x) * 0.05f, r - 0.05f, 0.012f, 0.0034f, lu, lv, px, 0f);
            // Shadow: the footprint seen from a point nudged towards the moon.
            if (InChurch(x + lu * 0.016f, y + lv * 0.016f) > 0 && InChurch(x, y) == 0) return c.Scaled(0.66f);
            int part = InChurch(x, y);
            if (part == 0) return c;
            Rgba roof = ChurchRoof;
            float k;
            switch (part)
            {
                case 1: k = (y > 0f ? lv : -lv) * 0.6f; break;                           // nave: ridge along x
                case 2: k = (x - 0.012f > 0f ? lu : -lu) * 0.6f; break;                  // transept: ridge along y
                case 3: k = ((x - 0.032f) * lu + y * lv) / 0.0085f * 0.5f; break;        // apse: a half cone
                default:                                                                   // tower: four facets
                    float fx = x + 0.04f, fy = y;
                    k = (Math.Abs(fx) > Math.Abs(fy) ? (fx > 0f ? lu : -lu) : (fy > 0f ? lv : -lv)) * 0.7f;
                    break;
            }
            Rgba col = k > 0f ? Rgba.Lerp(roof, look.Lit, k * 0.6f) : roof.Scaled(1f + k * 0.5f);
            if (part == 1 && Math.Abs(y) < 0.0007f) col = Rgba.Lerp(col, look.Lit, 0.3f);
            if (part == 2 && Math.Abs(x - 0.012f) < 0.0007f) col = Rgba.Lerp(col, look.Lit, 0.3f);
            return col;
        }

        /// <summary>0 outside, 1 nave, 2 transept, 3 apse, 4 tower.</summary>
        private static int InChurch(float x, float y)
        {
            if (Math.Abs(x + 0.04f) < 0.0085f && Math.Abs(y) < 0.0085f) return 4;
            if (Math.Abs(x - 0.012f) < 0.0085f && Math.Abs(y) < 0.022f) return 2;
            if (Math.Abs(x) < 0.032f && Math.Abs(y) < 0.0095f) return 1;
            float ax = x - 0.032f;
            if (ax > 0f && ax * ax + y * y < 0.0085f * 0.0085f) return 3;
            return 0;
        }

        /// <summary>Scattered tree crowns on a jittered grid, each lit on the moon side over its own shadow.</summary>
        private static Rgba Trees(Rgba c, Look look, float x, float y, float cell, float chance, int seed, float px, float lu, float lv)
        {
            int ix = (int)Math.Floor(x / cell), iy = (int)Math.Floor(y / cell);
            float bestCov = 0f, shadow = 0f;
            Rgba crown = c;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int h = MathUtil.Hash(ix + i, iy + j, seed) & 0x7fffffff;
                    if ((h & 1023) / 1023f > chance) continue;
                    float cx = (ix + i + 0.5f + (((h >> 10) & 255) / 255f - 0.5f) * 0.6f) * cell;
                    float cy = (iy + j + 0.5f + (((h >> 18) & 255) / 255f - 0.5f) * 0.6f) * cell;
                    float r = cell * (0.28f + ((h >> 26) & 15) / 15f * 0.16f);
                    float dx = x - cx, dy = y - cy;
                    float dist = MathUtil.Sqrt(dx * dx + dy * dy);
                    float sx = dx + lu * r * 0.9f, sy = dy + lv * r * 0.9f;
                    if (MathUtil.Sqrt(sx * sx + sy * sy) < r) shadow = 0.32f;
                    float cov = MathUtil.Clamp01((r - dist) / px + 0.5f);
                    if (cov > bestCov)
                    {
                        bestCov = cov;
                        float lit = (dx * lu + dy * lv) / r;
                        crown = look.Tree.Scaled(0.82f + 0.38f * lit + ((h >> 5) & 3) * 0.03f);
                        if (dist < r * 0.4f && lit > 0.15f) crown = Rgba.Lerp(crown, look.Lit, 0.1f);
                    }
                }
            c = c.Scaled(1f - shadow);
            return bestCov > 0f ? Rgba.Lerp(c, crown, bestCov) : c;
        }

        // ------------------------------------------------------------------ cells

        private static int Mod(int a, int m) => ((a % m) + m) % m;

        private static float Jit(int i, int seed) => ((MathUtil.Hash(i, seed) & 1023) / 1023f - 0.5f);

        /// <summary>Boundary of an irregular but straight lattice: line i sits near i * step.</summary>
        private static float Bound(int i, float step, int seed) => (i + Jit(i, seed) * 0.32f) * step;

        private static int Index(float x, float step, int seed)
        {
            int i = (int)Math.Floor(x / step);
            if (x < Bound(i, step, seed)) i--;
            else if (x >= Bound(i + 1, step, seed)) i++;
            return i;
        }

        private static void GridSteps(bool core, Look look, out float sx, out float sy)
        {
            if (core && look.CorePlan == 1) { sx = look.CoreBlock; sy = look.CoreBlock * 0.92f; }
            else if (look.Flat) { sx = 0.2f; sy = 0.24f; }
            else { sx = 0.135f; sy = 0.17f; }
        }

        /// <summary>
        /// The block a point lies in and the distance to its nearest street. The old town is
        /// radio-concentric (rings of blocks round the centre, six radial avenues); beyond the
        /// ring the streets form an irregular grid of straight, continuous lines.
        /// </summary>
        private static void Lattice(float x, float y, bool core, Look look, int seed, out int ia, out int ja, out float edge,
            out float nx, out float ny, out float along, out bool avenue, out bool canal, out int eh)
        {
            canal = false;
            if (core && look.CorePlan == 0)
            {
                const float ring = 0.078f;
                float rho = Math.Max(1e-4f, MathUtil.Sqrt(x * x + y * y));
                float phi = MathUtil.Atan2(y, x);
                int ri = Index(rho, ring, seed + 5);
                float r0 = Math.Max(0f, Bound(ri, ring, seed + 5)), r1 = Bound(ri + 1, ring, seed + 5), mid = (r0 + r1) * 0.5f;
                int n = Math.Max(5, (int)Math.Round(MathUtil.Tau * mid / (0.1f + (MathUtil.Hash(ri, seed) & 255) / 255f * 0.04f)));
                float sw = MathUtil.Tau / n, phase = (MathUtil.Hash(ri, seed + 1) & 1023) / 1023f * sw;
                float a = phi - phase;
                a -= (float)Math.Floor(a / MathUtil.Tau) * MathUtil.Tau;
                int si = (int)Math.Floor(a / sw);
                float fa = a - si * sw;
                float rx = x / rho, ry = y / rho;
                ia = ri; ja = si;
                float dIn = rho - r0, dOut = r1 - rho, dCw = fa * rho, dCcw = (sw - fa) * rho;
                edge = dIn; nx = -rx; ny = -ry; along = phi * rho; eh = MathUtil.Hash(ri * 2, 0, seed);
                avenue = ri > 0 && ri % 4 == 0;
                canal = look.Canals && ri > 0 && ri % 2 == 1;
                if (dOut < edge) { edge = dOut; nx = rx; ny = ry; eh = MathUtil.Hash(ri * 2 + 2, 0, seed); avenue = (ri + 1) % 4 == 0; canal = look.Canals && (ri + 1) % 2 == 1; }
                if (dCw < edge) { edge = dCw; nx = ry; ny = -rx; along = rho; eh = MathUtil.Hash(ri, si, seed + 7); avenue = false; canal = false; }
                if (dCcw < edge) { edge = dCcw; nx = -ry; ny = rx; along = rho; eh = MathUtil.Hash(ri, si + 1, seed + 7); avenue = false; canal = false; }
                // Six radial avenues from the centre to the old gates.
                float spoke = MathUtil.Tau / 6f, sp = (phi + MathUtil.Tau) / spoke;
                float dSpoke = Math.Abs(sp - (float)Math.Round(sp)) * spoke * rho;
                if (dSpoke < edge)
                {
                    edge = dSpoke;
                    float side = sp - (float)Math.Round(sp) > 0f ? -1f : 1f;
                    nx = -ry * side; ny = rx * side; along = rho; avenue = true; canal = false;
                    eh = MathUtil.Hash((int)Math.Round(sp), 0x5B, seed);
                }
                eh &= 0x7fffffff;
                return;
            }

            GridSteps(core, look, out float gx, out float gy);
            int col = Index(x, gx, seed), row = Index(y, gy, seed + 13);
            float b0 = Bound(col, gx, seed), b1 = Bound(col + 1, gx, seed);
            float c0 = Bound(row, gy, seed + 13), c1 = Bound(row + 1, gy, seed + 13);
            ia = col; ja = row;
            float dl = x - b0, dr = b1 - x, db = y - c0, dt = c1 - y;
            int lineV = col; bool vertical = true;
            edge = dl; nx = -1f; ny = 0f; along = y;
            if (dr < edge) { edge = dr; nx = 1f; lineV = col + 1; }
            if (db < edge) { edge = db; nx = 0f; ny = -1f; along = x; vertical = false; lineV = row; }
            if (dt < edge) { edge = dt; nx = 0f; ny = 1f; along = x; vertical = false; lineV = row + 1; }
            if (core)
            {
                // The old grid: a main cross (cardo and decumanus) and the odd wider street.
                avenue = lineV == 0 || Mod(lineV, 5) == 0;
                canal = false;
            }
            else
            {
                avenue = vertical ? Mod(lineV, 4) == 0 : Mod(lineV, 3) == 0;
                canal = look.Canals && vertical && Mod(lineV, 4) == 2;
            }
            eh = MathUtil.Hash(lineV, vertical ? 1 : 2, seed) & 0x7fffffff;
        }

        /// <summary>A point well inside a block, for its monument or pond.</summary>
        private static void BlockCentre(float x, float y, bool core, Look look, int seed, int ia, int ja, out float cx, out float cy)
        {
            if (core && look.CorePlan == 0)
            {
                float rho = Math.Max(1e-4f, MathUtil.Sqrt(x * x + y * y));
                float mid = (Bound(ia, 0.078f, seed + 5) + Bound(ia + 1, 0.078f, seed + 5)) * 0.5f;
                cx = x / rho * mid; cy = y / rho * mid;
                return;
            }
            GridSteps(core, look, out float gx, out float gy);
            cx = (Bound(ia, gx, seed) + Bound(ia + 1, gx, seed)) * 0.5f;
            cy = (Bound(ja, gy, seed + 13) + Bound(ja + 1, gy, seed + 13)) * 0.5f;
        }
    }
}
