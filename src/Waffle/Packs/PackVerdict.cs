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
        /// The values of all verdict lines, each once, in order.
        /// </summary>
        internal static List<string> Values(IEnumerable<string> lines, string tag)
        {
            ArgumentNullException.ThrowIfNull(lines);
            List<string> ret = new List<string>();
            foreach (string line in lines)
            {
                string? value = ValueOf(line, tag);
                if (!String.IsNullOrEmpty(value) && !ret.Contains(value)) ret.Add(value);
            }
            return ret;
        }

        /// <summary>
        /// The declared word that a value stands for, or null.
        /// </summary>
        internal static string? Known(string? value, IReadOnlyList<string> words)
        {
            ArgumentNullException.ThrowIfNull(words);
            return value == null ? null : words.FirstOrDefault(w => Normalize(w) == Normalize(value));
        }

        /// <summary>
        /// The declared word an answer settles on. Two different verdicts are none: an answer that says both has not decided.
        /// </summary>
        internal static string? Settle(IEnumerable<string> values, IReadOnlyList<string> words)
        {
            ArgumentNullException.ThrowIfNull(values);
            List<string> found = values.Select(v => Known(v, words)).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
            return found.Count == 1 ? found[0] : null;
        }
    }
}
