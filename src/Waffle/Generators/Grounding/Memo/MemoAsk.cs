namespace Waffle.Generators.Grounding.Memo
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A question about one fact of a memo: what the answer is, or would be, and the statements that it rests on.
    /// </summary>
    internal sealed class MemoAsk
    {
        internal int Entry { get; }

        internal int Topic { get; }

        /// <summary>
        /// The answer. Of an open question, the value that a careless reader takes.
        /// </summary>
        internal string Value { get; }

        /// <summary>
        /// True when the memo does not settle the question.
        /// </summary>
        internal bool Open { get; }

        /// <summary>
        /// The statements that lead to the answer. Each of them is needed.
        /// </summary>
        internal IReadOnlyList<MemoStatement> Needed { get; }

        internal MemoAsk(int entry, int topic, string value, bool open, IReadOnlyList<MemoStatement> needed)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(needed);
            Entry = entry;
            Topic = topic;
            Value = value;
            Open = open;
            Needed = needed;
        }
    }
}
