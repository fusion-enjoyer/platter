using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Platter.Core
{
    /// <summary>One audio file and the properties that matter for an audio CD.</summary>
    public class TrackInfo
    {
        public string Path;
        public string FileName;
        /// <summary>Name of the folder the file is in.</summary>
        public string FolderName = "";
        public int SampleRate;
        public int Channels;
        public int BitsPerSample;
        public long Samples;
        public bool Readable;
        /// <summary>For WAV and AIFF files: where the audio data starts in the file.</summary>
        public long DataOffset;
        /// <summary>"flac", "wav", "aiff" or "external" (decoded by the plugged-in codec, see <see cref="Codecs"/>).</summary>
        public string Container = "";
        /// <summary>32-bit float samples (WAV or AIFF-C).</summary>
        public bool FloatSamples;
        /// <summary>Big-endian samples (AIFF).</summary>
        public bool BigEndian;
        /// <summary>From the tags, else from the file name. The user may change it.</summary>
        public string Title = "";
        /// <summary>From the tags, else from an "Artist - Title" file name; empty when unknown.</summary>
        public string Artist = "";
        /// <summary>The file's ALBUM tag, if any.</summary>
        public string AlbumTag = "";
        /// <summary>The file's ALBUMARTIST tag, if any.</summary>
        public string AlbumArtistTag = "";

        /// <summary>Already exactly what a CD holds: 44.1 kHz, 16-bit integer, stereo. Such files are copied, not converted.</summary>
        public bool CdFormat
        {
            get { return Readable && SampleRate == 44100 && Channels == 2 && BitsPerSample == 16 && !FloatSamples && Container != "external"; }
        }

        /// <summary>Platter can convert it to CD audio: any common rate, 1 to 8 channels, 8 to 32-bit samples.</summary>
        public bool Supported
        {
            get
            {
                if (!Readable || SampleRate < 8000 || SampleRate > 384000 || Channels < 1 || Channels > 8) return false;
                if (Container == "external") return true;
                return BitsPerSample == 8 || BitsPerSample == 16 || BitsPerSample == 24 || BitsPerSample == 32;
            }
        }

        /// <summary>Length in samples once converted to 44.1 kHz.</summary>
        public long CdSamples
        {
            get { return SampleRate == 44100 || SampleRate <= 0 ? Samples : (Samples * 44100 + SampleRate - 1) / SampleRate; }
        }

        /// <summary>CD samples (44.1 kHz frames) cut from the start; the file itself is never changed.</summary>
        public long TrimStart;
        /// <summary>CD samples cut from the end.</summary>
        public long TrimEnd;
        /// <summary>Fade the last <see cref="Trim.FadeSeconds"/> seconds out to silence.</summary>
        public bool FadeOut;

        public bool Trimmed
        {
            get { return TrimStart > 0 || TrimEnd > 0 || FadeOut; }
        }

        /// <summary>CD samples that end up on the disc, after trimming.</summary>
        public long PlayedSamples
        {
            get { return Math.Max(0, CdSamples - TrimStart - TrimEnd); }
        }

        /// <summary>Length on disc in sectors (75 per second, 588 samples each); tracks are padded to whole sectors.</summary>
        public long Sectors
        {
            get { return (PlayedSamples + 587) / 588; }
        }

        /// <summary>Length on disc in whole seconds, after trimming.</summary>
        public int Seconds
        {
            get { return (int)Math.Round(PlayedSamples / 44100.0); }
        }
    }

    /// <summary>The tracks to burn, in disc order, plus the disc's name and artist.</summary>
    public class Album
    {
        /// <summary>Usable sectors on an 80-minute CD-R.</summary>
        public const long CdSectors = 359844;
        /// <summary>The 2-second silence every audio CD starts with, before track 1.</summary>
        public const long LeadInGap = 150;

        public string Folder;
        /// <summary>The folder's name when the album came from one folder.</summary>
        public string Name = "";
        public List<TrackInfo> Tracks = new List<TrackInfo>();

        string titleOverride;
        string artistOverride;

        /// <summary>The disc name: set by the user, else the ALBUM tag of the first track that has one, else the first folder's name.</summary>
        public string Title
        {
            get { return titleOverride ?? DefaultTitle; }
            set { titleOverride = value; }
        }

        /// <summary>The disc artist: set by the user, else ALBUMARTIST, else the artist all tracks share, else "Various Artists".</summary>
        public string Artist
        {
            get { return artistOverride ?? DefaultArtist; }
            set { artistOverride = value; }
        }

        /// <summary>True once the user typed a disc name; the automatic name no longer follows the tracks.</summary>
        public bool TitleChosen
        {
            get { return titleOverride != null; }
        }

        public bool ArtistChosen
        {
            get { return artistOverride != null; }
        }

        public string DefaultTitle
        {
            get
            {
                foreach (TrackInfo t in Tracks) if (t.AlbumTag.Length > 0) return t.AlbumTag;
                if (Tracks.Count > 0 && Tracks[0].FolderName.Length > 0) return Tracks[0].FolderName;
                return Name;
            }
        }

        public string DefaultArtist
        {
            get
            {
                foreach (TrackInfo t in Tracks) if (t.AlbumArtistTag.Length > 0) return t.AlbumArtistTag;
                return CommonArtist(Tracks);
            }
        }

        public long TotalSectors
        {
            get
            {
                long total = 0;
                foreach (TrackInfo t in Tracks) total += t.Sectors;
                return total;
            }
        }

        public int Minutes
        {
            get { return (int)Math.Round(TotalSectors / 75.0 / 60.0); }
        }

        public bool FitsOnCd
        {
            get { return TotalSectors + LeadInGap <= CdSectors; }
        }

        public List<TrackInfo> Unreadable
        {
            get { return Tracks.FindAll(delegate(TrackInfo t) { return !t.Readable; }); }
        }

        /// <summary>Readable files Platter can't convert (very unusual rates, more than 8 channels, odd sample sizes).</summary>
        public List<TrackInfo> WrongFormat
        {
            get { return Tracks.FindAll(delegate(TrackInfo t) { return t.Readable && !t.Supported; }); }
        }

        public bool Ready
        {
            get { return Tracks.Count > 0 && Tracks.Count <= 99 && Unreadable.Count == 0 && WrongFormat.Count == 0 && FitsOnCd; }
        }

        /// <summary>Appends tracks, skipping files that are already in the list. Returns how many were added.</summary>
        public int Add(IEnumerable<TrackInfo> tracks)
        {
            return Add(tracks, Tracks.Count);
        }

        /// <summary>Inserts tracks at <paramref name="index"/>, skipping files that are already in the list. Returns how many were added.</summary>
        public int Add(IEnumerable<TrackInfo> tracks, int index)
        {
            index = Math.Max(0, Math.Min(Tracks.Count, index));
            int added = 0;
            foreach (TrackInfo t in tracks)
            {
                TrackInfo current = t;
                bool known = Tracks.Exists(delegate(TrackInfo x) { return string.Equals(x.Path, current.Path, StringComparison.OrdinalIgnoreCase); });
                if (known) continue;
                Tracks.Insert(index + added, current);
                added++;
            }
            return added;
        }

        public void Remove(int index)
        {
            if (index >= 0 && index < Tracks.Count) Tracks.RemoveAt(index);
        }

        /// <summary>Moves the track at <paramref name="from"/> so that it ends up at position <paramref name="to"/>.</summary>
        public void Move(int from, int to)
        {
            if (from < 0 || from >= Tracks.Count) return;
            to = Math.Max(0, Math.Min(Tracks.Count - 1, to));
            if (from == to) return;
            TrackInfo t = Tracks[from];
            Tracks.RemoveAt(from);
            Tracks.Insert(to, t);
        }

        /// <summary>Sorts by file name the way people do (2 before 10).</summary>
        public void SortByName()
        {
            NaturalComparer names = new NaturalComparer();
            List<TrackInfo> sorted = new List<TrackInfo>(Tracks);
            // a stable sort, so equal names keep their order
            for (int i = 1; i < sorted.Count; i++)
            {
                TrackInfo key = sorted[i];
                int j = i - 1;
                while (j >= 0 && names.Compare(sorted[j].FileName, key.FileName) > 0) { sorted[j + 1] = sorted[j]; j--; }
                sorted[j + 1] = key;
            }
            Tracks = sorted;
        }

        /// <summary>
        /// Sorts by "title", "artist" (then title) or "time". Text is compared the way the current language orders
        /// letters, ignoring case; equal items keep their order.
        /// </summary>
        public void SortBy(string key, bool descending)
        {
            StringComparer text = StringComparer.CurrentCultureIgnoreCase;
            Comparison<TrackInfo> compare;
            if (key == "artist")
                compare = delegate(TrackInfo a, TrackInfo b)
                {
                    int c = text.Compare(a.Artist, b.Artist);
                    return c != 0 ? c : text.Compare(a.Title, b.Title);
                };
            else if (key == "time")
                compare = delegate(TrackInfo a, TrackInfo b) { return a.Sectors.CompareTo(b.Sectors); };
            else
                compare = delegate(TrackInfo a, TrackInfo b) { return text.Compare(a.Title, b.Title); };

            List<TrackInfo> sorted = new List<TrackInfo>(Tracks);
            for (int i = 1; i < sorted.Count; i++) // insertion sort: stable
            {
                TrackInfo current = sorted[i];
                int j = i - 1;
                while (j >= 0 && (descending ? compare(sorted[j], current) < 0 : compare(sorted[j], current) > 0))
                {
                    sorted[j + 1] = sorted[j];
                    j--;
                }
                sorted[j + 1] = current;
            }
            Tracks = sorted;
        }

        public void Clear()
        {
            Tracks.Clear();
            titleOverride = null;
            artistOverride = null;
            Name = "";
            Folder = null;
        }

        static string CommonArtist(List<TrackInfo> tracks)
        {
            string common = null;
            foreach (TrackInfo t in tracks)
            {
                if (t.Artist.Length == 0) return "Various Artists";
                if (common == null) common = t.Artist;
                else if (!common.Equals(t.Artist, StringComparison.OrdinalIgnoreCase)) return "Various Artists";
            }
            return common ?? "";
        }
    }

    public static class AlbumScanner
    {
        static readonly string[] Extensions = { ".flac", ".wav", ".aif", ".aiff", ".aifc" };

        /// <summary>Reads the FLAC and WAV files directly inside the folder; subfolders are ignored.</summary>
        public static Album Scan(string folder)
        {
            Album album = new Album();
            album.Folder = folder;
            album.Name = new DirectoryInfo(folder).Name;
            album.Add(ScanPaths(new string[] { folder }));
            return album;
        }

        /// <summary>
        /// Reads dropped or chosen items: a folder adds its audio files sorted by name, a file adds itself,
        /// anything else is ignored. Order follows the order of <paramref name="paths"/>.
        /// </summary>
        public static List<TrackInfo> ScanPaths(IEnumerable<string> paths)
        {
            List<TrackInfo> tracks = new List<TrackInfo>();
            foreach (string path in paths)
            {
                if (Directory.Exists(path))
                {
                    List<string> files = new List<string>();
                    foreach (string file in Directory.GetFiles(path)) if (IsAudio(file)) files.Add(file);
                    files.Sort(new NaturalComparer());
                    foreach (string file in files) tracks.Add(ScanFile(file));
                }
                else if (File.Exists(path) && IsAudio(path))
                {
                    tracks.Add(ScanFile(path));
                }
            }
            return tracks;
        }

        public static bool IsAudio(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return Array.IndexOf(Extensions, ext) >= 0 || Codecs.Handles(path);
        }

        public static TrackInfo ScanFile(string file)
        {
            TrackInfo track = new TrackInfo();
            track.Path = file;
            track.FileName = System.IO.Path.GetFileName(file);
            DirectoryInfo dir = new FileInfo(file).Directory;
            track.FolderName = dir != null ? dir.Name : "";
            if (Array.IndexOf(Extensions, System.IO.Path.GetExtension(file).ToLowerInvariant()) >= 0)
            {
                track.Readable = AudioHeader.Read(track);
            }
            else if (Codecs.Handles(file))
            {
                track.Container = "external";
                try { track.Readable = Codecs.Probe(file, track); }
                catch (Exception) { track.Readable = false; } // a broken file must not stop the scan
            }

            // the prober may have filled Title and Artist from the file's tags
            string tagTitle = track.Title ?? "", tagArtist = track.Artist ?? "";
            track.Artist = "";

            string artist, title;
            SplitFileName(track.FileName, out artist, out title);
            track.Title = title;

            if (track.Readable && file.EndsWith(".flac", StringComparison.OrdinalIgnoreCase))
            {
                Dictionary<string, string> tags = FlacTags.Read(file);
                string value;
                if (tags.TryGetValue("TITLE", out value)) tagTitle = value;
                if (tags.TryGetValue("ARTIST", out value)) tagArtist = value;
                if (tags.TryGetValue("ALBUM", out value)) track.AlbumTag = value;
                if (tags.TryGetValue("ALBUMARTIST", out value)) track.AlbumArtistTag = value;
            }

            if (tagTitle.Length > 0) track.Title = tagTitle;
            if (tagArtist.Length > 0) track.Artist = tagArtist;
            else if (tagTitle.Length == 0) track.Artist = artist; // only trust the file name when the tags say nothing
            return track;
        }

        /// <summary>"01. Moon Over The Castle.flac" becomes "Moon Over The Castle".</summary>
        public static string TitleFromFileName(string fileName)
        {
            string artist, title;
            SplitFileName(fileName, out artist, out title);
            return artist.Length > 0 ? artist + " - " + title : title;
        }

        /// <summary>
        /// Splits a file name into artist and title: a leading track number is dropped, and
        /// "Artist - Title" is split at the first " - ". Without such a separator the artist is empty.
        /// </summary>
        public static void SplitFileName(string fileName, out string artist, out string title)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(fileName).Trim();
            string stripped = Regex.Replace(name, @"^\s*\d+\s*[-._)\]]*\s*", "").Trim();
            if (stripped.Length == 0) stripped = name;

            artist = "";
            title = stripped;
            int dash = stripped.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && dash + 3 < stripped.Length)
            {
                artist = stripped.Substring(0, dash).Trim();
                title = stripped.Substring(dash + 3).Trim();
            }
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
