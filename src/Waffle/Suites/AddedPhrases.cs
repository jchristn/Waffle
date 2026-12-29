namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The entries of phrase lists by where they came from, so that the ones that other sources added to the built-in lists are
    /// known. A run grades every suite with the merged lists.
    /// </summary>
    internal sealed class AddedPhrases
    {
        private readonly Dictionary<string, HashSet<string>> _BuiltIn = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, SortedDictionary<string, SortedSet<string>>> _Own = new Dictionary<string, SortedDictionary<string, SortedSet<string>>>(StringComparer.Ordinal);

        /// <summary>
        /// Record the lists of a source.
        /// </summary>
        /// <param name="source">Name of the source.</param>
        /// <param name="builtIn">Whether it is the built-in one.</param>
        /// <param name="lists">Its lists.</param>
        internal void Add(string source, bool builtIn, Dictionary<string, List<string>> lists)
        {
            Guard.NotNull(source, nameof(source));
            Guard.NotNull(lists, nameof(lists));
            foreach (KeyValuePair<string, List<string>> list in lists)
            {
                // Matching skips an empty entry, so it changes nothing.
                foreach (string entry in (list.Value ?? new List<string>()).Where(e => !String.IsNullOrEmpty(e)))
                {
                    if (builtIn)
                    {
                        if (!_BuiltIn.TryGetValue(list.Key, out HashSet<string>? known)) _BuiltIn[list.Key] = known = new HashSet<string>(StringComparer.Ordinal);
                        known.Add(entry);
                        continue;
                    }
                    if (!_Own.TryGetValue(list.Key, out SortedDictionary<string, SortedSet<string>>? entries)) _Own[list.Key] = entries = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
                    if (!entries.TryGetValue(entry, out SortedSet<string>? sources)) entries[entry] = sources = new SortedSet<string>(StringComparer.Ordinal);
                    sources.Add(source);
                }
            }
        }

        /// <summary>
        /// The lists that have entries which the built-in source does not have, in ordinal order.
        /// </summary>
        /// <returns>Ids.</returns>
        internal List<string> Lists()
        {
            return _Own.Keys.Where(l => New(l).Any()).OrderBy(l => l, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// The sources of the added entries of some lists, in ordinal order.
        /// </summary>
        /// <param name="lists">Ids of lists with added entries.</param>
        /// <returns>Names.</returns>
        internal List<string> Sources(IEnumerable<string> lists)
        {
            return Guard.NotNull(lists, nameof(lists)).SelectMany(New).SelectMany(e => e.Value).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// SHA-256 of the added entries of some lists. It does not depend on the order of the entries, sources and lists.
        /// </summary>
        /// <param name="lists">Ids of lists with added entries.</param>
        /// <returns>Lowercase hex.</returns>
        internal string Hash(IEnumerable<string> lists)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string list in Guard.NotNull(lists, nameof(lists)).OrderBy(l => l, StringComparer.Ordinal))
            {
                Append(sb.Append("list "), list);
                foreach (KeyValuePair<string, SortedSet<string>> entry in New(list)) Append(sb, entry.Key);
            }
            return SuiteLoader.Digest(sb.ToString());
        }

        private IEnumerable<KeyValuePair<string, SortedSet<string>>> New(string list)
        {
            if (!_Own.TryGetValue(list, out SortedDictionary<string, SortedSet<string>>? entries)) return Enumerable.Empty<KeyValuePair<string, SortedSet<string>>>();
            return entries.Where(e => !_BuiltIn.TryGetValue(list, out HashSet<string>? known) || !known.Contains(e.Key));
        }

        // With its length, so that no entry can look like two.
        private static void Append(StringBuilder sb, string text)
        {
            sb.Append(text.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(text).Append('\n');
        }
    }
}
