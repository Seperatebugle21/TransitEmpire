using System;
using System.Threading.Tasks;

namespace TransitEmpire.Procedural
{
    public enum BlendMode { Normal, Add, Multiply, Replace }

    /// <summary>
    /// CPU raster image. Row 0 is the BOTTOM row (y up), matching both Unity textures and the
    /// simulation's world coordinates, so no flipping is needed when uploading.
    /// </summary>
    public sealed class Image
    {
        public readonly int Width;
        public readonly int Height;
        public readonly Rgba[] Pixels;

        public Image(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new Rgba[width * height];
        }

        public Image(int width, int height, Rgba fill) : this(width, height) => Fill(fill);

        public void Fill(Rgba c)
        {
            for (int i = 0; i < Pixels.Length; i++) Pixels[i] = c;
        }

        public Rgba Get(int x, int y) => Pixels[y * Width + x];

        public Rgba GetClamped(int x, int y)
        {
            x = x < 0 ? 0 : (x >= Width ? Width - 1 : x);
            y = y < 0 ? 0 : (y >= Height ? Height - 1 : y);
            return Pixels[y * Width + x];
        }

        /// <summary>Bilinear sample with normalised coordinates (0..1).</summary>
        public Rgba Sample(float u, float v)
        {
            float fx = u * Width - 0.5f, fy = v * Height - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = fx - x0, ty = fy - y0;
            Rgba a = GetClamped(x0, y0), b = GetClamped(x0 + 1, y0), c = GetClamped(x0, y0 + 1), d = GetClamped(x0 + 1, y0 + 1);
            return Rgba.Lerp(Rgba.Lerp(a, b, tx), Rgba.Lerp(c, d, tx), ty);
        }

        public void Set(int x, int y, Rgba c)
        {
            if ((uint)x < (uint)Width && (uint)y < (uint)Height) Pixels[y * Width + x] = c;
        }

        /// <summary>Blends a colour into a pixel with the given coverage (0..1).</summary>
        public void Blend(int x, int y, Rgba c, float coverage, BlendMode mode = BlendMode.Normal)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height || coverage <= 0f) return;
            int i = y * Width + x;
            Rgba src = c;
            src.a *= coverage > 1f ? 1f : coverage;
            switch (mode)
            {
                case BlendMode.Add: Pixels[i] = Rgba.Add(Pixels[i], src); break;
                case BlendMode.Multiply: Pixels[i] = Rgba.Multiply(Pixels[i], src); break;
                case BlendMode.Replace: Pixels[i] = Rgba.Lerp(Pixels[i], c, coverage > 1f ? 1f : coverage); break;
                default: Pixels[i] = Rgba.Over(Pixels[i], src); break;
            }
        }

        /// <summary>Draws another image on top at an offset.</summary>
        public void Draw(Image src, int ox, int oy, BlendMode mode = BlendMode.Normal, float opacity = 1f)
        {
            for (int y = 0; y < src.Height; y++)
            {
                int ty = y + oy;
                if ((uint)ty >= (uint)Height) continue;
                for (int x = 0; x < src.Width; x++)
                {
                    int tx = x + ox;
                    if ((uint)tx >= (uint)Width) continue;
                    Rgba c = src.Pixels[y * src.Width + x];
                    if (c.a > 0f) Blend(tx, ty, c, opacity, mode);
                }
            }
        }

        /// <summary>Encodes as tightly packed RGBA32 bytes, bottom row first (Unity's layout).</summary>
        /// <summary>Opaque images (terrain) as RGB24: three quarters of the memory of RGBA32.</summary>
        public byte[] ToRgb24()
        {
            var bytes = new byte[Width * Height * 3];
            Parallel.For(0, Height, y =>
            {
                int row = y * Width;
                for (int x = 0; x < Width; x++)
                {
                    Rgba c = Pixels[row + x];
                    int o = (row + x) * 3;
                    bytes[o] = Rgba.ToByte(c.r);
                    bytes[o + 1] = Rgba.ToByte(c.g);
                    bytes[o + 2] = Rgba.ToByte(c.b);
                }
            });
            return bytes;
        }

        public byte[] ToRgba32()
        {
            var bytes = new byte[Width * Height * 4];
            Parallel.For(0, Height, y =>
            {
                int row = y * Width;
                for (int x = 0; x < Width; x++)
                {
                    Rgba c = Pixels[row + x];
                    int o = (row + x) * 4;
                    bytes[o] = Rgba.ToByte(c.r);
                    bytes[o + 1] = Rgba.ToByte(c.g);
                    bytes[o + 2] = Rgba.ToByte(c.b);
                    bytes[o + 3] = Rgba.ToByte(c.a);
                }
            });
            return bytes;
        }

        /// <summary>Converts to premultiplied-free colour with alpha forced to 1 where opaque content is expected.</summary>
        public Image Clone()
        {
            var copy = new Image(Width, Height);
            Array.Copy(Pixels, copy.Pixels, Pixels.Length);
            return copy;
        }
    }
}
