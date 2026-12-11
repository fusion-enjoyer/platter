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
        /// <summary>Write speed as a multiple of 150 KB/s; 0 lets the drive choose. The drive uses the nearest speed it supports.</summary>
        public int Speed = 10;
        /// <summary>Write the track titles to the disc as CD-Text.</summary>
        public bool CdText = true;
        /// <summary>Seconds of silence before every track but the first; 0 is gapless.</summary>
        public int GapSeconds;
        /// <summary>Rehearse with the laser off before the real burn; a failed rehearsal leaves the disc blank.</summary>
        public bool TestFirst;
        /// <summary>Read the disc back after burning and compare it with the files.</summary>
        public bool Verify = true;
        /// <summary>Open the tray when finished.</summary>
        public bool Eject = true;
        /// <summary>Only rehearse (--dry-run): nothing is written, nothing is verified or ejected.</summary>
        public bool Dummy;
    }

    public class BurnProgress
    {
        /// <summary>"prepare", "test", "burn", "finish" or "verify".</summary>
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
        /// <summary>Short key for the UI: "tools", "match", "decode", "test", "stopped", "burn", "verify".</summary>
        public string Problem = "";
        /// <summary>The last lines the tools printed, for the person who has to fix it.</summary>
        public string Detail = "";
        /// <summary>Set when the disc was read back.</summary>
        public VerifyResult Verify;
    }

    public static class Burner
    {
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        const uint ES_CONTINUOUS = 0x80000000;
        const uint ES_SYSTEM_REQUIRED = 0x00000001;

        public static string BuildArguments(string address, BurnOptions options)
        {
            return BuildArguments(address, options, options.Dummy);
        }

        /// <summary>The arguments for cdrecord. Run in the folder that holds album.cue and the WAV files.</summary>
        public static string BuildArguments(string address, BurnOptions options, bool laserOff)
        {
            StringBuilder args = new StringBuilder();
            args.Append("dev=").Append(address);
            if (options.Speed > 0) args.Append(" speed=").Append(options.Speed);
            args.Append(" -v -dao -audio -pad");
            if (laserOff) args.Append(" -dummy");
            if (options.CdText) args.Append(" -text");
            // When verifying, Platter ejects after reading the disc back.
            if (options.Eject && !laserOff && !options.Verify) args.Append(" -eject");
            args.Append(" cuefile=album.cue");
            return args.ToString();
        }

        /// <summary>
        /// Turns the album into the files cdrecord needs: a plain WAV per track and a cue sheet.
        /// Returns null on success, otherwise a short key describing what failed.
        /// </summary>
        public static string Prepare(Album album, string folder, BurnOptions options, Action<BurnProgress> report, StringBuilder log)
        {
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
                    string cached = TrimCache.Lookup(track);
                    if (cached != null) File.Copy(cached, wav, true); // already decoded for the trim panel
                    else if (!ToCdWav(track, wav, folder, log))
                    {
                        log.AppendLine("Could not convert " + track.FileName);
                        return "decode";
                    }
                    if (track.Trimmed) Trim.Apply(wav, track.TrimStart, track.TrimEnd, track.FadeOut);
                }
                catch (InvalidOperationException ex)
                {
                    log.AppendLine(track.FileName + ": " + ex.Message);
                    return "decode";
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

            File.WriteAllText(Path.Combine(folder, "album.cue"), CueSheet.Build(album, options.CdText, options.GapSeconds), Encoding.ASCII);
            return null;
        }

        /// <summary>Writes one track as a plain 44.1 kHz/16-bit/stereo WAV, untrimmed. Used for burning and for the trim panel.</summary>
        public static bool ToCdWav(TrackInfo track, string wav, string folder, StringBuilder log)
        {
            if (track.CdFormat && track.Container == "wav")
            {
                WavFile.WriteCanonical(track.Path, track.DataOffset, track.Samples, wav);
                return true;
            }
            return Convert(track, wav, folder, log);
        }

        static bool FlacToWav(string flac, string source, string wav, StringBuilder log)
        {
            string text = Tools.Run(flac, "-d -s -f -o \"" + wav + "\" \"" + source + "\"", 600000);
            if (text != null && text.Trim().Length > 0) log.AppendLine(text.Trim());
            return File.Exists(wav);
        }

        /// <summary>
        /// Converts any supported track (FLAC, other rates, bit depths, channel counts, compressed formats) to a CD WAV.
        /// FLAC goes through the platform decoder (Media Foundation on Windows, bit for bit at 16 bits); the flac tool is
        /// only a fallback for development machines that have it.
        /// </summary>
        static bool Convert(TrackInfo track, string wav, string folder, StringBuilder log)
        {
            if (track.Container == "flac" && Codecs.Decode != null)
            {
                if (Decode(wav, log, delegate(CdConverter c) { return Codecs.Decode(track.Path, c); })) return true;
                log.AppendLine("Windows couldn't decode " + track.FileName + "; trying the flac tool.");
            }
            if (track.Container == "flac")
            {
                string flac = Tools.Find("flac.exe");
                if (flac == null) return false;
                string temp = Path.Combine(folder, "source.wav");
                try
                {
                    if (!FlacToWav(flac, track.Path, temp, log)) return false;
                    TrackInfo decoded = new TrackInfo();
                    decoded.Path = temp;
                    if (!AudioHeader.Read(decoded)) return false;
                    return Decode(wav, log, delegate(CdConverter c) { PcmFile.Read(decoded, c); return true; });
                }
                finally
                {
                    try { File.Delete(temp); } catch (IOException) { }
                }
            }
            return Decode(wav, log, delegate(CdConverter c)
            {
                if (track.Container == "wav" || track.Container == "aiff") { PcmFile.Read(track, c); return true; }
                if (track.Container == "external" && Codecs.Decode != null) return Codecs.Decode(track.Path, c);
                return false;
            });
        }

        // Runs one decoder into a fresh converter; a failed attempt leaves nothing half-written behind.
        static bool Decode(string wav, StringBuilder log, Func<CdConverter, bool> feed)
        {
            try
            {
                bool ok;
                using (CdConverter converter = new CdConverter(wav))
                {
                    ok = feed(converter) && converter.Finish() > 0;
                }
                if (!ok) try { File.Delete(wav); } catch (IOException) { }
                return ok;
            }
            catch (ArgumentException ex)
            {
                log.AppendLine(ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Prepares, (rehearses,) burns, (verifies) and ejects. Blocks until finished; call it from a worker thread.
        /// After a successful rehearsal, burnAfterTest is asked whether to go on; false stops with the disc still blank.
        /// </summary>
        public static BurnResult Run(Album album, DriveItem drive, BurnOptions options, Action<BurnProgress> report, Func<bool> burnAfterTest)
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

                if (options.TestFirst && !options.Dummy)
                {
                    if (Write(cdrecord, entry, album, folder, options, true, "test", report, log) != 0)
                    {
                        result.Problem = "test";
                        result.Detail = Tail(log.ToString());
                        return result;
                    }
                    if (burnAfterTest != null && !burnAfterTest())
                    {
                        result.Problem = "stopped";
                        return result;
                    }
                }

                if (Write(cdrecord, entry, album, folder, options, options.Dummy, "burn", report, log) != 0)
                {
                    result.Problem = "burn";
                    result.Detail = Tail(log.ToString());
                    return result;
                }

                if (options.Verify && !options.Dummy)
                {
                    result.Verify = VerifyDisc(drive, album, folder, report, log);
                    if (options.Eject) TryEject(drive);
                    if (result.Verify == null || !result.Verify.Ok)
                    {
                        result.Problem = "verify";
                        result.Detail = Tail(log.ToString());
                        return result;
                    }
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

        // One cdrecord pass. Returns cdrecord's exit code.
        static int Write(string cdrecord, DriveEntry entry, Album album, string folder, BurnOptions options, bool laserOff, string phase,
                         Action<BurnProgress> report, StringBuilder log)
        {
            long totalSectors = album.TotalSectors;
            List<TrackInfo> tracks = album.Tracks;
            return Tools.RunStreaming(cdrecord, BuildArguments(entry.Address, options, laserOff), folder, delegate(string line)
            {
                ProgressInfo info = CdrecordOutput.ParseProgress(line);
                if (info.Kind == ProgressKind.Track && info.Track >= 1 && info.Track <= tracks.Count)
                {
                    long before = 0;
                    for (int i = 0; i < info.Track - 1; i++) before += tracks[i].Sectors;
                    double inTrack = info.MbTotal > 0 ? (double)info.MbDone / info.MbTotal : 0;
                    BurnProgress p = new BurnProgress();
                    p.Phase = phase;
                    p.Track = info.Track;
                    p.Tracks = tracks.Count;
                    p.Fraction = (before + tracks[info.Track - 1].Sectors * inTrack) / totalSectors;
                    report(p);
                }
                else if (info.Kind == ProgressKind.Fixating && phase == "burn")
                {
                    BurnProgress p = new BurnProgress();
                    p.Phase = "finish";
                    p.Tracks = tracks.Count;
                    p.Fraction = 1;
                    report(p);
                }
                else if (info.Kind == ProgressKind.None) log.AppendLine(line);
            });
        }

        static VerifyResult VerifyDisc(DriveItem drive, Album album, string folder, Action<BurnProgress> report, StringBuilder log)
        {
            BurnProgress start = new BurnProgress();
            start.Phase = "verify";
            start.Track = 1;
            start.Tracks = album.Tracks.Count;
            report(start);

            int[] starts = RawCd.WaitForTrackStarts(drive.Letter, 120000);
            if (starts == null || starts.Length != album.Tracks.Count)
            {
                log.AppendLine("The disc's table of contents could not be read or has the wrong number of tracks.");
                return null;
            }

            string[] wavs = new string[album.Tracks.Count];
            for (int i = 0; i < wavs.Length; i++) wavs[i] = Path.Combine(folder, CueSheet.WavName(i));

            try
            {
                using (RawCd cd = new RawCd(drive.Letter))
                {
                    VerifyResult v = Verifier.Verify(cd.ReadSectors, starts, wavs, delegate(int track, int tracks, double fraction)
                    {
                        BurnProgress p = new BurnProgress();
                        p.Phase = "verify";
                        p.Track = track;
                        p.Tracks = tracks;
                        p.Fraction = fraction;
                        report(p);
                    });
                    log.AppendLine("Verify: unreadable sectors " + v.Unreadable + ", different sectors " + v.Different +
                                   (v.OffsetFound ? ", read offset " + v.ReadOffset : ", read offset not found"));
                    return v;
                }
            }
            catch (IOException ex)
            {
                log.AppendLine(ex.Message);
                return null;
            }
        }

        static void TryEject(DriveItem drive)
        {
            try
            {
                using (RawCd cd = new RawCd(drive.Letter)) cd.Eject();
            }
            catch (IOException) { }
        }

        static string Tail(string text)
        {
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int start = Math.Max(0, lines.Length - 6);
            return string.Join(Environment.NewLine, lines, start, lines.Length - start);
        }
    }
}
