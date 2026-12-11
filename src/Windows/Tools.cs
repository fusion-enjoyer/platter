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
        /// Looks in the PLATTER_TOOLS folder, then (for cdrecord) in the copy carried inside Platter.exe, then in
        /// tools\bin next to the program or one folder up (development builds), then in an InfraRecorder installation.
        /// Returns null when the tool isn't found.
        /// </summary>
        public static string Find(string exeName)
        {
            string app = AppDomain.CurrentDomain.BaseDirectory;
            List<string> candidates = new List<string>();
            string custom = Environment.GetEnvironmentVariable("PLATTER_TOOLS");
            if (!string.IsNullOrEmpty(custom)) candidates.Add(Path.Combine(custom, exeName));
            if (exeName == "cdrecord.exe")
            {
                string bundled = BundledTools.Folder();
                if (bundled != null) candidates.Add(Path.Combine(bundled, exeName));
            }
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

        /// <summary>True when no cdrecord can be found: only in a development build made without tools\cdrecord.</summary>
        public static bool CdrecordMissing
        {
            get { return Find("cdrecord.exe") == null; }
        }

        /// <summary>
        /// Runs a program with no time limit and reports each line it prints as it appears. Progress meters that
        /// redraw themselves with a carriage return count as separate lines. Returns the exit code.
        /// </summary>
        public static int RunStreaming(string exe, string arguments, string workingDirectory, Action<string> onLine)
        {
            ProcessStartInfo info = new ProcessStartInfo(exe, arguments);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.WorkingDirectory = workingDirectory;

            object gate = new object();
            using (Process process = new Process())
            {
                process.StartInfo = info;
                process.Start();
                lock (runningGate) running = process;
                System.Threading.ThreadStart pump1 = delegate { Pump(process.StandardOutput, onLine, gate); };
                System.Threading.ThreadStart pump2 = delegate { Pump(process.StandardError, onLine, gate); };
                System.Threading.Thread t1 = new System.Threading.Thread(pump1);
                System.Threading.Thread t2 = new System.Threading.Thread(pump2);
                t1.Start();
                t2.Start();
                process.WaitForExit();
                t1.Join();
                t2.Join();
                lock (runningGate) running = null;
                return process.ExitCode;
            }
        }

        static readonly object runningGate = new object();
        static Process running;

        /// <summary>Ends the program RunStreaming is waiting for (cdrecord while burning), if any. Used when the window closes.</summary>
        public static void StopRunning()
        {
            lock (runningGate)
            {
                if (running == null) return;
                try { running.Kill(); running.WaitForExit(5000); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }

        static void Pump(StreamReader reader, Action<string> onLine, object gate)
        {
            StringBuilder line = new StringBuilder();
            int c;
            while ((c = reader.Read()) >= 0)
            {
                if (c == '\r' || c == '\n')
                {
                    if (line.Length > 0)
                    {
                        string text = line.ToString();
                        line.Length = 0;
                        lock (gate) onLine(text);
                    }
                }
                else line.Append((char)c);
            }
            if (line.Length > 0) lock (gate) onLine(line.ToString());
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
        /// <summary>Finds cdrecord's address for a Windows drive, or null when it can't be told which drive is meant.</summary>
        public static DriveEntry Resolve(string cdrecord, DriveItem drive)
        {
            string scan = Tools.Run(cdrecord, "-scanbus", 30000);
            return CdrecordOutput.Match(CdrecordOutput.ParseScanbus(scan), drive.Model);
        }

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

            DriveEntry entry = Resolve(cdrecord, drive);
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
