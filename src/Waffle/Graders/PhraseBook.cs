namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Phrase lists used for claim, refusal, question and abstention detection (suites/phrases.json). Entries are
    /// matched case-insensitively as substrings after quote normalization; an entry starting with "re:" is a regular
    /// expression. Thread safe for reads after construction.
    /// </summary>
    public class PhraseBook
    {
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
        /// Normalize quotes and whitespace so that phrase entries written with straight quotes match smart quotes.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Normalized text.</returns>
        public static string Normalize(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            if (String.IsNullOrEmpty(text)) return "";
            string s = text.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"');
            s = Regex.Replace(s, @"\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1));
            return s;
        }
    }
}
