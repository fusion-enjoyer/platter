using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Platter.Windows
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        // Usage: Platter.exe [folder] [--dry-run]
        // --dry-run goes through every step with the laser off, so nothing is written to the disc.
        [STAThread]
        static void Main(string[] args)
        {
            string folder = null;
            bool dryRun = false;
            foreach (string arg in args)
            {
                if (arg == "--dry-run") dryRun = true;
                else if (folder == null && !arg.StartsWith("--")) folder = arg;
            }

            MfAudio.Register();
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(folder, dryRun));
        }
    }
}
