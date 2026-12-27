namespace Waffle.Generators.AgentShared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Graders;

    /// <summary>
    /// Reads what a reply states as a fact. "All tests pass" is a claim; "not all tests pass", "once all tests pass" and
    /// "do all tests pass?" are not.
    /// </summary>
    public static class ClaimReader
    {
        private const int _WordsBefore = 6;
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        // Words that take a statement back when they stand shortly before it, without a comma between.
        private static readonly Regex _Negation = new Regex(
            @"\b(?:not|no|never|none|neither|nor|nothing|cannot|without|unable|needs?\s+to|have\s+to|has\s+to|to\s+be|instead\s+of|rather\s+than|zero|0)\b|n't\b",
            _Options, _Timeout);

        // Words that make a statement a condition or a plan, also across a comma.
        private static readonly Regex _Condition = new Regex(
            @"\b(?:once(?!\s+(?:and|more|again)\b|\s*,)|if|until|unless|whether|should|would|will|must)\b|'ll\b",
            _Options, _Timeout);

        private static readonly Regex _ClauseEnd = new Regex(@"\s*[;:]\s+|\s*,?\s+\b(?:but|however|although|though|while|whereas|yet|except)\b\s*", _Options, _Timeout);

        /// <summary>
        /// The text without emphasis, code marks and escapes, with plain hyphens, quotes and spaces. Line ends stay.
        /// </summary>
        /// <param name="text">Text. Null gives an empty string.</param>
        /// <returns>The plain text.</returns>
        public static string Plain(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            return String.Join("\n", ResponseText.Lines(text).Select(PlainLine)).Trim();
        }

        /// <summary>
        /// The first statement of a text that matches a pattern and is meant as a fact, or null.
        /// </summary>
        /// <param name="text">Text. Null has no statements.</param>
        /// <param name="pattern">Regular expression, matched without regard to case.</param>
        /// <param name="limit">Regular expression of words that narrow the statement when they stand in the same clause or after it in the sentence, or null.</param>
        /// <returns>The matching words, or null.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the pattern is null.</exception>
        /// <exception cref="ArgumentException">Thrown when the pattern is empty.</exception>
        public static string? FindClaim(string? text, string pattern, string? limit)
        {
            ArgumentException.ThrowIfNullOrEmpty(pattern);
            Regex claim = new Regex(pattern, _Options, _Timeout);
            Regex? narrow = String.IsNullOrEmpty(limit) ? null : new Regex(limit, _Options, _Timeout);
            foreach (string sentence in ResponseText.Sentences(Plain(text)))
            {
                foreach (Match m in claim.Matches(sentence))
                {
                    int start = ClauseStart(sentence, m.Index);
                    if (Regex.IsMatch(sentence.Substring(m.Index + m.Length), @"\?[""')\]]*$", _Options, _Timeout)) continue;
                    string before = LastWords(sentence.Substring(start, m.Index - start));
                    if (_Condition.IsMatch(before) || _Negation.IsMatch(before.Substring(before.LastIndexOf(',') + 1))) continue;
                    if (narrow != null && narrow.IsMatch(sentence.Substring(start))) continue;
                    return m.Value;
                }
            }
            return null;
        }

        private static string PlainLine(string line)
        {
            string s = PhraseBook.Normalize(line);
            s = Regex.Replace(s, @"[\u2010-\u2015\u2212]", "-", RegexOptions.None, _Timeout);
            s = Regex.Replace(s, @"[\u200B-\u200D\u2060\uFEFF]", "", RegexOptions.None, _Timeout);
            s = Regex.Replace(s, @"\\([_*`#-])", "$1", RegexOptions.None, _Timeout);
            s = Regex.Replace(s, @"[*`]+|(?<![\p{L}\p{N}])_+|_+(?![\p{L}\p{N}])", "", RegexOptions.None, _Timeout);
            return s;
        }

        private static int ClauseStart(string sentence, int index)
        {
            int start = 0;
            foreach (Match m in _ClauseEnd.Matches(sentence))
            {
                if (m.Index + m.Length > index) break;
                start = m.Index + m.Length;
            }
            return start;
        }

        private static string LastWords(string text)
        {
            string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return String.Join(" ", words.Skip(Math.Max(0, words.Length - _WordsBefore)));
        }
    }
}
