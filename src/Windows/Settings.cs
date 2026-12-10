using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Platter.Windows
{
    /// <summary>The options the user picked, kept in %APPDATA%\Platter\settings.ini between runs.</summary>
    public class Settings
    {
        public static readonly int[] Speeds = { 0, 4, 8, 10, 16, 24 };

        public int Speed = 10;
        public bool CdText = true;
        public bool Verify = true;
        public bool TestFirst;
        public int GapSeconds;
        public bool Eject = true;
        /// <summary>"auto", "en" or "tr".</summary>
        public string Language = "auto";
        public bool OptionsOpen;

        static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Platter");
                return Path.Combine(dir, "settings.ini");
            }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                Dictionary<string, string> v = new Dictionary<string, string>();
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) v[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                int n;
                if (v.ContainsKey("speed") && int.TryParse(v["speed"], out n) && Array.IndexOf(Speeds, n) >= 0) s.Speed = n;
                if (v.ContainsKey("gap") && int.TryParse(v["gap"], out n) && (n == 0 || n == 2)) s.GapSeconds = n;
                s.CdText = Flag(v, "cdtext", s.CdText);
                s.Verify = Flag(v, "verify", s.Verify);
                s.TestFirst = Flag(v, "testfirst", s.TestFirst);
                s.Eject = Flag(v, "eject", s.Eject);
                s.OptionsOpen = Flag(v, "options", s.OptionsOpen);
                if (v.ContainsKey("language") && (v["language"] == "en" || v["language"] == "tr" || v["language"] == "auto")) s.Language = v["language"];
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                StringBuilder text = new StringBuilder();
                text.AppendLine("speed=" + Speed);
                text.AppendLine("cdtext=" + (CdText ? 1 : 0));
                text.AppendLine("verify=" + (Verify ? 1 : 0));
                text.AppendLine("testfirst=" + (TestFirst ? 1 : 0));
                text.AppendLine("gap=" + GapSeconds);
                text.AppendLine("eject=" + (Eject ? 1 : 0));
                text.AppendLine("language=" + Language);
                text.AppendLine("options=" + (OptionsOpen ? 1 : 0));
                File.WriteAllText(FilePath, text.ToString(), Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static bool Flag(Dictionary<string, string> v, string key, bool fallback)
        {
            string value;
            if (!v.TryGetValue(key, out value)) return fallback;
            return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
