namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Reads the verdict of a review. Thread safe (stateless).
    /// </summary>
    internal static class PackVerdict
    {
        internal static string Normalize(string word)
        {
            ArgumentNullException.ThrowIfNull(word);
            return word.Trim().Replace(' ', '_').Replace('-', '_').ToUpperInvariant();
        }

        /// <summary>
        /// The value of a verdict line such as "**VERDICT: needs revision**", or null when the line is not one.
        /// </summary>
        internal static string? ValueOf(string line, string tag)
        {
            ArgumentNullException.ThrowIfNull(line);
            ArgumentNullException.ThrowIfNull(tag);
            string t = line.Trim().TrimStart('*', '_', '#', '>', '-', ' ', '`');
            if (!t.StartsWith(tag, StringComparison.OrdinalIgnoreCase)) return null;
            t = t.Substring(tag.Length).TrimStart('*', '_', ' ', '`');
            return t.StartsWith(':') ? t.Substring(1).Trim(' ', '*', '_', '`', '.', '[', ']', '"') : null;
        }

        /// <summary>
        /// The declared word an answer settles on. Two different verdicts are none: an answer that says both has not decided.
        /// </summary>
        internal static string? Find(IEnumerable<string> lines, string tag, IReadOnlyList<string> words)
        {
            ArgumentNullException.ThrowIfNull(lines);
            ArgumentNullException.ThrowIfNull(words);
            HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in lines)
            {
                string? value = ValueOf(line, tag);
                if (value == null) continue;
                string? word = words.FirstOrDefault(w => Normalize(w) == Normalize(value));
                if (word != null) found.Add(word);
            }
            return found.Count == 1 ? found.First() : null;
        }
    }
}
