using System;
using System.Globalization;
using System.Text;

namespace Platter.Core
{
    /// <summary>Makes text safe for CD-Text, which stores single-byte characters only.</summary>
    public static class CdText
    {
        public const int MaxLength = 80;

        /// <summary>
        /// Strips accents, maps common punctuation to ASCII and replaces anything else with '?'.
        /// Quotes become apostrophes so the text can sit inside a quoted cue-sheet field.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder result = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (c == '"') { result.Append('\''); continue; }
                if (c >= 32 && c < 127) { result.Append(c); continue; }
                result.Append(Map(c));
            }
            string clean = result.ToString().Trim();
            if (clean.Length > MaxLength) clean = clean.Substring(0, MaxLength).TrimEnd();
            return clean;
        }

        static string Map(char c)
        {
            switch (c)
            {
                case 'ı': return "i";   // dotless i
                case 'İ': return "I";   // dotted capital I
                case 'ß': return "ss";
                case 'æ': return "ae";
                case 'Æ': return "AE";
                case 'ø': return "o";
                case 'Ø': return "O";
                case 'đ': return "d";
                case 'ł': return "l";
                case 'Ł': return "L";
                case '‘':
                case '’':
                case '“':
                case '”': return "'";
                case '–':
                case '—': return "-";
                case '…': return "...";
                case ' ': return " ";
                default:
                    return char.IsControl(c) ? "" : "?";
            }
        }
    }
}
