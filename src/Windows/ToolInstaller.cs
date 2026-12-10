using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Platter.Windows
{
    /// <summary>
    /// Downloads the two helper programs into %LOCALAPPDATA%\Platter\tools from their official sources, checking
    /// each download against a pinned SHA-256 before using it. Same sources and checksums as tools\get-tools.ps1;
    /// keep the two in step.
    /// </summary>
    public static class ToolInstaller
    {
        public const string FlacUrl = "https://github.com/xiph/flac/releases/download/1.5.0/flac-1.5.0-win.zip";
        public const string FlacSha256 = "53f1500f0d6e7c61379d7fee50d4a9f7f504c650009506d9ba015530d76c0dde";
        public const string CdrtoolsUrl = "https://sourceforge.net/projects/infrarecorder/files/InfraRecorder/0.53/ir053_x64.msi/download";
        public const string CdrtoolsSha256 = "332704763605252ef9e88d2a8ce6d076719f0acb307db231069483ae5ca407ff";

        /// <summary>Where Platter keeps the tools it downloaded itself.</summary>
        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.Combine("Platter", "tools")); }
        }

        public static bool Missing
        {
            get { return Tools.Find("cdrecord.exe") == null || Tools.Find("flac.exe") == null; }
        }

        /// <summary>Downloads and unpacks both tools. Returns null on success, otherwise a short English reason.</summary>
        public static string Install(string target, Action<string> step)
        {
            string work = Path.Combine(Path.GetTempPath(), "platter-tools-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(work);
            Directory.CreateDirectory(target);
            try
            {
                // FLAC: a zip with flac.exe, metaflac.exe and the libFLAC.dll they need
                step("flac");
                string zip = Path.Combine(work, "flac.zip");
                string problem = Download(FlacUrl, zip, FlacSha256);
                if (problem != null) return problem;
                string flacDir = Path.Combine(work, "flac");
                ZipFile.ExtractToDirectory(zip, flacDir);
                foreach (string name in new string[] { "flac.exe", "metaflac.exe", "libFLAC.dll" })
                {
                    string found = FindFile(flacDir, name, "Win64");
                    if (found == null) return name + " is missing from the FLAC download.";
                    File.Copy(found, Path.Combine(target, name), true);
                }
                CopyIfFound(flacDir, "COPYING.Xiph", Path.Combine(target, "COPYING.flac.txt"));

                // cdrecord: unpacked from the InfraRecorder installer without installing it (msiexec /a)
                step("cdrecord");
                string msi = Path.Combine(work, "ir.msi");
                problem = Download(CdrtoolsUrl, msi, CdrtoolsSha256);
                if (problem != null) return problem;
                string irDir = Path.Combine(work, "ir");
                ProcessStartInfo info = new ProcessStartInfo("msiexec.exe", "/a \"" + msi + "\" /qn TARGETDIR=\"" + irDir + "\"");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                using (Process p = Process.Start(info))
                {
                    if (!p.WaitForExit(180000)) { try { p.Kill(); } catch (InvalidOperationException) { } return "Unpacking the cdrecord installer took too long."; }
                    if (p.ExitCode != 0) return "Unpacking the cdrecord installer failed (msiexec " + p.ExitCode + ").";
                }
                foreach (string name in new string[] { "cdrecord.exe", "cygwin1.dll" })
                {
                    string found = FindFile(irDir, name, null);
                    if (found == null) return name + " is missing from the cdrecord download.";
                    File.Copy(found, Path.Combine(target, name), true);
                }
                CopyIfFound(irDir, "COPYING", Path.Combine(target, "COPYING.cdrtools.txt"));
                step("done");
                return null;
            }
            catch (IOException ex) { return ex.Message; }
            catch (UnauthorizedAccessException ex) { return ex.Message; }
            catch (InvalidDataException ex) { return ex.Message; }
            finally
            {
                try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        // Downloads with curl.exe when Windows has it (SourceForge serves real files to it), otherwise with .NET.
        // Either way, the file must match the pinned checksum.
        static string Download(string url, string file, string sha256)
        {
            string curl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "curl.exe");
            bool ok = false;
            for (int attempt = 0; attempt < 3 && !ok; attempt++)
            {
                if (File.Exists(curl))
                {
                    ProcessStartInfo info = new ProcessStartInfo(curl, "--silent --show-error --location --fail --output \"" + file + "\" \"" + url + "\"");
                    info.UseShellExecute = false;
                    info.CreateNoWindow = true;
                    using (Process p = Process.Start(info))
                    {
                        ok = p.WaitForExit(300000) && p.ExitCode == 0;
                    }
                }
                else
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2 on .NET 4.0
                        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                        request.UserAgent = "curl/8.0"; // SourceForge answers browsers with a web page instead of the file
                        request.AllowAutoRedirect = true;
                        using (WebResponse response = request.GetResponse())
                        using (Stream input = response.GetResponseStream())
                        using (FileStream output = File.Create(file))
                            input.CopyTo(output);
                        ok = true;
                    }
                    catch (WebException) { ok = false; }
                }
                if (!ok) System.Threading.Thread.Sleep(2000 * (attempt + 1));
            }
            if (!ok) return "Download failed: " + url;
            if (!string.Equals(Sha256(file), sha256, StringComparison.OrdinalIgnoreCase))
                return "The download didn't match its checksum, so it was not used: " + url;
            return null;
        }

        public static string Sha256(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder hex = new StringBuilder();
                foreach (byte b in hash) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        static string FindFile(string root, string name, string preferFolder)
        {
            string[] all = Directory.GetFiles(root, name, SearchOption.AllDirectories);
            if (all.Length == 0) return null;
            if (preferFolder != null)
                foreach (string f in all) if (f.IndexOf(preferFolder, StringComparison.OrdinalIgnoreCase) >= 0) return f;
            return all[0];
        }

        static void CopyIfFound(string root, string name, string destination)
        {
            string found = FindFile(root, name, null);
            if (found != null) File.Copy(found, destination, true);
        }
    }
}
