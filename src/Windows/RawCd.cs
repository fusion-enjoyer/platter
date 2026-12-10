using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Platter.Windows
{
    /// <summary>Direct, read-only access to an audio CD through Windows' CD-ROM driver: TOC, raw sectors, eject.</summary>
    public sealed class RawCd : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);

        const uint GENERIC_READ = 0x80000000;
        const uint OPEN_EXISTING = 3;
        const uint IOCTL_CDROM_READ_TOC = 0x00024000;
        const uint IOCTL_CDROM_RAW_READ = 0x0002403E;
        const uint IOCTL_STORAGE_EJECT_MEDIA = 0x002D4808;

        readonly SafeFileHandle handle;

        /// <param name="letter">Drive letter such as "G:".</param>
        public RawCd(string letter)
        {
            handle = CreateFile(@"\\.\" + letter.TrimEnd('\\'), GENERIC_READ, 3, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle.IsInvalid) throw new IOException("Cannot open drive " + letter);
        }

        /// <summary>Start sector of every audio track, or null when the disc can't be read yet.</summary>
        public int[] ReadTrackStarts()
        {
            byte[] toc = new byte[804];
            int returned;
            if (!DeviceIoControl(handle, IOCTL_CDROM_READ_TOC, null, 0, toc, toc.Length, out returned, IntPtr.Zero) || returned < 4) return null;
            int first = toc[2], last = toc[3];
            List<int> starts = new List<int>();
            for (int n = 0; n <= last - first; n++)
            {
                int at = 4 + n * 8;
                if (at + 8 > returned) break;
                if ((toc[at + 1] & 0x04) != 0) continue; // data track
                int lba = ((toc[at + 5] * 60 + toc[at + 6]) * 75 + toc[at + 7]) - 150;
                starts.Add(lba);
            }
            return starts.ToArray();
        }

        /// <summary>Waits until the drive answers with a table of contents after a burn; null if it doesn't within the time limit.</summary>
        public static int[] WaitForTrackStarts(string letter, int timeoutMs)
        {
            DateTime until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                try
                {
                    using (RawCd cd = new RawCd(letter))
                    {
                        int[] starts = cd.ReadTrackStarts();
                        if (starts != null && starts.Length > 0) return starts;
                    }
                }
                catch (IOException) { }
                if (DateTime.UtcNow > until) return null;
                Thread.Sleep(2000);
            }
        }

        public bool ReadSectors(int lba, int count, byte[] buffer)
        {
            byte[] input = new byte[16];
            BitConverter.GetBytes((long)lba * 2048).CopyTo(input, 0);
            BitConverter.GetBytes(count).CopyTo(input, 8);
            BitConverter.GetBytes(2).CopyTo(input, 12); // CDDA
            int returned;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (DeviceIoControl(handle, IOCTL_CDROM_RAW_READ, input, 16, buffer, count * 2352, out returned, IntPtr.Zero) && returned == count * 2352)
                    return true;
            }
            return false;
        }

        public void Eject()
        {
            int returned;
            DeviceIoControl(handle, IOCTL_STORAGE_EJECT_MEDIA, null, 0, null, 0, out returned, IntPtr.Zero);
        }

        public void Dispose()
        {
            handle.Dispose();
        }
    }
}
