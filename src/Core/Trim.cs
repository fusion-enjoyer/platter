using System;
using System.IO;
using System.Text;

namespace Platter.Core
{
    /// <summary>
    /// The level of a track over time, in 10 ms blocks of a 44.1 kHz CD WAV: enough to draw a waveform and to find
    /// silence at the start and end.
    /// </summary>
    public class Waveform
    {
        public const int BlockFrames = 441; // 10 ms at 44.1 kHz
        /// <summary>Loudest sample in each block, 0 to 1. Used to find silence.</summary>
        public float[] Peaks = new float[0];
        /// <summary>Average loudness (RMS) of each block, 0 to 1. Drawn inside the peaks so loud masters still show their shape.</summary>
        public float[] Rms = new float[0];
        /// <summary>Exact length in CD samples.</summary>
        public long Frames;

        /// <summary>Reads a plain 44-byte-header CD WAV (as written by <see cref="CdConverter"/>).</summary>
        public static Waveform FromCdWav(string path)
        {
            Waveform w = new Waveform();
            using (FileStream input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                long frames = Math.Max(0, (input.Length - 44) / 4);
                w.Frames = frames;
                w.Peaks = new float[(frames + BlockFrames - 1) / BlockFrames];
                w.Rms = new float[w.Peaks.Length];
                input.Position = 44;
                byte[] block = new byte[BlockFrames * 4];
                for (int b = 0; b < w.Peaks.Length; b++)
                {
                    int got = 0, want = (int)Math.Min(block.Length, (frames - (long)b * BlockFrames) * 4);
                    while (got < want)
                    {
                        int n = input.Read(block, got, want - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    int peak = 0, count = 0;
                    double squares = 0;
                    for (int i = 0; i + 1 < got; i += 2)
                    {
                        int s = (short)(block[i] | (block[i + 1] << 8));
                        int v = Math.Abs(s);
                        if (v > peak) peak = v;
                        squares += (double)s * s;
                        count++;
                    }
                    w.Peaks[b] = peak / 32768f;
                    w.Rms[b] = count > 0 ? (float)(Math.Sqrt(squares / count) / 32768.0) : 0f;
                }
            }
            return w;
        }
    }

    /// <summary>Cutting the start and end of a track, finding silence, and fading out.</summary>
    public static class Trim
    {
        /// <summary>Below this level (about -48 dB) a block counts as silence.</summary>
        public const float SilenceLevel = 0.004f;
        public const int FadeSeconds = 2;
        /// <summary>Kept before the first sound and after the last, so nothing audible is clipped.</summary>
        public const int LeadMargin = 2205;   // 0.05 s
        public const int TailMargin = 22050;  // 0.5 s

        /// <summary>How much silence there is at the start and at the end, in CD samples (0 when there is none).</summary>
        public static void FindSilence(Waveform w, out long start, out long end)
        {
            start = 0;
            end = 0;
            int first = -1, last = -1;
            for (int i = 0; i < w.Peaks.Length; i++) if (w.Peaks[i] >= SilenceLevel) { first = i; break; }
            for (int i = w.Peaks.Length - 1; i >= 0; i--) if (w.Peaks[i] >= SilenceLevel) { last = i; break; }
            if (first < 0) return; // nothing but silence: leave the track alone
            start = Math.Max(0, (long)first * Waveform.BlockFrames - LeadMargin);
            long soundEnd = Math.Min(w.Frames, ((long)last + 1) * Waveform.BlockFrames + TailMargin);
            end = Math.Max(0, w.Frames - soundEnd);
        }

        /// <summary>
        /// Rewrites a plain CD WAV in place, keeping everything but <paramref name="start"/> samples at the start and
        /// <paramref name="end"/> at the end, and fading the last seconds out when asked.
        /// </summary>
        public static void Apply(string wav, long start, long end, bool fadeOut)
        {
            string temp = wav + ".trim";
            using (FileStream input = new FileStream(wav, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                long frames = Math.Max(0, (input.Length - 44) / 4);
                start = Math.Max(0, Math.Min(frames, start));
                long keep = Math.Max(0, frames - start - Math.Max(0, end));
                if (keep == 0) throw new InvalidOperationException("Trimming would leave nothing of the track.");
                long fadeFrom = fadeOut ? Math.Max(0, keep - FadeSeconds * 44100L) : long.MaxValue;
                long fadeLength = keep - fadeFrom;

                using (FileStream output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                {
                    WriteHeader(output, keep);
                    input.Position = 44 + start * 4;
                    byte[] buffer = new byte[64 * 1024];
                    long done = 0;
                    while (done < keep)
                    {
                        int want = (int)Math.Min(buffer.Length / 4, keep - done) * 4;
                        int got = 0;
                        while (got < want)
                        {
                            int n = input.Read(buffer, got, want - got);
                            if (n <= 0) throw new IOException("Unexpected end of " + wav);
                            got += n;
                        }
                        if (done + got / 4 > fadeFrom)
                        {
                            for (int f = 0; f < got / 4; f++)
                            {
                                long at = done + f;
                                if (at < fadeFrom) continue;
                                double gain = 1.0 - (double)(at - fadeFrom + 1) / fadeLength;
                                for (int c = 0; c < 2; c++)
                                {
                                    int i = f * 4 + c * 2;
                                    short v = (short)(buffer[i] | (buffer[i + 1] << 8));
                                    short faded = (short)Math.Round(v * Math.Max(0, gain));
                                    buffer[i] = (byte)faded;
                                    buffer[i + 1] = (byte)(faded >> 8);
                                }
                            }
                        }
                        output.Write(buffer, 0, got);
                        done += got / 4;
                    }
                }
            }
            File.Delete(wav);
            File.Move(temp, wav);
        }

        static void WriteHeader(Stream s, long frames)
        {
            long bytes = frames * 4;
            BinaryWriter w = new BinaryWriter(s);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write((int)(36 + bytes));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)2);
            w.Write(44100);
            w.Write(44100 * 4);
            w.Write((short)4);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write((int)bytes);
            w.Flush();
        }

        /// <summary>"4:21.4" style time for CD samples.</summary>
        public static string Format(long samples)
        {
            long tenths = (long)Math.Round(samples / 4410.0);
            return (tenths / 600) + ":" + (tenths / 10 % 60).ToString("00") + "." + (tenths % 10);
        }

        /// <summary>Reads "m:ss.t", "m:ss" or plain seconds into CD samples; false if it isn't a time.</summary>
        public static bool TryParse(string text, out long samples)
        {
            samples = 0;
            if (string.IsNullOrEmpty(text)) return false;
            text = text.Trim().Replace(',', '.');
            double seconds;
            int colon = text.IndexOf(':');
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            if (colon >= 0)
            {
                int minutes;
                double rest;
                if (!int.TryParse(text.Substring(0, colon), out minutes) || minutes < 0) return false;
                if (!double.TryParse(text.Substring(colon + 1), System.Globalization.NumberStyles.Float, inv, out rest) || rest < 0 || rest >= 60) return false;
                seconds = minutes * 60 + rest;
            }
            else if (!double.TryParse(text, System.Globalization.NumberStyles.Float, inv, out seconds) || seconds < 0) return false;
            samples = (long)Math.Round(seconds * 44100);
            return true;
        }
    }
}
