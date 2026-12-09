using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Platter.Core;

namespace Platter.Windows
{
    /// <summary>Finds and runs the helper programs (cdrecord, flac).</summary>
    public static class Tools
    {
        /// <summary>
        /// Looks in tools\bin next to the program, then in tools\bin one folder up (running from dist),
        /// then in an InfraRecorder installation. Returns null when the tool isn't found.
        /// </summary>
        public static string Find(string exeName)
        {
            string app = AppDomain.CurrentDomain.BaseDirectory;
            List<string> candidates = new List<string>();
            candidates.Add(Path.Combine(app, Path.Combine("tools", Path.Combine("bin", exeName))));
            candidates.Add(Path.GetFullPath(Path.Combine(app, Path.Combine("..", Path.Combine("tools", Path.Combine("bin", exeName))))));
            if (exeName == "cdrecord.exe")
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                candidates.Add(Path.Combine(pf, Path.Combine("InfraRecorder", Path.Combine("cdrtools", exeName))));
            }
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            return null;
        }

        /// <summary>Runs a program, returns everything it printed, or null if it didn't finish in time.</summary>
        public static string Run(string exe, string arguments, int timeoutMs)
        {
            ProcessStartInfo info = new ProcessStartInfo(exe, arguments);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.WorkingDirectory = Path.GetTempPath();

            StringBuilder output = new StringBuilder();
            using (Process process = new Process())
            {
                process.StartInfo = info;
                DataReceivedEventHandler append = delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) lock (output) output.AppendLine(e.Data);
                };
                process.OutputDataReceived += append;
                process.ErrorDataReceived += append;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(timeoutMs))
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    return null;
                }
                process.WaitForExit();
            }
            lock (output) return output.ToString();
        }
    }

    /// <summary>Asks cdrecord what is in a drive.</summary>
    public static class DiscCheck
    {
        public static DiscStatus Check(DriveItem drive)
        {
            DiscStatus status = new DiscStatus();
            string cdrecord = Tools.Find("cdrecord.exe");
            if (cdrecord == null)
            {
                status.Kind = DiscKind.Error;
                status.Detail = "tools";
                return status;
            }

            string scan = Tools.Run(cdrecord, "-scanbus", 30000);
            DriveEntry entry = CdrecordOutput.Match(CdrecordOutput.ParseScanbus(scan), drive.Model);
            if (entry == null)
            {
                status.Kind = DiscKind.Error;
                status.Detail = "match";
                return status;
            }

            string info = Tools.Run(cdrecord, "dev=" + entry.Address + " -minfo", 45000);
            if (info == null)
            {
                status.Kind = DiscKind.Error;
                status.Detail = "timeout";
                return status;
            }
            return CdrecordOutput.ParseMinfo(info);
        }
    }
}
