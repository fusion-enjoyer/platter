using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Platter.Core;

namespace Platter.Windows
{
    public class BurnOptions
    {
        /// <summary>Write speed as a multiple of 150 KB/s; the drive uses the nearest speed it supports.</summary>
        public int Speed = 10;
        /// <summary>Write the track titles to the disc as CD-Text.</summary>
        public bool CdText = true;
        /// <summary>Simulate everything with the laser off; nothing is written.</summary>
        public bool Dummy;
        /// <summary>Open the tray when finished.</summary>
        public bool Eject = true;
    }

    public class BurnProgress
    {
        /// <summary>"prepare", "burn" or "finish".</summary>
        public string Phase = "prepare";
        /// <summary>One-based track number.</summary>
        public int Track;
        public int Tracks;
        /// <summary>0 to 1 within the current phase.</summary>
        public double Fraction;
    }

    public class BurnResult
    {
        public bool Ok;
        /// <summary>Short key for the UI: "tools", "match", "decode", "burn".</summary>
        public string Problem = "";
        /// <summary>The last lines the tools printed, for the person who has to fix it.</summary>
        public string Detail = "";
    }

    public static class Burner
    {
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        const uint ES_CONTINUOUS = 0x80000000;
        const uint ES_SYSTEM_REQUIRED = 0x00000001;

        /// <summary>The arguments for cdrecord. Run in the folder that holds album.cue and the WAV files.</summary>
        public static string BuildArguments(string address, BurnOptions options)
        {
            StringBuilder args = new StringBuilder();
            args.Append("dev=").Append(address);
            args.Append(" speed=").Append(options.Speed);
            args.Append(" -v -dao -audio -pad");
            if (options.Dummy) args.Append(" -dummy");
            if (options.CdText) args.Append(" -text");
            if (options.Eject) args.Append(" -eject");
            args.Append(" cuefile=album.cue");
            return args.ToString();
        }

        /// <summary>
        /// Turns the album into the files cdrecord needs: a plain WAV per track and a cue sheet.
        /// Returns null on success, otherwise a short key describing what failed.
        /// </summary>
        public static string Prepare(Album album, string folder, BurnOptions options, Action<BurnProgress> report, StringBuilder log)
        {
            string flac = null;
            for (int i = 0; i < album.Tracks.Count; i++)
            {
                TrackInfo track = album.Tracks[i];
                string wav = Path.Combine(folder, CueSheet.WavName(i));

                BurnProgress p = new BurnProgress();
                p.Phase = "prepare";
                p.Track = i + 1;
                p.Tracks = album.Tracks.Count;
                p.Fraction = (double)i / album.Tracks.Count;
                report(p);

                try
                {
                    if (track.Path.EndsWith(".flac", StringComparison.OrdinalIgnoreCase))
                    {
                        if (flac == null) flac = Tools.Find("flac.exe");
                        if (flac == null) return "tools";
                        string text = Tools.Run(flac, "-d -s -f -o \"" + wav + "\" \"" + track.Path + "\"", 600000);
                        if (text != null && text.Trim().Length > 0) log.AppendLine(text.Trim());
                        if (!File.Exists(wav) || new FileInfo(wav).Length < track.Samples * 4)
                        {
                            log.AppendLine("Could not decode " + track.FileName);
                            return "decode";
                        }
                    }
                    else
                    {
                        WavFile.WriteCanonical(track.Path, track.DataOffset, track.Samples, wav);
                    }
                }
                catch (IOException ex)
                {
                    log.AppendLine(ex.Message);
                    return "decode";
                }
                catch (UnauthorizedAccessException ex)
                {
                    log.AppendLine(ex.Message);
                    return "decode";
                }
            }

            File.WriteAllText(Path.Combine(folder, "album.cue"), CueSheet.Build(album, options.CdText), Encoding.ASCII);
            return null;
        }

        /// <summary>Prepares and burns the album. Blocks until finished; call it from a worker thread.</summary>
        public static BurnResult Run(Album album, DriveItem drive, BurnOptions options, Action<BurnProgress> report)
        {
            BurnResult result = new BurnResult();
            StringBuilder log = new StringBuilder();

            string cdrecord = Tools.Find("cdrecord.exe");
            if (cdrecord == null) { result.Problem = "tools"; return result; }
            DriveEntry entry = DiscCheck.Resolve(cdrecord, drive);
            if (entry == null) { result.Problem = "match"; return result; }

            string folder = Path.Combine(Path.GetTempPath(), "platter-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED); // no sleeping in the middle of a burn
            try
            {
                string problem = Prepare(album, folder, options, report, log);
                if (problem != null)
                {
                    result.Problem = problem;
                    result.Detail = Tail(log.ToString());
                    return result;
                }

                long totalSectors = album.TotalSectors;
                List<TrackInfo> tracks = album.Tracks;
                int exit = Tools.RunStreaming(cdrecord, BuildArguments(entry.Address, options), folder, delegate(string line)
                {
                    ProgressInfo info = CdrecordOutput.ParseProgress(line);
                    if (info.Kind == ProgressKind.Track && info.Track >= 1 && info.Track <= tracks.Count)
                    {
                        long before = 0;
                        for (int i = 0; i < info.Track - 1; i++) before += tracks[i].Sectors;
                        double inTrack = info.MbTotal > 0 ? (double)info.MbDone / info.MbTotal : 0;
                        BurnProgress p = new BurnProgress();
                        p.Phase = "burn";
                        p.Track = info.Track;
                        p.Tracks = tracks.Count;
                        p.Fraction = (before + tracks[info.Track - 1].Sectors * inTrack) / totalSectors;
                        report(p);
                    }
                    else if (info.Kind == ProgressKind.Fixating)
                    {
                        BurnProgress p = new BurnProgress();
                        p.Phase = "finish";
                        p.Tracks = tracks.Count;
                        p.Fraction = 1;
                        report(p);
                    }
                    else log.AppendLine(line);
                });

                if (exit != 0)
                {
                    result.Problem = "burn";
                    result.Detail = Tail(log.ToString());
                    return result;
                }
                result.Ok = true;
                return result;
            }
            finally
            {
                SetThreadExecutionState(ES_CONTINUOUS);
                try { Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static string Tail(string text)
        {
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int start = Math.Max(0, lines.Length - 6);
            return string.Join(Environment.NewLine, lines, start, lines.Length - start);
        }
    }
}
