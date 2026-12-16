using System;
using System.Threading.Tasks;

namespace TransitEmpire.Procedural
{
    /// <summary>Separable box blur (three passes approximate a Gaussian). Used for glows and soft shadows.</summary>
    public static class Blur
    {
        public static void Gaussian(Image img, float radius)
        {
            int r = Math.Max(1, (int)Math.Round(radius / 1.7f));
            for (int pass = 0; pass < 3; pass++)
            {
                BoxHorizontal(img, r);
                BoxVertical(img, r);
            }
        }

        /// <summary>Blurs a single float channel in place.</summary>
        public static void Gaussian(float[] data, int width, int height, float radius)
        {
            int r = Math.Max(1, (int)Math.Round(radius / 1.7f));
            var tmp = new float[data.Length];
            for (int pass = 0; pass < 3; pass++)
            {
                Parallel.For(0, height, y =>
                {
                    int row = y * width;
                    float sum = 0f;
                    for (int k = -r; k <= r; k++) sum += data[row + Clamp(k, width)];
                    float norm = 1f / (2 * r + 1);
                    for (int x = 0; x < width; x++)
                    {
                        tmp[row + x] = sum * norm;
                        sum += data[row + Clamp(x + r + 1, width)] - data[row + Clamp(x - r, width)];
                    }
                });
                Parallel.For(0, width, x =>
                {
                    float sum = 0f;
                    for (int k = -r; k <= r; k++) sum += tmp[Clamp(k, height) * width + x];
                    float norm = 1f / (2 * r + 1);
                    for (int y = 0; y < height; y++)
                    {
                        data[y * width + x] = sum * norm;
                        sum += tmp[Clamp(y + r + 1, height) * width + x] - tmp[Clamp(y - r, height) * width + x];
                    }
                });
            }
        }

        private static int Clamp(int v, int size) => v < 0 ? 0 : (v >= size ? size - 1 : v);

        // Blurs premultiplied so transparent pixels do not bleed black into glows.
        private static void BoxHorizontal(Image img, int r)
        {
            int w = img.Width;
            var src = img.Pixels;
            Parallel.For(0, img.Height, y =>
            {
                var line = new Rgba[w];
                int row = y * w;
                float sr = 0, sg = 0, sb = 0, sa = 0;
                for (int k = -r; k <= r; k++) Acc(src[row + Clamp(k, w)], ref sr, ref sg, ref sb, ref sa, 1f);
                float norm = 1f / (2 * r + 1);
                for (int x = 0; x < w; x++)
                {
                    line[x] = Unpremultiply(sr * norm, sg * norm, sb * norm, sa * norm);
                    Acc(src[row + Clamp(x + r + 1, w)], ref sr, ref sg, ref sb, ref sa, 1f);
                    Acc(src[row + Clamp(x - r, w)], ref sr, ref sg, ref sb, ref sa, -1f);
                }
                Array.Copy(line, 0, src, row, w);
            });
        }

        private static void BoxVertical(Image img, int r)
        {
            int w = img.Width, h = img.Height;
            var src = img.Pixels;
            Parallel.For(0, w, x =>
            {
                var line = new Rgba[h];
                float sr = 0, sg = 0, sb = 0, sa = 0;
                for (int k = -r; k <= r; k++) Acc(src[Clamp(k, h) * w + x], ref sr, ref sg, ref sb, ref sa, 1f);
                float norm = 1f / (2 * r + 1);
                for (int y = 0; y < h; y++)
                {
                    line[y] = Unpremultiply(sr * norm, sg * norm, sb * norm, sa * norm);
                    Acc(src[Clamp(y + r + 1, h) * w + x], ref sr, ref sg, ref sb, ref sa, 1f);
                    Acc(src[Clamp(y - r, h) * w + x], ref sr, ref sg, ref sb, ref sa, -1f);
                }
                for (int y = 0; y < h; y++) src[y * w + x] = line[y];
            });
        }

        private static void Acc(Rgba c, ref float r, ref float g, ref float b, ref float a, float sign)
        {
            float pa = c.a * sign;
            r += c.r * pa;
            g += c.g * pa;
            b += c.b * pa;
            a += pa;
        }

        private static Rgba Unpremultiply(float r, float g, float b, float a)
        {
            if (a <= 1e-5f) return Rgba.Clear;
            float inv = 1f / a;
            return new Rgba(r * inv, g * inv, b * inv, a);
        }
    }
}
