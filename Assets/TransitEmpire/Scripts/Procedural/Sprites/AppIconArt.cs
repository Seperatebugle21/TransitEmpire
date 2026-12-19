using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// The app icon: a night train coming down the line towards you under a pale moon, its lamp
    /// lighting the rails, in the game's muted dusk palette. Fully opaque (the App Store refuses
    /// transparent icons) and drawn at any size from the same shapes.
    /// </summary>
    public static class AppIconArt
    {
        private static readonly Rgba SkyTop = Rgba.Hex("#0B1520");
        private static readonly Rgba SkyMid = Rgba.Hex("#1C2E3B");
        private static readonly Rgba Horizon = Rgba.Hex("#4A4C4C");
        private static readonly Rgba Ember = Rgba.Hex("#8A6A4A");
        private static readonly Rgba Moon = Rgba.Hex("#E4E2D6");
        private static readonly Rgba MoonShade = Rgba.Hex("#C9CBC2");
        private static readonly Rgba FarHills = Rgba.Hex("#1A2A35");
        private static readonly Rgba NearHills = Rgba.Hex("#111D26");
        private static readonly Rgba Ground = Rgba.Hex("#0C151C");
        private static readonly Rgba Body = Rgba.Hex("#22313C");
        private static readonly Rgba BodyDark = Rgba.Hex("#16222B");
        private static readonly Rgba Rim = Rgba.Hex("#9FB3C0");
        private static readonly Rgba Lamp = Rgba.Hex("#F4D9A0");
        private static readonly Rgba Gold = Rgba.Hex("#E3B66C");
        private static readonly Rgba Rail = Rgba.Hex("#8C9AA4");
        private static readonly Rgba Sleeper = Rgba.Hex("#2A2622");
        private static readonly Rgba Buffer = Rgba.Hex("#6E3A33");

        public static Image Render(int size)
        {
            var img = new Image(size, size, SkyTop);
            var p = new Painter(img);
            float s = size;
            float X(float u) => u * s;
            float Y(float v) => v * s;

            // Sky: deep blue overhead, a cold grey band and the last ember of dusk at the horizon.
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / s;
                Rgba c;
                if (v > 0.62f) c = Rgba.Lerp(SkyMid, SkyTop, MathUtil.SmoothStep(0.62f, 1f, v));
                else if (v > 0.42f) c = Rgba.Lerp(Horizon, SkyMid, MathUtil.SmoothStep(0.42f, 0.62f, v));
                else c = Rgba.Lerp(Ember, Horizon, MathUtil.SmoothStep(0.34f, 0.42f, v));
                for (int x = 0; x < size; x++)
                {
                    // A faint vignette towards the corners.
                    float dx = (x + 0.5f) / s - 0.5f, dy = v - 0.55f;
                    float vig = 1f - 0.35f * MathUtil.Clamp01((dx * dx + dy * dy) * 2.2f);
                    img.Set(x, y, c.Scaled(vig));
                }
            }

            // A few stars, fixed so every size shows the same sky.
            var rng = new Rng(20261219);
            for (int i = 0; i < 46; i++)
            {
                float u = rng.Range(0.04f, 0.96f), v = rng.Range(0.66f, 0.97f);
                if (Vec2.Distance(new Vec2(u, v), new Vec2(0.7f, 0.78f)) < 0.2f) continue;
                float r = rng.Range(0.0018f, 0.0042f) * s;
                p.Circle(X(u), Y(v), Math.Max(0.6f, r), Moon.WithAlpha(rng.Range(0.25f, 0.7f)));
            }

            // The moon, with a wide cold halo.
            p.Mode = BlendMode.Add;
            p.Glow(X(0.7f), Y(0.78f), 0.36f * s, Rgba.Hex("#5C7486").WithAlpha(0.55f), 1f);
            p.Mode = BlendMode.Normal;
            p.Circle(X(0.7f), Y(0.78f), 0.105f * s, Moon);
            p.Circle(X(0.68f), Y(0.80f), 0.026f * s, MoonShade.WithAlpha(0.6f));
            p.Circle(X(0.735f), Y(0.755f), 0.018f * s, MoonShade.WithAlpha(0.5f));
            p.Circle(X(0.715f), Y(0.825f), 0.012f * s, MoonShade.WithAlpha(0.45f));

            // Hills: two silhouettes, the farther one catching a little moonlight.
            Hill(p, s, 0.43f, 0.07f, 3.1f, 0.4f, FarHills);
            Hill(p, s, 0.395f, 0.05f, 5.3f, 1.9f, NearHills);
            p.Rect(0, 0, s, Y(0.40f), Ground);

            // The line: two rails converging on the horizon, sleepers closing up with distance.
            var vp = new Vec2(0.5f, 0.43f);
            float baseHalf = 0.34f;
            for (int i = 0; i < 16; i++)
            {
                float t = (float)Math.Pow(i / 16f, 1.6f);
                float v = Lerp(0f, vp.y, t);
                float half = baseHalf * (1f - t) * 1.25f;
                float h = 0.022f * (1f - t) + 0.003f;
                p.RoundedRect(X(0.5f - half), Y(v - h * 0.5f), X(0.5f + half), Y(v + h * 0.5f), h * s * 0.3f, Sleeper);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                p.Polygon(new List<Vec2>
                {
                    new Vec2(X(0.5f + side * (baseHalf - 0.016f)), 0f),
                    new Vec2(X(0.5f + side * (baseHalf + 0.016f)), 0f),
                    new Vec2(X(vp.x + side * 0.004f), Y(vp.y)),
                    new Vec2(X(vp.x + side * 0.001f), Y(vp.y)),
                }, Rail);
            }

            // The lamp's beam pooling on the rails in front of the engine.
            p.Mode = BlendMode.Add;
            p.Polygon(new List<Vec2>
            {
                new Vec2(X(0.5f - 0.05f), Y(0.30f)),
                new Vec2(X(0.5f + 0.05f), Y(0.30f)),
                new Vec2(X(0.5f + 0.42f), 0f),
                new Vec2(X(0.5f - 0.42f), 0f),
            }, Lamp.WithAlpha(0.16f), 6f);
            p.Glow(X(0.5f), Y(0.12f), 0.32f * s, Gold.WithAlpha(0.35f), 1f);
            p.Mode = BlendMode.Normal;

            // The engine, head-on: a rounded boiler front, cab windows lit, the lamp blazing.
            float cx = 0.5f;
            // Shadow under the buffers.
            p.RoundedRect(X(cx - 0.2f), Y(0.255f), X(cx + 0.2f), Y(0.285f), 0.012f * s, BodyDark.WithAlpha(0.8f));
            // Frame under the boiler, so the rails pass behind the engine, not through it.
            p.RoundedRect(X(cx - 0.17f), Y(0.27f), X(cx + 0.17f), Y(0.40f), 0.02f * s, BodyDark);
            // Cab behind the boiler.
            p.RoundedRect(X(cx - 0.185f), Y(0.34f), X(cx + 0.185f), Y(0.635f), 0.04f * s, BodyDark);
            p.RoundedRect(X(cx - 0.2f), Y(0.62f), X(cx + 0.2f), Y(0.66f), 0.016f * s, Body);
            // Cab windows, warm.
            p.RoundedRect(X(cx - 0.165f), Y(0.53f), X(cx - 0.09f), Y(0.60f), 0.012f * s, Gold.Scaled(0.85f));
            p.RoundedRect(X(cx + 0.09f), Y(0.53f), X(cx + 0.165f), Y(0.60f), 0.012f * s, Gold.Scaled(0.85f));
            // Boiler front: a disc with a rim of moonlight on the upper right.
            p.Circle(X(cx), Y(0.47f), 0.15f * s, Body);
            p.Arc(X(cx), Y(0.47f), 0.145f * s, 0.012f * s, 0.15f, 1.6f, Rim.WithAlpha(0.75f), true);
            p.Ring(X(cx), Y(0.47f), 0.118f * s, 0.008f * s, BodyDark);
            // Chimney.
            p.RoundedRect(X(cx - 0.032f), Y(0.6f), X(cx + 0.032f), Y(0.70f), 0.01f * s, Body);
            p.RoundedRect(X(cx - 0.044f), Y(0.69f), X(cx + 0.044f), Y(0.715f), 0.008f * s, BodyDark);
            p.Line(X(cx + 0.03f), Y(0.62f), X(cx + 0.03f), Y(0.69f), 0.006f * s, Rim.WithAlpha(0.5f));
            // Buffer beam with two buffers.
            p.RoundedRect(X(cx - 0.21f), Y(0.275f), X(cx + 0.21f), Y(0.335f), 0.01f * s, Buffer);
            p.Circle(X(cx - 0.155f), Y(0.305f), 0.022f * s, BodyDark);
            p.Circle(X(cx + 0.155f), Y(0.305f), 0.022f * s, BodyDark);
            // Wheels peeking below.
            p.RoundedRect(X(cx - 0.17f), Y(0.235f), X(cx - 0.11f), Y(0.28f), 0.01f * s, BodyDark);
            p.RoundedRect(X(cx + 0.11f), Y(0.235f), X(cx + 0.17f), Y(0.28f), 0.01f * s, BodyDark);
            // The lamp.
            p.Mode = BlendMode.Add;
            p.Glow(X(cx), Y(0.47f), 0.2f * s, Lamp.WithAlpha(0.65f), 1f);
            p.Mode = BlendMode.Normal;
            p.Circle(X(cx), Y(0.47f), 0.06f * s, Gold);
            p.Circle(X(cx), Y(0.47f), 0.042f * s, Lamp);
            p.Circle(X(cx - 0.012f), Y(0.482f), 0.014f * s, Rgba.White.WithAlpha(0.9f));

            // Smoke drifting back from the chimney, catching the moon.
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                float u = cx - 0.01f - t * 0.26f, v = 0.74f + t * 0.1f + (float)Math.Sin(t * 5f) * 0.012f;
                float r = (0.035f + t * 0.045f) * s;
                p.Circle(X(u), Y(v), r, Rgba.Hex("#7F8C93").WithAlpha(0.32f * (1f - t * 0.7f)), r * 0.5f);
            }
            return img;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static void Hill(Painter p, float s, float baseV, float amp, float freq, float phase, Rgba color)
        {
            var pts = new List<Vec2> { new Vec2(0f, 0f) };
            const int steps = 48;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float v = baseV + amp * (0.6f * (float)Math.Sin(u * freq + phase) + 0.4f * (float)Math.Sin(u * freq * 2.3f + phase * 1.7f));
                pts.Add(new Vec2(u * s, v * s));
            }
            pts.Add(new Vec2(s, 0f));
            p.Polygon(pts, color);
        }
    }
}
