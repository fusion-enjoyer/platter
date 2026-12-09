using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Platter.Core
{
    /// <summary>Reads Vorbis comments (title, artist, ...) from a FLAC file without any external tool.</summary>
    public static class FlacTags
    {
        /// <summary>Returns tags with upper-case keys; an empty dictionary when there are none or the file isn't FLAC.</summary>
        public static Dictionary<string, string> Read(string path)
        {
            Dictionary<string, string> tags = new Dictionary<string, string>();
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] magic = new byte[4];
                    if (stream.Read(magic, 0, 4) != 4 || magic[0] != 'f' || magic[1] != 'L' || magic[2] != 'a' || magic[3] != 'C')
                        return tags;

                    while (true)
                    {
                        byte[] header = new byte[4];
                        if (stream.Read(header, 0, 4) != 4) break;
                        bool last = (header[0] & 0x80) != 0;
                        int type = header[0] & 0x7F;
                        int length = (header[1] << 16) | (header[2] << 8) | header[3];

                        if (type == 4 && length <= 4 * 1024 * 1024)
                        {
                            byte[] block = new byte[length];
                            if (stream.Read(block, 0, length) != length) break;
                            Parse(block, tags);
                            break;
                        }
                        stream.Position += length;
                        if (last) break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return tags;
        }

        static void Parse(byte[] block, Dictionary<string, string> tags)
        {
            int pos = 0;
            uint vendor = ReadUInt32(block, ref pos);
            pos += (int)Math.Min(vendor, (uint)(block.Length - pos));
            uint count = ReadUInt32(block, ref pos);
            for (uint i = 0; i < count && pos + 4 <= block.Length; i++)
            {
                uint len = ReadUInt32(block, ref pos);
                if (len > block.Length - pos) break;
                string entry = Encoding.UTF8.GetString(block, pos, (int)len);
                pos += (int)len;
                int eq = entry.IndexOf('=');
                if (eq <= 0) continue;
                string key = entry.Substring(0, eq).ToUpperInvariant();
                if (!tags.ContainsKey(key)) tags[key] = entry.Substring(eq + 1).Trim();
            }
        }

        static uint ReadUInt32(byte[] b, ref int pos)
        {
            if (pos + 4 > b.Length) { pos = b.Length; return 0; }
            uint v = (uint)(b[pos] | (b[pos + 1] << 8) | (b[pos + 2] << 16) | (b[pos + 3] << 24));
            pos += 4;
            return v;
        }
    }
}
