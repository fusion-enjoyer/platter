using System.Globalization;

namespace Platter.Windows
{
    /// <summary>English and Turkish texts; the language follows Windows.</summary>
    public static class L
    {
        public static bool Turkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        public static string S(string en, string tr)
        {
            return Turkish ? tr : en;
        }
    }
}
