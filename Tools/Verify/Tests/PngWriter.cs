using System;
using System.IO;
using System.IO.Compression;
using TransitEmpire.Procedural;

namespace TransitEmpire.Verify
{
    /// <summary>Minimal PNG encoder (RGBA8, zlib via System.IO.Compression) for preview images.</summary>
    public static class PngWriter
    {
        public static void Save(Image img, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] rgba = img.ToRgba32();
            int w = img.Width, h = img.Height;
            var raw = new byte[(w * 4 + 1) * h];
            for (int y = 0; y < h; y++)
            {
                int srcRow = (h - 1 - y) * w * 4; // PNG is top-down, our images are bottom-up
                int dst = y * (w * 4 + 1);
                raw[dst] = 0;
                Buffer.BlockCopy(rgba, srcRow, raw, dst + 1, w * 4);
            }
            using var fs = File.Create(path);
            fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var ihdr = new byte[13];
            WriteInt(ihdr, 0, w);
            WriteInt(ihdr, 4, h);
            ihdr[8] = 8; ihdr[9] = 6;
            Chunk(fs, "IHDR", ihdr);
            using (var ms = new MemoryStream())
            {
                using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
                Chunk(fs, "IDAT", ms.ToArray());
            }
            Chunk(fs, "IEND", Array.Empty<byte>());
        }

        private static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4];
            WriteInt(len, 0, data.Length);
            s.Write(len);
            var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            s.Write(typeBytes);
            s.Write(data);
            uint crc = Crc(typeBytes, 0xFFFFFFFF);
            crc = Crc(data, crc) ^ 0xFFFFFFFF;
            var c = new byte[4];
            WriteInt(c, 0, (int)crc);
            s.Write(c);
        }

        private static void WriteInt(byte[] b, int o, int v)
        {
            b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
        }

        private static uint[] _table;

        private static uint Crc(byte[] data, uint crc)
        {
            if (_table == null)
            {
                _table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    _table[n] = c;
                }
            }
            foreach (byte b in data) crc = _table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }
    }
}
