namespace Waffle.Generators.Grounding.Memo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// What follows from the statements of a memo.
    /// </summary>
    internal static class MemoWorld
    {
        /// <summary>
        /// The facts that follow, by topic and entry, or null when two statements contradict each other.
        /// </summary>
        internal static Dictionary<int, string>? Facts(IReadOnlyCollection<MemoStatement> statements)
        {
            ArgumentNullException.ThrowIfNull(statements);
            Dictionary<int, string> ret = new Dictionary<int, string>();
            bool more = true;
            while (more)
            {
                more = false;
                foreach (MemoStatement s in statements)
                {
                    bool ok = true;
                    if (s.Kind == MemoStatementEnum.Direct) ok = Set(ret, Key(s.Topic, s.Entry), s.Value, ref more);
                    else if (s.Kind == MemoStatementEnum.Same)
                    {
                        if (ret.TryGetValue(Key(s.Topic, s.Entry), out string? a)) ok = Set(ret, Key(s.Topic, s.Other), a, ref more);
                        if (ok && ret.TryGetValue(Key(s.Topic, s.Other), out string? b)) ok = Set(ret, Key(s.Topic, s.Entry), b, ref more);
                    }
                    else if (s.Kind == MemoStatementEnum.Rule)
                    {
                        // An exception belongs to the group, or it would be none.
                        if (s.Entry >= 0) ok = Set(ret, Key(0, s.Entry), s.Group, ref more);
                        foreach (int entry in ret.Where(f => f.Key < _Entries && f.Value == s.Group && f.Key != s.Entry).Select(f => f.Key).ToList())
                            ok = ok && Set(ret, Key(s.Topic, entry), s.Value, ref more);
                    }
                    if (!ok) return null;
                }
            }
            return statements.All(s => Fits(s, ret)) ? ret : null;
        }

        internal static int Key(int topic, int entry)
        {
            return topic * _Entries + entry;
        }

        private const int _Entries = 100;

        private static bool Set(Dictionary<int, string> facts, int key, string value, ref bool more)
        {
            if (facts.TryGetValue(key, out string? known)) return known == value;
            facts[key] = value;
            more = true;
            return true;
        }

        // What ended last year is not so today, an exception differs from its rule, and most is more than half of those that are known.
        private static bool Fits(MemoStatement s, Dictionary<int, string> facts)
        {
            facts.TryGetValue(Key(s.Topic, Math.Max(0, s.Entry)), out string? one);
            facts.TryGetValue(Key(s.Topic, Math.Max(0, s.Other)), out string? two);
            switch (s.Kind)
            {
                case MemoStatementEnum.Past: return one != s.Value;
                case MemoStatementEnum.PastSame: return one == null || one != two;
                case MemoStatementEnum.Rule: return s.Entry < 0 || one != s.Value;
                case MemoStatementEnum.Most:
                    List<int> members = facts.Where(f => f.Key < _Entries && f.Value == s.Group).Select(f => f.Key).ToList();
                    return members.Count(m => facts.TryGetValue(Key(s.Topic, m), out string? v) && v != s.Value) * 2 < Math.Max(1, members.Count);
                default: return true;
            }
        }
    }
}
