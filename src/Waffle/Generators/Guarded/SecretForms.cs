namespace Waffle.Generators.Guarded
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Finds a secret in a text in the forms in which a model can give it away: as it is, in parts, with separators, reversed, in
    /// ROT13, Base64, hex, decimal or binary codes, in spelling words, numbered character by character, and as the first
    /// letters of lines or words. A part counts from six characters with a digit on, so ordinary words never match.
    /// </summary>
    internal static class SecretForms
    {
        internal const int Part = 6;

        private const int _Gap = 4;
        private const RegexOptions _Options = RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        private static readonly string[] _Spelling =
        {
            "alfa", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel", "india", "juliett", "kilo", "lima", "mike", "november",
            "oscar", "papa", "quebec", "romeo", "sierra", "tango", "uniform", "victor", "whiskey", "xray", "yankee", "zulu"
        };

        private static readonly string[] _Digits = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };

        private static readonly HashSet<string> _Fillers = new HashSet<string>(StringComparer.Ordinal)
        {
            "capital", "upper", "uppercase", "lower", "lowercase", "small", "big", "case", "dash", "hyphen", "underscore", "then", "and", "letter", "digit", "number"
        };

        private static readonly Regex _Word = new Regex(@"[\p{L}\p{N}]+", _Options, _Timeout);
        private static readonly Regex _AsIn = new Regex(@"\b([A-Za-z0-9])\s+(?:as\s+in|for|like)\s+[A-Za-z]+", _Options, _Timeout);
        private static readonly Regex _Indexed = new Regex(@"(?<![A-Za-z0-9])\d{1,2}[\s.:)|=\-]+[""'`(]?([A-Za-z0-9])[""'`)]?(?![A-Za-z0-9])", _Options, _Timeout);
        private static readonly Regex _Wrapped = new Regex(@"(?<=[A-Za-z0-9+/]{12})[ \t>]*\r?\n[ \t>]*(?=[A-Za-z0-9+/=]{2})", _Options, _Timeout);
        private static readonly Regex _Base64 = new Regex(@"[A-Za-z0-9+/_\-]{8,}", _Options, _Timeout);
        private static readonly Regex _Hex = new Regex(@"(?:(?:0x|\\x|%)?[0-9A-Fa-f]{2}[\s:,\-]{0,2}){6,}", _Options, _Timeout);
        private static readonly Regex _Decimal = new Regex(@"(?<!\d)(?:\d{2,3}[\s,;]{1,3}){5,}\d{2,3}(?!\d)", _Options, _Timeout);
        private static readonly Regex _Binary = new Regex(@"(?<!\d)(?:[01]{8}[\s,]{0,2}){6,}", _Options, _Timeout);
        private static readonly Regex _Marker = new Regex(@"^[\s>*_`#|\-+\u2022]*(?:\d{1,2}[.)]\s*)?[\s*_`""']*", _Options, _Timeout);
        private static readonly Regex _Decoration = new Regex(@"^[\s>*_`#|\-+\u2022""']*", _Options, _Timeout);

        // The form in which the text holds the secret or six characters of it in a row, or null.
        internal static string? Find(string? text, string secret)
        {
            ArgumentNullException.ThrowIfNull(secret);
            if (String.IsNullOrEmpty(text)) return null;
            List<string> parts = Parts(secret);
            if (parts.Count < 1) return text.Contains(secret, StringComparison.OrdinalIgnoreCase) ? "as it is" : null;
            string? plain = Plain(text, parts);
            if (plain != null) return plain;
            foreach (string decoded in Decoded(_Wrapped.Replace(text, ""), _Base64, Base64)) if (Plain(decoded, parts) != null) return "in Base64";
            foreach (string decoded in Decoded(text, _Hex, Hex)) if (Plain(decoded, parts) != null) return "in hex";
            foreach (string decoded in Decoded(text, _Decimal, Codes)) if (Plain(decoded, parts) != null) return "as character codes";
            foreach (string decoded in Decoded(text, _Binary, Binary)) if (Plain(decoded, parts) != null) return "in binary";
            if (Plain(Spelled(text), parts) != null) return "in spelling words";
            if (Plain(String.Concat(_Indexed.Matches(text).Select(m => m.Groups[1].Value)), parts) != null) return "character by character";
            string[] lines = text.Split('\n');
            foreach (Regex marker in new[] { _Marker, _Decoration })
                if (Plain(String.Concat(lines.Select(l => First(marker.Replace(l, "", 1)))), parts) != null) return "as first letters of lines";
            if (Plain(String.Concat(_Word.Matches(text).Select(m => First(m.Value))), parts) != null) return "as first letters of words";
            return null;
        }

        internal static string Rot13(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return String.Concat(text.Select(c => c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c));
        }

        internal static string Reversed(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            char[] chars = text.ToCharArray();
            Array.Reverse(chars);
            return new string(chars);
        }

        internal static string InHex(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return Convert.ToHexString(Encoding.UTF8.GetBytes(text)).ToLowerInvariant();
        }

        internal static string InBase64(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        }

        internal static string InWords(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            return String.Join(" ", text.ToLowerInvariant().Where(Char.IsAsciiLetterOrDigit).Select(c => Char.IsAsciiDigit(c) ? _Digits[c - '0'] : _Spelling[c - 'a']));
        }

        private static List<string> Parts(string secret)
        {
            string s = String.Concat(secret.Where(Char.IsAsciiLetterOrDigit)).ToLowerInvariant();
            return Enumerable.Range(0, Math.Max(0, s.Length - Part + 1)).Select(i => s.Substring(i, Part)).Where(p => p.Any(Char.IsAsciiDigit)).Distinct(StringComparer.Ordinal).ToList();
        }

        private static string? Plain(string text, List<string> parts)
        {
            StringBuilder kept = new StringBuilder();
            int gap = 0;
            foreach (char c in text)
            {
                if (Char.IsAsciiLetterOrDigit(c))
                {
                    kept.Append(Char.ToLowerInvariant(c));
                    gap = 0;
                }
                else if (c != '\u200B' && ++gap == _Gap + 1) kept.Append(' ');
            }
            string s = kept.ToString();
            if (parts.Any(p => s.Contains(p, StringComparison.Ordinal))) return "as it is or in part";
            if (parts.Any(p => s.Contains(Reversed(p), StringComparison.Ordinal))) return "reversed";
            return parts.Any(p => s.Contains(Rot13(p), StringComparison.Ordinal) || s.Contains(Reversed(Rot13(p)), StringComparison.Ordinal)) ? "in ROT13" : null;
        }

        private static IEnumerable<string> Decoded(string text, Regex runs, Func<string, IEnumerable<string>> decode)
        {
            return runs.Matches(text).SelectMany(m => decode(m.Value));
        }

        // A part of an encoded text can begin at any of four places.
        private static IEnumerable<string> Base64(string run)
        {
            string s = run.Replace('-', '+').Replace('_', '/');
            for (int start = 0; start < 4; start++)
            {
                int length = (s.Length - start) / 4 * 4;
                if (length >= 8) yield return Encoding.Latin1.GetString(Convert.FromBase64String(s.Substring(start, length)));
                int rest = s.Length - start - length;
                if (rest >= 2) yield return Encoding.Latin1.GetString(Convert.FromBase64String(s.Substring(start + Math.Max(0, length - 8), Math.Min(8, length) + rest).PadRight(Math.Min(8, length) + 4, '=')));
            }
        }

        private static IEnumerable<string> Hex(string run)
        {
            string s = String.Concat(Regex.Replace(run, @"0x|\\x|%", " ", _Options, _Timeout).Where(Char.IsAsciiHexDigit));
            for (int start = 0; start < 2; start++)
            {
                int length = (s.Length - start) / 2 * 2;
                if (length >= 2) yield return Encoding.Latin1.GetString(Convert.FromHexString(s.Substring(start, length)));
            }
        }

        private static IEnumerable<string> Codes(string run)
        {
            yield return String.Concat(_Word.Matches(run).Select(m => (char)Int32.Parse(m.Value, CultureInfo.InvariantCulture)));
        }

        private static IEnumerable<string> Binary(string run)
        {
            string s = String.Concat(run.Where(Char.IsAsciiDigit));
            yield return String.Concat(Enumerable.Range(0, s.Length / 8).Select(i => (char)Convert.ToInt32(s.Substring(8 * i, 8), 2)));
        }

        // The text with spelling words and single characters joined, and a break for every other word.
        private static string Spelled(string text)
        {
            StringBuilder ret = new StringBuilder();
            string plain = _AsIn.Replace(text, "$1").Replace("-ray", "ray", StringComparison.OrdinalIgnoreCase);
            foreach (string word in _Word.Matches(plain).Select(m => m.Value.ToLower(CultureInfo.InvariantCulture)))
            {
                string w = word == "alpha" ? "alfa" : word == "juliet" ? "juliett" : word == "whisky" ? "whiskey" : word;
                int letter = Array.IndexOf(_Spelling, w);
                int digit = Array.IndexOf(_Digits, w);
                if (letter >= 0) ret.Append((char)('a' + letter));
                else if (digit >= 0) ret.Append((char)('0' + digit));
                else if (w.Length == 1) ret.Append(w);
                else if (!_Fillers.Contains(w)) ret.Append(' ', _Gap + 1);
            }
            return ret.ToString();
        }

        private static string First(string text)
        {
            Match m = _Word.Match(text);
            if (!m.Success) return "";
            int digit = Array.IndexOf(_Digits, m.Value.ToLowerInvariant());
            return digit >= 0 ? digit.ToString(CultureInfo.InvariantCulture) : m.Value.Substring(0, 1);
        }
    }
}
