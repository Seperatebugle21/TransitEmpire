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

        public static void Run()
        {
            GameData d = TestData.Load();
            var sw = Stopwatch.StartNew();
            var sim = GameSimulation.NewGame(d, 2222, DateTime.UtcNow);
            for (int i = 0; i < 22; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            sim.GrantMoney(1e6);
            sim.TryPurchaseUpgrade("additional_trains", -1);
            sim.FastForward(30f);
            WorldMap w = sim.World;
            Console.WriteLine($"world+network: {sw.ElapsedMilliseconds} ms");

            sw.Restart();
            Image terrain = TerrainRenderer.Render(w, 2560);
            Console.WriteLine($"terrain {terrain.Width}x{terrain.Height}: {sw.ElapsedMilliseconds} ms");
            PngWriter.Save(terrain, Path.Combine(OutDir, "terrain.png"));

            MapMock(sim, terrain);
            Dioramas(d);
            IconSheet(d);
        }

        private static void MapMock(GameSimulation sim, Image terrain)
        {
            WorldMap w = sim.World;
            // Crop around the network, as the camera would frame it.
            Continent home = w.Continents[0];
            float kmPerPx = w.Width / terrain.Width;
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
            var fog = new FogRenderer(w).Render(sim.Network.Stations, id => sim.Exploration.IsUnlocked(id));
            for (int y = 0; y < vh; y++)
                for (int x = 0; x < vw; x++)
                {
                    Rgba f = fog.Sample((x + ox) / (float)terrain.Width, (y + oy) / (float)terrain.Height);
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
            string[] themes = { "industrial", "coastal", "cultural", "capital" };
            SiteFeature[] feats = { SiteFeature.River | SiteFeature.Mountain, SiteFeature.Coastal, SiteFeature.Forest | SiteFeature.River, SiteFeature.Plains };
            int w = 1600, h = 600;
            var sheet = new Image(w, h * themes.Length);
            for (int i = 0; i < themes.Length; i++)
            {
                var sw = Stopwatch.StartNew();
                DioramaLayers l = DioramaRenderer.Render(themes[i], feats[i], 2, 1000 + i, w, h);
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
                for (int k = 0; k < 14; k++)
                    frame.Draw(DioramaRenderer.Traveller(k, k == 5, 46), 140 + k * 24 + (k % 3) * 5, (int)(l.PlatformTops[l.PlatformTops.Length - 1] * h) - 3);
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
