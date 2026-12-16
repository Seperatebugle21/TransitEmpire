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
