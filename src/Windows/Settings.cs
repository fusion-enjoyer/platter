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
        public const int MaxGap = 5;

        public int Speed = 10;
        public bool CdText = true;
        public bool Verify = true;
        public bool TestFirst;
        /// <summary>After a good test run, burn without asking (for when nobody waits at the computer).</summary>
        public bool AutoBurn;
        /// <summary>Seconds of silence between tracks, 0 to <see cref="MaxGap"/>.</summary>
        public int GapSeconds;
        public bool Eject = true;
        /// <summary>"en" or "tr". Starts as Turkish on a Turkish Windows, English everywhere else.</summary>
        public string Language = L.SystemTurkish ? "tr" : "en";
        /// <summary>Dark colours. Starts the way Windows is set for apps.</summary>
        public bool Dark = Theme.WindowsPrefersDark();
        public bool OptionsOpen;

        static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Platter"); }
        }

        static string FilePath
        {
            get { return Path.Combine(Folder, "settings.ini"); }
        }

        /// <summary>The burn history, next to the settings: %APPDATA%\Platter\history.txt.</summary>
        public static string HistoryPath
        {
            get { return Path.Combine(Folder, "history.txt"); }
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
                if (v.ContainsKey("gap") && int.TryParse(v["gap"], out n) && n >= 0 && n <= MaxGap) s.GapSeconds = n;
                s.CdText = Flag(v, "cdtext", s.CdText);
                s.Verify = Flag(v, "verify", s.Verify);
                s.TestFirst = Flag(v, "testfirst", s.TestFirst);
                s.AutoBurn = Flag(v, "autoburn", s.AutoBurn);
                s.Eject = Flag(v, "eject", s.Eject);
                s.OptionsOpen = Flag(v, "options", s.OptionsOpen);
                if (v.ContainsKey("language") && (v["language"] == "en" || v["language"] == "tr")) s.Language = v["language"];
                if (v.ContainsKey("theme") && (v["theme"] == "dark" || v["theme"] == "light")) s.Dark = v["theme"] == "dark";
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
                text.AppendLine("autoburn=" + (AutoBurn ? 1 : 0));
                text.AppendLine("gap=" + GapSeconds);
                text.AppendLine("eject=" + (Eject ? 1 : 0));
                text.AppendLine("language=" + Language);
                text.AppendLine("theme=" + (Dark ? "dark" : "light"));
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
