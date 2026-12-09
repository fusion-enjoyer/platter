using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Platter.Core
{
    public enum DiscKind
    {
        /// <summary>Not looked at yet, or the check is running.</summary>
        Unknown,
        NoDisc,
        /// <summary>An empty, writable CD-R or CD-RW.</summary>
        Blank,
        /// <summary>A CD that already has data on it.</summary>
        NotBlank,
        /// <summary>A DVD, Blu-ray or other non-CD medium.</summary>
        NotCd,
        Error
    }

    public class DiscStatus
    {
        public DiscKind Kind = DiscKind.Unknown;
        /// <summary>For example "CD-R" or "CD-RW".</summary>
        public string MediaType = "";
        public long FreeSectors;
        public string Detail = "";

        public int FreeMinutes
        {
            get { return (int)Math.Round(FreeSectors / 75.0 / 60.0); }
        }
    }

    public class DriveEntry
    {
        /// <summary>cdrecord's bus,target,lun address such as 0,0,0.</summary>
        public string Address;
        public string Vendor;
        public string Model;
    }

    public enum ProgressKind
    {
        None,
        /// <summary>A track is being written.</summary>
        Track,
        /// <summary>All audio is written; the disc is being closed.</summary>
        Fixating
    }

    public class ProgressInfo
    {
        public ProgressKind Kind = ProgressKind.None;
        /// <summary>One-based track number as cdrecord counts them.</summary>
        public int Track;
        public int MbDone;
        public int MbTotal;
    }

    /// <summary>Understands the text printed by cdrecord, so the rest of the program never has to.</summary>
    public static class CdrecordOutput
    {
        static readonly Regex TrackLine = new Regex(@"^\s*Track\s+(\d+):\s+(\d+)\s+of\s+(\d+)\s+MB\s+written", RegexOptions.IgnoreCase);

        /// <summary>Parses one line of cdrecord's output while writing.</summary>
        public static ProgressInfo ParseProgress(string line)
        {
            ProgressInfo info = new ProgressInfo();
            if (line == null) return info;
            Match m = TrackLine.Match(line);
            if (m.Success)
            {
                info.Kind = ProgressKind.Track;
                info.Track = int.Parse(m.Groups[1].Value);
                info.MbDone = int.Parse(m.Groups[2].Value);
                info.MbTotal = int.Parse(m.Groups[3].Value);
            }
            else if (line.IndexOf("Fixating", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                info.Kind = ProgressKind.Fixating;
            }
            return info;
        }

        /// <summary>Parses the output of <c>cdrecord -minfo</c>.</summary>
        public static DiscStatus ParseMinfo(string output)
        {
            DiscStatus status = new DiscStatus();
            if (output == null) output = "";

            if (output.IndexOf("Cannot open or use SCSI driver", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                status.Kind = DiscKind.Error;
                status.Detail = "Cannot open the drive.";
                return status;
            }

            string mediaClass = Field(output, "Mounted media class");
            string mediaType = Field(output, "Mounted media type");
            string diskStatus = Field(output, "disk status");
            string remaining = Field(output, "Remaining writable size");

            if (mediaClass.Length == 0)
            {
                status.Kind = DiscKind.NoDisc;
                return status;
            }
            status.MediaType = mediaType;
            if (!mediaClass.Equals("CD", StringComparison.OrdinalIgnoreCase))
            {
                status.Kind = DiscKind.NotCd;
                return status;
            }
            if (!diskStatus.Equals("empty", StringComparison.OrdinalIgnoreCase))
            {
                status.Kind = DiscKind.NotBlank;
                return status;
            }
            long free;
            long.TryParse(remaining, out free);
            status.FreeSectors = free;
            status.Kind = DiscKind.Blank;
            return status;
        }

        /// <summary>Parses the output of <c>cdrecord -scanbus</c> into drive entries.</summary>
        public static List<DriveEntry> ParseScanbus(string output)
        {
            List<DriveEntry> list = new List<DriveEntry>();
            if (output == null) return list;
            Regex line = new Regex(@"^\s*(\d+,\d+,\d+)\s+\d+\)\s+'([^']*)'\s+'([^']*)'", RegexOptions.Multiline);
            foreach (Match m in line.Matches(output))
            {
                DriveEntry entry = new DriveEntry();
                entry.Address = m.Groups[1].Value;
                entry.Vendor = m.Groups[2].Value.Trim();
                entry.Model = m.Groups[3].Value.Trim();
                list.Add(entry);
            }
            return list;
        }

        /// <summary>Finds the scanbus entry for a drive whose Windows name is known; a lone drive always matches.</summary>
        public static DriveEntry Match(List<DriveEntry> entries, string windowsName)
        {
            if (entries.Count == 1) return entries[0];
            if (string.IsNullOrEmpty(windowsName)) return null;
            foreach (DriveEntry e in entries)
            {
                if (e.Model.Length > 0 && windowsName.IndexOf(e.Model, StringComparison.OrdinalIgnoreCase) >= 0) return e;
            }
            return null;
        }

        static string Field(string output, string name)
        {
            Match m = Regex.Match(output, "^" + Regex.Escape(name) + @":[ \t]*(.*?)[ \t]*\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : "";
        }
    }
}
