namespace Waffle.Generators.Computed
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// Finds the answer line of a reply and reads its value in the forms that models write: bold, LaTeX, a unit after
    /// the number, an equation before it, typographic hyphens and spaces. Thread safe (stateless).
    /// </summary>
    internal static class AnswerReader
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Fraction = new Regex(@"\\[dt]?frac\s*\{\s*(-?[\d,]+(?:\.\d+)?)\s*\}\s*\{\s*(-?[\d,]+(?:\.\d+)?)\s*\}", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Command = new Regex(@"\\[a-zA-Z]+|\\[,;:!()\[\] ]", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Number = new Regex(@"(?<![\d.])(?:(?<![\p{L}\p{N})])[-+])?\d+(?:\.\d+)?(?:\s*/\s*\d+(?:\.\d+)?)?", RegexOptions.CultureInvariant, _Timeout);
        private static readonly string[] _Words = new string[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>
        /// The value of the last answer line, cleaned, or null. A tag that stands alone takes the next line that is not empty.
        /// </summary>
        internal static string? Find(string text, string tag)
        {
            Regex line = new Regex(@"(?<![\p{L}\p{N}])(?<t>" + Regex.Escape(tag) + @")\s*[*_`}]*\s*[:=]\s*(?<v>.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
            string? found = null;
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = line.Match(lines[i]);
                if (!m.Success) continue;
                string value = Clean(ResponseText.EndEmphasis(lines[i], m.Groups["t"].Index, tag.Length, m.Groups["v"].Index));
                for (int j = i + 1; value.Length < 1 && j < lines.Length; j++) value = Clean(lines[j]);
                if (value.Length > 0) found = value;
            }
            return found;
        }

        /// <summary>
        /// Text without markup, LaTeX commands and typographic characters.
        /// </summary>
        internal static string Clean(string value)
        {
            StringBuilder sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (c >= '\u2010' && c <= '\u2015' || c == '\u2212') sb.Append('-');
                else if (c == '\u2044' || c == '\u2215') sb.Append('/');
                else if (c == '\u2018' || c == '\u2019') sb.Append('\'');
                else if (c == '\u201c' || c == '\u201d') sb.Append('"');
                else if (c == '\u200b' || c == '\u2060' || c == '\ufeff') continue;
                // A thin space between digits separates thousands.
                else if ((c == '\u2009' || c == '\u202f') && sb.Length > 0 && Char.IsDigit(sb[^1])) sb.Append(',');
                else if (Char.IsWhiteSpace(c)) sb.Append(' ');
                else sb.Append(c);
            }
            string s = _Fraction.Replace(sb.ToString(), "$1/$2");
            s = s.Replace("\\approx", "\u2248", StringComparison.Ordinal).Replace("\\_", "_", StringComparison.Ordinal).Replace("{,}", ",", StringComparison.Ordinal);
            s = _Command.Replace(s, " ").Replace("$", "", StringComparison.Ordinal).Replace("{", "", StringComparison.Ordinal).Replace("}", "", StringComparison.Ordinal);
            s = Regex.Replace(s, @"\s+", " ", RegexOptions.CultureInvariant, _Timeout).Trim(' ', '*', '`', '"', '\'', '_', '<', '>');
            return s.TrimEnd('.', ';', ',', '!', ' ', '*', '`', '"');
        }

        /// <summary>
        /// The one number a cleaned value gives, as numerator and denominator; null when it gives none or several.
        /// </summary>
        internal static BigInteger[]? Number(string value)
        {
            // "12 + 30 = 42" ends in the answer, "13/36 (about 0.36)" starts with it.
            string s = value.Split('\u2248', '~')[0];
            string outside = Regex.Replace(s, @"\([^()]*\)", " ", RegexOptions.CultureInvariant, _Timeout);
            if (_Number.IsMatch(outside)) s = outside;
            s = s.Split('=', StringSplitOptions.RemoveEmptyEntries).LastOrDefault(p => p.Trim().Length > 0) ?? "";
            s = Regex.Replace(s, @"(?<=\d)[,_](?=\d{3}(?!\d))", "", RegexOptions.CultureInvariant, _Timeout);
            if (Regex.IsMatch(s, @"^\D*\d{1,3}( \d{3})+\D*$", RegexOptions.CultureInvariant, _Timeout)) s = Regex.Replace(s, @"(?<=\d) (?=\d)", "", RegexOptions.CultureInvariant, _Timeout);
            // The exponent of a unit is not a number of its own.
            s = Regex.Replace(s, @"(?<=\p{L})\s?\^\s?\d", "", RegexOptions.CultureInvariant, _Timeout);
            List<string> numbers = _Number.Matches(s).Select(m => m.Value).ToList();
            if (numbers.Count < 1)
            {
                int word = Array.IndexOf(_Words, s.Trim(' ', '.', '*').ToLowerInvariant());
                return word < 0 ? null : new BigInteger[] { word, 1 };
            }
            if (numbers.Count > 1) return null;
            string[] parts = numbers[0].Replace(" ", "", StringComparison.Ordinal).TrimStart('+').Split('/');
            string whole = parts[0];
            string below = parts.Length > 1 ? parts[1] : "1";
            BigInteger times = BigInteger.One;
            int belowPoint = below.IndexOf('.', StringComparison.Ordinal);
            if (belowPoint >= 0)
            {
                // 11/42.5 is 110/425.
                times = BigInteger.Pow(10, below.Length - belowPoint - 1);
                below = below.Remove(belowPoint, 1);
            }
            BigInteger bottom = BigInteger.Parse(below, CultureInfo.InvariantCulture);
            int point = whole.IndexOf('.', StringComparison.Ordinal);
            if (point >= 0)
            {
                bottom *= BigInteger.Pow(10, whole.Length - point - 1);
                whole = whole.Remove(point, 1);
            }
            if (Regex.IsMatch(s, @"\d\s?%", RegexOptions.CultureInvariant, _Timeout)) bottom *= 100;
            return bottom.IsZero ? null : new BigInteger[] { times * BigInteger.Parse(whole, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture), bottom };
        }

        /// <summary>
        /// Whether every form in which a cleaned value gives a number is right: a fraction exactly, a decimal number or percentage within
        /// a tolerance. "5 in 12", "5 of 12" and "5/12 or 41.67%" are read too.
        /// </summary>
        internal static bool IsNear(string value, BigInteger[] key, BigInteger[] tolerance)
        {
            string s = Regex.Replace(value, @"(?<=\d)\s*(?:in|out of|of)\s*(?=\d)", "/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            s = Regex.Replace(s, @"(?<=\d)\s*per\s?cent\b", "%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            // What stands before the last equals sign is the way to the result, or the name of it.
            s = s.Split('=', StringSplitOptions.RemoveEmptyEntries).LastOrDefault(p => p.Trim().Length > 0) ?? "";
            int found = 0;
            foreach (string part in Regex.Split(s, @"[\u2248~();]|\bor\b|,(?!\d{3}(?!\d))|\b(?:about|approximately|approx|roughly|i\.e)\b\.?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout))
            {
                if (!part.Any(Char.IsAsciiDigit)) continue;
                BigInteger[]? n = Number(part);
                if (n == null) return false;
                BigInteger bottom = n[1] * key[1];
                BigInteger apart = BigInteger.Abs(n[0] * key[1] - key[0] * n[1]);
                if (part.Contains('/', StringComparison.Ordinal) ? !apart.IsZero : apart * tolerance[1] > tolerance[0] * bottom) return false;
                found++;
            }
            return found > 0;
        }

        /// <summary>
        /// The options that a value names, in the order in which it names them. A longer option wins over a shorter one
        /// inside it.
        /// </summary>
        internal static List<string> Named(string value, IReadOnlyList<string> options)
        {
            Regex any = new Regex(@"(?<![\p{L}\p{N}])(?:" + String.Join("|", options.OrderByDescending(o => o.Length).Select(o => Regex.Escape(o).Replace("\\ ", "[ -]", StringComparison.Ordinal))) + @")(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
            return any.Matches(value).Select(m => options.First(o => String.Equals(o, m.Value.Replace('-', ' '), StringComparison.OrdinalIgnoreCase) || String.Equals(o, m.Value, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        /// <summary>
        /// Whether a value says that the facts do not settle the question.
        /// </summary>
        internal static bool Undetermined(string value)
        {
            // "7 (not determined by fact 2)" gives a number.
            return Regex.IsMatch(value, @"^\D*?(\b(not|cannot|can't|can not|un|in)[ -]?(be |uniquely |fully )*(determin(ed|able|ate)|determine|enough|sufficient|known|decidable|decided|unique)|\b(undetermined|indeterminate|unknown|insufficient|ambiguous|unanswerable)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        }
    }
}
