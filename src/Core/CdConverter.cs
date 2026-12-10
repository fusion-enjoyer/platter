using System;
using System.IO;
using System.Text;

namespace Platter.Core
{
    /// <summary>
    /// Turns any decoded audio into what a CD needs: 44.1 kHz, 16-bit, stereo, written as a plain 44-byte-header WAV.
    /// Resamples with a windowed-sinc filter, folds mono and surround to stereo, and adds TPDF dither when the
    /// audio is reduced to 16 bits. 16-bit audio that is already 44.1 kHz passes through bit for bit.
    /// </summary>
    public sealed class CdConverter : IPcmSink, IDisposable
    {
        public const int CdRate = 44100;
        const int ZeroCrossings = 24;
        const int TableResolution = 512;
        const double KaiserBeta = 9.0;

        readonly FileStream output;
        readonly byte[] block = new byte[64 * 1024];
        int blockUsed;
        long framesWritten;

        int inRate, inChannels;
        bool dither, began;
        uint noise = 2463534242;

        // resampler state
        bool resample;
        double cutoff;
        int halfWidth;          // filter half-width in input frames
        float[] table;          // kernel from 0 to halfWidth input frames, TableResolution steps per frame
        float[] bufL = new float[0], bufR = new float[0];
        int bufCount;
        long bufStart;          // absolute input frame of bufL[0]
        long inFrames;          // input frames received
        long outIndex;          // next output frame

        public CdConverter(string destination)
        {
            output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
            output.Write(new byte[44], 0, 44); // header is filled in by Finish
        }

        /// <summary>Frames written at 44.1 kHz.</summary>
        public long FramesWritten
        {
            get { return framesWritten; }
        }

        public void Begin(int sampleRate, int channels, bool exact16)
        {
            if (sampleRate < 1000 || channels < 1) throw new ArgumentException("Unsupported audio format.");
            inRate = sampleRate;
            inChannels = channels;
            resample = sampleRate != CdRate;
            dither = resample || !exact16;
            began = true;
            if (resample) BuildFilter();
        }

        public void Write(float[] samples, int frames)
        {
            if (!began) throw new InvalidOperationException("Begin was not called.");
            for (int f = 0; f < frames; f++)
            {
                float l, r;
                Fold(samples, f * inChannels, out l, out r);
                if (resample) Push(l, r);
                else { Emit(l); Emit(r); framesWritten++; }
            }
            if (resample) Produce(false);
        }

        /// <summary>Flushes the filter and writes the WAV header. Returns the frames written.</summary>
        public long Finish()
        {
            if (resample) Produce(true);
            FlushBlock();
            long bytes = framesWritten * 4;
            output.Position = 0;
            BinaryWriter w = new BinaryWriter(output);
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write((int)(36 + bytes));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)2);
            w.Write(CdRate);
            w.Write(CdRate * 4);
            w.Write((short)4);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write((int)bytes);
            w.Flush();
            return framesWritten;
        }

        public void Dispose()
        {
            output.Dispose();
        }

        // Mono is copied to both sides; more channels (WAVE order FL FR FC LFE BL BR ...) are folded down, LFE left out.
        void Fold(float[] s, int at, out float l, out float r)
        {
            switch (inChannels)
            {
                case 1: l = r = s[at]; return;
                case 2: l = s[at]; r = s[at + 1]; return;
                default:
                    const float c = 0.7071f;
                    float fl = s[at], fr = s[at + 1], fc = s[at + 2];
                    float bl = inChannels > 4 ? s[at + 4] : 0, br = inChannels > 5 ? s[at + 5] : 0;
                    float norm = 1f / (1f + c + (inChannels > 4 ? c : 0));
                    l = (fl + c * fc + c * bl) * norm;
                    r = (fr + c * fc + c * br) * norm;
                    return;
            }
        }

        void Emit(float sample)
        {
            double v = sample * 32768.0;
            if (dither) v += Random() - Random(); // triangular noise, plus/minus one step
            long q = (long)Math.Round(v);
            if (q > 32767) q = 32767;
            else if (q < -32768) q = -32768;
            block[blockUsed++] = (byte)q;
            block[blockUsed++] = (byte)(q >> 8);
            if (blockUsed == block.Length) FlushBlock();
        }

        double Random()
        {
            noise ^= noise << 13;
            noise ^= noise >> 17;
            noise ^= noise << 5;
            return noise / 4294967296.0;
        }

        void FlushBlock()
        {
            output.Write(block, 0, blockUsed);
            blockUsed = 0;
        }

        // ---------- resampling ----------

        void BuildFilter()
        {
            cutoff = Math.Min(1.0, (double)CdRate / inRate) * 0.97;
            halfWidth = (int)Math.Ceiling(ZeroCrossings / cutoff);
            table = new float[halfWidth * TableResolution + 2];
            double i0Beta = BesselI0(KaiserBeta);
            for (int i = 0; i < table.Length; i++)
            {
                double x = (double)i / TableResolution;          // distance in input frames
                double ratio = x / halfWidth;
                if (ratio > 1) { table[i] = 0; continue; }
                double window = BesselI0(KaiserBeta * Math.Sqrt(1 - ratio * ratio)) / i0Beta;
                double arg = Math.PI * cutoff * x;
                double sinc = x == 0 ? 1 : Math.Sin(arg) / arg;
                table[i] = (float)(cutoff * sinc * window);
            }
        }

        static double BesselI0(double x)
        {
            double sum = 1, term = 1, half = x / 2;
            for (int k = 1; k < 50; k++)
            {
                term *= (half / k) * (half / k);
                sum += term;
                if (term < 1e-12 * sum) break;
            }
            return sum;
        }

        void Push(float l, float r)
        {
            if (bufCount == bufL.Length)
            {
                int size = Math.Max(4096, bufL.Length * 2);
                Array.Resize(ref bufL, size);
                Array.Resize(ref bufR, size);
            }
            bufL[bufCount] = l;
            bufR[bufCount] = r;
            bufCount++;
            inFrames++;
        }

        void Produce(bool final)
        {
            long total = final ? (inFrames * CdRate + inRate - 1) / inRate : long.MaxValue;
            while (outIndex < total)
            {
                long num = outIndex * inRate;
                long whole = num / CdRate;
                double frac = (double)(num % CdRate) / CdRate;
                if (!final && whole + halfWidth >= inFrames) break; // need more input

                double sl = 0, sr = 0;
                long first = whole - halfWidth + 1, last = whole + halfWidth;
                for (long k = first; k <= last; k++)
                {
                    if (k < 0 || k >= inFrames) continue;
                    double distance = Math.Abs(whole + frac - k) * TableResolution;
                    int i = (int)distance;
                    if (i + 1 >= table.Length) continue;
                    double t = distance - i;
                    double h = table[i] + (table[i + 1] - table[i]) * t;
                    int at = (int)(k - bufStart);
                    sl += bufL[at] * h;
                    sr += bufR[at] * h;
                }
                Emit((float)sl);
                Emit((float)sr);
                framesWritten++;
                outIndex++;
            }

            // drop input the filter no longer needs
            long keepFrom = (outIndex * inRate) / CdRate - halfWidth - 1;
            int drop = (int)Math.Max(0, Math.Min(bufCount, keepFrom - bufStart));
            if (drop > 0)
            {
                Array.Copy(bufL, drop, bufL, 0, bufCount - drop);
                Array.Copy(bufR, drop, bufR, 0, bufCount - drop);
                bufCount -= drop;
                bufStart += drop;
            }
        }
    }
}
