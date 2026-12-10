using System;
using System.IO;

namespace Platter.Core
{
    /// <summary>Reads format and length straight from FLAC, WAV and AIFF headers, without decoding.</summary>
    public static class AudioHeader
    {
        public static bool Read(TrackInfo track)
        {
            try
            {
                using (FileStream stream = new FileStream(track.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] magic = new byte[4];
                    if (stream.Read(magic, 0, 4) != 4) return false;
                    stream.Position = 0;

                    if (magic[0] == 'f' && magic[1] == 'L' && magic[2] == 'a' && magic[3] == 'C')
                    {
                        track.Container = "flac";
                        return ReadFlac(stream, track);
                    }
                    if (magic[0] == 'R' && magic[1] == 'I' && magic[2] == 'F' && magic[3] == 'F')
                    {
                        track.Container = "wav";
                        return ReadWav(stream, track);
                    }
                    if (magic[0] == 'F' && magic[1] == 'O' && magic[2] == 'R' && magic[3] == 'M')
                    {
                        track.Container = "aiff";
                        return ReadAiff(stream, track);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return false;
        }

        // FLAC: "fLaC", then the STREAMINFO block (34 bytes) holds rate, channels, depth and sample count.
        static bool ReadFlac(Stream stream, TrackInfo track)
        {
            byte[] b = new byte[26];
            if (stream.Read(b, 0, 26) != 26) return false;
            if ((b[4] & 0x7F) != 0) return false; // first block must be STREAMINFO

            track.SampleRate = (b[18] << 12) | (b[19] << 4) | (b[20] >> 4);
            track.Channels = ((b[20] >> 1) & 7) + 1;
            track.BitsPerSample = (((b[20] & 1) << 4) | (b[21] >> 4)) + 1;
            track.Samples = ((long)(b[21] & 0x0F) << 32) | ((long)b[22] << 24) | ((long)b[23] << 16) | ((long)b[24] << 8) | b[25];
            return track.SampleRate > 0 && track.Samples > 0;
        }

        // WAV: walk the chunks to find "fmt " and "data". Integer PCM and 32-bit float are accepted.
        static bool ReadWav(Stream stream, TrackInfo track)
        {
            BinaryReader r = new BinaryReader(stream);
            r.ReadBytes(12); // RIFF, size, WAVE
            bool haveFormat = false;
            long dataBytes = -1;

            while (stream.Position + 8 <= stream.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(r.ReadBytes(4));
                uint size = r.ReadUInt32();
                long next = stream.Position + size + (size & 1);

                if (id == "fmt " && size >= 16)
                {
                    int tag = r.ReadUInt16();
                    track.Channels = r.ReadUInt16();
                    track.SampleRate = (int)r.ReadUInt32();
                    r.ReadUInt32();
                    r.ReadUInt16();
                    track.BitsPerSample = r.ReadUInt16();
                    if (tag == 0xFFFE && size >= 40)
                    {
                        r.ReadUInt16(); // cbSize
                        r.ReadUInt16(); // valid bits
                        r.ReadUInt32(); // channel mask
                        tag = r.ReadUInt16(); // first two bytes of the sub-format GUID are the format code
                    }
                    if (tag == 3) track.FloatSamples = true;
                    else if (tag != 1 && tag != 0xFFFE) return false; // PCM and float only
                    if (track.FloatSamples && track.BitsPerSample != 32) return false;
                    haveFormat = true;
                }
                else if (id == "data")
                {
                    track.DataOffset = stream.Position;
                    dataBytes = size;
                    if (stream.Position + dataBytes > stream.Length) dataBytes = stream.Length - stream.Position;
                    break;
                }
                if (next > stream.Length) break;
                stream.Position = next;
            }

            if (!haveFormat || dataBytes < 0 || track.Channels == 0 || track.BitsPerSample == 0 || track.BitsPerSample % 8 != 0) return false;
            track.Samples = dataBytes / (track.Channels * (track.BitsPerSample / 8));
            return track.SampleRate > 0 && track.Samples > 0;
        }

        // AIFF / AIFF-C: big-endian chunks; COMM has the format, SSND the samples.
        static bool ReadAiff(Stream stream, TrackInfo track)
        {
            byte[] head = new byte[12];
            if (stream.Read(head, 0, 12) != 12) return false;
            string kind = System.Text.Encoding.ASCII.GetString(head, 8, 4);
            if (kind != "AIFF" && kind != "AIFC") return false;
            track.BigEndian = true;

            bool haveFormat = false, haveData = false;
            byte[] chunk = new byte[8];
            while (stream.Position + 8 <= stream.Length)
            {
                if (stream.Read(chunk, 0, 8) != 8) break;
                string id = System.Text.Encoding.ASCII.GetString(chunk, 0, 4);
                long size = ((long)chunk[4] << 24) | ((long)chunk[5] << 16) | ((long)chunk[6] << 8) | chunk[7];
                long start = stream.Position;

                if (id == "COMM" && size >= 18)
                {
                    byte[] c = new byte[Math.Min(size, 64)];
                    stream.Read(c, 0, c.Length);
                    track.Channels = (c[0] << 8) | c[1];
                    track.Samples = ((long)c[2] << 24) | ((long)c[3] << 16) | ((long)c[4] << 8) | c[5];
                    track.BitsPerSample = (c[6] << 8) | c[7];
                    track.SampleRate = (int)Math.Round(Extended(c, 8));
                    if (kind == "AIFC" && c.Length >= 22)
                    {
                        string compression = System.Text.Encoding.ASCII.GetString(c, 18, 4);
                        if (compression == "sowt") track.BigEndian = false;          // little-endian integer
                        else if (compression == "fl32" || compression == "FL32") track.FloatSamples = true;
                        else if (compression != "NONE") return false;                // compressed AIFF-C is not supported
                    }
                    haveFormat = true;
                }
                else if (id == "SSND" && size >= 8)
                {
                    byte[] s = new byte[8];
                    stream.Read(s, 0, 8);
                    long offset = ((long)s[0] << 24) | ((long)s[1] << 16) | ((long)s[2] << 8) | s[3];
                    track.DataOffset = start + 8 + offset;
                    haveData = true;
                }
                long next = start + size + (size & 1);
                if (next > stream.Length) break;
                stream.Position = next;
            }

            if (!haveFormat || !haveData || track.Channels == 0 || track.BitsPerSample == 0) return false;
            int bytes = (track.BitsPerSample + 7) / 8;
            track.BitsPerSample = bytes * 8;
            long available = (stream.Length - track.DataOffset) / (bytes * track.Channels);
            if (track.Samples > available) track.Samples = available;
            return track.SampleRate > 0 && track.Samples > 0;
        }

        // The 80-bit IEEE extended float AIFF uses for the sample rate.
        static double Extended(byte[] b, int at)
        {
            int exponent = ((b[at] & 0x7F) << 8) | b[at + 1];
            ulong mantissa = 0;
            for (int i = 0; i < 8; i++) mantissa = (mantissa << 8) | b[at + 2 + i];
            if (exponent == 0 && mantissa == 0) return 0;
            double value = mantissa * Math.Pow(2, exponent - 16383 - 63);
            return (b[at] & 0x80) != 0 ? -value : value;
        }
    }
}
