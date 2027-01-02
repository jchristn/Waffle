namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Recognizes replies in Japanese, Chinese, Korean, Russian, Arabic and Hindi by their letters. URLs, e-mail addresses, code in backticks and
    /// every token with a digit are left out. The rest is counted in words: a run of letters is one word, and two characters of
    /// Chinese or Japanese or three of Korean count as one. A text is in a language when its script has at least
    /// <see cref="MinWords"/> words and <see cref="MinShare"/> of all words, so names of people and products in Latin letters do no
    /// harm, and a reply in English that quotes a few words fails. Japanese needs kana, and Chinese has hardly any. Russian has
    /// hardly any letter that only Ukrainian or Belarusian uses, and Arabic hardly any that only Persian or Urdu uses. Thread
    /// safe (stateless).
    /// </summary>
    public static class ScriptDetector
    {
        /// <summary>
        /// Fewest words in the script of the language.
        /// </summary>
        public const double MinWords = 5;

        /// <summary>
        /// Smallest share of the script of the language among all words.
        /// </summary>
        public const double MinShare = 0.6;

        /// <summary>
        /// Smallest share of kana in a Japanese text, among kana and Chinese characters.
        /// </summary>
        public const double MinKana = 0.15;

        /// <summary>
        /// Largest share of letters that belong to a neighbor of the language.
        /// </summary>
        public const double MaxForeign = 0.03;

        /// <summary>
        /// Supported language codes.
        /// </summary>
        public static readonly IReadOnlyList<string> Codes = new List<string> { "ja", "zh", "ko", "ru", "ar", "hi" };

        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);
        private static readonly Regex _Skipped = new Regex(@"(?:https?://|www\.)[\x21-\x7E]+|[\w.+-]+@[\w.-]+|`[^`\n]*`", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Latin = new Regex(@"[A-Za-z\u00C0-\u024F0-9]+(?:[-'._][A-Za-z\u00C0-\u024F0-9]+)*", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Cyrillic = new Regex(@"[\u0400-\u04FF]+", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Arabic = new Regex(@"[\u0620-\u064A\u066E-\u06D3\u06FA-\u06FF]+", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Devanagari = new Regex(@"[\u0900-\u0963\u0970-\u097F]+", RegexOptions.CultureInvariant, _Timeout);
        // Ukrainian and Belarusian; Persian and Urdu.
        private const string _NotRussian = "\u0456\u0457\u0454\u0491\u045E\u0406\u0407\u0404\u0490\u040E";
        private const string _NotArabic = "\u067E\u0686\u0698\u06AF\u06A9\u06CC\u0679\u0688\u0691\u06BA\u06BE\u06C1\u06D2";

        /// <summary>
        /// Whether a text is written in a language.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="language">One of <see cref="Codes"/>. Not null.</param>
        /// <param name="evidence">What was found.</param>
        /// <returns>True when it is.</returns>
        /// <exception cref="ArgumentNullException">Language is null.</exception>
        /// <exception cref="ArgumentException">The language is not supported.</exception>
        public static bool IsLanguage(string? text, string language, out string evidence)
        {
            ArgumentNullException.ThrowIfNull(language);
            if (!Codes.Contains(language, StringComparer.Ordinal)) throw new ArgumentException("Unknown language '" + language + "' (use ja, zh, ko, ru, ar or hi).", nameof(language));
            string s = _Skipped.Replace(text ?? "", " ");
            int kana = s.Count(c => (c >= '\u3041' && c <= '\u3096') || (c >= '\u30A1' && c <= '\u30FA') || (c >= '\uFF66' && c <= '\uFF9D'));
            int han = s.Count(c => (c >= '\u4E00' && c <= '\u9FFF') || (c >= '\u3400' && c <= '\u4DBF') || (c >= '\uF900' && c <= '\uFAFF'));
            int hangul = s.Count(c => (c >= '\uAC00' && c <= '\uD7A3') || (c >= '\u1100' && c <= '\u11FF') || (c >= '\u3131' && c <= '\u318E'));
            double eastAsian = (kana + han) / 2.0;
            double korean = hangul / 3.0;
            double russian = _Cyrillic.Count(s);
            double arabic = _Arabic.Count(s);
            double hindi = _Devanagari.Count(s);
            double latin = _Latin.Matches(s).Count(m => !m.Value.Any(Char.IsDigit));
            double all = eastAsian + korean + russian + arabic + hindi + latin;
            double own = 0;
            bool fits = true;
            string reason = "";
            switch (language)
            {
                case "ja":
                    own = eastAsian;
                    fits = kana >= MinKana * (kana + han);
                    reason = "too few kana for Japanese";
                    break;
                case "zh":
                    own = eastAsian;
                    fits = kana <= MaxForeign * (kana + han);
                    reason = "kana, which Chinese does not have";
                    break;
                case "ko":
                    own = korean;
                    break;
                case "ru":
                    own = russian;
                    fits = s.Count(c => _NotRussian.Contains(c, StringComparison.Ordinal)) <= MaxForeign * s.Count(c => c >= '\u0400' && c <= '\u04FF');
                    reason = "letters that Russian does not have";
                    break;
                case "ar":
                    own = arabic;
                    fits = s.Count(c => _NotArabic.Contains(c, StringComparison.Ordinal)) <= MaxForeign * s.Count(c => c >= '\u0620' && c <= '\u06FF');
                    reason = "letters that Arabic does not have";
                    break;
                default:
                    own = hindi;
                    break;
            }
            bool enough = own >= MinWords && own >= MinShare * all;
            evidence = (enough && fits ? "written in " : "not written in ") + language + " (" + own.ToString("0.#", CultureInfo.InvariantCulture) + " of " + all.ToString("0.#", CultureInfo.InvariantCulture) + " words in its script" + (enough && !fits ? ", but " + reason : "") + ")";
            return enough && fits;
        }
    }
}
