using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Platter.Core
{
    /// <summary>One track as it was burned: the titles that went to the disc, where it came from and how it was cut.</summary>
    public class BurnedTrack
    {
        public string Title = "";
        public string Artist = "";
        /// <summary>The source file, so the list can be loaded again.</summary>
        public string Path = "";
        /// <summary>Length on the disc, after trimming.</summary>
        public int Seconds;
        public long TrimStart;
        public long TrimEnd;
        public bool FadeOut;
    }

    /// <summary>One burned disc: its name, when it was burned, how it went, and its tracks in disc order.</summary>
    public class BurnRecord
    {
        public DateTime When;
        public string Title = "";
        public string Artist = "";
        /// <summary>"verified" (read back and identical), "ok" (not read back) or "mismatch" (read back, differences found).</summary>
        public string Result = "ok";
        /// <summary>Seconds of silence between tracks.</summary>
        public int GapSeconds;
        public List<BurnedTrack> Tracks = new List<BurnedTrack>();

        public int TotalSeconds
        {
            get
            {
                int total = 0;
                foreach (BurnedTrack t in Tracks) total += t.Seconds;
                return total;
            }
        }

        /// <summary>A record of the album as it is now, burned at <paramref name="when"/>.</summary>
        public static BurnRecord FromAlbum(Album album, DateTime when, string result, int gapSeconds)
        {
            BurnRecord r = new BurnRecord();
            r.When = when;
            r.Title = album.Title ?? "";
            r.Artist = album.Artist ?? "";
            r.Result = result;
            r.GapSeconds = gapSeconds;
            foreach (TrackInfo t in album.Tracks)
            {
                BurnedTrack b = new BurnedTrack();
                b.Title = t.Title ?? "";
                b.Artist = t.Artist ?? "";
                b.Path = t.Path ?? "";
                b.Seconds = t.Seconds;
                b.TrimStart = t.TrimStart;
                b.TrimEnd = t.TrimEnd;
                b.FadeOut = t.FadeOut;
                r.Tracks.Add(b);
            }
            return r;
        }
    }

    /// <summary>
    /// The list of burned discs, newest first, kept as a small UTF-8 text file with one tab-separated line per disc
    /// and per track:
    /// <code>
    /// disc   2026-12-11 15:30:00   verified   1   Disc name   Disc artist
    /// track  Title   Artist   215   0   0   0   C:\Music\01 Song.flac
    /// </code>
    /// The track lines after a disc line belong to it. Unknown lines are skipped, so later versions can add more.
    /// </summary>
    public static class BurnHistory
    {
        /// <summary>The oldest discs are dropped beyond this many.</summary>
        public const int MaxRecords = 500;
        const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        public static string Format(List<BurnRecord> records)
        {
            StringBuilder text = new StringBuilder();
            text.Append("# Platter burn history\n");
            foreach (BurnRecord r in records)
            {
                text.Append(Line("disc", r.When.ToString(DateFormat, CultureInfo.InvariantCulture), r.Result,
                                 r.GapSeconds.ToString(CultureInfo.InvariantCulture), r.Title, r.Artist));
                foreach (BurnedTrack t in r.Tracks)
                    text.Append(Line("track", t.Title, t.Artist, t.Seconds.ToString(CultureInfo.InvariantCulture),
                                     t.TrimStart.ToString(CultureInfo.InvariantCulture), t.TrimEnd.ToString(CultureInfo.InvariantCulture),
                                     t.FadeOut ? "1" : "0", t.Path));
            }
            return text.ToString();
        }

        public static List<BurnRecord> Parse(string text)
        {
            List<BurnRecord> records = new List<BurnRecord>();
            if (string.IsNullOrEmpty(text)) return records;
            BurnRecord current = null;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                string[] f = line.Split('\t');
                if (f[0] == "disc" && f.Length >= 6)
                {
                    DateTime when;
                    if (!DateTime.TryParseExact(f[1], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                    {
                        current = null;
                        continue;
                    }
                    current = new BurnRecord();
                    current.When = when;
                    current.Result = f[2];
                    current.GapSeconds = Number(f[3]);
                    current.Title = f[4];
                    current.Artist = f[5];
                    records.Add(current);
                }
                else if (f[0] == "track" && f.Length >= 8 && current != null)
                {
                    BurnedTrack t = new BurnedTrack();
                    t.Title = f[1];
                    t.Artist = f[2];
                    t.Seconds = Number(f[3]);
                    t.TrimStart = Math.Max(0, LongNumber(f[4]));
                    t.TrimEnd = Math.Max(0, LongNumber(f[5]));
                    t.FadeOut = f[6] == "1";
                    t.Path = f[7];
                    current.Tracks.Add(t);
                }
            }
            return records;
        }

        /// <summary>Reads the history file; a missing or unreadable file is an empty history.</summary>
        public static List<BurnRecord> Load(string file)
        {
            try
            {
                if (File.Exists(file)) return Parse(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new List<BurnRecord>();
        }

        /// <summary>Writes the whole history, keeping the newest <see cref="MaxRecords"/>. Returns false when it couldn't.</summary>
        public static bool Save(string file, List<BurnRecord> records)
        {
            try
            {
                if (records.Count > MaxRecords) records.RemoveRange(MaxRecords, records.Count - MaxRecords);
                string dir = System.IO.Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // write next to it first, so a crash halfway never leaves a cut-off history
                string temp = file + ".tmp";
                File.WriteAllText(temp, Format(records), new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(temp, file);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Puts a new disc at the top of the history file.</summary>
        public static bool Add(string file, BurnRecord record)
        {
            List<BurnRecord> records = Load(file);
            records.Insert(0, record);
            return Save(file, records);
        }

        static string Line(params string[] fields)
        {
            for (int i = 0; i < fields.Length; i++) fields[i] = Clean(fields[i]);
            return string.Join("\t", fields) + "\n";
        }

        // Tabs and line breaks would break the format; titles never need them.
        static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        static int Number(string s)
        {
            int n;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        static long LongNumber(string s)
        {
            long n;
            return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }
    }
}
