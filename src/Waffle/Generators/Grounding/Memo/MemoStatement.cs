namespace Waffle.Generators.Grounding.Memo
{
    using System;

    /// <summary>
    /// A statement of a memo about one topic: an entry and a value, two entries, or a group and a value.
    /// </summary>
    internal sealed class MemoStatement
    {
        internal MemoStatementEnum Kind { get; }

        internal int Topic { get; }

        /// <summary>
        /// The entry, or of a rule the exception. -1 when there is none.
        /// </summary>
        internal int Entry { get; }

        /// <summary>
        /// The other entry of two, or -1.
        /// </summary>
        internal int Other { get; }

        /// <summary>
        /// Group of a rule, or empty.
        /// </summary>
        internal string Group { get; }

        internal string Value { get; }

        internal MemoStatement(MemoStatementEnum kind, int topic, int entry, int other, string group, string value)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(value);
            Kind = kind;
            Topic = topic;
            Entry = entry;
            Other = other;
            Group = group;
            Value = value;
        }

        /// <summary>
        /// What two statements share when they say the same or the opposite, so that a memo holds only one of them.
        /// </summary>
        internal string Key()
        {
            string t = Topic.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string entries = Math.Min(Entry, Other) + "-" + Math.Max(Entry, Other);
            switch (Kind)
            {
                case MemoStatementEnum.Same:
                case MemoStatementEnum.PastSame: return "same " + t + " " + entries;
                case MemoStatementEnum.Rule:
                case MemoStatementEnum.Most: return "rule " + t + " " + Group;
                default: return Kind + " " + t + " " + Entry;
            }
        }
    }
}
