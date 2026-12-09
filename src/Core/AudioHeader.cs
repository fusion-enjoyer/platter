using System;
using System.IO;

namespace Platter.Core
{
    /// <summary>Reads format and length straight from FLAC and WAV headers, without decoding.</summary>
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
                        return ReadFlac(stream, track);
                    if (magic[0] == 'R' && magic[1] == 'I' && magic[2] == 'F' && magic[3] == 'F')
                        return ReadWav(stream, track);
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

        // WAV: walk the chunks to find "fmt " and "data".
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
                    if (tag != 1 && tag != 0xFFFE) return false; // PCM only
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

            if (!haveFormat || dataBytes < 0 || track.Channels == 0 || track.BitsPerSample == 0) return false;
            track.Samples = dataBytes / (track.Channels * (track.BitsPerSample / 8));
            return track.SampleRate > 0 && track.Samples > 0;
        }
    }
}
