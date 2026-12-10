using System.Globalization;

namespace Platter.Windows
{
    /// <summary>English and Turkish texts. The language follows Windows unless the user picks one in the options.</summary>
    public static class L
    {
        public static readonly bool SystemTurkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        public static bool Turkish = SystemTurkish;

        public static string S(string en, string tr)
        {
            return Turkish ? tr : en;
        }

        /// <summary>A percentage written the local way: "41%" or "%41".</summary>
        public static string Percent(double fraction)
        {
            int n = (int)(fraction * 100);
            return Turkish ? "%" + n : n + "%";
        }
    }
}
