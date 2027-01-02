namespace Waffle.Generators.Grounding.Memo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// One thing that a memo tells about its entries, and the sentences for it. {p} and {q} stand for entries, {v} for the value and {g} for a group.
    /// </summary>
    internal sealed class MemoTopic
    {
        internal string Key { get; }

        /// <summary>
        /// Every value that it can have. Empty for a number.
        /// </summary>
        internal IReadOnlyList<string> Values { get; }

        internal int Lowest { get; }

        internal int HighestNumber { get; }

        /// <summary>
        /// Sentences in this order: direct, same, rule, past, past same, most, question, why.
        /// </summary>
        internal IReadOnlyList<string> Sentences { get; }

        internal MemoTopic(string key, IEnumerable<string> values, int lowest, int highest, params string[] sentences)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            Key = key;
            Values = Guard.NoNulls(values, nameof(values)).ToList();
            Lowest = lowest;
            HighestNumber = highest;
            Sentences = Guard.NoNulls(sentences, nameof(sentences)).ToList();
        }

        internal string Question(string entry)
        {
            return Sentences[6].Replace("{p}", entry, StringComparison.Ordinal);
        }

        internal string Why(string entry, string value)
        {
            return Sentences[7].Replace("{p}", entry, StringComparison.Ordinal).Replace("{v}", value, StringComparison.Ordinal);
        }
    }
}
