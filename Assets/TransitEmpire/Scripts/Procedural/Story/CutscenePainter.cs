using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>One depth layer of a cutscene illustration.</summary>
    public sealed class CutsceneLayer
    {
        public Image Image;
        /// <summary>0 = sky (still) … 1 = foreground (moves the most when the camera drifts).</summary>
        public float Parallax;
    }

    /// <summary>A light the player sees flicker or pulse (drawn as an animated glow on top).</summary>
    public struct CutsceneLight
    {
        public int Layer;
        /// <summary>Position as a fraction of the layer (0..1, y up).</summary>
        public float U, V;
        /// <summary>Radius as a fraction of the screen height.</summary>
        public float Radius;
        public Rgba Color;
        /// <summary>0 = steady electric light … 1 = a guttering flame.</summary>
        public float Flicker;
    }

    /// <summary>A painted scene: layers back to front, animated lights, weather and smoke.</summary>
    public sealed class CutsceneArt
    {
        public readonly List<CutsceneLayer> Layers = new List<CutsceneLayer>();
        public readonly List<CutsceneLight> Lights = new List<CutsceneLight>();
        /// <summary>Points (layer, u, v) where smoke or steam rises.</summary>
        public readonly List<(int layer, float u, float v)> Smoke = new List<(int, float, float)>();
        /// <summary>none, snow, rain, embers, motes or birds.</summary>
        public string Weather = "motes";
        /// <summary>Warmth of the scene's light (tints the drifting particles).</summary>
        public Rgba Accent = Palette.Lantern;
    }

    /// <summary>
    /// Paints the story's illustrations: moody, layered silhouettes in the game's dusk palette
    /// (cold blue air, dark land, warm lamps), so the cutscene player can drift the layers at
    /// different speeds and the scene feels deep. Pure and deterministic; runs on a worker thread.
    /// </summary>
    public static class CutscenePainter
    {
        public static readonly string[] Scenes =
        {
            "dusk_plain", "station_lamp", "letter", "locomotive", "two_towns", "ledger", "platform_crowd", "ferry",
            "wires", "map_table", "border", "meridian_stone", "camp", "flags", "heart_grey", "dawn",
        };

        // Dusk palette.
        private static readonly Rgba SkyTop = Rgba.Hex("#08111A");
        private static readonly Rgba SkyMid = Rgba.Hex("#172633");
        private static readonly Rgba SkyLow = Rgba.Hex("#3B3C45");
        private static readonly Rgba Horizon = Rgba.Hex("#6A5552");
        private static readonly Rgba FarLand = Rgba.Hex("#2B3B47");
        private static readonly Rgba MidLand = Rgba.Hex("#151F28");
        private static readonly Rgba NearLand = Rgba.Hex("#070B10");
        private static readonly Rgba Rim = Rgba.Hex("#8FA7B4");
        private static readonly Rgba Window = Rgba.Hex("#E9BE76");
        private static readonly Rgba Electric = Rgba.Hex("#CFE3EE");
        private static readonly Rgba Paper = Rgba.Hex("#C9BFA8");
        private static readonly Rgba InkBlue = Rgba.Hex("#1E2A3A");
        private static readonly Rgba Wood = Rgba.Hex("#2A1E17");

        private sealed class Layer
        {
            public readonly Image Img;
            public readonly Painter P;
            public readonly int W, H;
            public Layer(int w, int h, bool opaque)
            {
                W = w; H = h;
                Img = opaque ? new Image(w, h, SkyTop) : new Image(w, h);
                P = new Painter(Img);
            }
            public float X(float u) => u * W;
            public float Y(float v) => v * H;
        }

        /// <summary>Paints <paramref name="scene"/> for a screen <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public static CutsceneArt Paint(string scene, int seed, int width, int height)
        {
            var art = new CutsceneArt();
            var rng = new Rng(MathUtil.Hash(seed, scene.GetHashCode() & 0x7fffffff));
            var noise = new Noise(MathUtil.Hash(seed, 0xC07));
            float[] parallax = { 0f, 0.25f, 0.55f, 1f };
            var layers = new Layer[parallax.Length];
            for (int i = 0; i < layers.Length; i++)
                layers[i] = new Layer((int)(width * (1f + 0.16f * parallax[i])), height, i == 0);

            switch (scene)
            {
                case "dusk_plain": DuskPlain(layers, art, rng, noise); break;
                case "station_lamp": StationLamp(layers, art, rng, noise); break;
                case "letter": Desk(layers, art, rng, noise, "letter"); break;
                case "ledger": Desk(layers, art, rng, noise, "ledger"); break;
                case "map_table": Desk(layers, art, rng, noise, "map"); break;
                case "locomotive": Locomotive(layers, art, rng, noise); break;
                case "two_towns": TwoTowns(layers, art, rng, noise); break;
                case "platform_crowd": PlatformCrowd(layers, art, rng, noise); break;
                case "ferry": Ferry(layers, art, rng, noise); break;
                case "wires": Wires(layers, art, rng, noise); break;
                case "border": Border(layers, art, rng, noise); break;
                case "meridian_stone": MeridianStone(layers, art, rng, noise); break;
                case "camp": Camp(layers, art, rng, noise); break;
                case "flags": Flags(layers, art, rng, noise); break;
                case "heart_grey": HeartGrey(layers, art, rng, noise); break;
                case "dawn": Dawn(layers, art, rng, noise); break;
                default: DuskPlain(layers, art, rng, noise); break;
            }
            for (int i = 0; i < layers.Length; i++) art.Layers.Add(new CutsceneLayer { Image = layers[i].Img, Parallax = parallax[i] });
            return art;
        }

        // ================================================================== scenes

        private static void DuskPlain(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.34f, 0.9f);
            Moon(L[0], 0.76f, 0.78f, 0.035f);
            Ridge(L[1], n, 0.36f, 0.08f, 2.2f, 11f, FarLand, 0.0f);
            Mist(L[1], n, 0.22f, 0.4f, Rgba.Hex("#56666F"), 0.55f, 7f);
            Ridge(L[2], n, 0.24f, 0.05f, 3.5f, 23f, MidLand, 0.25f);
            // One tiny lit farmhouse far off.
            House(L[2], rng, 0.67f, 0.245f, 0.022f, MidLand, true, art, 2);
            Mist(L[2], n, 0.12f, 0.3f, Rgba.Hex("#3E4D57"), 0.65f, 13f);
            Grass(L[3], n, rng, 0.12f, NearLand);
            Fence(L[3], rng, 0.06f, 0.16f, 0.18f);
            art.Weather = "motes";
        }

        private static void StationLamp(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.3f, 0.6f);
            Ridge(L[1], n, 0.33f, 0.05f, 2.5f, 31f, FarLand, 0f);
            Mist(L[1], n, 0.2f, 0.42f, Rgba.Hex("#4D5D67"), 0.6f, 5f);
            // A small station: a brick house with a canopy over the platform.
            Layer m = L[2];
            float baseV = 0.24f;
            Box(m, 0f, 0f, 1f, baseV - 0.04f, MidLand);
            Box(m, 0.38f, baseV, 0.62f, baseV + 0.24f, Rgba.Hex("#1B252E"));
            Gable(m, 0.36f, baseV + 0.24f, 0.64f, baseV + 0.33f, Rgba.Hex("#121A21"));
            Chimney(m, 0.58f, baseV + 0.28f, 0.012f, 0.08f, art, 2);
            Windows(m, rng, 0.4f, baseV + 0.06f, 0.6f, baseV + 0.18f, 4, 2, 0.75f, art, 2);
            Canopy(m, 0.2f, 0.8f, baseV + 0.16f, Rgba.Hex("#0F161D"));
            Platform(m, 0.08f, 0.92f, baseV - 0.04f, baseV, Rgba.Hex("#232E37"));
            SideRails(m, baseV - 0.08f, Rgba.Hex("#55636D"));
            // The one lamp.
            LampPost(L[3], art, 3, 0.73f, 0.04f, 0.55f, Palette.Lantern, 0.9f);
            Mist(L[2], n, 0.05f, 0.22f, Rgba.Hex("#3A4955"), 0.55f, 9f);
            art.Weather = "motes";
        }

        private static void Desk(Layer[] L, CutsceneArt art, Rng rng, Noise n, string what)
        {
            // A desk at night under a lamp. The "sky" layer is the room in shadow.
            Layer bg = L[0];
            bg.P.VerticalGradient(0, 0, bg.W - 1, bg.H - 1, Rgba.Hex("#0B0D10"), Rgba.Hex("#14181D"));
            // Window with blue dusk light at the back.
            Box(bg, 0.62f, 0.55f, 0.9f, 0.95f, Rgba.Hex("#22313D"));
            bg.P.Rect(bg.X(0.755f) - 2, bg.Y(0.55f), bg.X(0.755f) + 2, bg.Y(0.95f), Rgba.Hex("#0E1318"));
            bg.P.Rect(bg.X(0.62f), bg.Y(0.745f) - 2, bg.X(0.9f), bg.Y(0.745f) + 2, Rgba.Hex("#0E1318"));
            Mist(bg, n, 0.55f, 0.95f, Rgba.Hex("#4F6574"), 0.35f, 3f, 0.62f, 0.9f);

            Layer desk = L[1];
            // Wooden desk top with grain, receding upward.
            for (int y = 0; y < (int)(desk.H * 0.58f); y++)
            {
                float v = y / (float)desk.H;
                for (int x = 0; x < desk.W; x++)
                {
                    float u = x / (float)desk.W;
                    float grain = n.Fbm(u * 3f, v * 60f + n.Sample(u * 2f, v * 4f) * 2f, 3);
                    float k = 0.8f + grain * 0.25f;
                    Rgba c = Wood.Scaled(k * (0.75f + v * 0.45f));
                    desk.Img.Blend(x, y, c.WithAlpha(1f), 1f);
                }
            }
            desk.P.Rect(0, desk.Y(0.575f), desk.W, desk.Y(0.59f), Rgba.Hex("#100B08"));

            Layer near = L[2];
            float cx = 0.47f;
            if (what == "letter")
            {
                PaperSheet(near, n, rng, cx - 0.17f, 0.08f, cx + 0.15f, 0.5f, -0.05f, 13);
                Envelope(near, 0.68f, 0.07f, 0.86f, 0.2f, 0.08f);
                InkPot(near, 0.2f, 0.12f);
            }
            else if (what == "ledger")
            {
                PaperSheet(near, n, rng, cx - 0.3f, 0.06f, cx - 0.01f, 0.5f, 0.03f, 16);
                PaperSheet(near, n, rng, cx + 0.01f, 0.06f, cx + 0.3f, 0.5f, -0.03f, 16);
                near.P.Line(near.X(cx), near.Y(0.07f), near.X(cx), near.Y(0.5f), 5f, Rgba.Hex("#00000060"));
                // A pressed flower in the gutter.
                Flower(near, cx + 0.06f, 0.2f);
            }
            else
            {
                MapSheet(near, n, rng, 0.14f, 0.05f, 0.86f, 0.52f);
                Compass(near, 0.75f, 0.14f, 0.05f);
            }
            // The lamp: a pool of warm light on the desk.
            Layer top = L[3];
            float lampU = what == "map" ? 0.12f : 0.84f;
            top.P.Rect(top.X(lampU) - top.W * 0.006f, 0, top.X(lampU) + top.W * 0.006f, top.Y(0.62f), Rgba.Hex("#0A0908"));
            top.P.Polygon(new[]
            {
                new Vec2(top.X(lampU - 0.07f), top.Y(0.6f)), new Vec2(top.X(lampU + 0.07f), top.Y(0.6f)),
                new Vec2(top.X(lampU + 0.035f), top.Y(0.7f)), new Vec2(top.X(lampU - 0.035f), top.Y(0.7f)),
            }, Rgba.Hex("#1A1410"));
            Light(art, 3, lampU, 0.58f, 0.7f, Palette.Lantern, 0.55f);
            Light(art, 1, 0.47f, 0.3f, 0.9f, Palette.Lantern.WithAlpha(0.6f), 0.4f);
            art.Weather = "motes";
            art.Accent = Palette.Lantern;
        }

        private static void Locomotive(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            // Inside a dark engine shed, light from the open doors behind.
            Layer bg = L[0];
            bg.P.VerticalGradient(0, 0, bg.W - 1, bg.H - 1, Rgba.Hex("#0A0E12"), Rgba.Hex("#111820"));
            Box(bg, 0.3f, 0.08f, 0.7f, 0.82f, Rgba.Hex("#2A3742"));
            Mist(bg, n, 0.08f, 0.82f, Rgba.Hex("#6B7F8C"), 0.5f, 4f, 0.3f, 0.7f);
            Layer shed = L[1];
            // Roof trusses and pillars.
            for (int i = 0; i <= 6; i++)
            {
                float u = 0.04f + i * 0.155f;
                shed.P.Rect(shed.X(u) - 6, 0, shed.X(u) + 6, shed.H, Rgba.Hex("#0B1015"));
            }
            for (int i = 0; i < 5; i++)
            {
                float v = 0.86f + i * 0.03f;
                shed.P.Line(0, shed.Y(v), shed.W, shed.Y(v + 0.04f), 5f, Rgba.Hex("#0B1015"));
            }
            Layer m = L[2];
            m.P.Rect(0, 0, m.W, m.Y(0.15f), Rgba.Hex("#0B1015"));
            SideRails(m, 0.15f, Rgba.Hex("#4A5862"));
            Engine(m, 0.2f, 0.16f, 0.62f, art, 2);
            Mist(L[3], n, 0f, 0.3f, Rgba.Hex("#2C3944"), 0.4f, 6f);
            art.Weather = "motes";
        }

        private static void TwoTowns(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.4f, 0.8f);
            Ridge(L[1], n, 0.42f, 0.07f, 2f, 3f, FarLand, 0f);
            Town(L[1], rng, 0.16f, 0.39f, 0.18f, 0.035f, FarLand.Scaled(0.85f), art, 1);
            Town(L[1], rng, 0.7f, 0.41f, 0.2f, 0.04f, FarLand.Scaled(0.85f), art, 1);
            Mist(L[1], n, 0.25f, 0.45f, Rgba.Hex("#56666F"), 0.45f, 6f);
            // The valley and a viaduct carrying the line between them.
            Ridge(L[2], n, 0.27f, 0.04f, 3f, 17f, MidLand, 0.2f);
            Viaduct(L[2], 0.05f, 0.95f, 0.3f, 0.12f, MidLand);
            Train(L[2], 0.42f, 0.305f, 0.16f, 0.02f, art, 2);
            Mist(L[2], n, 0.05f, 0.25f, Rgba.Hex("#3D4C57"), 0.7f, 11f);
            Grass(L[3], n, rng, 0.09f, NearLand);
            art.Weather = "motes";
        }

        private static void PlatformCrowd(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Layer bg = L[0];
            bg.P.VerticalGradient(0, 0, bg.W - 1, bg.H - 1, Rgba.Hex("#121A21"), Rgba.Hex("#1F2C37"));
            // Great arched train shed.
            Layer far = L[1];
            for (int i = 0; i < 3; i++)
            {
                float cy = 0.18f, r = 0.9f - i * 0.04f;
                far.P.Arc(far.X(0.5f), far.Y(cy), far.H * r, 10f, 0.15f, MathUtil.Pi - 0.15f, Rgba.Hex("#0B1117"));
            }
            for (int i = 0; i < 14; i++)
            {
                float a = 0.2f + i * (MathUtil.Pi - 0.4f) / 13f;
                float x = far.X(0.5f) + MathUtil.Cos(a) * far.H * 0.88f, y = far.Y(0.18f) + MathUtil.Sin(a) * far.H * 0.88f;
                far.P.Line(far.X(0.5f) + MathUtil.Cos(a) * far.H * 0.5f, far.Y(0.18f) + MathUtil.Sin(a) * far.H * 0.5f, x, y, 4f, Rgba.Hex("#0B1117C0"));
            }
            Mist(far, n, 0.3f, 0.9f, Rgba.Hex("#5B6D79"), 0.35f, 4f);
            for (int i = 0; i < 5; i++) HangingLamp(far, art, 1, 0.12f + i * 0.19f, 0.72f, Electric);
            Layer m = L[2];
            // A train at the platform with lit windows.
            Train(m, -0.02f, 0.2f, 0.7f, 0.15f, art, 2);
            Platform(m, 0f, 1f, 0f, 0.2f, Rgba.Hex("#1C252D"));
            Layer near = L[3];
            // The crowd: silhouettes of every height, coats and hats, one embrace.
            for (int i = 0; i < 26; i++)
            {
                float u = rng.Range(0.02f, 0.98f);
                float h = rng.Range(0.2f, 0.27f);
                Person(near, rng, u, rng.Range(0.0f, 0.05f), h, NearLand);
            }
            Embrace(near, 0.56f, 0.04f, 0.27f);
            art.Weather = "motes";
        }

        private static void Ferry(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.42f, 0.7f);
            Layer far = L[1];
            Ridge(far, n, 0.44f, 0.03f, 4f, 41f, FarLand, 0f);
            // A lighthouse on the far headland, its beam sweeping.
            far.P.Polygon(new[] { new Vec2(far.X(0.79f), far.Y(0.43f)), new Vec2(far.X(0.81f), far.Y(0.43f)), new Vec2(far.X(0.804f), far.Y(0.56f)), new Vec2(far.X(0.796f), far.Y(0.56f)) }, FarLand.Scaled(0.7f));
            Light(art, 1, 0.8f, 0.565f, 0.05f, Palette.Lantern, 0.2f);
            Beam(far, 0.8f, 0.565f, MathUtil.Pi - 0.06f, 0.55f, 0.07f, Palette.Lantern.WithAlpha(0.2f));
            Water(L[2], n, 0.0f, 0.43f, art);
            Layer m = L[2];
            Boat(m, 0.33f, 0.2f, 0.28f, art, 2);
            Mist(m, n, 0.15f, 0.42f, Rgba.Hex("#4D5D67"), 0.55f, 6f);
            Mist(L[3], n, 0.0f, 0.16f, Rgba.Hex("#33414C"), 0.5f, 9f);
            art.Weather = "motes";
        }

        private static void Wires(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.3f, 0.9f);
            Ridge(L[1], n, 0.32f, 0.06f, 2.2f, 7f, FarLand, 0f);
            Mist(L[1], n, 0.2f, 0.38f, Rgba.Hex("#56666F"), 0.5f, 5f);
            Layer m = L[2];
            Ridge(m, n, 0.2f, 0.02f, 3f, 19f, MidLand, 0.15f);
            // Telegraph poles marching away with sagging wires, and electric lamps along the line.
            float[] us = { 0.08f, 0.3f, 0.48f, 0.62f, 0.73f, 0.81f, 0.87f };
            float[] hs = { 0.58f, 0.42f, 0.32f, 0.25f, 0.2f, 0.165f, 0.14f };
            for (int i = 0; i < us.Length; i++)
            {
                float u = us[i], bottom = 0.2f - hs[i] * 0.2f, top = bottom + hs[i];
                float w = 2.5f + hs[i] * 14f;
                m.P.Rect(m.X(u) - w * 0.5f, m.Y(bottom), m.X(u) + w * 0.5f, m.Y(top), Rgba.Hex("#0A1016"));
                m.P.Rect(m.X(u) - w * 4f, m.Y(top - 0.02f), m.X(u) + w * 4f, m.Y(top - 0.02f) + w * 0.7f, Rgba.Hex("#0A1016"));
                if (i < us.Length - 1)
                {
                    float nu = us[i + 1], ntop = 0.2f - hs[i + 1] * 0.2f + hs[i + 1];
                    for (int k = -1; k <= 1; k += 2)
                        Catenary(m, u + k * w * 3.2f / m.W, top - 0.02f, nu + k * (2.5f + hs[i + 1] * 14f) * 3.2f / m.W, ntop - 0.02f, 0.03f * hs[i] * 2f, Rgba.Hex("#0A1016"));
                }
                Light(art, 2, u + 0.012f, top - 0.05f, 0.03f + hs[i] * 0.05f, Electric, 0.05f);
            }
            Rails(L[3], 0.3f, 0f, 0.9f, 0.18f, 0.9f, 0.0f, Rgba.Hex("#56646E"));
            Grass(L[3], n, rng, 0.07f, NearLand);
            art.Weather = "motes";
            art.Accent = Electric;
        }

        private static void Border(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.38f, 0.5f);
            Layer far = L[1];
            Ridge(far, n, 0.4f, 0.09f, 2.4f, 13f, FarLand.Scaled(0.9f), 0f);
            Town(far, rng, 0.5f, 0.36f, 0.5f, 0.05f, FarLand.Scaled(0.7f), art, 1, 0.9f);
            Mist(far, n, 0.2f, 0.5f, Rgba.Hex("#4F5F69"), 0.6f, 4f);
            Layer m = L[2];
            // Border post: a hut, a striped barrier pushed aside, a sign.
            Box(m, 0.64f, 0.18f, 0.76f, 0.34f, Rgba.Hex("#141D24"));
            Gable(m, 0.63f, 0.34f, 0.77f, 0.39f, Rgba.Hex("#0E151B"));
            Windows(m, rng, 0.66f, 0.23f, 0.74f, 0.29f, 2, 1, 0.5f, art, 2);
            m.P.Rect(m.X(0.6f) - 5, m.Y(0.18f), m.X(0.6f) + 5, m.Y(0.27f), Rgba.Hex("#0C1217"));
            for (int i = 0; i < 6; i++)
            {
                float u0 = 0.6f - i * 0.05f, u1 = u0 - 0.05f;
                float v0 = 0.26f - i * 0.024f, v1 = v0 - 0.024f;
                m.P.Line(m.X(u0), m.Y(v0), m.X(u1), m.Y(v1), 9f, i % 2 == 0 ? Rgba.Hex("#6E3B34") : Rgba.Hex("#8F8A80"));
            }
            Rails(m, 0.45f, 0.0f, 0.5f, 0.38f, 0.7f, 0.0f, Rgba.Hex("#3F4D57"));
            Mist(m, n, 0.1f, 0.35f, Rgba.Hex("#3A4955"), 0.55f, 8f);
            Grass(L[3], n, rng, 0.1f, NearLand);
            art.Weather = "snow";
        }

        private static void MeridianStone(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.3f, 1f);
            Moon(L[0], 0.22f, 0.8f, 0.03f);
            Ridge(L[1], n, 0.3f, 0.04f, 1.8f, 5f, FarLand, 0f);
            Mist(L[1], n, 0.18f, 0.36f, Rgba.Hex("#55656E"), 0.5f, 5f);
            Layer m = L[2];
            Ridge(m, n, 0.2f, 0.015f, 2f, 9f, MidLand, 0.1f);
            // The rail running dead straight to the horizon.
            Rails(m, 0.42f, -0.05f, 0.5f, 0.205f, 1.6f, 0.0f, Rgba.Hex("#5C6C77"));
            // The stone, with its single groove catching the moon.
            float u = 0.7f;
            m.P.Polygon(new[]
            {
                new Vec2(m.X(u - 0.05f), m.Y(0.1f)), new Vec2(m.X(u + 0.055f), m.Y(0.1f)),
                new Vec2(m.X(u + 0.042f), m.Y(0.44f)), new Vec2(m.X(u + 0.01f), m.Y(0.48f)), new Vec2(m.X(u - 0.04f), m.Y(0.43f)),
            }, Rgba.Hex("#1B232A"));
            m.P.Line(m.X(u + 0.003f), m.Y(0.12f), m.X(u + 0.006f), m.Y(0.45f), 3.5f, Rgba.Hex("#8DA2AE"));
            m.P.Line(m.X(u - 0.04f), m.Y(0.12f), m.X(u - 0.034f), m.Y(0.42f), 2f, Rim.WithAlpha(0.35f));
            Grass(L[3], n, rng, 0.06f, NearLand);
            art.Weather = "motes";
            art.Accent = Electric;
        }

        private static void Camp(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.34f, 0.7f);
            Ridge(L[1], n, 0.36f, 0.06f, 2.6f, 9f, FarLand, 0f);
            Trees(L[1], rng, n, 0.33f, 0.12f, FarLand.Scaled(0.75f), 40);
            Mist(L[1], n, 0.2f, 0.42f, Rgba.Hex("#4E5E68"), 0.55f, 5f);
            Layer m = L[2];
            Ridge(m, n, 0.22f, 0.02f, 3f, 29f, MidLand, 0.1f);
            // A small halt sign, a tent glowing from inside, a lamp on a post.
            m.P.Polygon(new[] { new Vec2(m.X(0.36f), m.Y(0.2f)), new Vec2(m.X(0.56f), m.Y(0.2f)), new Vec2(m.X(0.46f), m.Y(0.4f)) }, Rgba.Hex("#2E2A24"));
            m.P.Polygon(new[] { new Vec2(m.X(0.43f), m.Y(0.2f)), new Vec2(m.X(0.49f), m.Y(0.2f)), new Vec2(m.X(0.46f), m.Y(0.3f)) }, Palette.Lantern.WithAlpha(0.75f));
            Light(art, 2, 0.46f, 0.24f, 0.12f, Palette.Lantern, 0.6f);
            LampPost(m, art, 2, 0.66f, 0.2f, 0.3f, Palette.Lantern, 1f);
            m.P.Rect(m.X(0.24f) - 3, m.Y(0.2f), m.X(0.24f) + 3, m.Y(0.33f), Rgba.Hex("#0D1318"));
            m.P.Rect(m.X(0.2f), m.Y(0.3f), m.X(0.28f), m.Y(0.345f), Rgba.Hex("#1E262D"));
            art.Smoke.Add((2, 0.52f, 0.21f));
            Grass(L[3], n, rng, 0.1f, NearLand);
            art.Weather = "embers";
        }

        private static void Flags(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Sky(L[0], n, rng, 0.3f, 0.6f);
            Layer far = L[1];
            Ridge(far, n, 0.27f, 0.01f, 2f, 3f, FarLand.Scaled(0.8f), 0f);
            Town(far, rng, 0.5f, 0.28f, 0.95f, 0.07f, FarLand.Scaled(0.8f), art, 1, 0.8f);
            Mist(far, n, 0.2f, 0.4f, Rgba.Hex("#56666F"), 0.45f, 4f);
            Layer m = L[2];
            // A grand terminus facade with a clock and a row of flags in many colours.
            Box(m, 0f, 0f, 1f, 0.155f, Rgba.Hex("#10171D"));
            Box(m, 0.22f, 0.15f, 0.78f, 0.5f, Rgba.Hex("#18222B"));
            m.P.Arc(m.X(0.5f), m.Y(0.38f), m.H * 0.13f, 12f, 0f, MathUtil.Pi, Rgba.Hex("#0F161D"));
            m.P.Circle(m.X(0.5f), m.Y(0.58f), m.H * 0.055f, Rgba.Hex("#BFB7A3"));
            m.P.Ring(m.X(0.5f), m.Y(0.58f), m.H * 0.055f, 5f, Rgba.Hex("#0F161D"));
            m.P.Line(m.X(0.5f), m.Y(0.58f), m.X(0.5f), m.Y(0.58f) + m.H * 0.04f, 3f, Rgba.Hex("#0F161D"));
            m.P.Line(m.X(0.5f), m.Y(0.58f), m.X(0.5f) + m.H * 0.03f, m.Y(0.58f), 3f, Rgba.Hex("#0F161D"));
            Box(m, 0.44f, 0.5f, 0.56f, 0.53f, Rgba.Hex("#18222B"));
            Windows(m, rng, 0.25f, 0.2f, 0.75f, 0.45f, 9, 3, 0.85f, art, 2);
            Rgba[] colours = { Rgba.Hex("#7A3A35"), Rgba.Hex("#3E5A72"), Rgba.Hex("#C9B27A"), Rgba.Hex("#4C6B4E"), Rgba.Hex("#8C8C86"), Rgba.Hex("#5B3F63"), Rgba.Hex("#A8693E"), Rgba.Hex("#2F4F5F") };
            for (int i = 0; i < 8; i++)
            {
                float u = 0.25f + i * 0.0714f;
                m.P.Rect(m.X(u) - 2, m.Y(0.5f), m.X(u) + 2, m.Y(0.66f), Rgba.Hex("#0B1117"));
                Flag(m, u, 0.64f, 0.045f, 0.035f, colours[i], i * 0.7f);
            }
            Platform(L[3], 0f, 1f, 0.0f, 0.12f, Rgba.Hex("#141C23"));
            for (int i = 0; i < 12; i++) Person(L[3], rng, rng.Range(0.05f, 0.95f), 0.08f, rng.Range(0.13f, 0.17f), NearLand);
            art.Weather = "motes";
        }

        private static void HeartGrey(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Layer bg = L[0];
            bg.P.VerticalGradient(0, 0, bg.W - 1, bg.H - 1, Rgba.Hex("#1D272F"), Rgba.Hex("#2E3B45"));
            Mist(bg, n, 0f, 1f, Rgba.Hex("#7D8D97"), 0.5f, 2.5f);
            Layer far = L[1];
            Mist(far, n, 0f, 1f, Rgba.Hex("#9AA9B1"), 0.55f, 3.5f);
            Layer m = L[2];
            // A headlamp beam boring into the wall of mist.
            Beam(m, 0.18f, 0.22f, 0.05f, 0.9f, 0.09f, Rgba.Hex("#F4E7C8").WithAlpha(0.25f));
            Light(art, 2, 0.18f, 0.22f, 0.07f, Rgba.Hex("#F4E7C8"), 0.05f);
            Rails(m, 0.2f, 0.0f, 0.75f, 0.32f, 0.6f, 0.0f, Rgba.Hex("#465560"));
            Mist(m, n, 0.15f, 0.8f, Rgba.Hex("#B4C0C6"), 0.45f, 5f);
            Mist(L[3], n, 0f, 0.5f, Rgba.Hex("#8E9DA6"), 0.4f, 8f);
            art.Weather = "motes";
            art.Accent = Rgba.Hex("#F4E7C8");
        }

        private static void Dawn(Layer[] L, CutsceneArt art, Rng rng, Noise n)
        {
            Layer sky = L[0];
            // The first warm sky anyone has seen: still cold above, rose and gold at the horizon.
            for (int y = 0; y < sky.H; y++)
            {
                float v = y / (float)sky.H;
                Rgba c = v < 0.32f ? Rgba.Lerp(Rgba.Hex("#E6B98A"), Rgba.Hex("#B07A6E"), v / 0.32f)
                    : v < 0.6f ? Rgba.Lerp(Rgba.Hex("#B07A6E"), Rgba.Hex("#3E4F63"), (v - 0.32f) / 0.28f)
                    : Rgba.Lerp(Rgba.Hex("#3E4F63"), Rgba.Hex("#16222F"), (v - 0.6f) / 0.4f);
                for (int x = 0; x < sky.W; x++)
                {
                    float d = n.Sample(x * 0.7f, y * 0.7f) * 0.012f;
                    sky.Img.Pixels[y * sky.W + x] = new Rgba(c.r + d, c.g + d, c.b + d, 1f);
                }
            }
            sky.P.Glow(sky.X(0.62f), sky.Y(0.3f), sky.H * 0.6f, Rgba.Hex("#FFD9A0"), 0.6f);
            sky.P.Circle(sky.X(0.62f), sky.Y(0.29f), sky.H * 0.05f, Rgba.Hex("#FFF1D6"), 2f);
            // Rays.
            for (int i = 0; i < 9; i++)
            {
                float a = MathUtil.Pi * (0.08f + i * 0.105f);
                sky.P.Line(sky.X(0.62f), sky.Y(0.29f), sky.X(0.62f) + MathUtil.Cos(a) * sky.W, sky.Y(0.29f) + MathUtil.Sin(a) * sky.W, sky.H * 0.03f, Rgba.Hex("#FFE6BE").WithAlpha(0.05f), sky.H * 0.03f);
            }
            Ridge(L[1], n, 0.3f, 0.05f, 2f, 3f, Rgba.Hex("#5E5660"), 0.0f, Rgba.Hex("#E7B98F"));
            Mist(L[1], n, 0.18f, 0.34f, Rgba.Hex("#C7A091"), 0.45f, 5f);
            Layer m = L[2];
            Ridge(m, n, 0.2f, 0.03f, 3f, 13f, Rgba.Hex("#2A2B33"), 0.3f, Rgba.Hex("#E2B285"));
            // Many lines converging on the light.
            for (int k = 0; k < 4; k++) Rails(m, 0.15f + k * 0.24f, 0f, 0.62f, 0.2f, 0.4f, 0f, Rgba.Hex("#C9A27E"));
            Train(m, 0.47f, 0.205f, 0.07f, 0.012f, art, 2);
            Grass(L[3], n, rng, 0.08f, Rgba.Hex("#14141A"), Rgba.Hex("#E0AE82"));
            art.Weather = "birds";
            art.Accent = Rgba.Hex("#FFD9A0");
        }

        // ================================================================== building blocks

        private static void Sky(Layer l, Noise n, Rng rng, float horizonV, float stars)
        {
            for (int y = 0; y < l.H; y++)
            {
                float v = y / (float)l.H;
                Rgba c;
                if (v < horizonV) c = Rgba.Lerp(Horizon, SkyLow, v / horizonV);
                else if (v < horizonV + 0.25f) c = Rgba.Lerp(SkyLow, SkyMid, (v - horizonV) / 0.25f);
                else c = Rgba.Lerp(SkyMid, SkyTop, MathUtil.Clamp01((v - horizonV - 0.25f) / (1f - horizonV - 0.25f)));
                for (int x = 0; x < l.W; x++)
                {
                    // Faint cloud banks and dithering (no banding on big gradients).
                    float u = x / (float)l.W;
                    float cloud = MathUtil.SmoothStep(0.05f, 0.6f, n.Fbm(u * 3f, v * 9f + 3.1f, 4)) * MathUtil.SmoothStep(horizonV, horizonV + 0.3f, v) * 0.08f;
                    float d = (n.Sample(x * 0.9f, y * 0.9f)) * 0.008f;
                    l.Img.Pixels[y * l.W + x] = new Rgba(c.r + cloud * 0.8f + d, c.g + cloud * 0.9f + d, c.b + cloud + d, 1f);
                }
            }
            int count = (int)(stars * l.W * l.H / 9000f);
            for (int i = 0; i < count; i++)
            {
                float u = rng.NextFloat(), v = rng.Range(horizonV + 0.12f, 1f);
                float b = rng.Range(0.12f, 0.6f) * MathUtil.SmoothStep(horizonV + 0.1f, horizonV + 0.4f, v);
                l.P.Circle(l.X(u), l.Y(v), rng.Range(0.5f, 1.3f), Rgba.Hex("#CFE0EA").WithAlpha(b), 1f);
            }
        }

        private static void Moon(Layer l, float u, float v, float r)
        {
            float cx = l.X(u), cy = l.Y(v), R = l.H * r;
            l.P.Glow(cx, cy, R * 7f, Rgba.Hex("#9FB6C4"), 0.25f);
            // A crescent: inside the moon, outside the shadow disc (no dark disc painted over the sky).
            float sx = cx + R * 0.38f, sy = cy + R * 0.22f, sr = R * 0.92f;
            var lit = Rgba.Hex("#C9D6DC");
            for (int y = (int)(cy - R - 2); y <= (int)(cy + R + 2); y++)
                for (int x = (int)(cx - R - 2); x <= (int)(cx + R + 2); x++)
                {
                    float dm = MathUtil.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float ds = MathUtil.Sqrt((x + 0.5f - sx) * (x + 0.5f - sx) + (y + 0.5f - sy) * (y + 0.5f - sy));
                    float cov = MathUtil.Clamp01(R - dm + 0.5f) * MathUtil.Clamp01((ds - sr) / 1.5f + 0.5f);
                    // The dark side still shows faintly (earthshine).
                    float earth = MathUtil.Clamp01(R - dm + 0.5f) * 0.08f;
                    l.Img.Blend(x, y, lit, Math.Max(cov, earth));
                }
        }

        /// <summary>A land silhouette whose top follows noise (heights as fractions of the layer).</summary>
        private static void Ridge(Layer l, Noise n, float baseV, float amp, float freq, float offset, Rgba color, float rimAmount, Rgba? rimColor = null)
        {
            Rgba rim = rimColor ?? Rim;
            for (int x = 0; x < l.W; x++)
            {
                float u = x / (float)l.W;
                float h = (baseV + n.Fbm(u * freq + offset, offset * 0.37f, 5) * amp) * l.H;
                int top = Math.Min(l.H - 1, (int)Math.Ceiling(h));
                for (int y = 0; y <= top; y++)
                {
                    float cov = MathUtil.Clamp01(h - y);
                    if (cov <= 0f) continue;
                    // Atmospheric depth: lighter towards the top edge.
                    float k = 1f + MathUtil.Clamp01(1f - (h - y) / (l.H * 0.12f)) * 0.08f;
                    Rgba c = color.Scaled(k);
                    if (rimAmount > 0f && h - y < 2.5f) c = Rgba.Lerp(c, rim, rimAmount);
                    l.Img.Blend(x, y, c.WithAlpha(1f), cov);
                }
            }
        }

        /// <summary>Drifting mist in a horizontal band (optionally only between u0 and u1).</summary>
        private static void Mist(Layer l, Noise n, float v0, float v1, Rgba color, float alpha, float scale, float u0 = 0f, float u1 = 1f)
        {
            int y0 = Math.Max(0, (int)(v0 * l.H)), y1 = Math.Min(l.H - 1, (int)(v1 * l.H));
            int x0 = Math.Max(0, (int)(u0 * l.W)), x1 = Math.Min(l.W - 1, (int)(u1 * l.W));
            for (int y = y0; y <= y1; y++)
            {
                float t = (y - y0) / (float)Math.Max(1, y1 - y0);
                float band = MathUtil.SmoothStep(0f, 0.35f, t) * MathUtil.SmoothStep(1f, 0.55f, t);
                for (int x = x0; x <= x1; x++)
                {
                    float u = x / (float)l.W, v = y / (float)l.H;
                    float f = n.Fbm(u * scale, v * scale * 2.2f + scale, 4) * 0.5f + 0.5f;
                    float a = alpha * band * MathUtil.SmoothStep(0.25f, 0.85f, f);
                    if (a > 0.003f) l.Img.Blend(x, y, color, a);
                }
            }
        }

        private static void Grass(Layer l, Noise n, Rng rng, float height, Rgba color, Rgba? rim = null)
        {
            Ridge(l, n, height * 0.6f, height * 0.25f, 6f, 51f, color, rim.HasValue ? 0.5f : 0.12f, rim);
            int blades = l.W / 3;
            for (int i = 0; i < blades; i++)
            {
                float x = rng.Range(0f, l.W), h = rng.Range(0.3f, 1f) * height * l.H;
                float lean = rng.Range(-0.35f, 0.35f) * h;
                l.P.Line(x, 0, x + lean, h * 0.55f + height * 0.35f * l.H, rng.Range(1.2f, 2.6f), color);
            }
        }

        private static void Fence(Layer l, Rng rng, float v0, float v1, float spacing)
        {
            for (float u = 0.02f; u < 1f; u += spacing)
            {
                float lean = rng.Range(-0.01f, 0.01f);
                l.P.Line(l.X(u), l.Y(v0 - 0.03f), l.X(u + lean), l.Y(v1), 7f, NearLand);
            }
            l.P.Line(0, l.Y(v1 - 0.03f), l.W, l.Y(v1 - 0.04f), 4f, NearLand);
            l.P.Line(0, l.Y(v0 + 0.02f), l.W, l.Y(v0 + 0.03f), 4f, NearLand);
        }

        private static void Box(Layer l, float u0, float v0, float u1, float v1, Rgba color) => l.P.Rect(l.X(u0), l.Y(v0), l.X(u1), l.Y(v1), color);

        private static void Gable(Layer l, float u0, float v0, float u1, float v1, Rgba color) =>
            l.P.Triangle(l.X(u0), l.Y(v0), l.X(u1), l.Y(v0), l.X((u0 + u1) * 0.5f), l.Y(v1), color);

        private static void Chimney(Layer l, float u, float v, float w, float h, CutsceneArt art, int layer)
        {
            Box(l, u - w * 0.5f, v, u + w * 0.5f, v + h, Rgba.Hex("#0E151B"));
            art.Smoke.Add((layer, u, v + h));
        }

        private static void Windows(Layer l, Rng rng, float u0, float v0, float u1, float v1, int cols, int rows, float litChance, CutsceneArt art, int layer)
        {
            float cw = (u1 - u0) / cols, rh = (v1 - v0) / rows;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float wu0 = u0 + c * cw + cw * 0.25f, wu1 = wu0 + cw * 0.5f;
                    float wv0 = v0 + r * rh + rh * 0.2f, wv1 = wv0 + rh * 0.6f;
                    bool lit = rng.Chance(litChance);
                    Rgba col = lit ? Window.Scaled(rng.Range(0.75f, 1f)) : Rgba.Hex("#0A0F14");
                    l.P.Rect(l.X(wu0), l.Y(wv0), l.X(wu1), l.Y(wv1), col);
                    if (lit)
                    {
                        l.P.Glow(l.X((wu0 + wu1) * 0.5f), l.Y((wv0 + wv1) * 0.5f), l.H * rh * 0.9f, Window, 0.18f);
                        if (rng.Chance(0.25f)) Light(art, layer, (wu0 + wu1) * 0.5f, (wv0 + wv1) * 0.5f, rh * 0.55f, Window, 0.3f);
                    }
                }
        }

        private static void House(Layer l, Rng rng, float u, float v, float size, Rgba color, bool lit, CutsceneArt art, int layer)
        {
            float w = size, h = size * 0.75f;
            Box(l, u - w * 0.5f, v, u + w * 0.5f, v + h, color);
            Gable(l, u - w * 0.6f, v + h, u + w * 0.6f, v + h + size * 0.45f, color);
            if (!lit) return;
            l.P.Rect(l.X(u - w * 0.15f), l.Y(v + h * 0.3f), l.X(u + w * 0.05f), l.Y(v + h * 0.65f), Window);
            Light(art, layer, u - w * 0.05f, v + h * 0.47f, 0.05f, Window, 0.45f);
            if (rng.Chance(0.6f)) art.Smoke.Add((layer, u + w * 0.3f, v + h + size * 0.3f));
        }

        private static void Town(Layer l, Rng rng, float cu, float baseV, float spread, float maxH, Rgba color, CutsceneArt art, int layer, float litChance = 0.55f)
        {
            int count = (int)(spread * 90f) + 6;
            for (int i = 0; i < count; i++)
            {
                float u = cu + rng.Range(-0.5f, 0.5f) * spread * (0.4f + 0.6f * rng.NextFloat());
                float w = rng.Range(0.008f, 0.02f), h = rng.Range(0.3f, 1f) * maxH;
                float v = baseV - rng.Range(0f, 0.01f);
                Box(l, u - w * 0.5f, v, u + w * 0.5f, v + h, color);
                if (rng.Chance(0.6f)) Gable(l, u - w * 0.6f, v + h, u + w * 0.6f, v + h + w * 0.8f, color);
                if (rng.Chance(0.12f)) Box(l, u - w * 0.12f, v + h, u + w * 0.12f, v + h + maxH * 0.7f, color); // a spire
                int windows = rng.Range(1, 4);
                for (int k = 0; k < windows; k++)
                {
                    if (!rng.Chance(litChance)) continue;
                    float wu = u + rng.Range(-0.35f, 0.35f) * w, wv = v + rng.Range(0.15f, 0.85f) * h;
                    l.P.Rect(l.X(wu) - 1.4f, l.Y(wv) - 1.8f, l.X(wu) + 1.4f, l.Y(wv) + 1.8f, Window.Scaled(rng.Range(0.7f, 1f)));
                    if (rng.Chance(0.15f)) Light(art, layer, wu, wv, 0.012f, Window, 0.35f);
                }
            }
            l.P.Glow(l.X(cu), l.Y(baseV + maxH * 0.3f), l.H * spread * 0.6f, Window, 0.12f);
        }

        private static void Trees(Layer l, Rng rng, Noise n, float baseV, float maxH, Rgba color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float u = rng.NextFloat(), h = rng.Range(0.4f, 1f) * maxH;
                float w = h * 0.22f;
                float v = baseV + n.Fbm(u * 2.6f + 9f, 3.3f, 5) * 0.06f - 0.01f;
                for (int k = 0; k < 4; k++)
                {
                    float t = k / 4f;
                    l.P.Triangle(l.X(u - w * (1f - t * 0.6f)), l.Y(v + h * t * 0.8f), l.X(u + w * (1f - t * 0.6f)), l.Y(v + h * t * 0.8f), l.X(u), l.Y(v + h * (t * 0.8f + 0.35f)), color);
                }
            }
        }

        private static void Canopy(Layer l, float u0, float u1, float v, Rgba color)
        {
            l.P.Polygon(new[] { new Vec2(l.X(u0), l.Y(v)), new Vec2(l.X(u1), l.Y(v)), new Vec2(l.X(u1 - 0.02f), l.Y(v + 0.035f)), new Vec2(l.X(u0 + 0.02f), l.Y(v + 0.035f)) }, color);
            for (float u = u0 + 0.04f; u < u1 - 0.02f; u += 0.09f) l.P.Rect(l.X(u) - 3, l.Y(v - 0.16f), l.X(u) + 3, l.Y(v), color);
            // Fretwork valance.
            for (float u = u0; u < u1; u += 0.012f) l.P.Circle(l.X(u), l.Y(v) - 2, 3f, color);
        }

        private static void Platform(Layer l, float u0, float u1, float v0, float v1, Rgba color)
        {
            Box(l, u0, v0, u1, v1, color);
            l.P.Rect(l.X(u0), l.Y(v1) - 3, l.X(u1), l.Y(v1), Rgba.Hex("#6B7780"));
        }

        /// <summary>Two rails and sleepers in perspective from (u0,v0) near to (u1,v1) far.</summary>
        private static void Rails(Layer l, float u0, float v0, float u1, float v1, float gauge0, float gauge1, Rgba color)
        {
            float g0 = gauge0 * 0.16f, g1 = Math.Max(0.002f, gauge1 * 0.16f);
            // Sleepers bunch up with distance (perspective), and the ballast bed narrows with them.
            const int sleepers = 34;
            for (int i = 0; i < sleepers; i++)
            {
                float t = 1f - MathUtil.Pow(1f - i / (float)sleepers, 2.2f);
                float u = MathUtil.Lerp(u0, u1, t), v = MathUtil.Lerp(v0, v1, t), g = MathUtil.Lerp(g0, g1, t);
                l.P.Line(l.X(u - g * 0.8f), l.Y(v), l.X(u + g * 0.8f), l.Y(v), Math.Max(1f, 10f * (1f - t)), Rgba.Hex("#2A333B"));
            }
            // Rails: thick and bright near the viewer, hair-thin at the vanishing point.
            const int segments = 24;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < segments; i++)
                {
                    float ta = i / (float)segments, tb = (i + 1f) / segments;
                    float ua = MathUtil.Lerp(u0, u1, ta) + s * MathUtil.Lerp(g0, g1, ta) * 0.5f, va = MathUtil.Lerp(v0, v1, ta);
                    float ub = MathUtil.Lerp(u0, u1, tb) + s * MathUtil.Lerp(g0, g1, tb) * 0.5f, vb = MathUtil.Lerp(v0, v1, tb);
                    float width = MathUtil.Lerp(6f, 1.2f, MathUtil.Pow(ta, 0.6f));
                    l.P.Line(l.X(ua), l.Y(va), l.X(ub), l.Y(vb), width, color.WithAlpha(color.a * MathUtil.Lerp(1f, 0.55f, ta)));
                }
        }

        private static void LampPost(Layer l, CutsceneArt art, int layer, float u, float v, float h, Rgba color, float flicker)
        {
            l.P.Rect(l.X(u) - 4, l.Y(v), l.X(u) + 4, l.Y(v + h), Rgba.Hex("#06090C"));
            l.P.Rect(l.X(u) - 9, l.Y(v), l.X(u) + 9, l.Y(v) + 10, Rgba.Hex("#06090C"));
            l.P.Line(l.X(u), l.Y(v + h), l.X(u) + l.H * 0.04f, l.Y(v + h) + 6, 4f, Rgba.Hex("#06090C"));
            float lx = l.X(u) + l.H * 0.04f, ly = l.Y(v + h) - l.H * 0.02f;
            l.P.RoundedRect(lx - 9, ly - 12, lx + 9, ly + 12, 3f, color);
            l.P.Glow(lx, ly, l.H * 0.22f, color, 0.35f);
            Light(art, layer, lx / l.W, ly / l.H, 0.16f, color, flicker);
        }

        private static void HangingLamp(Layer l, CutsceneArt art, int layer, float u, float v, Rgba color)
        {
            l.P.Line(l.X(u), l.H, l.X(u), l.Y(v), 2f, Rgba.Hex("#0B1117"));
            l.P.Circle(l.X(u), l.Y(v), 7f, color);
            Light(art, layer, u, v, 0.07f, color, 0.05f);
        }

        private static void Light(CutsceneArt art, int layer, float u, float v, float radius, Rgba color, float flicker) =>
            art.Lights.Add(new CutsceneLight { Layer = layer, U = u, V = v, Radius = radius, Color = color, Flicker = flicker });

        private static void Engine(Layer l, float u0, float v0, float length, CutsceneArt art, int layer)
        {
            float h = 0.3f, u1 = u0 + length;
            Rgba body = Rgba.Hex("#141C23"), dark = Rgba.Hex("#0A0F14"), brass = Rgba.Hex("#8C7449");
            // Frame, boiler, smokebox, cab.
            Box(l, u0, v0 + 0.05f, u1, v0 + 0.09f, dark);
            l.P.RoundedRect(l.X(u0 + 0.05f), l.Y(v0 + 0.09f), l.X(u1 - 0.14f), l.Y(v0 + 0.09f + h * 0.55f), l.H * 0.06f, body);
            l.P.Line(l.X(u0 + 0.06f), l.Y(v0 + 0.09f + h * 0.5f), l.X(u1 - 0.15f), l.Y(v0 + 0.09f + h * 0.5f), 3f, Rim.WithAlpha(0.35f));
            for (int i = 0; i < 4; i++) l.P.Line(l.X(u0 + 0.12f + i * 0.08f), l.Y(v0 + 0.1f), l.X(u0 + 0.12f + i * 0.08f), l.Y(v0 + 0.08f + h * 0.55f), 4f, brass.WithAlpha(0.6f));
            Box(l, u1 - 0.15f, v0 + 0.09f, u1, v0 + 0.09f + h * 0.85f, body);
            Box(l, u1 - 0.17f, v0 + 0.09f + h * 0.85f, u1 + 0.01f, v0 + 0.11f + h * 0.85f, dark);
            l.P.Rect(l.X(u1 - 0.12f), l.Y(v0 + 0.09f + h * 0.45f), l.X(u1 - 0.04f), l.Y(v0 + 0.09f + h * 0.72f), Window.Scaled(0.8f));
            Light(art, layer, u1 - 0.08f, v0 + 0.09f + h * 0.58f, 0.1f, Palette.Lantern, 0.5f);
            // Chimney and dome.
            Box(l, u0 + 0.1f, v0 + 0.09f + h * 0.55f, u0 + 0.135f, v0 + 0.09f + h * 0.85f, dark);
            l.P.Circle(l.X(u0 + 0.28f), l.Y(v0 + 0.09f + h * 0.58f), l.H * 0.035f, brass.Scaled(0.7f));
            art.Smoke.Add((layer, u0 + 0.117f, v0 + 0.09f + h * 0.87f));
            // Wheels.
            for (int i = 0; i < 3; i++)
            {
                float wu = u0 + 0.16f + i * 0.13f;
                l.P.Circle(l.X(wu), l.Y(v0 + 0.06f), l.H * 0.065f, dark);
                l.P.Ring(l.X(wu), l.Y(v0 + 0.06f), l.H * 0.06f, 3f, Rim.WithAlpha(0.4f));
            }
            l.P.Line(l.X(u0 + 0.16f), l.Y(v0 + 0.06f), l.X(u0 + 0.42f), l.Y(v0 + 0.06f), 6f, brass.Scaled(0.6f));
            // Headlamp and the name on the cab side.
            l.P.Circle(l.X(u0 + 0.05f), l.Y(v0 + 0.09f + h * 0.3f), l.H * 0.025f, Rgba.Hex("#F2E3BF"));
            l.P.Glow(l.X(u0 + 0.05f), l.Y(v0 + 0.09f + h * 0.3f), l.H * 0.2f, Rgba.Hex("#F2E3BF"), 0.4f);
            Light(art, layer, u0 + 0.05f, v0 + 0.09f + h * 0.3f, 0.14f, Rgba.Hex("#F2E3BF"), 0.05f);
            l.P.Rect(l.X(u1 - 0.135f), l.Y(v0 + 0.17f), l.X(u1 - 0.025f), l.Y(v0 + 0.2f), brass);
        }

        private static void Train(Layer l, float u0, float v0, float length, float h, CutsceneArt art, int layer)
        {
            int cars = Math.Max(2, (int)(length / (h * 3.2f)));
            float carLen = length / cars;
            for (int c = 0; c < cars; c++)
            {
                float a = u0 + c * carLen + carLen * 0.04f, b = u0 + (c + 1) * carLen - carLen * 0.04f;
                l.P.RoundedRect(l.X(a), l.Y(v0), l.X(b), l.Y(v0 + h), Math.Min(8f, l.H * h * 0.25f), Rgba.Hex("#121A21"));
                int windows = Math.Max(2, (int)((b - a) / (h * 0.55f)));
                for (int w = 0; w < windows; w++)
                {
                    float wu = a + (b - a) * (w + 0.5f) / windows;
                    l.P.Rect(l.X(wu) - l.H * h * 0.14f, l.Y(v0 + h * 0.42f), l.X(wu) + l.H * h * 0.14f, l.Y(v0 + h * 0.78f), Window.Scaled(0.9f));
                }
                l.P.Glow(l.X((a + b) * 0.5f), l.Y(v0 + h * 0.6f), l.H * h * 2.2f, Window, 0.1f);
            }
            Light(art, layer, u0 + length, v0 + h * 0.5f, h * 3f, Rgba.Hex("#F2E3BF"), 0.05f);
        }

        private static void Viaduct(Layer l, float u0, float u1, float topV, float h, Rgba color)
        {
            const int arches = 11;
            float x0 = l.X(u0), x1 = l.X(u1), deck = l.Y(topV), deckBottom = deck - l.H * 0.02f, baseY = l.Y(topV - h);
            float span = (x1 - x0) / arches, pier = span * 0.2f, half = (span - pier) * 0.5f;
            float spring = Math.Max(baseY + 2f, deckBottom - half);
            l.P.Rect(x0, deckBottom, x1, deck, color);
            for (int i = 0; i <= arches; i++)
            {
                float px = x0 + i * span;
                l.P.Rect(px - pier * 0.5f, baseY, px + pier * 0.5f, spring + 1f, color);
            }
            for (int i = 0; i < arches; i++)
            {
                // The spandrel: everything between the arch's curve and the deck.
                float cx = x0 + (i + 0.5f) * span;
                var pts = new List<Vec2>();
                for (int k = 0; k <= 16; k++)
                {
                    float a = MathUtil.Pi * (1f - k / 16f);
                    pts.Add(new Vec2(cx + MathUtil.Cos(a) * half, spring + MathUtil.Sin(a) * half));
                }
                pts.Add(new Vec2(cx + half + 1f, spring));
                pts.Add(new Vec2(cx + half + 1f, deckBottom + 1f));
                pts.Add(new Vec2(cx - half - 1f, deckBottom + 1f));
                pts.Add(new Vec2(cx - half - 1f, spring));
                l.P.Polygon(pts, color);
            }
        }

        private static void SideRails(Layer l, float v, Rgba color)
        {
            float y = l.Y(v);
            l.P.Rect(0, y - l.H * 0.012f, l.W, y - l.H * 0.004f, Rgba.Hex("#0C1116"));
            for (float x = 0; x < l.W; x += l.H * 0.03f) l.P.Rect(x, y - l.H * 0.012f, x + l.H * 0.012f, y - l.H * 0.006f, Rgba.Hex("#1A2229"));
            l.P.Rect(0, y - 3f, l.W, y, color);
            l.P.Rect(0, y - 1f, l.W, y, Rim.WithAlpha(0.5f));
        }

        private static void Water(Layer l, Noise n, float v0, float v1, CutsceneArt art)
        {
            int y0 = (int)(v0 * l.H), y1 = (int)(v1 * l.H);
            for (int y = y0; y < y1; y++)
            {
                float t = (y - y0) / (float)Math.Max(1, y1 - y0);
                Rgba c = Rgba.Lerp(Rgba.Hex("#060B10"), Rgba.Hex("#24323D"), t);
                for (int x = 0; x < l.W; x++)
                {
                    float u = x / (float)l.W;
                    float ripple = n.Fbm(u * 6f, t * 40f / (0.2f + t), 3);
                    float k = 1f + ripple * 0.18f * (1f - t * 0.5f);
                    l.Img.Blend(x, y, c.Scaled(k).WithAlpha(1f), 1f);
                }
            }
            art.Weather = "motes";
        }

        private static void Boat(Layer l, float u, float v, float length, CutsceneArt art, int layer)
        {
            Rgba hull = Rgba.Hex("#0B1015");
            l.P.Polygon(new[] { new Vec2(l.X(u), l.Y(v + 0.06f)), new Vec2(l.X(u + length), l.Y(v + 0.06f)), new Vec2(l.X(u + length * 0.93f), l.Y(v)), new Vec2(l.X(u + length * 0.06f), l.Y(v)) }, hull);
            Box(l, u + length * 0.3f, v + 0.06f, u + length * 0.7f, v + 0.13f, Rgba.Hex("#141C23"));
            for (int i = 0; i < 5; i++) l.P.Rect(l.X(u + length * (0.34f + i * 0.07f)), l.Y(v + 0.085f), l.X(u + length * (0.38f + i * 0.07f)), l.Y(v + 0.11f), Window.Scaled(0.85f));
            Box(l, u + length * 0.55f, v + 0.13f, u + length * 0.6f, v + 0.2f, hull);
            art.Smoke.Add((layer, u + length * 0.575f, v + 0.2f));
            l.P.Line(l.X(u + length * 0.12f), l.Y(v + 0.06f), l.X(u + length * 0.12f), l.Y(v + 0.26f), 3f, hull);
            Light(art, layer, u + length * 0.12f, v + 0.25f, 0.06f, Palette.Lantern, 0.7f);
            Light(art, layer, u + length * 0.5f, v + 0.1f, 0.12f, Window, 0.2f);
            // Reflection of the lights in the black water.
            for (int i = 0; i < 18; i++) l.P.Line(l.X(u + length * 0.12f) + (i % 3 - 1) * 2, l.Y(v - 0.01f - i * 0.008f), l.X(u + length * 0.12f) + (i % 3 - 1) * 2 + 10, l.Y(v - 0.01f - i * 0.008f), 2f, Palette.Lantern.WithAlpha(0.25f * (1f - i / 18f)));
        }

        /// <summary>A soft cone of light from (u,v) towards <paramref name="angle"/> (radians), <paramref name="length"/> layer-widths long.</summary>
        private static void Beam(Layer l, float u, float v, float angle, float length, float spread, Rgba color)
        {
            float x = l.X(u), y = l.Y(v), len = length * l.W;
            for (int i = 0; i < 6; i++)
            {
                float s = spread * (0.35f + i * 0.13f);
                var a = new Vec2(x + MathUtil.Cos(angle + s) * len, y + MathUtil.Sin(angle + s) * len);
                var b = new Vec2(x + MathUtil.Cos(angle - s) * len, y + MathUtil.Sin(angle - s) * len);
                l.P.Polygon(new[] { new Vec2(x, y), a, b }, color.WithAlpha(color.a * (1f - i * 0.12f) * 0.5f), 8f);
            }
        }

        private static void Catenary(Layer l, float u0, float v0, float u1, float v1, float sag, Rgba color)
        {
            var pts = new List<Vec2>();
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                float u = MathUtil.Lerp(u0, u1, t), v = MathUtil.Lerp(v0, v1, t) - sag * 4f * t * (1f - t);
                pts.Add(new Vec2(l.X(u), l.Y(v)));
            }
            l.P.Polyline(pts, 1.6f, color);
        }

        private static void Person(Layer l, Rng rng, float u, float v, float h, Rgba color)
        {
            float x = l.X(u), y = l.Y(v), H = h * l.H;
            float w = H * rng.Range(0.18f, 0.26f);
            bool coat = rng.Chance(0.6f);
            l.P.Polygon(new[]
            {
                new Vec2(x - w * (coat ? 0.65f : 0.45f), y + H * 0.08f), new Vec2(x + w * (coat ? 0.65f : 0.45f), y + H * 0.08f),
                new Vec2(x + w * 0.5f, y + H * 0.78f), new Vec2(x - w * 0.5f, y + H * 0.78f),
            }, color);
            l.P.Line(x - w * 0.18f, y, x - w * 0.2f, y + H * 0.2f, w * 0.3f, color);
            l.P.Line(x + w * 0.18f, y, x + w * 0.2f, y + H * 0.2f, w * 0.3f, color);
            l.P.Circle(x, y + H * 0.86f, w * 0.38f, color);
            int hat = rng.Range(0, 3);
            if (hat == 1) l.P.Rect(x - w * 0.55f, y + H * 0.91f, x + w * 0.55f, y + H * 0.93f, color);
            if (hat >= 1) l.P.RoundedRect(x - w * 0.32f, y + H * 0.9f, x + w * 0.32f, y + H * (hat == 1 ? 1.02f : 0.97f), 3f, color);
            if (rng.Chance(0.25f)) l.P.Rect(x + w * 0.5f, y + H * 0.22f, x + w * 0.95f, y + H * 0.42f, color); // a suitcase
        }

        private static void Embrace(Layer l, float u, float v, float h)
        {
            float x = l.X(u), y = l.Y(v), H = h * l.H;
            l.P.Polygon(new[] { new Vec2(x - H * 0.2f, y + H * 0.08f), new Vec2(x + H * 0.2f, y + H * 0.08f), new Vec2(x + H * 0.13f, y + H * 0.76f), new Vec2(x - H * 0.15f, y + H * 0.76f) }, NearLand);
            l.P.Circle(x - H * 0.06f, y + H * 0.84f, H * 0.075f, NearLand);
            l.P.Circle(x + H * 0.08f, y + H * 0.8f, H * 0.07f, NearLand);
            l.P.Line(x - H * 0.14f, y + H * 0.55f, x + H * 0.16f, y + H * 0.62f, H * 0.05f, NearLand);
            l.P.Glow(x, y + H * 0.6f, H * 0.7f, Window, 0.12f);
        }

        private static void Flag(Layer l, float u, float v, float w, float h, Rgba color, float phase)
        {
            var pts = new List<Vec2>();
            const int k = 12;
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k;
                pts.Add(new Vec2(l.X(u + t * w), l.Y(v) + MathUtil.Sin(t * 5f + phase) * l.H * 0.006f * t));
            }
            for (int i = k; i >= 0; i--)
            {
                float t = i / (float)k;
                pts.Add(new Vec2(l.X(u + t * w), l.Y(v - h) + MathUtil.Sin(t * 5f + phase + 0.4f) * l.H * 0.006f * t));
            }
            l.P.Polygon(pts, color);
        }

        private static void PaperSheet(Layer l, Noise n, Rng rng, float u0, float v0, float u1, float v1, float tilt, int lines)
        {
            float cx = (u0 + u1) * 0.5f * l.W, cy = (v0 + v1) * 0.5f * l.H;
            Vec2 Rot(float x, float y)
            {
                float dx = x - cx, dy = y - cy;
                return new Vec2(cx + dx * MathUtil.Cos(tilt) - dy * MathUtil.Sin(tilt), cy + dx * MathUtil.Sin(tilt) + dy * MathUtil.Cos(tilt));
            }
            float x0 = l.X(u0), x1 = l.X(u1), y0 = l.Y(v0), y1 = l.Y(v1);
            l.P.Polygon(new[] { Rot(x0 + 8, y0 - 10), Rot(x1 + 8, y0 - 10), Rot(x1 + 8, y1 - 10), Rot(x0 + 8, y1 - 10) }, Rgba.Hex("#00000070"), 10f);
            l.P.Polygon(new[] { Rot(x0, y0), Rot(x1, y0), Rot(x1, y1), Rot(x0, y1) }, Paper);
            // Ageing towards the edges.
            l.P.Glow(cx, cy, (x1 - x0) * 0.9f, Rgba.Hex("#E4DDCB"), 0.3f);
            // Handwriting: wavering ink lines, the last one short.
            float lh = (y1 - y0) / (lines + 3);
            for (int i = 0; i < lines; i++)
            {
                float yy = y1 - lh * (i + 2);
                float end = i == lines - 1 ? 0.45f : rng.Range(0.75f, 0.95f);
                var pts = new List<Vec2>();
                for (int s = 0; s <= 28; s++)
                {
                    float t = s / 28f * end;
                    float xx = x0 + (x1 - x0) * (0.1f + t * 0.8f);
                    pts.Add(Rot(xx, yy + n.Sample(xx * 0.08f, yy * 0.08f) * lh * 0.22f));
                }
                l.P.Polyline(pts, 1.6f, InkBlue.WithAlpha(0.8f));
            }
        }

        private static void Envelope(Layer l, float u0, float v0, float u1, float v1, float tilt)
        {
            float cx = (u0 + u1) * 0.5f * l.W, cy = (v0 + v1) * 0.5f * l.H;
            Vec2 Rot(float x, float y)
            {
                float dx = x - cx, dy = y - cy;
                return new Vec2(cx + dx * MathUtil.Cos(tilt) - dy * MathUtil.Sin(tilt), cy + dx * MathUtil.Sin(tilt) + dy * MathUtil.Cos(tilt));
            }
            float x0 = l.X(u0), x1 = l.X(u1), y0 = l.Y(v0), y1 = l.Y(v1);
            l.P.Polygon(new[] { Rot(x0, y0), Rot(x1, y0), Rot(x1, y1), Rot(x0, y1) }, Rgba.Hex("#B3A78E"));
            l.P.Polyline(new[] { Rot(x0, y1), Rot((x0 + x1) * 0.5f, (y0 + y1) * 0.45f), Rot(x1, y1) }, 2f, Rgba.Hex("#7E745F"));
            l.P.Circle(Rot((x0 + x1) * 0.5f, (y0 + y1) * 0.47f).x, Rot((x0 + x1) * 0.5f, (y0 + y1) * 0.47f).y, l.H * 0.018f, Rgba.Hex("#7A2E2A"));
        }

        private static void InkPot(Layer l, float u, float v)
        {
            l.P.RoundedRect(l.X(u) - l.H * 0.04f, l.Y(v), l.X(u) + l.H * 0.04f, l.Y(v) + l.H * 0.07f, 6f, Rgba.Hex("#0D1218"));
            l.P.Rect(l.X(u) - l.H * 0.02f, l.Y(v) + l.H * 0.07f, l.X(u) + l.H * 0.02f, l.Y(v) + l.H * 0.085f, Rgba.Hex("#0D1218"));
            l.P.Line(l.X(u) - l.H * 0.025f, l.Y(v) + l.H * 0.05f, l.X(u) - l.H * 0.015f, l.Y(v) + l.H * 0.02f, 3f, Palette.Lantern.WithAlpha(0.5f));
            l.P.Line(l.X(u) + l.H * 0.01f, l.Y(v) + l.H * 0.08f, l.X(u) + l.H * 0.12f, l.Y(v) + l.H * 0.22f, 4f, Rgba.Hex("#2B2118"));
        }

        private static void Flower(Layer l, float u, float v)
        {
            float x = l.X(u), y = l.Y(v);
            l.P.Line(x, y, x + 30, y + l.H * 0.16f, 2.5f, Rgba.Hex("#4C5442"));
            for (int i = 0; i < 5; i++)
            {
                float a = i * MathUtil.Tau / 5f;
                l.P.Circle(x + 30 + MathUtil.Cos(a) * 9, y + l.H * 0.16f + MathUtil.Sin(a) * 9, 7f, Rgba.Hex("#6E5A6A"));
            }
            l.P.Circle(x + 30, y + l.H * 0.16f, 5f, Rgba.Hex("#8C7449"));
        }

        private static void MapSheet(Layer l, Noise n, Rng rng, float u0, float v0, float u1, float v1)
        {
            float x0 = l.X(u0), x1 = l.X(u1), y0 = l.Y(v0), y1 = l.Y(v1);
            l.P.Rect(x0 + 10, y0 - 12, x1 + 10, y1 - 12, Rgba.Hex("#00000070"));
            for (int y = (int)y0; y < (int)y1; y++)
            {
                for (int x = (int)x0; x < (int)x1; x++)
                {
                    float u = (x - x0) / (x1 - x0), v = (y - y0) / (y1 - y0);
                    // Coastlines of land on the chart; beyond the dashed edge, grey hatching for the mist.
                    float e = n.Fbm(u * 3f + 7f, v * 2f + 3f, 5);
                    Rgba c = e > 0.05f ? Rgba.Hex("#BDB197") : Rgba.Hex("#A9AE9F");
                    float mist = MathUtil.SmoothStep(0.62f, 0.8f, u + n.Sample(u * 4f, v * 4f) * 0.06f);
                    if (mist > 0f && ((x + y) / 6) % 2 == 0) c = Rgba.Lerp(c, Rgba.Hex("#6E6F6A"), mist * 0.7f);
                    if (Math.Abs(e - 0.05f) < 0.012f) c = InkBlue;
                    l.Img.Blend(x, y, c, 1f);
                }
            }
            // Routes inked in red, ending at the mist.
            var pts = new List<Vec2>();
            float px = x0 + (x1 - x0) * 0.12f, py = y0 + (y1 - y0) * 0.3f;
            for (int i = 0; i < 9; i++)
            {
                pts.Add(new Vec2(px, py));
                px += (x1 - x0) * rng.Range(0.05f, 0.08f);
                py += (y1 - y0) * rng.Range(-0.07f, 0.09f);
            }
            l.P.Polyline(pts, 3f, Rgba.Hex("#7A2E2A"));
            foreach (Vec2 p in pts) l.P.Circle(p.x, p.y, 5f, Rgba.Hex("#3A1A18"));
            l.P.Line(x0 + (x1 - x0) * 0.66f, y0, x0 + (x1 - x0) * 0.7f, y1, 2f, InkBlue.WithAlpha(0.6f));
        }

        private static void Compass(Layer l, float u, float v, float r)
        {
            float x = l.X(u), y = l.Y(v), R = r * l.H;
            l.P.Circle(x, y, R, Rgba.Hex("#8C7449"));
            l.P.Circle(x, y, R * 0.85f, Rgba.Hex("#D8CDB2"));
            l.P.Triangle(x, y + R * 0.75f, x - R * 0.12f, y, x + R * 0.12f, y, Rgba.Hex("#7A2E2A"));
            l.P.Triangle(x, y - R * 0.75f, x - R * 0.12f, y, x + R * 0.12f, y, InkBlue);
        }
    }
}
