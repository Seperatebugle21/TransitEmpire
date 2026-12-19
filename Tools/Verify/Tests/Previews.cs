using System;
using System.Diagnostics;
using System.IO;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>
    /// Renders the procedural art to PNG so the art direction can be reviewed without Unity:
    /// terrain, a mid-game map mock-up (fog, routes, markers, trains), dioramas and the icon set.
    /// </summary>
    public static class Previews
    {
        public static string OutDir => Path.Combine(Program.RepoRoot, "Tools", "Verify", "out");

        public static void Run(string only = null)
        {
            if (only == "cutscenes") { Cutscenes(); return; }
            if (only == "icon") { AppIcon(); return; }
            if (only == "trains") { TrainSheet(); return; }
            if (only == "figures") { FigureSheet(); return; }
            if (only == "stations") { StationSheet(); Dioramas(TestData.Load()); return; }
            GameData d = TestData.Load();
            var sw = Stopwatch.StartNew();
            var sim = GameSimulation.NewGame(d, 2222, DateTime.UtcNow);
            for (int i = 0; i < 22; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            sim.GrantMoney(1e6);
            sim.TryPurchaseUpgrade("additional_trains", -1);
            sim.FastForward(30f);
            WorldMap w = sim.World;
            Console.WriteLine($"world+network: {sw.ElapsedMilliseconds} ms");
            if (only == "tiles") { DetailTiles(sim); return; }

            sw.Restart();
            Region homeRegion = w.Regions[0];
            Image terrain = TerrainRenderer.Render(w, homeRegion.MinX, homeRegion.MinY, homeRegion.MaxX - homeRegion.MinX, homeRegion.MaxY - homeRegion.MinY, 2560);
            Console.WriteLine($"terrain {terrain.Width}x{terrain.Height}: {sw.ElapsedMilliseconds} ms");
            PngWriter.Save(terrain, Path.Combine(OutDir, "terrain.png"));

            MapMock(sim, terrain);
            DetailTiles(sim);
            AtlasOverview(sim);
            Dioramas(d);
            IconSheet(d);
            Cutscenes();
            TrainSheet();
            StationSheet();
            FigureSheet();
            AppIcon();
        }

        /// <summary>The app icon at full size, plus a strip of the sizes a phone shows it at.</summary>
        private static void AppIcon()
        {
            var sw = Stopwatch.StartNew();
            Image full = AppIconArt.Render(1024);
            PngWriter.Save(full, Path.Combine(OutDir, "app_icon.png"));
            int[] sizes = { 180, 120, 87, 60, 40 };
            var strip = new Image(180 * sizes.Length + 20 * (sizes.Length + 1), 220, Rgba.Hex("#202428"));
            int x = 20;
            foreach (int size in sizes)
            {
                strip.Draw(AppIconArt.Render(size), x, 20);
                x += 180 + 20;
            }
            PngWriter.Save(strip, Path.Combine(OutDir, "app_icon_sizes.png"));
            Console.WriteLine($"app icon: {sw.ElapsedMilliseconds} ms");
        }

        /// <summary>Every traveller variant: eight walk frames then four idle frames, on a dusk background.</summary>
        private static void FigureSheet()
        {
            const int h = 96;
            int fw = FigureArt.FrameWidth(h);
            var sheet = new Image(fw * FigureArt.Frames, h * (FigureArt.Variants + 1));
            sheet.Fill(Rgba.Hex("#2A3A47"));
            var sw = Stopwatch.StartNew();
            for (int v = 0; v <= FigureArt.Variants; v++)
                sheet.Draw(FigureArt.Sheet(v % FigureArt.Variants, v == FigureArt.Variants, h), 0, (FigureArt.Variants - v) * h);
            Console.WriteLine($"figures: {FigureArt.Variants + 1} sheets in {sw.ElapsedMilliseconds} ms");

            // Boats with their wakes on a night sea, at the size the map shows them (x3).
            var sea = new Image(600, 160);
            sea.Fill(Rgba.Hex("#16303F"));
            for (int v = 0; v < 3; v++)
            {
                Image wake = LightSprites.Wake(128, 48), boat = LightSprites.Boat(v, 64, 24);
                int x = 20 + v * 195;
                for (int i = 0; i < wake.Pixels.Length; i++) wake.Pixels[i] = new Rgba(0.85f, 0.92f, 0.96f, wake.Pixels[i].a * 0.3f);
                sea.Draw(wake, x, 56);
                sea.Draw(boat, x + 110, 68);
            }
            PngWriter.Save(sea, Path.Combine(OutDir, "boats.png"));
            PngWriter.Save(sheet, Path.Combine(OutDir, "figures.png"));
        }

        /// <summary>A grid of station buildings: every architecture in two manners and two grades (shed layer over a plain dusk).</summary>
        private static void StationSheet()
        {
            const int w = 1024, h = 384, cols = 4;
            var picks = new System.Collections.Generic.List<StationType>();
            for (int a = 0; a < StationCatalog.Archetypes; a++)
            {
                picks.Add(StationCatalog.Create(a % StationCatalog.Cultures, a, a % 2 == 0 ? 1 : 3));
                picks.Add(StationCatalog.Create((a + 3) % StationCatalog.Cultures, a, a % 2 == 0 ? 3 : 0));
            }
            int rows = (picks.Count + cols - 1) / cols;
            var sheet = new Image(w * cols, h * rows);
            for (int i = 0; i < picks.Count; i++)
            {
                var frame = new Image(w, h);
                var fp = new Painter(frame);
                fp.VerticalGradient(0, 0, w - 1, h - 1, Rgba.Hex("#2A3F50"), Rgba.Hex("#060B12"));
                fp.Rect(0, 0, w, h * 0.2f, Rgba.Hex("#0D151D"));
                var layer = new Image(w, h);
                var lights = new Image(w, h);
                StationArchitecture.Draw(new Painter(layer), new Painter(lights), w, h, picks[i], new Rng(31 + i), new System.Collections.Generic.List<Vec2>());
                Blur.Gaussian(lights, 3f);
                layer.Draw(lights, 0, 0, BlendMode.Add, 1f);
                frame.Draw(layer, 0, 0);
                sheet.Draw(frame, (i % cols) * w, (rows - 1 - i / cols) * h);
            }
            PngWriter.Save(sheet, Path.Combine(OutDir, "stations.png"));
        }

        /// <summary>The home company's fifteen classes plus a sample of foreign ones: engine and one carriage each.</summary>
        private static void TrainSheet()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 2222, DateTime.UtcNow);
            var classes = new System.Collections.Generic.List<TrainClass>(sim.TrainClasses.OfRegion(0));
            for (int r = 1; r <= 3; r++) classes.AddRange(sim.TrainClasses.OfRegion(r));
            Console.WriteLine($"train classes: {sim.TrainClasses.All.Count} in the atlas");
            const int rowH = 104, cols = 3, colW = 700;
            int rows = (classes.Count + cols - 1) / cols;
            var sheet = new Image(cols * colW, rows * rowH);
            sheet.Fill(Rgba.Hex("#1A2733"));
            for (int i = 0; i < classes.Count; i++)
            {
                int x = (i % cols) * colW + 10, y = (rows - 1 - i / cols) * rowH + 4;
                Image car = TrainArt.Carriage(classes[i]);
                Image loco = TrainArt.Locomotive(classes[i]);
                sheet.Draw(car, x, y);
                sheet.Draw(loco, x + car.Width + 4, y);
            }
            PngWriter.Save(sheet, Path.Combine(OutDir, "trains.png"));
        }

        /// <summary>Every story illustration, flattened the way the cutscene player shows it (layers centred, lights glowing).</summary>
        private static void Cutscenes()
        {
            const int w = 960, h = 540, cols = 4;
            int rows = (CutscenePainter.Scenes.Length + cols - 1) / cols;
            var sheet = new Image(w * cols, h * rows);
            for (int i = 0; i < CutscenePainter.Scenes.Length; i++)
            {
                var sw = Stopwatch.StartNew();
                CutsceneArt art = CutscenePainter.Paint(CutscenePainter.Scenes[i], 77, w, h);
                long ms = sw.ElapsedMilliseconds;
                var frame = new Image(w, h);
                for (int k = 0; k < art.Layers.Count; k++)
                {
                    Image layer = art.Layers[k].Image;
                    int ox = -(layer.Width - w) / 2;
                    frame.Draw(layer, ox, 0);
                    var glow = new Painter(frame) { Mode = BlendMode.Add };
                    foreach (CutsceneLight light in art.Lights)
                        if (light.Layer == k)
                            glow.Glow(ox + light.U * layer.Width, light.V * h, light.Radius * h, light.Color, 0.35f);
                }
                sheet.Draw(frame, (i % cols) * w, (rows - 1 - i / cols) * h);
                PngWriter.Save(frame, Path.Combine(OutDir, $"cutscene_{CutscenePainter.Scenes[i]}.png"));
                Console.WriteLine($"cutscene {CutscenePainter.Scenes[i]}: {ms} ms, {art.Lights.Count} lights, {art.Smoke.Count} smoke, weather {art.Weather}");
            }
            PngWriter.Save(sheet, Path.Combine(OutDir, "cutscenes.png"));
        }

        /// <summary>Close-up detail tiles around the first city at five zoom levels, plus a 2×2 seam check.</summary>
        private static void DetailTiles(GameSimulation sim)
        {
            var ctx = new TerrainContext(sim.World);
            var towns = new System.Collections.Generic.List<TownSpot>();
            foreach (Station s in sim.Network.Stations)
                towns.Add(new TownSpot { Position = s.Position, Level = 4 + s.Id % 6, Seed = s.Id * 7919, Angle = s.Id * 0.7f });
            Vec2 c = sim.Network.Stations[0].Position;
            float[] sizes = { 400f, 100f, 25f, 6f, 1.6f };
            const int px = 256;
            var sheet = new Image(px * sizes.Length + 8 * (sizes.Length - 1), px * 2 + 8);
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < sizes.Length; i++)
            {
                Image tile = TerrainRenderer.RenderTile(ctx, c.x - sizes[i] * 0.5f, c.y - sizes[i] * 0.5f, sizes[i], px, towns);
                sheet.Draw(tile, i * (px + 8), px + 8);
            }
            Console.WriteLine($"detail tiles: {sw.ElapsedMilliseconds / sizes.Length} ms per 256px tile");
            // Seam check: four neighbouring 3 km tiles next to the city, drawn edge to edge.
            for (int k = 0; k < 4; k++)
            {
                int tx = k % 2, ty = k / 2;
                Image tile = TerrainRenderer.RenderTile(ctx, c.x - 3f + tx * 3f, c.y - 3f + ty * 3f, 3f, px / 2, towns);
                sheet.Draw(tile, tx * (px / 2), ty * (px / 2));
            }
            PngWriter.Save(sheet, Path.Combine(OutDir, "detail_tiles.png"));

            // The same town as each country builds it: the deepest zoom (1.56 km tile) and two
            // levels coarser, to check that detail fades into texture instead of aliasing.
            var townSheet = new Image(3 * 392, 6 * 392);
            townSheet.Fill(Rgba.Hex("#101820"));
            sw.Restart();
            for (int style = 0; style < 6; style++)
            {
                var styled = new System.Collections.Generic.List<TownSpot>();
                foreach (TownSpot t in towns) styled.Add(new TownSpot { Position = t.Position, Level = 7, Seed = t.Seed, Angle = t.Angle, Style = style });
                float[] views = { 1.15f, 0.78f, 6.25f };
                for (int k = 0; k < views.Length; k++)
                {
                    Vec2 at = new Vec2(c.x + (k == 1 ? 0.62f : 0f), c.y + (k == 1 ? 0.55f : 0.25f));
                    Image tile = TerrainRenderer.RenderTile(ctx, at.x - views[k] * 0.5f, at.y - views[k] * 0.5f, views[k], 384, styled);
                    townSheet.Draw(tile, k * 392, (5 - style) * 392);
                }
            }
            Console.WriteLine($"town tiles: {sw.ElapsedMilliseconds / 18} ms per 384px tile");
            PngWriter.Save(townSheet, Path.Combine(OutDir, "towns.png"));
        }

        /// <summary>The whole atlas at a glance with only the home country open (as a new player sees it).</summary>
        private static void AtlasOverview(GameSimulation sim)
        {
            WorldMap w = sim.World;
            var sw = Stopwatch.StartNew();
            // Every country, as a late-game player would know them (the variety of landscapes).
            AtlasGenerator.EnsureThrough(w, w.Regions.Count - 1);
            Image atlas = TerrainRenderer.Render(w, 2400);
            PngWriter.Save(atlas, Path.Combine(OutDir, "atlas_full.png"));
            var fogRenderer = new FogRenderer(w, 1000);
            var continents = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < w.Continents.Count; i++) if (sim.Exploration.IsUnlocked(i)) continents.Add(i);
            var points = new System.Collections.Generic.List<Vec2>();
            foreach (Station s in sim.Network.Stations) points.Add(s.Position);
            FogImage fog = fogRenderer.Render(points, continents, new System.Collections.Generic.HashSet<int> { 0, 1 });
            for (int y = 0; y < atlas.Height; y++)
                for (int x = 0; x < atlas.Width; x++)
                {
                    float wx = w.MinX + (x + 0.5f) * w.Width / atlas.Width, wy = w.MinY + (y + 0.5f) * w.Height / atlas.Height;
                    Rgba f = fog.Image.Sample((wx - fog.X0) / fog.SpanX, (wy - fog.Y0) / fog.SpanY);
                    atlas.Pixels[y * atlas.Width + x] = Rgba.Over(atlas.Pixels[y * atlas.Width + x], f);
                }
            Console.WriteLine($"atlas overview: {sw.ElapsedMilliseconds} ms");
            PngWriter.Save(atlas, Path.Combine(OutDir, "atlas.png"));
        }

        private static void MapMock(GameSimulation sim, Image terrain)
        {
            WorldMap w = sim.World;
            // Crop around the network, as the camera would frame it.
            Continent home = w.Continents[0];
            float kmPerPx = (w.Regions[0].MaxX - w.Regions[0].MinX) / terrain.Width;
            float cx = 0, cy = 0;
            foreach (Station s in sim.Network.Stations) { cx += s.Position.x; cy += s.Position.y; }
            cx /= sim.Network.Stations.Count; cy /= sim.Network.Stations.Count;
            int vw = 1400, vh = 788;
            int ox = (int)(cx / kmPerPx) - vw / 2, oy = (int)(cy / kmPerPx) - vh / 2;
            var view = new Image(vw, vh);
            for (int y = 0; y < vh; y++)
                for (int x = 0; x < vw; x++)
                    view.Pixels[y * vw + x] = terrain.GetClamped(x + ox, y + oy);

            // Fog of war.
            var fogRenderer = new FogRenderer(w, 1792);
            var unlocked = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < w.Continents.Count; i++) if (sim.Exploration.IsUnlocked(i)) unlocked.Add(i);
            var stationPoints = new System.Collections.Generic.List<Vec2>();
            foreach (Station s in sim.Network.Stations) stationPoints.Add(s.Position);
            FogImage fog = fogRenderer.Render(stationPoints, unlocked, new System.Collections.Generic.HashSet<int>(sim.Exploration.UnlockedRegions));
            for (int y = 0; y < vh; y++)
                for (int x = 0; x < vw; x++)
                {
                    float wx = (x + ox + 0.5f) * kmPerPx, wy = (y + oy + 0.5f) * kmPerPx;
                    Rgba f = fog.Image.Sample((wx - fog.X0) / fog.SpanX, (wy - fog.Y0) / fog.SpanY);
                    view.Pixels[y * vw + x] = Rgba.Over(view.Pixels[y * vw + x], f);
                }

            var p = new Painter(view);
            Vec2 ToView(Vec2 km) => new Vec2(km.x / kmPerPx - ox, km.y / kmPerPx - oy);
            // Routes: glow + pale thread.
            foreach (Route r in sim.Network.Routes)
            {
                var pts = new System.Collections.Generic.List<Vec2>();
                foreach (Vec2 pt in r.Path) pts.Add(ToView(pt));
                p.Polyline(pts, 7f, Palette.Moonlight.WithAlpha(0.08f));
                p.Polyline(pts, 3.2f, Palette.Ink.WithAlpha(0.7f));
                p.Polyline(pts, 1.6f, Palette.PaleInk.WithAlpha(0.9f));
            }
            // Trains.
            var loco = SpriteLibrary.TrainDot(40);
            foreach (Train t in sim.Trains.Trains)
            {
                Vec2 pos = ToView(sim.Trains.GetPose(t, out _));
                view.Draw(loco, (int)pos.x - 20, (int)pos.y - 20);
            }
            // Station markers.
            foreach (Station s in sim.Network.Stations)
            {
                ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
                var marker = SpriteLibrary.StationMarker(theme.icon, Rgba.Hex(theme.color), 72);
                Vec2 pos = ToView(s.Position);
                view.Draw(marker, (int)pos.x - 36, (int)pos.y - 36);
            }
            // Vignette.
            var vig = AtmosphereTextures.Vignette(256);
            for (int y = 0; y < vh; y++)
                for (int x = 0; x < vw; x++)
                    view.Pixels[y * vw + x] = Rgba.Over(view.Pixels[y * vw + x], vig.Sample(x / (float)vw, y / (float)vh));
            PngWriter.Save(view, Path.Combine(OutDir, "map_mock.png"));
        }

        private static void Dioramas(GameData d)
        {
            string[] themes = { "industrial", "coastal", "cultural", "capital", "rural", "technology" };
            SiteFeature[] feats = { SiteFeature.River | SiteFeature.Mountain, SiteFeature.Coastal, SiteFeature.Forest | SiteFeature.River, SiteFeature.Plains, SiteFeature.Plains, SiteFeature.Coastal };
            int[] arch = { DioramaRenderer.ArchIron, DioramaRenderer.ArchCanopy, DioramaRenderer.ArchGothic, DioramaRenderer.ArchGlass, DioramaRenderer.ArchHalt, DioramaRenderer.ArchGlass };
            int[] levels = { 3, 6, 5, 10, 1, 9 };
            int[] styles = { 0, 1, 2, 3, 0, 4 };
            int w = 1600, h = 600;
            var sheet = new Image(w, h * themes.Length);
            for (int i = 0; i < themes.Length; i++)
            {
                var sw = Stopwatch.StartNew();
                StationType type = StationCatalog.Create(styles[i], StationCatalog.ArchetypeFor(themes[i], feats[i], 1000 + i), StationCatalog.GradeFor(levels[i]));
                DioramaLayers l = DioramaRenderer.Render(themes[i], feats[i], 2, 1000 + i, w, h, levels[i], styles[i], arch[i], type);
                Console.WriteLine($"  {themes[i]}: {type.Name}");
                var frame = new Image(w, h);
                frame.Draw(l.Sky, 0, 0);
                frame.Draw(l.Far, 0, 0);
                frame.Draw(l.Mid, 0, 0);
                frame.Draw(l.City, 0, 0);
                frame.Draw(l.Shed, 0, 0);
                frame.Draw(l.Platform, 0, 0);
                var loco = DioramaRenderer.LocomotiveSide();
                var car = DioramaRenderer.CarriageSide();
                int railY = (int)(l.TrackHeights[l.TrackHeights.Length - 1] * h);
                frame.Draw(car, 520, railY - 14);
                frame.Draw(car, 770, railY - 14);
                frame.Draw(loco, 1020, railY - 14);
                // What the game adds live: clock hands (here at ten past ten) and chimney smoke.
                var fp = new Painter(frame);
                foreach (Dial dl in l.Clocks)
                {
                    float cx = dl.X * w, cy = dl.Y * h, r = dl.R * h;
                    fp.Line(cx, cy, cx + MathUtil.Sin(-0.52f) * r * 0.52f, cy + MathUtil.Cos(-0.52f) * r * 0.52f, Math.Max(2f, r * 0.13f), Rgba.Hex("#070B10"));
                    fp.Line(cx, cy, cx + MathUtil.Sin(0.84f) * r * 0.8f, cy + MathUtil.Cos(0.84f) * r * 0.8f, Math.Max(1.5f, r * 0.085f), Rgba.Hex("#070B10"));
                }
                foreach (Vec2 sm in l.Smoke)
                    for (int k = 0; k < 4; k++) fp.Glow(sm.x * w + k * 6f, sm.y * h + 6f + k * 12f, 8f + k * 4f, Rgba.Hex("#7D8B96"), 0.35f - k * 0.06f);
                Console.WriteLine($"    clocks {l.Clocks.Length}, chimneys {l.Smoke.Length}");
                for (int k = 0; k < 14; k++)
                    frame.Draw(FigureArt.Frame((k * 3) % FigureArt.Variants, k == 5, (k * 5) % FigureArt.Frames, 46), 140 + k * 24 + (k % 3) * 5, (int)(l.PlatformTops[l.PlatformTops.Length - 1] * h) - 3);
                sheet.Draw(frame, 0, h * (themes.Length - 1 - i));
                Console.WriteLine($"diorama {themes[i]}: {sw.ElapsedMilliseconds} ms");
            }
            PngWriter.Save(sheet, Path.Combine(OutDir, "dioramas.png"));

            // Every fleet generation, on a dusk backdrop.
            var fleet = new Image(1180, 5 * 110);
            fleet.Fill(Rgba.Hex("#1A2733"));
            for (int m = 0; m < 5; m++)
            {
                int y = (4 - m) * 110 + 8;
                fleet.Draw(DioramaRenderer.CarriageSide(m), 20, y);
                fleet.Draw(DioramaRenderer.CarriageSide(m), 300, y);
                fleet.Draw(DioramaRenderer.LocomotiveSide(m), 580, y);
            }
            PngWriter.Save(fleet, Path.Combine(OutDir, "fleet_models.png"));
        }

        private static void IconSheet(GameData d)
        {
            int cell = 112, cols = 12;
            int rows = (Glyphs.All.Length + cols - 1) / cols + 2;
            var sheet = new Image(cell * cols, cell * rows, Palette.Panel.WithAlpha(1f));
            var p = new Painter(sheet);
            for (int i = 0; i < Glyphs.All.Length; i++)
            {
                int cx = (i % cols) * cell + cell / 2, cy = sheet.Height - ((i / cols) * cell + cell / 2);
                Glyphs.Draw(p, Glyphs.All[i], cx, cy, cell * 0.5f, Palette.TextPrimary);
            }
            int row = (Glyphs.All.Length + cols - 1) / cols;
            for (int i = 0; i < d.Themes.Count; i++)
            {
                var marker = SpriteLibrary.StationMarker(d.Themes[i].icon, Rgba.Hex(d.Themes[i].color), cell);
                sheet.Draw(marker, i * cell, sheet.Height - (row + 1) * cell);
            }
            sheet.Draw(SpriteLibrary.Locomotive(), 9 * cell, sheet.Height - (row + 1) * cell + 40);
            sheet.Draw(SpriteLibrary.CarriageTop(), 9 * cell + 96, sheet.Height - (row + 1) * cell + 40);
            sheet.Draw(SpriteLibrary.SelectionRing(cell), 11 * cell, sheet.Height - (row + 1) * cell);
            PngWriter.Save(sheet, Path.Combine(OutDir, "icons.png"));
        }
    }
}
