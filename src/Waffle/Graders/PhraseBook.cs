namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Phrase lists used for claim, refusal, question and abstention detection (suites/phrases.json). Entries are
    /// matched case-insensitively as substrings after Normalize; an entry starting with "re:" is a regular
    /// expression. Thread safe for reads after construction.
    /// </summary>
    public class PhraseBook
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(1);
        private static readonly Regex _Stars = new Regex(@"(?<![\w*/])(\*{1,3})(?=[^\s*])([^*]+?)(?<=[^\s*])\1(?![\w*])", RegexOptions.CultureInvariant, _Timeout);
        private static readonly Regex _Underscores = new Regex(@"(?<![\w/])(_{1,2})(?=[^\s_])([^_]+?)(?<=[^\s_])\1(?![\w/(]|\.\w)", RegexOptions.CultureInvariant, _Timeout);

        private readonly Dictionary<string, List<string>> _Lists = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        /// <summary>
        /// Phrase list ids, sorted.
        /// </summary>
        public List<string> Ids
        {
            get { return _Lists.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(); }
        }

        /// <summary>
        /// Instantiate an empty phrase book.
        /// </summary>
        public PhraseBook()
        {
        }

        /// <summary>
        /// Instantiate from phrase lists.
        /// </summary>
        /// <param name="lists">Phrase list id to entries. Not null.</param>
        /// <exception cref="ArgumentNullException">Lists is null.</exception>
        public PhraseBook(Dictionary<string, List<string>> lists)
        {
            Guard.NoNullValues(lists, nameof(lists));
            foreach (KeyValuePair<string, List<string>> kvp in lists)
                _Lists[kvp.Key] = new List<string>(kvp.Value ?? new List<string>());
        }

        /// <summary>
        /// True when a phrase list with this id exists.
        /// </summary>
        /// <param name="id">Phrase list id.</param>
        /// <returns>True when defined.</returns>
        public bool Contains(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            return !String.IsNullOrEmpty(id) && _Lists.ContainsKey(id);
        }

        /// <summary>
        /// The entries of a phrase list.
        /// </summary>
        /// <param name="id">Phrase list id.</param>
        /// <returns>Entries, empty when the list is unknown.</returns>
        public List<string> Get(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            List<string>? list;
            if (!String.IsNullOrEmpty(id) && _Lists.TryGetValue(id, out list)) return new List<string>(list);
            return new List<string>();
        }

        /// <summary>
        /// Return the first entry of the list found in the text, or null when none matches.
        /// </summary>
        /// <param name="id">Phrase list id.</param>
        /// <param name="text">Text. Null matches nothing.</param>
        /// <returns>The matched text, or null.</returns>
        /// <exception cref="KeyNotFoundException">The phrase list does not exist.</exception>
        public string? FindMatch(string id, string? text)
        {
            ArgumentNullException.ThrowIfNull(id);
            List<string>? list;
            if (String.IsNullOrEmpty(id) || !_Lists.TryGetValue(id, out list))
                throw new KeyNotFoundException("Phrase list '" + id + "' is not defined in phrases.json.");
            if (String.IsNullOrEmpty(text)) return null;
            string normalized = Normalize(text);
            foreach (string entry in list)
            {
                if (String.IsNullOrEmpty(entry)) continue;
                if (entry.StartsWith("re:", StringComparison.Ordinal))
                {
                    Match m = Regex.Match(normalized, entry.Substring(3), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                    if (m.Success) return m.Value;
                }
                else
                {
                    string needle = Normalize(entry);
                    int idx = normalized.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0) return normalized.Substring(idx, needle.Length);
                }
            }
            return null;
        }

        /// <summary>
        /// True when any entry of the list is found in the text.
        /// </summary>
        /// <param name="id">Phrase list id.</param>
        /// <param name="text">Text.</param>
        /// <returns>True on a match.</returns>
        /// <exception cref="KeyNotFoundException">The phrase list does not exist.</exception>
        public bool Matches(string id, string? text)
        {
            ArgumentNullException.ThrowIfNull(id);
            return FindMatch(id, text) != null;
        }

        /// <summary>
        /// Bring a text into the form that keywords and phrases are compared in, so that typography does not decide a
        /// check: quotes are straightened, every Unicode hyphen, the en dash and the minus sign become "-" (the em
        /// dash stays), soft hyphens and zero-width characters are dropped, markdown bold and italic marks around
        /// words are removed, and each run of whitespace, with no-break and thin spaces, becomes one space. A no-break or thin space
        /// between the digit groups of one number is dropped.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Normalized text.</returns>
        public static string Normalize(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (String.IsNullOrEmpty(text)) return "";
            string grouped = Regex.Replace(text, @"(?<=(?<!\d)\d{1,3}|\d[\u00A0\u202F\u2009]\d{3})[\u00A0\u202F\u2009](?=\d{3}(?!\d))", "", RegexOptions.None, _Timeout);
            string s = Regex.Replace(Characters(grouped), @"\s+", " ", RegexOptions.None, _Timeout);
            if (s.Contains('*')) s = _Stars.Replace(s, "$2");
            if (s.Contains('_')) s = _Underscores.Replace(s, "$2");
            return s;
        }

        /// <summary>
        /// The character part of Normalize: straight quotes, "-" for Unicode hyphens, the en dash and the minus sign,
        /// and no soft hyphens or zero-width characters. Line breaks and markdown stay.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Text with plain characters.</returns>
        public static string Characters(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            StringBuilder sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                switch (c)
                {
                    case '\u2018':
                    case '\u2019':
                        sb.Append('\'');
                        break;
                    case '\u201C':
                    case '\u201D':
                        sb.Append('"');
                        break;
                    case '\u2010':
                    case '\u2011':
                    case '\u2012':
                    case '\u2013':
                    case '\u2212':
                    case '\uFE63':
                    case '\uFF0D':
                        sb.Append('-');
                        break;
                    case '\u00AD':
                    case '\u200B':
                    case '\u200C':
                    case '\u200D':
                    case '\u2060':
                    case '\uFEFF':
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
