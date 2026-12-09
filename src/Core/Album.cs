using System;
using System.Collections.Generic;
using System.IO;

namespace Platter.Core
{
    /// <summary>One audio file and the properties that matter for an audio CD.</summary>
    public class TrackInfo
    {
        public string Path;
        public string FileName;
        public int SampleRate;
        public int Channels;
        public int BitsPerSample;
        public long Samples;
        public bool Readable;

        public bool CdFormat
        {
            get { return Readable && SampleRate == 44100 && Channels == 2 && BitsPerSample == 16; }
        }

        /// <summary>Length on disc in sectors (75 per second, 588 samples each); tracks are padded to whole sectors.</summary>
        public long Sectors
        {
            get { return (Samples + 587) / 588; }
        }
    }

    /// <summary>A folder of tracks, in disc order.</summary>
    public class Album
    {
        /// <summary>Usable sectors on an 80-minute CD-R.</summary>
        public const long CdSectors = 359844;

        public string Folder;
        public string Name;
        public List<TrackInfo> Tracks = new List<TrackInfo>();

        public long TotalSectors
        {
            get
            {
                long total = 0;
                foreach (TrackInfo t in Tracks)
                {
                    total += t.Sectors;
                }
                return total;
            }
        }

        public int Minutes
        {
            get { return (int)Math.Round(TotalSectors / 75.0 / 60.0); }
        }

        public bool FitsOnCd
        {
            get { return TotalSectors <= CdSectors; }
        }

        public List<TrackInfo> Unreadable
        {
            get { return Tracks.FindAll(delegate(TrackInfo t) { return !t.Readable; }); }
        }

        public List<TrackInfo> WrongFormat
        {
            get { return Tracks.FindAll(delegate(TrackInfo t) { return t.Readable && !t.CdFormat; }); }
        }

        public bool Ready
        {
            get { return Tracks.Count > 0 && Unreadable.Count == 0 && WrongFormat.Count == 0 && FitsOnCd; }
        }
    }

    public static class AlbumScanner
    {
        /// <summary>Reads the FLAC and WAV files directly inside the folder; subfolders are ignored.</summary>
        public static Album Scan(string folder)
        {
            Album album = new Album();
            album.Folder = folder;
            album.Name = new DirectoryInfo(folder).Name;

            List<string> files = new List<string>();
            foreach (string file in Directory.GetFiles(folder))
            {
                string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
                if (ext == ".flac" || ext == ".wav")
                {
                    files.Add(file);
                }
            }
            files.Sort(new NaturalComparer());

            foreach (string file in files)
            {
                TrackInfo track = new TrackInfo();
                track.Path = file;
                track.FileName = System.IO.Path.GetFileName(file);
                track.Readable = AudioHeader.Read(track);
                album.Tracks.Add(track);
            }
            return album;
        }
    }

    /// <summary>Orders names the way people do: "2" before "10".</summary>
    public class NaturalComparer : IComparer<string>
    {
        public int Compare(string a, string b)
        {
            string x = System.IO.Path.GetFileName(a);
            string y = System.IO.Path.GetFileName(b);
            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int si = i, sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;
                    string nx = x.Substring(si, i - si).TrimStart('0');
                    string ny = y.Substring(sj, j - sj).TrimStart('0');
                    if (nx.Length != ny.Length) return nx.Length - ny.Length;
                    int c = string.CompareOrdinal(nx, ny);
                    if (c != 0) return c;
                }
                else
                {
                    int c = char.ToLowerInvariant(x[i]).CompareTo(char.ToLowerInvariant(y[j]));
                    if (c != 0) return c;
                    i++;
                    j++;
                }
            }
            return (x.Length - i) - (y.Length - j);
        }
    }
}
