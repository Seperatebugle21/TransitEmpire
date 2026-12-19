using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Procedural
{
    /// <summary>
    /// Travellers as small animated silhouettes. Each variant (coat, dress, hat, luggage, build) is
    /// a sprite sheet: eight walk frames (a two-segment leg gait with counter-swinging arms and a
    /// body that rises at mid-stance) followed by four idle frames (breathing, a shift of weight, a
    /// glance aside). The game picks walk frames by distance walked, so feet never slide.
    /// </summary>
    public static class FigureArt
    {
        public const int WalkFrames = 8, IdleFrames = 4, Frames = WalkFrames + IdleFrames;
        public const int Variants = 24;

        private static readonly Rgba[] Bodies = { Rgba.Hex("#18232D"), Rgba.Hex("#1C2630"), Rgba.Hex("#141E27"), Rgba.Hex("#202A33") };

        private enum Outfit { Coat, Jacket, Dress, Cape }
        private enum Hat { None, Cap, Bowler, Brim, Cloche, Beret }
        private enum Carry { Nothing, Suitcase, Umbrella, Bag, Parcel }

        private struct Look
        {
            public Outfit Outfit;
            public Hat Hat;
            public Carry Carry;
            public float Height, Build;
            public Rgba Body;
            /// <summary>A scarf or hat band in a muted colour; alpha 0 for none.</summary>
            public Rgba Accent;
            public bool Child;
        }

        private static readonly Rgba[] Accents = { Rgba.Hex("#7A3F3A"), Rgba.Hex("#3F6A6E"), Rgba.Hex("#8A7344"), Rgba.Hex("#4E4A6E"), Rgba.Hex("#5E6E4A") };

        private static Look LookFor(int variant)
        {
            var r = new Rng(MathUtil.Hash(variant, 0xF16));
            var look = new Look
            {
                Outfit = (Outfit)(variant % 4),
                Hat = (Hat)r.Range(0, 6),
                Carry = (Carry)r.Range(0, 5),
                Height = r.Range(0.9f, 1f),
                Build = r.Range(0.85f, 1.15f),
                Body = Bodies[r.Range(0, Bodies.Length)],
                Accent = r.Chance(0.45f) ? Accents[r.Range(0, Accents.Length)].Scaled(0.85f) : default,
            };
            if (variant % 8 == 7)
            {
                // A child: shorter, slighter, a cap or nothing, at most a small bag.
                look.Child = true;
                look.Height = r.Range(0.58f, 0.66f);
                look.Build = r.Range(0.82f, 0.95f);
                look.Hat = r.Chance(0.5f) ? Hat.Cap : Hat.None;
                look.Carry = r.Chance(0.4f) ? Carry.Bag : Carry.Nothing;
            }
            return look;
        }

        /// <summary>Width of one frame for a figure <paramref name="height"/> pixels tall.</summary>
        public static int FrameWidth(int height) => (int)(height * 0.62f);

        /// <summary>The whole sheet: <see cref="Frames"/> frames side by side.</summary>
        public static Image Sheet(int variant, bool vip, int height = 64)
        {
            int fw = FrameWidth(height);
            var img = new Image(fw * Frames, height);
            var p = new Painter(img);
            Look look = LookFor(variant);
            for (int f = 0; f < Frames; f++) DrawFrame(p, look, vip, f, fw * f + fw * 0.5f, height);
            return img;
        }

        /// <summary>One frame on its own (for stills and previews).</summary>
        public static Image Frame(int variant, bool vip, int frame, int height = 64)
        {
            int fw = FrameWidth(height);
            var img = new Image(fw, height);
            DrawFrame(new Painter(img), LookFor(variant), vip, frame, fw * 0.5f, height);
            return img;
        }

        private static void DrawFrame(Painter p, Look look, bool vip, int frame, float cx, int canvasH)
        {
            float H = canvasH * 0.94f * look.Height;
            bool walking = frame < WalkFrames;
            float phi = walking ? frame / (float)WalkFrames * MathUtil.Tau : 0f;
            int idle = walking ? -1 : frame - WalkFrames;

            // Gait: thighs swing ±24°, the knee folds while the leg swings through, the body is
            // highest when one leg stands straight beneath it.
            float bob = walking ? MathUtil.Cos(phi * 2f) * H * 0.012f : (idle == 1 ? H * 0.006f : 0f);
            float shift = idle == 2 ? H * 0.015f : 0f;
            float hipY = H * 0.47f + bob, hipX = cx + shift;
            float lean = walking ? H * 0.03f : 0f;
            float shoulderY = H * 0.765f + bob + (idle == 1 ? H * 0.006f : 0f), shoulderX = cx + lean * 0.6f + shift * 0.5f;
            float thigh = H * 0.245f, shin = H * 0.235f, upper = H * 0.17f, fore = H * 0.16f;
            float legW = H * 0.06f * look.Build, armW = H * 0.045f * look.Build;
            Rgba body = look.Body, far = body.Scaled(0.72f);
            Rgba rim = (vip ? Palette.Lantern : Palette.PaleInk).WithAlpha(0.8f);

            if (vip) p.Glow(cx, H * 0.55f, H * 0.55f, Palette.Lantern, 0.55f);

            void Leg(float swing, Rgba c)
            {
                float a = walking ? MathUtil.Sin(swing) * 0.42f : (idle == 2 ? 0.06f : 0f);
                float knee = walking ? 0.08f + Math.Max(0f, -MathUtil.Cos(swing)) * 0.62f : 0.04f;
                float kx = hipX + MathUtil.Sin(a) * thigh, ky = hipY - MathUtil.Cos(a) * thigh;
                float sa = a - knee;
                float fx = kx + MathUtil.Sin(sa) * shin, fy = ky - MathUtil.Cos(sa) * shin;
                p.Line(hipX, hipY, kx, ky, legW, c);
                p.Line(kx, ky, fx, fy, legW * 0.85f, c);
                // Shoe, pointing the way the figure faces (to the right).
                p.Line(fx - legW * 0.2f, fy + legW * 0.2f, fx + H * 0.06f, fy + legW * 0.15f, legW * 0.7f, c);
            }

            void Arm(float swing, Rgba c, bool carries)
            {
                float a = walking ? -MathUtil.Sin(swing) * 0.36f : (idle == 3 ? -0.05f : 0.04f);
                if (carries) a = a * 0.4f + (look.Carry == Carry.Umbrella ? 0.22f : 0.08f); // a heavy case swings less, held a little away
                float ex = shoulderX + MathUtil.Sin(a) * upper, ey = shoulderY - MathUtil.Cos(a) * upper;
                float fa = a + (walking ? 0.25f + Math.Max(0f, MathUtil.Sin(swing)) * 0.35f : 0.12f);
                float hx = ex + MathUtil.Sin(fa) * fore, hy = ey - MathUtil.Cos(fa) * fore;
                p.Line(shoulderX, shoulderY, ex, ey, armW, c);
                p.Line(ex, ey, hx, hy, armW * 0.9f, c);
                if (!carries) return;
                Rgba edge = Palette.PaleInk.WithAlpha(0.35f);
                switch (look.Carry)
                {
                    case Carry.Suitcase:
                    {
                        Rgba leather = Rgba.Hex("#3A2D25");
                        float x0 = hx - H * 0.075f, x1 = hx + H * 0.075f, y0 = hy - H * 0.14f, y1 = hy - H * 0.025f;
                        p.RoundedRect(x0, y0, x1, y1, H * 0.012f, leather);
                        p.Line(x0 + 1f, y1 - 0.6f, x1 - 1f, y1 - 0.6f, 1f, edge);
                        p.Line(x0, (y0 + y1) * 0.5f, x1, (y0 + y1) * 0.5f, 0.8f, leather.Scaled(0.6f));
                        p.Line(hx - H * 0.02f, y1, hx - H * 0.02f, hy, 1.1f, leather.Scaled(0.7f));
                        p.Line(hx + H * 0.02f, y1, hx + H * 0.02f, hy, 1.1f, leather.Scaled(0.7f));
                        break;
                    }
                    case Carry.Umbrella:
                    {
                        // A furled umbrella used as a cane: the tip meets the ground ahead of the
                        // planted foot, the hooked handle in the hand.
                        Rgba cloth = Rgba.Hex("#10161C");
                        float tipX = hx + H * 0.1f + (walking ? MathUtil.Sin(swing) * H * 0.05f : 0f), tipY = H * 0.01f;
                        p.Line(hx, hy, tipX, tipY, H * 0.018f, cloth);
                        p.Polygon(new[] { new Vec2(hx + (tipX - hx) * 0.15f - H * 0.02f, hy + (tipY - hy) * 0.15f), new Vec2(hx + (tipX - hx) * 0.15f + H * 0.02f, hy + (tipY - hy) * 0.15f), new Vec2(hx + (tipX - hx) * 0.7f, hy + (tipY - hy) * 0.7f) }, cloth);
                        p.Arc(hx - H * 0.02f, hy, H * 0.02f, 1.2f, 0f, MathUtil.Pi, cloth);
                        break;
                    }
                    case Carry.Bag:
                    {
                        Rgba canvas = Rgba.Hex("#2E2C36");
                        p.Arc(hx, hy - H * 0.04f, H * 0.035f, 1.1f, 0f, MathUtil.Pi, canvas.Scaled(0.8f));
                        p.RoundedRect(hx - H * 0.055f, hy - H * 0.11f, hx + H * 0.055f, hy - H * 0.035f, H * 0.02f, canvas);
                        p.Line(hx - H * 0.045f, hy - H * 0.04f, hx + H * 0.045f, hy - H * 0.04f, 0.9f, edge);
                        break;
                    }
                    case Carry.Parcel:
                    {
                        Rgba paper = Rgba.Hex("#4A3F2E");
                        float x0 = hx - H * 0.055f, x1 = hx + H * 0.055f, y0 = hy - H * 0.06f, y1 = hy + H * 0.03f;
                        p.Rect(x0, y0, x1, y1, paper);
                        p.Line(hx, y0, hx, y1, 0.9f, paper.Scaled(0.55f));
                        p.Line(x0, (y0 + y1) * 0.5f, x1, (y0 + y1) * 0.5f, 0.9f, paper.Scaled(0.55f));
                        p.Line(x0, y1 - 0.5f, x1, y1 - 0.5f, 0.9f, edge);
                        break;
                    }
                }
            }

            // Far limbs first (slightly darker), then torso, then near limbs.
            bool carries = look.Carry != Carry.Nothing;
            Leg(phi + MathUtil.Pi, far);
            Arm(phi + MathUtil.Pi, far, false);
            if (look.Outfit != Outfit.Dress && look.Outfit != Outfit.Cape) Leg(phi, body);

            // Torso and clothing.
            float sw = H * 0.1f * look.Build, hw = H * 0.085f * look.Build;
            switch (look.Outfit)
            {
                case Outfit.Coat:
                    p.Polygon(new[] { new Vec2(shoulderX - sw, shoulderY), new Vec2(shoulderX + sw, shoulderY), new Vec2(hipX + hw * 1.35f + lean * 0.3f, H * 0.27f + bob), new Vec2(hipX - hw * 1.45f, H * 0.27f + bob) }, body);
                    break;
                case Outfit.Dress:
                    p.Polygon(new[] { new Vec2(shoulderX - sw * 0.85f, shoulderY), new Vec2(shoulderX + sw * 0.85f, shoulderY), new Vec2(hipX + hw * 0.9f, hipY), new Vec2(hipX + hw * 1.9f + (walking ? MathUtil.Sin(phi) * H * 0.02f : 0f), H * 0.2f + bob), new Vec2(hipX - hw * 1.9f, H * 0.2f + bob), new Vec2(hipX - hw * 0.9f, hipY) }, body);
                    break;
                case Outfit.Cape:
                    p.Polygon(new[] { new Vec2(shoulderX - sw * 1.1f, shoulderY + H * 0.01f), new Vec2(shoulderX + sw, shoulderY + H * 0.01f), new Vec2(hipX + hw * 1.8f, H * 0.34f + bob), new Vec2(hipX - hw * 2.1f - (walking ? H * 0.02f : 0f), H * 0.32f + bob) }, body);
                    break;
                default:
                    p.Polygon(new[] { new Vec2(shoulderX - sw, shoulderY), new Vec2(shoulderX + sw, shoulderY), new Vec2(hipX + hw, hipY - H * 0.04f), new Vec2(hipX - hw, hipY - H * 0.04f) }, body);
                    break;
            }
            // Under a dress or cape the near leg shows only below the hem.
            if (look.Outfit == Outfit.Dress || look.Outfit == Outfit.Cape) Leg(phi, body);
            if (look.Accent.a > 0f)
            {
                // Scarf: a band at the collar and a tail that trails behind as they walk.
                float tail = walking ? H * (0.05f + 0.015f * MathUtil.Sin(phi * 2f)) : H * 0.012f;
                p.Line(shoulderX - sw * 0.85f, shoulderY + H * 0.005f, shoulderX + sw * 0.85f, shoulderY + H * 0.005f, H * 0.035f, look.Accent);
                p.Line(shoulderX - sw * 0.6f, shoulderY, shoulderX - sw * 0.7f - tail, shoulderY - H * 0.1f, H * 0.03f, look.Accent.Scaled(0.85f));
            }
            Arm(phi, Rgba.Lerp(body, Palette.PaleInk, 0.07f), carries);

            // Head, turned a little on the glance frame, and the hat.
            float headR = H * 0.072f, headX = shoulderX + lean * 0.3f + (idle == 3 ? H * 0.01f : 0f), headY = shoulderY + H * 0.1f;
            p.Line(shoulderX, shoulderY, headX, headY - headR * 0.6f, H * 0.04f, body);
            p.Circle(headX, headY, headR, body);
            switch (look.Hat)
            {
                case Hat.Cap: p.RoundedRect(headX - headR, headY + headR * 0.3f, headX + headR * 0.9f, headY + headR * 1.05f, 2f, body); p.Line(headX + headR * 0.6f, headY + headR * 0.4f, headX + headR * 1.6f, headY + headR * 0.3f, 1.6f, body); break;
                case Hat.Bowler: p.Circle(headX, headY + headR * 0.75f, headR * 0.85f, body); p.Line(headX - headR * 1.3f, headY + headR * 0.4f, headX + headR * 1.3f, headY + headR * 0.4f, 1.8f, body); break;
                case Hat.Brim:
                    p.Rect(headX - headR * 0.75f, headY + headR * 0.5f, headX + headR * 0.75f, headY + headR * 1.6f, body);
                    p.Line(headX - headR * 1.5f, headY + headR * 0.5f, headX + headR * 1.5f, headY + headR * 0.5f, 2f, body);
                    if (look.Accent.a > 0f) p.Rect(headX - headR * 0.75f, headY + headR * 0.6f, headX + headR * 0.75f, headY + headR * 0.85f, look.Accent.Scaled(0.8f));
                    break;
                case Hat.Cloche: p.Circle(headX, headY + headR * 0.35f, headR * 1.15f, body); break;
                case Hat.Beret: p.RoundedRect(headX - headR * 1.2f, headY + headR * 0.55f, headX + headR * 0.9f, headY + headR * 1.1f, 3f, body); break;
            }

            // Moonlit rim along the back of the head and shoulders.
            p.Line(shoulderX - sw, shoulderY - H * 0.02f, shoulderX - sw * 0.9f, shoulderY - H * 0.16f, 1.3f, rim);
            p.Arc(headX, headY, headR * 0.82f, Math.Max(1f, headR * 0.28f), MathUtil.Pi * 0.6f, MathUtil.Pi * 1.25f, rim.WithAlpha(0.55f));
        }
    }
}
