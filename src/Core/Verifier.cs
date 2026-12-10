using System;
using System.Collections.Generic;
using System.IO;

namespace Platter.Core
{
    /// <summary>Reads <paramref name="count"/> raw audio sectors (2352 bytes each) starting at <paramref name="lba"/>.</summary>
    public delegate bool SectorReader(int lba, int count, byte[] buffer);

    public class VerifyTrack
    {
        public int Track;
        public int Sectors;
        public int Unreadable;
        public int Different;
    }

    public class VerifyResult
    {
        public List<VerifyTrack> Tracks = new List<VerifyTrack>();
        /// <summary>The drive's read offset in samples, if it could be measured.</summary>
        public int ReadOffset;
        public bool OffsetFound;
        public long Unreadable;
        public long Different;

        public bool Ok
        {
            get { return Tracks.Count > 0 && Unreadable == 0 && Different == 0; }
        }
    }

    /// <summary>
    /// Compares a burned disc with the WAV files it was made from. The drive is reached only through a
    /// <see cref="SectorReader"/>, so this works for any platform and can be tested without a drive.
    /// </summary>
    public static class Verifier
    {
        public const int SectorBytes = 2352;
        const int Chunk = 25;
        const int MaxOffsetSamples = 3000;

        /// <param name="read">Raw sector reader for the disc.</param>
        /// <param name="trackStarts">Start sector of every track, from the disc's table of contents.</param>
        /// <param name="wavFiles">The plain 44-byte-header WAVs that were burned, in track order.</param>
        /// <param name="progress">Called with (track, tracks, fraction of the whole disc).</param>
        public static VerifyResult Verify(SectorReader read, int[] trackStarts, string[] wavFiles, Action<int, int, double> progress)
        {
            VerifyResult result = new VerifyResult();
            using (Reference reference = new Reference(trackStarts, wavFiles))
            {
                int offset;
                result.OffsetFound = FindOffset(read, reference, out offset);
                result.ReadOffset = offset;
                long offsetBytes = (long)offset * 4;

                long totalSectors = 0;
                foreach (long s in reference.Sectors) totalSectors += s;
                long doneSectors = 0;

                byte[] disc = new byte[Chunk * SectorBytes];
                byte[] expected = new byte[Chunk * SectorBytes];
                for (int t = 0; t < wavFiles.Length; t++)
                {
                    VerifyTrack track = new VerifyTrack();
                    track.Track = t + 1;
                    track.Sectors = (int)reference.Sectors[t];
                    for (int done = 0; done < track.Sectors; done += Chunk)
                    {
                        int count = Math.Min(Chunk, track.Sectors - done);
                        int lba = trackStarts[t] + done;
                        if (!read(lba, count, disc))
                        {
                            track.Unreadable += count;
                        }
                        else
                        {
                            long start = (long)lba * SectorBytes + offsetBytes;
                            reference.Read(start, expected, count * SectorBytes);
                            for (int s = 0; s < count; s++)
                            {
                                for (int k = 0; k < SectorBytes; k++)
                                {
                                    long pos = start + s * SectorBytes + k;
                                    if (pos < 0 || pos >= reference.End) continue; // outside the audio because of the read offset
                                    if (disc[s * SectorBytes + k] != expected[s * SectorBytes + k]) { track.Different++; break; }
                                }
                            }
                        }
                        doneSectors += count;
                        if (progress != null) progress(t + 1, wavFiles.Length, (double)doneSectors / totalSectors);
                    }
                    result.Unreadable += track.Unreadable;
                    result.Different += track.Different;
                    result.Tracks.Add(track);
                }
            }
            return result;
        }

        // Drives deliver audio shifted by a fixed number of samples. Find it by matching a stretch of real
        // (non-silent) audio from the disc against the files.
        static bool FindOffset(SectorReader read, Reference reference, out int offset)
        {
            offset = 0;
            byte[] disc = new byte[Chunk * SectorBytes];
            byte[] window = new byte[Chunk * SectorBytes + 2 * MaxOffsetSamples * 4];
            const int compare = 4000;

            for (int t = 0; t < reference.Sectors.Length; t++)
            {
                long sectors = reference.Sectors[t];
                for (int probe = 1; probe <= 3; probe++)
                {
                    int lba = (int)(reference.Starts[t] + sectors * probe / 4);
                    if (sectors < Chunk * 2 || !read(lba, Chunk, disc)) continue;
                    if (IsSilent(disc, compare)) continue;

                    long windowStart = (long)lba * SectorBytes - MaxOffsetSamples * 4;
                    reference.Read(windowStart, window, window.Length);
                    // Search outward from 0 (0, +1, -1, +2, ...): real drives have small offsets, and repetitive
                    // audio can also match at a far-away shift, so the nearest match is the right one.
                    for (int step = 0; step <= 2 * MaxOffsetSamples; step++)
                    {
                        int candidate = (step % 2 == 1) ? (step + 1) / 2 : -(step / 2);
                        int at = (candidate + MaxOffsetSamples) * 4, k = 0;
                        while (k < compare && window[at + k] == disc[k]) k++;
                        if (k == compare)
                        {
                            offset = candidate;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        static bool IsSilent(byte[] data, int length)
        {
            int nonZero = 0;
            for (int i = 0; i < length; i++) if (data[i] != 0) nonZero++;
            return nonZero < length / 4;
        }

        /// <summary>The audio the disc should hold: each WAV at its track start, padded to whole sectors, silence elsewhere.</summary>
        sealed class Reference : IDisposable
        {
            public readonly long[] Starts;
            public readonly long[] Sectors;
            public readonly long End;
            readonly long[] dataBytes;
            readonly FileStream[] files;

            public Reference(int[] trackStarts, string[] wavFiles)
            {
                Starts = new long[wavFiles.Length];
                Sectors = new long[wavFiles.Length];
                dataBytes = new long[wavFiles.Length];
                files = new FileStream[wavFiles.Length];
                for (int i = 0; i < wavFiles.Length; i++)
                {
                    files[i] = new FileStream(wavFiles[i], FileMode.Open, FileAccess.Read, FileShare.Read);
                    dataBytes[i] = Math.Max(0, files[i].Length - 44);
                    Starts[i] = trackStarts[i];
                    Sectors[i] = (dataBytes[i] + SectorBytes - 1) / SectorBytes;
                }
                int last = wavFiles.Length - 1;
                End = last >= 0 ? (Starts[last] + Sectors[last]) * SectorBytes : 0;
            }

            /// <summary>Fills <paramref name="buffer"/> with the expected bytes from absolute disc byte position <paramref name="position"/>.</summary>
            public void Read(long position, byte[] buffer, int length)
            {
                Array.Clear(buffer, 0, length);
                for (int i = 0; i < files.Length; i++)
                {
                    long trackStart = Starts[i] * SectorBytes;
                    long from = Math.Max(position, trackStart);
                    long to = Math.Min(position + length, trackStart + dataBytes[i]);
                    if (from >= to) continue;
                    files[i].Position = 44 + (from - trackStart);
                    int at = (int)(from - position), want = (int)(to - from);
                    while (want > 0)
                    {
                        int got = files[i].Read(buffer, at, want);
                        if (got <= 0) break;
                        at += got;
                        want -= got;
                    }
                }
            }

            public void Dispose()
            {
                foreach (FileStream f in files) if (f != null) f.Dispose();
            }
        }
    }
}
