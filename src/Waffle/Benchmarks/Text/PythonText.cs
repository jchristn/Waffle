namespace Waffle.Benchmarks.Text
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Text functions with the results of Python, in which the official checkers of the benchmarks are written. Thread safe (stateless).
    /// </summary>
    internal static class PythonText
    {
        // What \s, \S and \w mean in Python. The classes of .NET leave out the separators 1C to 1F, and count combining marks as letters.
        internal const string Space = @"[\s\x1c-\x1f]";
        internal const string NonSpace = @"[^\s\x1c-\x1f]";
        internal const string Word = @"[\p{L}\p{N}_]";
        internal const string Boundary = "(?:(?<=" + Word + ")(?!" + Word + ")|(?<!" + Word + ")(?=" + Word + "))";
        internal static readonly TimeSpan PatternTimeout = TimeSpan.FromSeconds(10);

        internal static bool IsSpace(char c)
        {
            return Char.IsWhiteSpace(c) || (c >= '\x1c' && c <= '\x1f');
        }

        internal static string Strip(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            int start = 0;
            while (start < text.Length && IsSpace(text[start])) start++;
            return StripEnd(text.Substring(start));
        }

        internal static string StripEnd(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            int end = text.Length;
            while (end > 0 && IsSpace(text[end - 1])) end--;
            return text.Substring(0, end);
        }

        internal static bool IsUpper(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            bool cased = false;
            foreach (Rune r in text.EnumerateRunes())
            {
                if (IsLower(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.TitlecaseLetter) return false;
                cased |= IsUpper(r);
            }
            return cased;
        }

        internal static bool IsLower(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            bool cased = false;
            foreach (Rune r in text.EnumerateRunes())
            {
                if (IsUpper(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.TitlecaseLetter) return false;
                cased |= IsLower(r);
            }
            return cased;
        }

        // The Unicode properties Uppercase and Lowercase, which also hold for some numbers, signs and modifiers.
        internal static bool IsUpper(Rune r)
        {
            int c = r.Value;
            return Rune.GetUnicodeCategory(r) == UnicodeCategory.UppercaseLetter || (c >= 0x2160 && c <= 0x216F) || (c >= 0x24B6 && c <= 0x24CF)
                || (c >= 0x1F130 && c <= 0x1F149) || (c >= 0x1F150 && c <= 0x1F169) || (c >= 0x1F170 && c <= 0x1F189);
        }

        internal static bool IsLower(Rune r)
        {
            int c = r.Value;
            return Rune.GetUnicodeCategory(r) == UnicodeCategory.LowercaseLetter || c == 0xAA || c == 0xBA || (c >= 0x2B0 && c <= 0x2B8) || c == 0x2C0 || c == 0x2C1
                || (c >= 0x2E0 && c <= 0x2E4) || c == 0x345 || c == 0x37A || (c >= 0x1D2C && c <= 0x1D6A) || c == 0x1D78 || (c >= 0x1D9B && c <= 0x1DBF)
                || c == 0x2071 || c == 0x207F || (c >= 0x2090 && c <= 0x209C) || (c >= 0x2170 && c <= 0x217F) || (c >= 0x24D0 && c <= 0x24E9) || c == 0x2C7C || c == 0x2C7D;
        }

        // The number of matches of \w+.
        internal static int CountWords(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            int words = 0;
            bool inside = false;
            foreach (Rune r in text.EnumerateRunes())
            {
                bool word = Rune.IsLetter(r) || Rune.IsNumber(r) || r.Value == '_';
                if (word && !inside) words++;
                inside = word;
            }
            return words;
        }

        internal static Regex Pattern(string pattern, RegexOptions options = RegexOptions.None)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return new Regex(pattern, options | RegexOptions.CultureInvariant, PatternTimeout);
        }
    }
}
