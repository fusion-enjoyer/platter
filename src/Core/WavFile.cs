using System;
using System.IO;
using System.Text;

namespace Platter.Core
{
    public static class WavFile
    {
        /// <summary>
        /// Writes a plain 44-byte-header WAV (44.1 kHz, 16-bit, stereo) holding exactly the given number of samples
        /// taken from <paramref name="dataOffset"/> of the source. Used so cdrecord never meets odd chunks or headers.
        /// </summary>
        public static void WriteCanonical(string source, long dataOffset, long samples, string destination)
        {
            long bytes = samples * 4;
            using (FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write))
            {
                BinaryWriter w = new BinaryWriter(output);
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

                input.Position = dataOffset;
                byte[] buffer = new byte[64 * 1024];
                long left = bytes;
                while (left > 0)
                {
                    int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                    if (read <= 0) throw new IOException("Unexpected end of file: " + source);
                    output.Write(buffer, 0, read);
                    left -= read;
                }
                w.Flush();
            }
        }
    }
}
