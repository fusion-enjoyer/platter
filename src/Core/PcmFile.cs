using System;
using System.IO;

namespace Platter.Core
{
    /// <summary>Reads the samples of an uncompressed WAV or AIFF file (8, 16, 24, 32-bit integer or 32-bit float) into a sink.</summary>
    public static class PcmFile
    {
        public static void Read(TrackInfo track, IPcmSink sink)
        {
            int bytesPerSample = track.BitsPerSample / 8;
            int frameBytes = bytesPerSample * track.Channels;
            bool exact16 = track.BitsPerSample == 16 && !track.FloatSamples;
            sink.Begin(track.SampleRate, track.Channels, exact16);

            const int framesPerBlock = 8192;
            byte[] raw = new byte[framesPerBlock * frameBytes];
            float[] samples = new float[framesPerBlock * track.Channels];
            using (FileStream input = new FileStream(track.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                input.Position = track.DataOffset;
                long left = track.Samples;
                while (left > 0)
                {
                    int frames = (int)Math.Min(framesPerBlock, left);
                    int want = frames * frameBytes, got = 0;
                    while (got < want)
                    {
                        int n = input.Read(raw, got, want - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    frames = got / frameBytes;
                    if (frames == 0) break;
                    Convert(raw, frames * track.Channels, bytesPerSample, track.FloatSamples, track.BigEndian, samples);
                    sink.Write(samples, frames);
                    left -= frames;
                }
            }
        }

        static void Convert(byte[] raw, int count, int size, bool isFloat, bool bigEndian, float[] dst)
        {
            for (int i = 0; i < count; i++)
            {
                int at = i * size;
                if (isFloat)
                {
                    if (bigEndian) { byte[] b = { raw[at + 3], raw[at + 2], raw[at + 1], raw[at] }; dst[i] = BitConverter.ToSingle(b, 0); }
                    else dst[i] = BitConverter.ToSingle(raw, at);
                    continue;
                }
                int v;
                switch (size)
                {
                    case 1:
                        v = bigEndian ? (sbyte)raw[at] : raw[at] - 128; // WAV 8-bit is unsigned, AIFF 8-bit is signed
                        dst[i] = v / 128f;
                        break;
                    case 2:
                        v = bigEndian ? (short)((raw[at] << 8) | raw[at + 1]) : (short)(raw[at] | (raw[at + 1] << 8));
                        dst[i] = v / 32768f;
                        break;
                    case 3:
                        v = bigEndian ? (raw[at] << 24) | (raw[at + 1] << 16) | (raw[at + 2] << 8)
                                      : (raw[at + 2] << 24) | (raw[at + 1] << 16) | (raw[at] << 8);
                        dst[i] = (float)(v / 2147483648.0);
                        break;
                    default:
                        v = bigEndian ? (raw[at] << 24) | (raw[at + 1] << 16) | (raw[at + 2] << 8) | raw[at + 3]
                                      : BitConverter.ToInt32(raw, at);
                        dst[i] = (float)(v / 2147483648.0);
                        break;
                }
            }
        }
    }
}
