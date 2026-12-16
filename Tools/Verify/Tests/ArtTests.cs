using System;
using System.Collections.Generic;
using System.IO;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    public static class ArtTests
    {
        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Sound effects synthesise cleanly", SoundEffects));
            t.Add(("Generative music streams without clipping", Music));
            t.Add(("All glyphs and sprites draw visible pixels", Sprites));
            t.Add(("Terrain rendering is deterministic", TerrainDeterministic));
            t.Add(("Light sprites and sea mask are well formed", LightShapes));
            t.Add(("Weather is deterministic, bounded and varied", Weather));
        }

        private static void LightShapes()
        {
            Image cone = LightSprites.HeadlightCone(128, 64);
            Assert.True(cone.Pixels[32 * 128 + 20].a > cone.Pixels[32 * 128 + 120].a, "Headlight is brightest near the lamp");
            Assert.True(cone.Pixels[32 * 128 + 60].a > cone.Pixels[2 * 128 + 60].a, "Headlight is brightest on its axis");
            Image shaft = LightSprites.LightShaft(32, 128);
            Assert.True(shaft.Pixels[110 * 32 + 16].a > shaft.Pixels[10 * 32 + 16].a, "Light shaft is brightest at the top");
            Image pool = LightSprites.LightPool(64);
            Assert.True(pool.Pixels[32 * 64 + 32].a > 0.9f && pool.Pixels[0].a < 0.01f, "Light pool is bright at the centre, dark at the corner");
            foreach (Image img in new[] { LightSprites.Ferry(96, 40), LightSprites.Bird(32, 0), LightSprites.Bird(32, 1), LightSprites.Puff(64, 3), LightSprites.Flake(16), LightSprites.Twinkle(32), LightSprites.RainStreak(4, 48) })
            {
                int visible = 0;
                foreach (Rgba px in img.Pixels) if (px.a > 0.2f) visible++;
                Assert.True(visible > 4, "Light sprite has visible pixels");
            }

            GameData d = TestData.Load();
            WorldMap w = WorldGenerator.Generate(42, d.Balance.world, d.Balance.continentNames);
            Image sea = LightSprites.SeaMask(w, 160);
            int water = 0, land = 0;
            for (int y = 0; y < sea.Height; y++)
            for (int x = 0; x < sea.Width; x++)
            {
                var p = new Vec2((x + 0.5f) * w.Width / sea.Width, (y + 0.5f) * w.Width / sea.Width);
                if (!w.InBounds(p)) continue;
                bool deep = w.SampleElevation(p) < w.SeaLevel - 0.15f, high = w.SampleElevation(p) > w.SeaLevel + 0.05f;
                float a = sea.Pixels[y * sea.Width + x].a;
                if (deep) { Assert.True(a > 0.9f, "Deep sea is fully masked in"); water++; }
                if (high) { Assert.True(a < 0.01f, "Land is masked out"); land++; }
            }
            Assert.True(water > 100 && land > 100, $"Sea mask covers both sea and land ({water}/{land})");
        }

        private static void Weather()
        {
            GameData d = TestData.Load();
            WorldMap w = WorldGenerator.Generate(7, d.Balance.world, d.Balance.continentNames);
            var a = new WeatherModel(w);
            var b = new WeatherModel(w);
            int rainy = 0, snowy = 0, foggy = 0, total = 0;
            for (int i = 0; i < 400; i++)
            {
                var p = new Vec2((i * 397 % 6400), (i * 211 % 4000));
                float hours = i * 3.7f;
                float hod = hours % 24f;
                WeatherSample s = a.Sample(p, hours, hod), t = b.Sample(p, hours, hod);
                Assert.True(s.Rain == t.Rain && s.Snow == t.Snow && s.Fog == t.Fog && s.Cloud == t.Cloud, "Weather is deterministic");
                foreach (float v in new[] { s.Rain, s.Snow, s.Fog, s.Cloud })
                    Assert.True(v >= 0f && v <= 1f && !float.IsNaN(v), "Weather values stay within 0..1");
                Assert.True(s.Rain + s.Snow <= 1.0001f, "Rain and snow share one precipitation budget");
                total++;
                if (s.Rain > 0.3f) rainy++;
                if (s.Snow > 0.3f) snowy++;
                if (s.Fog > 0.3f) foggy++;
            }
            Assert.True(rainy > 0 && rainy < total * 0.6f, $"Rain happens sometimes ({rainy}/{total})");
            Assert.True(foggy > 0, $"Fog appears ({foggy}/{total})");
            Console.WriteLine($"      weather: rain {rainy}, snow {snowy}, fog {foggy} of {total}");
        }

        private static void SoundEffects()
        {
            foreach (string id in SoundSynth.All)
            {
                float[] s = SoundSynth.Generate(id);
                float peak = 0f;
                foreach (float v in s)
                {
                    Assert.True(!float.IsNaN(v) && !float.IsInfinity(v), $"{id}: invalid sample");
                    peak = Math.Max(peak, Math.Abs(v));
                }
                Assert.True(peak > 0.1f && peak <= 1f, $"{id}: peak {peak} out of range");
                Wav.Save(s, 1, SoundSynth.SampleRate, Path.Combine(Previews.OutDir, "audio", id + ".wav"));
            }
        }

        private static void Music()
        {
            var music = new GenerativeMusic(44100, 1234) { Volume = 0.6f };
            var buffer = new float[1024 * 2];
            var all = new List<float>();
            float peak = 0f;
            double sumSq = 0;
            for (int block = 0; block < 44100 * 20 / 1024; block++)
            {
                music.Render(buffer, 2);
                foreach (float v in buffer)
                {
                    Assert.True(!float.IsNaN(v), "Music produced NaN");
                    peak = Math.Max(peak, Math.Abs(v));
                    sumSq += v * v;
                }
                all.AddRange(buffer);
            }
            double rms = Math.Sqrt(sumSq / all.Count);
            Assert.True(peak < 0.99f, $"Music clips (peak {peak})");
            Assert.True(rms > 0.01, $"Music is too quiet (rms {rms})");
            Wav.Save(all.ToArray(), 2, 44100, Path.Combine(Previews.OutDir, "audio", "music_sample.wav"));
            Console.WriteLine($"        music: peak {peak:0.00}, rms {rms:0.000}");
        }

        private static void Sprites()
        {
            foreach (string id in Glyphs.All)
            {
                Image img = SpriteLibrary.Icon(id, 64);
                int visible = 0;
                foreach (Rgba px in img.Pixels) if (px.a > 0.5f) visible++;
                Assert.True(visible > 60, $"Glyph '{id}' is nearly empty ({visible} px)");
            }
            DioramaLayers l = DioramaRenderer.Render("commercial", SiteFeature.Coastal, 3, 5, 512, 192);
            Assert.Equal(3, l.TrackHeights.Length, "Three platforms give three tracks");
        }

        private static void TerrainDeterministic()
        {
            GameData d = TestData.Load();
            WorldMap w = WorldGenerator.Generate(42, d.Balance.world, d.Balance.continentNames);
            Image a = TerrainRenderer.Render(w, 320), b = TerrainRenderer.Render(w, 320);
            for (int i = 0; i < a.Pixels.Length; i++)
                Assert.True(a.Pixels[i].r == b.Pixels[i].r && a.Pixels[i].g == b.Pixels[i].g, "Terrain must render identically");
        }
    }

    public static class Wav
    {
        public static void Save(float[] samples, int channels, int rate, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Length * 2;
            w.Write("RIFF"u8.ToArray()); w.Write(36 + bytes); w.Write("WAVE"u8.ToArray());
            w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write("data"u8.ToArray()); w.Write(bytes);
            foreach (float s in samples) w.Write((short)Math.Clamp(s * 32767f, -32768f, 32767f));
        }
    }
}
