using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Platter.Windows
{
    /// <summary>
    /// cdrecord.exe and cygwin1.dll travel inside Platter.exe as gzipped resources (tools/build.ps1 puts them there
    /// from tools\cdrecord, built from source by tools/build-cdrecord.sh). On first use they are unpacked to
    /// %LOCALAPPDATA%\Platter\cdrecord-&lt;hash&gt;, a folder per build, so a newer Platter never runs an older copy.
    /// To run another cdrecord instead (for example a rebuilt cygwin1.dll), point the PLATTER_TOOLS variable at its folder.
    /// </summary>
    public static class BundledTools
    {
        /// <summary>The files, in the order they are unpacked; the resource names are these plus ".gz".</summary>
        public static readonly string[] Files = { "cygwin1.dll", "cdrecord.exe", "BUILD-INFO.txt" };

        static readonly object gate = new object();
        static string unpacked;
        static bool tried;

        /// <summary>True when this Platter.exe was built with cdrecord inside.</summary>
        public static bool Present
        {
            get { return Assembly.GetExecutingAssembly().GetManifestResourceInfo("cdrecord.exe.gz") != null; }
        }

        /// <summary>
        /// The folder holding the unpacked tools, unpacking them first if needed; null when this build carries none
        /// or they can't be written. Files already there are checked against the embedded ones, never trusted as is.
        /// </summary>
        public static string Folder()
        {
            lock (gate)
            {
                if (!tried) { tried = true; unpacked = UnpackTo(Root); }
                return unpacked;
            }
        }

        /// <summary>Unpacks into a cdrecord-&lt;hash&gt; folder under root and returns it; null when there is nothing to unpack or it fails.</summary>
        public static string UnpackTo(string root)
        {
            if (!Present) return null;
            try
            {
                byte[][] data = new byte[Files.Length][];
                for (int i = 0; i < Files.Length; i++) data[i] = Read(Files[i]);
                string folder = Path.Combine(root, "cdrecord-" + Hash(data[1]).Substring(0, 12));
                Directory.CreateDirectory(folder);
                for (int i = 0; i < Files.Length; i++)
                {
                    string path = Path.Combine(folder, Files[i]);
                    if (File.Exists(path) && Hash(File.ReadAllBytes(path)) == Hash(data[i])) continue;
                    string temp = path + ".tmp";
                    File.WriteAllBytes(temp, data[i]);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(temp, path);
                }
                return folder;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Where the unpacked copies go.</summary>
        public static string Root
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Platter"); }
        }

        /// <summary>What was embedded and where its source is, as written by the build (empty when nothing is embedded).</summary>
        public static string Info()
        {
            if (!Present) return "";
            return Encoding.UTF8.GetString(Read("BUILD-INFO.txt"));
        }

        static byte[] Read(string name)
        {
            using (Stream raw = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".gz"))
            {
                if (raw == null) throw new IOException(name + " is not embedded.");
                using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
                using (MemoryStream output = new MemoryStream())
                {
                    gz.CopyTo(output);
                    return output.ToArray();
                }
            }
        }

        static string Hash(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                StringBuilder hex = new StringBuilder();
                foreach (byte b in sha.ComputeHash(data)) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }
    }
}
