using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Platter.Windows
{
    /// <summary>Light and dark colours for every part of the window.</summary>
    public class Theme
    {
        public bool Dark;
        public Color Back, Surface, Raised, Text, Muted, Faint, Border, Hover, Selection, SelectionText;
        public Color Accent, Danger, Success, Warning, Primary, PrimaryText, Track;
        /// <summary>Soft backgrounds for the status card.</summary>
        public Color SuccessBack, DangerBack, NeutralBack;

        public static readonly Theme Light = new Theme
        {
            Dark = false,
            Back = Color.White,
            Surface = Color.White,
            Raised = Color.FromArgb(246, 246, 248),
            Text = Color.FromArgb(32, 33, 36),
            Muted = Color.FromArgb(105, 107, 113),
            Faint = Color.FromArgb(150, 152, 158),
            Border = Color.FromArgb(216, 218, 222),
            Hover = Color.FromArgb(243, 244, 246),
            Selection = Color.FromArgb(253, 240, 219),
            SelectionText = Color.FromArgb(32, 33, 36),
            Accent = Color.FromArgb(232, 162, 58),
            Danger = Color.FromArgb(190, 35, 35),
            Success = Color.FromArgb(46, 125, 50),
            Warning = Color.FromArgb(196, 120, 20),
            Primary = Color.FromArgb(32, 33, 36),
            PrimaryText = Color.White,
            Track = Color.FromArgb(230, 231, 234),
            SuccessBack = Color.FromArgb(232, 245, 233),
            DangerBack = Color.FromArgb(253, 236, 234),
            NeutralBack = Color.FromArgb(244, 245, 247),
        };

        public static readonly Theme DarkTheme = new Theme
        {
            Dark = true,
            Back = Color.FromArgb(30, 31, 34),
            Surface = Color.FromArgb(38, 39, 43),
            Raised = Color.FromArgb(46, 47, 52),
            Text = Color.FromArgb(232, 233, 236),
            Muted = Color.FromArgb(160, 162, 168),
            Faint = Color.FromArgb(118, 120, 126),
            Border = Color.FromArgb(62, 64, 70),
            Hover = Color.FromArgb(48, 49, 54),
            Selection = Color.FromArgb(78, 60, 32),
            SelectionText = Color.FromArgb(245, 236, 222),
            Accent = Color.FromArgb(240, 172, 72),
            Danger = Color.FromArgb(240, 110, 100),
            Success = Color.FromArgb(110, 200, 120),
            Warning = Color.FromArgb(240, 172, 72),
            Primary = Color.FromArgb(236, 236, 238),
            PrimaryText = Color.FromArgb(30, 31, 34),
            Track = Color.FromArgb(58, 60, 66),
            SuccessBack = Color.FromArgb(30, 52, 36),
            DangerBack = Color.FromArgb(64, 34, 34),
            NeutralBack = Color.FromArgb(44, 45, 50),
        };

        /// <summary>True when Windows is set to dark mode for apps.</summary>
        public static bool WindowsPrefersDark()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch (Exception) { return false; }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>Makes the title bar dark or light (Windows 10 20H1 and later; older versions ignore it).</summary>
        public static void TitleBar(Form form, bool dark)
        {
            if (!form.IsHandleCreated) return;
            int on = dark ? 1 : 0;
            try
            {
                if (DwmSetWindowAttribute(form.Handle, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref on, 4); // earlier Windows 10 builds
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }
}
