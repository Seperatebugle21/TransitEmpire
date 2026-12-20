using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Vector glyph library: city-theme emblems and interface icons, drawn with anti-aliased SDF
    /// primitives in a unit box [-1, 1] (y up). Thin, precise strokes and solid silhouettes give a
    /// restrained, engraved look rather than a cartoon one. Holes are cut with an eraser pass so
    /// icons stay transparent and can be tinted freely in the UI.
    /// </summary>
    public static class Glyphs
    {
        public static readonly string[] All =
        {
            "industrial", "coastal", "technology", "cultural", "rural", "commercial", "capital", "frontier",
            "coin", "people", "train", "clock", "gear", "map", "back", "close", "plus", "upgrade", "platform",
            "vip", "explore", "lock", "chart", "wrench", "sun", "fog", "wheat", "briefcase", "spark",
            "festival", "megaphone", "hall", "gate", "lounge", "speed", "carriage", "schedule", "seat",
            "signal", "flag", "crown", "info", "music", "sound", "check", "globe", "warning", "station",
            "book", "binoculars", "textsize", "vibrate", "play", "camera", "eye", "star", "bolt", "gift", "auto", "list",
        };

        private struct Ctx
        {
            public Painter P;
            public float Cx, Cy, H;
            public Rgba Color;
            public float X(float u) => Cx + u * H;
            public float Y(float v) => Cy + v * H;
            public float S(float w) => w * H;
        }

        public static void Draw(Painter painter, string id, float cx, float cy, float size, Rgba color)
        {
            var c = new Ctx { P = painter, Cx = cx, Cy = cy, H = size * 0.5f, Color = color };
            BlendMode saved = painter.Mode;
            switch (id)
            {
                case "industrial": Industrial(c); break;
                case "coastal": Coastal(c); break;
                case "technology": Technology(c); break;
                case "cultural": Cultural(c); break;
                case "rural": Rural(c); break;
                case "commercial": Commercial(c); break;
                case "capital": Capital(c); break;
                case "frontier": Frontier(c); break;
                case "coin": Coin(c); break;
                case "people": People(c); break;
                case "train": TrainFront(c); break;
                case "clock": Clock(c); break;
                case "gear": Gear(c); break;
                case "map": MapIcon(c); break;
                case "back": Chevron(c, -1); break;
                case "close": Line(c, -0.55f, -0.55f, 0.55f, 0.55f, 0.16f); Line(c, -0.55f, 0.55f, 0.55f, -0.55f, 0.16f); break;
                case "plus": Line(c, -0.6f, 0f, 0.6f, 0f, 0.16f); Line(c, 0f, -0.6f, 0f, 0.6f, 0.16f); break;
                case "upgrade": Line(c, -0.5f, 0.05f, 0f, 0.55f, 0.16f); Line(c, 0f, 0.55f, 0.5f, 0.05f, 0.16f); Line(c, 0f, 0.5f, 0f, -0.65f, 0.16f); break;
                case "platform": Platform(c); break;
                case "vip": Star(c, 5, 0.9f, 0.4f, 0f); break;
                case "explore": Compass(c); break;
                case "lock": Lock(c); break;
                case "chart": Chart(c); break;
                case "wrench": Wrench(c); break;
                case "sun": Sun(c); break;
                case "fog": Fog(c); break;
                case "wheat": Wheat(c); break;
                case "briefcase": Briefcase(c); break;
                case "spark": Star(c, 4, 0.95f, 0.22f, 0f); break;
                case "festival": Lantern(c); break;
                case "megaphone": Megaphone(c); break;
                case "hall": Hall(c); break;
                case "gate": Gate(c); break;
                case "lounge": Lounge(c); break;
                case "speed": Speed(c); break;
                case "carriage": Carriage(c); break;
                case "schedule": Schedule(c); break;
                case "seat": Seat(c); break;
                case "signal": Signal(c); break;
                case "flag": Flag(c); break;
                case "crown": Crown(c); break;
                case "info": Info(c); break;
                case "music": Music(c); break;
                case "sound": Sound(c); break;
                case "check": Line(c, -0.6f, 0f, -0.15f, -0.45f, 0.17f); Line(c, -0.15f, -0.45f, 0.65f, 0.5f, 0.17f); break;
                case "globe": Globe(c); break;
                case "warning": Warning(c); break;
                case "station": Station(c); break;
                case "book": Book(c); break;
                case "binoculars": Binoculars(c); break;
                case "textsize": TextSize(c); break;
                case "vibrate": Vibrate(c); break;
                case "play": Poly(c, -0.42f, -0.62f, -0.42f, 0.62f, 0.62f, 0f); break;
                case "camera": Camera(c); break;
                case "eye": Eye(c); break;
                case "star": Star(c); break;
                case "bolt": Poly(c, 0.18f, 0.82f, -0.5f, -0.08f, -0.04f, -0.08f, -0.2f, -0.82f, 0.5f, 0.12f, 0.04f, 0.12f); break;
                case "gift": Gift(c); break;
                case "auto": Auto(c); break;
                case "list":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.5f - i * 0.5f;
                        Circle(c, -0.56f, y, 0.11f);
                        Rect(c, -0.32f, y - 0.08f, 0.68f, y + 0.08f, 0.08f);
                    }
                    break;
                default: c.P.Ring(cx, cy, c.S(0.7f), c.S(0.14f), color); break;
            }
            painter.Mode = saved;
        }

        private static void Star(Ctx c)
        {
            var xy = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = MathUtil.Pi * 0.5f + i * MathUtil.Pi / 5f;
                float r = (i & 1) == 0 ? 0.82f : 0.36f;
                xy[i * 2] = MathUtil.Cos(a) * r;
                xy[i * 2 + 1] = MathUtil.Sin(a) * r - 0.04f;
            }
            Poly(c, xy);
        }

        private static void Gift(Ctx c)
        {
            Rect(c, -0.62f, -0.7f, 0.62f, 0.18f, 0.08f);
            Rect(c, -0.72f, 0.12f, 0.72f, 0.42f, 0.08f);
            Erase(c, () => { Rect(c, -0.09f, -0.72f, 0.09f, 0.44f); Rect(c, -0.74f, 0.06f, 0.74f, 0.13f); });
            Ring(c, -0.24f, 0.6f, 0.17f, 0.1f);
            Ring(c, 0.24f, 0.6f, 0.17f, 0.1f);
        }

        private static void Auto(Ctx c)
        {
            // A compass rose turning by itself: the survey office.
            Ring(c, 0f, 0f, 0.62f, 0.12f);
            Poly(c, 0f, 0.5f, 0.14f, 0f, 0f, -0.5f, -0.14f, 0f);
            c.P.Arc(c.X(0f), c.Y(0f), c.S(0.86f), c.S(0.1f), 0.3f, 1.4f, c.Color, true);
            Poly(c, 0.62f, 0.66f, 0.38f, 0.92f, 0.3f, 0.56f);
        }

        // ------------------------------------------------------------------ helpers

        private static void Rect(Ctx c, float x0, float y0, float x1, float y1, float r = 0f) => c.P.RoundedRect(c.X(x0), c.Y(y0), c.X(x1), c.Y(y1), c.S(r), c.Color);
        private static void Line(Ctx c, float x0, float y0, float x1, float y1, float w) => c.P.Line(c.X(x0), c.Y(y0), c.X(x1), c.Y(y1), c.S(w), c.Color);
        private static void Circle(Ctx c, float x, float y, float r) => c.P.Circle(c.X(x), c.Y(y), c.S(r), c.Color);
        private static void Ring(Ctx c, float x, float y, float r, float w) => c.P.Ring(c.X(x), c.Y(y), c.S(r), c.S(w), c.Color);

        private static void Poly(Ctx c, params float[] xy)
        {
            var pts = new List<Vec2>(xy.Length / 2);
            for (int i = 0; i < xy.Length; i += 2) pts.Add(new Vec2(c.X(xy[i]), c.Y(xy[i + 1])));
            c.P.Polygon(pts, c.Color);
        }

        private static void Erase(Ctx c, Action draw)
        {
            BlendMode saved = c.P.Mode;
            c.P.Mode = BlendMode.Replace;
            draw();
            c.P.Mode = saved;
        }

        private static Ctx Eraser(Ctx c) { c.Color = Rgba.Clear; return c; }

        // ------------------------------------------------------------------ theme emblems

        private static void Industrial(Ctx c)
        {
            Rect(c, -0.85f, -0.75f, 0.85f, -0.05f);
            Poly(c, -0.85f, -0.05f, -0.85f, 0.3f, -0.4f, -0.05f);
            Poly(c, -0.4f, -0.05f, -0.4f, 0.3f, 0.05f, -0.05f);
            Poly(c, 0.05f, -0.05f, 0.05f, 0.3f, 0.5f, -0.05f);
            Rect(c, 0.5f, -0.05f, 0.7f, 0.72f);
            Rect(c, 0.46f, 0.66f, 0.74f, 0.76f);
            var smoke = c; smoke.Color = c.Color.WithAlpha(c.Color.a * 0.55f);
            Circle(smoke, 0.66f, 0.92f, 0.1f);
            Circle(smoke, 0.84f, 0.98f, 0.08f);
            var e = Eraser(c);
            Erase(c, () => { for (int i = 0; i < 4; i++) Rect(e, -0.7f + i * 0.33f, -0.55f, -0.52f + i * 0.33f, -0.32f, 0.03f); });
        }

        private static void Coastal(Ctx c)
        {
            Poly(c, -0.24f, -0.62f, 0.24f, -0.62f, 0.14f, 0.32f, -0.14f, 0.32f);
            Rect(c, -0.2f, 0.32f, 0.2f, 0.36f);
            Rect(c, -0.13f, 0.4f, 0.13f, 0.58f, 0.03f);
            Poly(c, -0.2f, 0.58f, 0.2f, 0.58f, 0f, 0.78f);
            var beam = c; beam.Color = c.Color.WithAlpha(c.Color.a * 0.35f);
            Poly(beam, 0.16f, 0.5f, 0.95f, 0.66f, 0.95f, 0.32f);
            Poly(beam, -0.16f, 0.5f, -0.95f, 0.66f, -0.95f, 0.32f);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.72f - i * 0.0f;
                Line(c, -0.9f + i * 0.62f, y, -0.6f + i * 0.62f, y + 0.08f, 0.09f);
                Line(c, -0.6f + i * 0.62f, y + 0.08f, -0.3f + i * 0.62f, y, 0.09f);
            }
            var e = Eraser(c);
            Erase(c, () => { Rect(e, -0.08f, -0.3f, 0.08f, -0.18f); Rect(e, -0.06f, 0.0f, 0.06f, 0.1f); });
        }

        private static void Technology(Ctx c)
        {
            Rect(c, -0.13f, -0.8f, 0.13f, 0.6f, 0.04f);
            Line(c, 0f, 0.6f, 0f, 0.92f, 0.06f);
            Circle(c, 0f, 0.92f, 0.07f);
            Rect(c, -0.55f, -0.8f, -0.27f, 0.2f, 0.04f);
            Rect(c, 0.27f, -0.8f, 0.6f, -0.05f, 0.04f);
            Ring(c, 0f, 0.35f, 0.34f, 0.05f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                for (int i = 0; i < 5; i++) Rect(e, -0.06f, -0.65f + i * 0.24f, 0.06f, -0.55f + i * 0.24f);
                for (int i = 0; i < 3; i++) Rect(e, -0.46f, -0.65f + i * 0.26f, -0.36f, -0.55f + i * 0.26f);
            });
        }

        private static void Cultural(Ctx c)
        {
            Rect(c, -0.75f, -0.8f, 0.75f, -0.68f);
            Rect(c, -0.62f, -0.68f, 0.62f, 0.02f);
            c.P.Circle(c.X(0f), c.Y(0.02f), c.S(0.46f), c.Color);
            Erase(c, () => Rect(Eraser(c), -0.7f, -0.68f, 0.7f, -0.02f));
            Rect(c, -0.62f, -0.68f, 0.62f, 0.02f);
            Line(c, 0f, 0.46f, 0f, 0.86f, 0.06f);
            Circle(c, 0f, 0.62f, 0.06f);
            var e = Eraser(c);
            Erase(c, () => { for (int i = 0; i < 4; i++) Rect(e, -0.47f + i * 0.28f, -0.6f, -0.37f + i * 0.28f, -0.1f, 0.05f); });
        }

        private static void Rural(Ctx c)
        {
            Poly(c, -0.26f, -0.82f, 0.26f, -0.82f, 0.13f, 0.18f, -0.13f, 0.18f);
            Circle(c, 0f, 0.24f, 0.09f);
            for (int i = 0; i < 4; i++)
            {
                float a = MathUtil.Pi * 0.25f + i * MathUtil.Pi * 0.5f;
                float dx = MathUtil.Cos(a), dy = MathUtil.Sin(a);
                Line(c, 0f, 0.24f, dx * 0.72f, 0.24f + dy * 0.72f, 0.06f);
                Poly(c, dx * 0.24f - dy * 0.0f, 0.24f + dy * 0.24f + dx * 0.0f,
                        dx * 0.72f, 0.24f + dy * 0.72f,
                        dx * 0.72f - dy * 0.17f, 0.24f + dy * 0.72f + dx * 0.17f,
                        dx * 0.3f - dy * 0.17f, 0.24f + dy * 0.3f + dx * 0.17f);
            }
            Erase(c, () => Rect(Eraser(c), -0.07f, -0.82f, 0.07f, -0.55f, 0.06f));
        }

        private static void Commercial(Ctx c)
        {
            Rect(c, -0.7f, -0.8f, -0.28f, 0.25f, 0.03f);
            Rect(c, -0.2f, -0.8f, 0.22f, 0.82f, 0.03f);
            Poly(c, -0.2f, 0.82f, 0.22f, 0.82f, 0.01f, 0.95f);
            Rect(c, 0.3f, -0.8f, 0.72f, 0.0f, 0.03f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                for (int y = 0; y < 6; y++) { Rect(e, -0.11f, -0.62f + y * 0.22f, -0.03f, -0.52f + y * 0.22f); Rect(e, 0.05f, -0.62f + y * 0.22f, 0.13f, -0.52f + y * 0.22f); }
                for (int y = 0; y < 4; y++) Rect(e, -0.55f, -0.62f + y * 0.22f, -0.43f, -0.52f + y * 0.22f);
                for (int y = 0; y < 3; y++) Rect(e, 0.45f, -0.62f + y * 0.2f, 0.57f, -0.52f + y * 0.2f);
            });
        }

        private static void Capital(Ctx c)
        {
            Poly(c, -0.85f, 0.32f, 0.85f, 0.32f, 0f, 0.78f);
            Rect(c, -0.8f, 0.2f, 0.8f, 0.32f);
            for (int i = 0; i < 5; i++) Rect(c, -0.68f + i * 0.32f, -0.6f, -0.56f + i * 0.32f, 0.2f);
            Rect(c, -0.82f, -0.72f, 0.82f, -0.6f);
            Rect(c, -0.92f, -0.84f, 0.92f, -0.72f);
            Erase(c, () => Poly(Eraser(c), -0.5f, 0.42f, 0.5f, 0.42f, 0f, 0.64f));
        }

        private static void Frontier(Ctx c)
        {
            Poly(c, -0.95f, -0.75f, -0.25f, 0.45f, 0.4f, -0.75f);
            Poly(c, 0.05f, -0.75f, 0.5f, 0.05f, 0.95f, -0.75f);
            Erase(c, () => Poly(Eraser(c), -0.25f, 0.45f, -0.45f, 0.11f, -0.32f, 0.2f, -0.22f, 0.08f, -0.1f, 0.2f, -0.03f, 0.08f));
            Line(c, -0.25f, 0.45f, -0.25f, 0.95f, 0.05f);
            Poly(c, -0.23f, 0.95f, 0.15f, 0.84f, -0.23f, 0.72f);
        }

        // ------------------------------------------------------------------ interface icons

        private static void Coin(Ctx c)
        {
            Circle(c, 0f, 0f, 0.85f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                c.P.Ring(c.X(0f), c.Y(0f), c.S(0.66f), c.S(0.07f), Rgba.Clear);
                c.P.Arc(c.X(0.08f), c.Y(0f), c.S(0.34f), c.S(0.13f), MathUtil.Pi * 0.32f, MathUtil.Pi * 1.68f, Rgba.Clear);
                Line(e, -0.42f, 0.09f, 0.08f, 0.09f, 0.09f);
                Line(e, -0.42f, -0.09f, 0.04f, -0.09f, 0.09f);
            });
        }

        private static void People(Ctx c)
        {
            Circle(c, -0.3f, 0.38f, 0.22f);
            c.P.Circle(c.X(-0.3f), c.Y(-0.55f), c.S(0.48f), c.Color);
            Erase(c, () => Rect(Eraser(c), -1f, -1.2f, 1f, -0.62f));
            var back = c; back.Color = c.Color.WithAlpha(c.Color.a * 0.6f);
            Circle(back, 0.38f, 0.32f, 0.18f);
            back.P.Circle(back.X(0.38f), back.Y(-0.5f), back.S(0.38f), back.Color);
            Erase(c, () => Rect(Eraser(c), -1f, -1.2f, 1f, -0.62f));
        }

        private static void TrainFront(Ctx c)
        {
            Rect(c, -0.55f, -0.55f, 0.55f, 0.8f, 0.22f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                Rect(e, -0.38f, 0.18f, 0.38f, 0.6f, 0.08f);
                Circle(e, -0.3f, -0.25f, 0.09f);
                Circle(e, 0.3f, -0.25f, 0.09f);
            });
            Line(c, -0.35f, -0.62f, -0.6f, -0.92f, 0.1f);
            Line(c, 0.35f, -0.62f, 0.6f, -0.92f, 0.1f);
        }

        private static void Clock(Ctx c)
        {
            Ring(c, 0f, 0f, 0.78f, 0.14f);
            Line(c, 0f, 0f, 0f, 0.48f, 0.12f);
            Line(c, 0f, 0f, 0.34f, -0.18f, 0.12f);
        }

        private static void Gear(Ctx c)
        {
            Circle(c, 0f, 0f, 0.6f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Tau / 8f;
                Line(c, MathUtil.Cos(a) * 0.5f, MathUtil.Sin(a) * 0.5f, MathUtil.Cos(a) * 0.82f, MathUtil.Sin(a) * 0.82f, 0.24f);
            }
            Erase(c, () => Circle(Eraser(c), 0f, 0f, 0.26f));
        }

        private static void MapIcon(Ctx c)
        {
            Poly(c, -0.85f, -0.6f, -0.3f, -0.8f, 0.3f, -0.6f, 0.85f, -0.8f, 0.85f, 0.6f, 0.3f, 0.8f, -0.3f, 0.6f, -0.85f, 0.8f);
            var e = Eraser(c);
            Erase(c, () => { Line(e, -0.3f, -0.68f, -0.3f, 0.52f, 0.07f); Line(e, 0.3f, -0.52f, 0.3f, 0.68f, 0.07f); });
        }

        private static void Chevron(Ctx c, int dir)
        {
            Line(c, -0.25f * dir, 0.6f, 0.3f * dir, 0f, 0.17f);
            Line(c, 0.3f * dir, 0f, -0.25f * dir, -0.6f, 0.17f);
        }

        private static void Platform(Ctx c)
        {
            Rect(c, -0.85f, 0.05f, 0.85f, 0.35f, 0.05f);
            Line(c, -0.9f, -0.35f, 0.9f, -0.35f, 0.08f);
            Line(c, -0.9f, -0.65f, 0.9f, -0.65f, 0.08f);
            for (int i = 0; i < 5; i++) Line(c, -0.7f + i * 0.35f, -0.78f, -0.7f + i * 0.35f, -0.22f, 0.07f);
            Line(c, -0.6f, 0.35f, -0.6f, 0.75f, 0.08f);
            Rect(c, -0.78f, 0.62f, -0.42f, 0.82f, 0.04f);
        }

        private static void Star(Ctx c, int points, float outer, float inner, float rotation)
        {
            var xy = new float[points * 4];
            for (int i = 0; i < points * 2; i++)
            {
                float a = MathUtil.Pi * 0.5f + rotation + i * MathUtil.Pi / points;
                float r = i % 2 == 0 ? outer : inner;
                xy[i * 2] = MathUtil.Cos(a) * r;
                xy[i * 2 + 1] = MathUtil.Sin(a) * r;
            }
            Poly(c, xy);
        }

        private static void Compass(Ctx c)
        {
            Ring(c, 0f, 0f, 0.8f, 0.1f);
            Poly(c, 0f, 0.62f, 0.18f, 0f, 0f, -0.62f, -0.18f, 0f);
            Erase(c, () => Poly(Eraser(c), 0f, -0.55f, 0.12f, -0.02f, -0.12f, -0.02f));
            Circle(c, 0f, 0f, 0.06f);
        }

        private static void Lock(Ctx c)
        {
            c.P.Arc(c.X(0f), c.Y(0.15f), c.S(0.38f), c.S(0.14f), 0f, MathUtil.Pi, c.Color, false);
            Line(c, -0.38f, 0.15f, -0.38f, -0.05f, 0.14f);
            Line(c, 0.38f, 0.15f, 0.38f, -0.05f, 0.14f);
            Rect(c, -0.6f, -0.82f, 0.6f, 0.0f, 0.1f);
            Erase(c, () => { Circle(Eraser(c), 0f, -0.35f, 0.1f); Rect(Eraser(c), -0.04f, -0.6f, 0.04f, -0.35f); });
        }

        private static void Chart(Ctx c)
        {
            Rect(c, -0.75f, -0.75f, -0.4f, -0.15f, 0.04f);
            Rect(c, -0.18f, -0.75f, 0.17f, 0.2f, 0.04f);
            Rect(c, 0.4f, -0.75f, 0.75f, 0.7f, 0.04f);
            Line(c, -0.9f, -0.88f, 0.9f, -0.88f, 0.07f);
        }

        private static void Wrench(Ctx c)
        {
            Line(c, -0.6f, -0.6f, 0.25f, 0.25f, 0.24f);
            Circle(c, 0.42f, 0.42f, 0.36f);
            Erase(c, () => { Rect(Eraser(c), 0.38f, 0.38f, 0.95f, 0.95f); Circle(Eraser(c), 0.42f, 0.42f, 0.14f); });
            Circle(c, -0.6f, -0.6f, 0.12f);
        }

        private static void Sun(Ctx c)
        {
            Circle(c, 0f, 0f, 0.38f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathUtil.Tau / 8f;
                Line(c, MathUtil.Cos(a) * 0.58f, MathUtil.Sin(a) * 0.58f, MathUtil.Cos(a) * 0.86f, MathUtil.Sin(a) * 0.86f, 0.11f);
            }
        }

        private static void Fog(Ctx c)
        {
            for (int row = 0; row < 3; row++)
            {
                float y = 0.45f - row * 0.45f;
                float shift = row % 2 == 0 ? 0f : 0.2f;
                for (int s = 0; s < 4; s++)
                {
                    float x0 = -0.85f + shift + s * 0.42f;
                    Line(c, x0, y, x0 + 0.21f, y + 0.08f, 0.11f);
                    Line(c, x0 + 0.21f, y + 0.08f, x0 + 0.42f, y, 0.11f);
                }
            }
        }

        private static void Wheat(Ctx c)
        {
            Line(c, 0f, -0.9f, 0f, 0.7f, 0.07f);
            for (int i = 0; i < 4; i++)
            {
                float y = -0.25f + i * 0.28f;
                c.P.Circle(c.X(-0.17f), c.Y(y), c.S(0.13f), c.Color);
                c.P.Circle(c.X(0.17f), c.Y(y), c.S(0.13f), c.Color);
            }
            Circle(c, 0f, 0.82f, 0.12f);
        }

        private static void Briefcase(Ctx c)
        {
            Rect(c, -0.82f, -0.65f, 0.82f, 0.4f, 0.12f);
            c.P.RoundedRectOutline(c.X(-0.3f), c.Y(0.3f), c.X(0.3f), c.Y(0.68f), c.S(0.1f), c.S(0.12f), c.Color);
            Erase(c, () => Line(Eraser(c), -0.82f, -0.05f, 0.82f, -0.05f, 0.08f));
        }

        private static void Lantern(Ctx c)
        {
            Line(c, 0f, 0.95f, 0f, 0.62f, 0.05f);
            Rect(c, -0.28f, 0.52f, 0.28f, 0.66f, 0.04f);
            c.P.RoundedRect(c.X(-0.46f), c.Y(-0.55f), c.X(0.46f), c.Y(0.52f), c.S(0.38f), c.Color);
            Rect(c, -0.28f, -0.68f, 0.28f, -0.55f, 0.04f);
            Line(c, 0f, -0.68f, 0f, -0.92f, 0.05f);
            var e = Eraser(c);
            Erase(c, () => { Line(e, -0.16f, -0.38f, -0.16f, 0.36f, 0.06f); Line(e, 0.16f, -0.38f, 0.16f, 0.36f, 0.06f); });
        }

        private static void Megaphone(Ctx c)
        {
            Poly(c, -0.7f, -0.2f, -0.7f, 0.25f, 0.55f, 0.75f, 0.55f, -0.7f);
            Rect(c, -0.88f, -0.2f, -0.62f, 0.25f, 0.06f);
            Line(c, -0.45f, -0.25f, -0.3f, -0.7f, 0.12f);
            c.P.Arc(c.X(0.55f), c.Y(0.02f), c.S(0.3f), c.S(0.08f), -0.9f, 0.9f, c.Color);
        }

        private static void Hall(Ctx c)
        {
            Poly(c, -0.9f, 0.2f, 0f, 0.75f, 0.9f, 0.2f);
            Rect(c, -0.78f, -0.8f, 0.78f, 0.22f);
            Erase(c, () =>
            {
                var e = Eraser(c);
                Rect(e, -0.3f, -0.8f, 0.3f, -0.2f);
                Circle(e, 0f, -0.2f, 0.3f);
                Circle(e, 0f, 0.42f, 0.1f);
            });
        }

        private static void Gate(Ctx c)
        {
            Rect(c, -0.7f, -0.8f, -0.45f, 0.55f, 0.06f);
            Rect(c, 0.45f, -0.8f, 0.7f, 0.55f, 0.06f);
            Line(c, -0.45f, 0.05f, 0.42f, 0.05f, 0.1f);
            Line(c, -0.45f, -0.25f, 0.2f, -0.25f, 0.1f);
            Circle(c, -0.575f, 0.38f, 0.07f);
        }

        private static void Lounge(Ctx c)
        {
            Rect(c, -0.62f, -0.15f, 0.62f, 0.62f, 0.16f);
            Rect(c, -0.9f, -0.55f, -0.55f, 0.25f, 0.14f);
            Rect(c, 0.55f, -0.55f, 0.9f, 0.25f, 0.14f);
            Rect(c, -0.62f, -0.55f, 0.62f, -0.12f, 0.08f);
            Line(c, -0.7f, -0.6f, -0.7f, -0.85f, 0.1f);
            Line(c, 0.7f, -0.6f, 0.7f, -0.85f, 0.1f);
        }

        private static void Speed(Ctx c)
        {
            c.P.Arc(c.X(0f), c.Y(-0.15f), c.S(0.72f), c.S(0.14f), MathUtil.Pi * -0.1f, MathUtil.Pi * 1.1f, c.Color);
            Line(c, 0f, -0.15f, 0.42f, 0.32f, 0.13f);
            Circle(c, 0f, -0.15f, 0.13f);
        }

        private static void Carriage(Ctx c)
        {
            Rect(c, -0.9f, -0.45f, 0.9f, 0.45f, 0.14f);
            var e = Eraser(c);
            Erase(c, () => { for (int i = 0; i < 4; i++) Rect(e, -0.7f + i * 0.38f, -0.05f, -0.45f + i * 0.38f, 0.25f, 0.05f); });
            Circle(c, -0.5f, -0.6f, 0.16f);
            Circle(c, 0.5f, -0.6f, 0.16f);
        }

        private static void Schedule(Ctx c)
        {
            Rect(c, -0.75f, -0.8f, 0.75f, 0.65f, 0.12f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                Rect(e, -0.6f, -0.65f, 0.6f, 0.3f, 0.05f);
            });
            for (int i = 0; i < 3; i++) Line(c, -0.42f, 0.1f - i * 0.28f, 0.42f, 0.1f - i * 0.28f, 0.08f);
            Line(c, -0.4f, 0.55f, -0.4f, 0.85f, 0.1f);
            Line(c, 0.4f, 0.55f, 0.4f, 0.85f, 0.1f);
        }

        private static void Seat(Ctx c)
        {
            Poly(c, -0.55f, -0.1f, -0.35f, 0.85f, -0.1f, 0.85f, -0.22f, -0.1f);
            Rect(c, -0.55f, -0.25f, 0.6f, 0.0f, 0.08f);
            Line(c, -0.4f, -0.25f, -0.4f, -0.85f, 0.1f);
            Line(c, 0.45f, -0.25f, 0.45f, -0.85f, 0.1f);
            Line(c, 0.05f, 0.25f, 0.6f, 0.25f, 0.1f);
        }

        private static void Signal(Ctx c)
        {
            Line(c, 0f, -0.9f, 0f, 0.2f, 0.12f);
            Rect(c, -0.3f, 0.05f, 0.3f, 0.92f, 0.28f);
            var e = Eraser(c);
            Erase(c, () => { Circle(e, 0f, 0.68f, 0.13f); Circle(e, 0f, 0.3f, 0.13f); });
            Circle(c, 0f, 0.68f, 0.07f);
            Rect(c, -0.4f, -0.92f, 0.4f, -0.8f, 0.04f);
        }

        /// <summary>An open journal: two pages bowed at the spine, lines of writing cut out.</summary>
        private static void Book(Ctx c)
        {
            Poly(c, -0.9f, -0.55f, -0.9f, 0.62f, -0.5f, 0.72f, -0.04f, 0.6f, -0.04f, -0.6f, -0.5f, -0.48f);
            Poly(c, 0.04f, -0.6f, 0.04f, 0.6f, 0.5f, 0.72f, 0.9f, 0.62f, 0.9f, -0.55f, 0.5f, -0.48f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.38f - i * 0.24f;
                    Line(e, -0.72f, y + 0.02f, -0.22f, y - 0.04f, 0.07f);
                    Line(e, 0.22f, y - 0.04f, 0.72f, y + 0.02f, 0.07f);
                }
            });
        }

        private static void Binoculars(Ctx c)
        {
            Circle(c, -0.45f, -0.3f, 0.38f);
            Circle(c, 0.45f, -0.3f, 0.38f);
            Rect(c, -0.7f, -0.3f, -0.2f, 0.55f, 0.12f);
            Rect(c, 0.2f, -0.3f, 0.7f, 0.55f, 0.12f);
            Rect(c, -0.22f, 0.05f, 0.22f, 0.35f, 0.06f);
            var e = Eraser(c);
            Erase(c, () => { Circle(e, -0.45f, -0.3f, 0.2f); Circle(e, 0.45f, -0.3f, 0.2f); });
        }

        private static void Camera(Ctx c)
        {
            // Body, viewfinder hump and a lens ring.
            Rect(c, -0.85f, -0.55f, 0.85f, 0.45f, 0.16f);
            Rect(c, -0.32f, 0.35f, 0.18f, 0.62f, 0.08f);
            var e = Eraser(c);
            Erase(c, () => Circle(e, 0f, -0.05f, 0.36f));
            Circle(c, 0f, -0.05f, 0.2f);
            Circle(c, 0.58f, 0.25f, 0.07f);
        }

        private static void Eye(Ctx c)
        {
            // An almond outline with the iris and pupil.
            Poly(c, -0.9f, 0f, -0.45f, 0.42f, 0f, 0.55f, 0.45f, 0.42f, 0.9f, 0f, 0.45f, -0.42f, 0f, -0.55f, -0.45f, -0.42f);
            var e = Eraser(c);
            Erase(c, () => Poly(e, -0.7f, 0f, -0.36f, 0.3f, 0f, 0.4f, 0.36f, 0.3f, 0.7f, 0f, 0.36f, -0.3f, 0f, -0.4f, -0.36f, -0.3f));
            Circle(c, 0f, 0f, 0.27f);
        }

        private static void TextSize(Ctx c)
        {
            // A large and a small capital A.
            Line(c, -0.85f, -0.7f, -0.42f, 0.7f, 0.15f);
            Line(c, -0.42f, 0.7f, 0.01f, -0.7f, 0.15f);
            Line(c, -0.63f, -0.15f, -0.2f, -0.15f, 0.12f);
            Line(c, 0.25f, -0.7f, 0.55f, 0.2f, 0.12f);
            Line(c, 0.55f, 0.2f, 0.85f, -0.7f, 0.12f);
            Line(c, 0.38f, -0.33f, 0.72f, -0.33f, 0.1f);
        }

        private static void Vibrate(Ctx c)
        {
            Rect(c, -0.3f, -0.75f, 0.3f, 0.75f, 0.12f);
            var e = Eraser(c);
            Erase(c, () => Rect(e, -0.18f, -0.55f, 0.18f, 0.6f, 0.04f));
            for (int s = -1; s <= 1; s += 2)
            {
                Line(c, s * 0.5f, -0.35f, s * 0.5f, 0.35f, 0.09f);
                Line(c, s * 0.72f, -0.22f, s * 0.72f, 0.22f, 0.09f);
            }
        }

        private static void Flag(Ctx c)
        {
            Line(c, -0.6f, -0.9f, -0.6f, 0.85f, 0.1f);
            Poly(c, -0.55f, 0.82f, 0.75f, 0.62f, 0.35f, 0.38f, 0.75f, 0.12f, -0.55f, 0.18f);
        }

        private static void Crown(Ctx c)
        {
            Poly(c, -0.85f, -0.45f, -0.85f, 0.45f, -0.42f, 0.05f, 0f, 0.65f, 0.42f, 0.05f, 0.85f, 0.45f, 0.85f, -0.45f);
            Rect(c, -0.85f, -0.7f, 0.85f, -0.52f, 0.04f);
            Circle(c, -0.85f, 0.52f, 0.1f);
            Circle(c, 0f, 0.74f, 0.1f);
            Circle(c, 0.85f, 0.52f, 0.1f);
        }

        private static void Info(Ctx c)
        {
            Ring(c, 0f, 0f, 0.8f, 0.12f);
            Circle(c, 0f, 0.38f, 0.1f);
            Line(c, 0f, 0.12f, 0f, -0.45f, 0.15f);
        }

        private static void Music(Ctx c)
        {
            Line(c, -0.2f, -0.55f, -0.2f, 0.7f, 0.1f);
            Line(c, 0.55f, -0.38f, 0.55f, 0.85f, 0.1f);
            Poly(c, -0.25f, 0.62f, 0.6f, 0.85f, 0.6f, 0.62f, -0.25f, 0.4f);
            Circle(c, -0.38f, -0.58f, 0.22f);
            Circle(c, 0.37f, -0.41f, 0.22f);
        }

        private static void Sound(Ctx c)
        {
            Poly(c, -0.85f, -0.25f, -0.85f, 0.25f, -0.5f, 0.25f, -0.05f, 0.65f, -0.05f, -0.65f, -0.5f, -0.25f);
            c.P.Arc(c.X(0.05f), c.Y(0f), c.S(0.35f), c.S(0.1f), -0.85f, 0.85f, c.Color);
            c.P.Arc(c.X(0.05f), c.Y(0f), c.S(0.65f), c.S(0.1f), -0.85f, 0.85f, c.Color);
        }

        private static void Globe(Ctx c)
        {
            Ring(c, 0f, 0f, 0.8f, 0.1f);
            Line(c, -0.8f, 0f, 0.8f, 0f, 0.08f);
            Line(c, 0f, -0.8f, 0f, 0.8f, 0.08f);
            c.P.Arc(c.X(0f), c.Y(0f), c.S(0.45f), c.S(0.08f), MathUtil.Pi * 0.5f, MathUtil.Pi * 1.5f, c.Color);
            c.P.Arc(c.X(0f), c.Y(0f), c.S(0.45f), c.S(0.08f), MathUtil.Pi * -0.5f, MathUtil.Pi * 0.5f, c.Color);
            Line(c, -0.68f, 0.42f, 0.68f, 0.42f, 0.07f);
            Line(c, -0.68f, -0.42f, 0.68f, -0.42f, 0.07f);
        }

        private static void Warning(Ctx c)
        {
            Poly(c, 0f, 0.85f, 0.92f, -0.75f, -0.92f, -0.75f);
            var e = Eraser(c);
            Erase(c, () => { Line(e, 0f, 0.35f, 0f, -0.2f, 0.14f); Circle(e, 0f, -0.45f, 0.09f); });
        }

        private static void Station(Ctx c)
        {
            Poly(c, -0.9f, 0.1f, 0f, 0.7f, 0.9f, 0.1f);
            Rect(c, -0.75f, -0.75f, 0.75f, 0.12f);
            var e = Eraser(c);
            Erase(c, () =>
            {
                Rect(e, -0.25f, -0.75f, 0.25f, -0.15f);
                Circle(e, 0f, -0.15f, 0.25f);
                Circle(e, 0f, 0.35f, 0.12f);
            });
        }
    }
}
