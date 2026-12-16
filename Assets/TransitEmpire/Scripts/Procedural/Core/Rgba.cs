using System;
using System.Globalization;

namespace TransitEmpire.Procedural
{
    /// <summary>Linear-ish float colour with straight (non-premultiplied) alpha, components 0..1.</summary>
    public struct Rgba
    {
        public float r, g, b, a;

        public Rgba(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }

        public static readonly Rgba Clear = new Rgba(0f, 0f, 0f, 0f);
        public static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        public static readonly Rgba Black = new Rgba(0f, 0f, 0f, 1f);

        /// <summary>Parses "#RRGGBB" or "#RRGGBBAA".</summary>
        public static Rgba Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return White;
            string h = hex.TrimStart('#');
            if (h.Length != 6 && h.Length != 8) return White;
            uint v = uint.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (h.Length == 6) v = (v << 8) | 0xFF;
            return new Rgba(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
        }

        public Rgba WithAlpha(float alpha) => new Rgba(r, g, b, alpha);
        public Rgba Scaled(float k) => new Rgba(r * k, g * k, b * k, a);

        public static Rgba Lerp(Rgba x, Rgba y, float t)
        {
            return new Rgba(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
        }

        /// <summary>Desaturates towards luminance by <paramref name="amount"/> (0..1).</summary>
        public Rgba Desaturate(float amount)
        {
            float l = r * 0.299f + g * 0.587f + b * 0.114f;
            return new Rgba(r + (l - r) * amount, g + (l - g) * amount, b + (l - b) * amount, a);
        }

        public float Luminance => r * 0.299f + g * 0.587f + b * 0.114f;

        /// <summary>Porter-Duff "source over destination" with straight alpha.</summary>
        public static Rgba Over(Rgba dst, Rgba src)
        {
            float sa = src.a;
            if (sa <= 0f) return dst;
            if (sa >= 1f) return src;
            float da = dst.a * (1f - sa);
            float outA = sa + da;
            if (outA <= 1e-6f) return Clear;
            float inv = 1f / outA;
            return new Rgba((src.r * sa + dst.r * da) * inv, (src.g * sa + dst.g * da) * inv, (src.b * sa + dst.b * da) * inv, outA);
        }

        /// <summary>Additive light: brightens the destination by src·alpha (keeps destination alpha).</summary>
        public static Rgba Add(Rgba dst, Rgba src)
        {
            float k = src.a;
            float outA = Math.Max(dst.a, Math.Min(1f, dst.a + k * 0.5f));
            return new Rgba(Math.Min(1f, dst.r + src.r * k), Math.Min(1f, dst.g + src.g * k), Math.Min(1f, dst.b + src.b * k), outA);
        }

        public static Rgba Multiply(Rgba dst, Rgba src)
        {
            float k = src.a;
            return new Rgba(dst.r * (1f - k + src.r * k), dst.g * (1f - k + src.g * k), dst.b * (1f - k + src.b * k), dst.a);
        }

        public static byte ToByte(float v) => (byte)(v <= 0f ? 0 : v >= 1f ? 255 : (int)(v * 255f + 0.5f));
    }
}
