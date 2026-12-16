using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace TransitEmpire.EditorTools
{
    /// <summary>
    /// Extracts a .unitypackage (a gzipped tar of GUID folders holding "pathname", "asset" and
    /// "asset.meta") straight into the project. Unlike AssetDatabase.ImportPackage, which is
    /// queued and never runs inside a single batch-mode build, this writes the files right away;
    /// a synchronous AssetDatabase.Refresh then imports them before the build starts.
    /// </summary>
    public static class UnityPackageExtractor
    {
        private sealed class Entry
        {
            public string Path;
            public byte[] Asset;
            public byte[] Meta;
        }

        /// <summary>Returns the number of files written. Existing files are left untouched.</summary>
        public static int Extract(string packagePath, string projectRoot)
        {
            var entries = new Dictionary<string, Entry>();
            using (FileStream file = File.OpenRead(packagePath))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            {
                var header = new byte[512];
                while (ReadFully(gzip, header, 512))
                {
                    if (IsZeroBlock(header)) break;
                    string name = ReadString(header, 0, 100);
                    string prefix = ReadString(header, 345, 155);
                    if (prefix.Length > 0) name = prefix + "/" + name;
                    long size = Convert.ToInt64(ReadString(header, 124, 12).Trim().TrimEnd('\0').PadLeft(1, '0'), 8);
                    char type = (char)header[156];
                    byte[] data = new byte[size];
                    if (size > 0 && !ReadFully(gzip, data, (int)size)) break;
                    long pad = (512 - size % 512) % 512;
                    if (pad > 0) ReadFully(gzip, new byte[pad], (int)pad);
                    if (type != '0' && type != '\0') continue; // directories, links, pax headers

                    if (name.StartsWith("./", StringComparison.Ordinal)) name = name.Substring(2);
                    int slash = name.IndexOf('/');
                    if (slash <= 0) continue;
                    string guid = name.Substring(0, slash), part = name.Substring(slash + 1);
                    if (!entries.TryGetValue(guid, out Entry e)) entries[guid] = e = new Entry();
                    switch (part)
                    {
                        case "pathname": e.Path = Encoding.UTF8.GetString(data).Split('\n')[0].Trim(); break;
                        case "asset": e.Asset = data; break;
                        case "asset.meta": e.Meta = data; break;
                    }
                }
            }

            int written = 0;
            foreach (Entry e in entries.Values)
            {
                if (string.IsNullOrEmpty(e.Path) || !e.Path.StartsWith("Assets/", StringComparison.Ordinal) || e.Path.Contains("..")) continue;
                string target = System.IO.Path.Combine(projectRoot, e.Path);
                if (e.Asset == null)
                {
                    Directory.CreateDirectory(target); // folder entry
                }
                else if (!File.Exists(target))
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target));
                    File.WriteAllBytes(target, e.Asset);
                    written++;
                }
                if (e.Meta != null && !File.Exists(target + ".meta")) File.WriteAllBytes(target + ".meta", e.Meta);
            }
            return written;
        }

        private static bool ReadFully(Stream s, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = s.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        private static bool IsZeroBlock(byte[] block)
        {
            foreach (byte b in block) if (b != 0) return false;
            return true;
        }

        private static string ReadString(byte[] buffer, int offset, int length)
        {
            int end = offset;
            while (end < offset + length && buffer[end] != 0) end++;
            return Encoding.UTF8.GetString(buffer, offset, end - offset);
        }
    }
}
