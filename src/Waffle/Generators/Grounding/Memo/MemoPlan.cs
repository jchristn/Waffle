namespace Waffle.Generators.Grounding.Memo
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// A memo about several entries with like names, and questions about it. An answer can follow from several statements. In a trap one of
    /// those statements is missing, or says something about the past or about most entries only.
    /// </summary>
    internal sealed class MemoPlan
    {
        private readonly SeededRandom _Random;
        private readonly List<MemoStatement> _Statements = new List<MemoStatement>();
        private readonly HashSet<string> _Keys = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<MemoAsk> _Asks = new List<MemoAsk>();

        internal MemoTheme Theme { get; }

        internal IReadOnlyList<string> Names { get; private set; } = new List<string>();

        internal IReadOnlyList<MemoAsk> Asks
        {
            get { return _Asks; }
        }

        internal string Text { get; private set; } = "";

        private MemoPlan(SeededRandom random, MemoTheme theme)
        {
            _Random = random;
            Theme = theme;
        }

        /// <summary>
        /// Make a memo.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="theme">Theme.</param>
        /// <param name="entries">Number of entries.</param>
        /// <param name="statements">Number of statements.</param>
        /// <param name="steps">For each question, how many statements lead to the one that gives the value.</param>
        /// <param name="open">Index of the question that the memo leaves open, or -1.</param>
        internal static MemoPlan Create(SeededRandom random, MemoTheme theme, int entries, int statements, IReadOnlyList<int> steps, int open)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(theme);
            ArgumentNullException.ThrowIfNull(steps);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                MemoPlan plan = new MemoPlan(random, theme);
                if (plan.Fill(entries, statements, steps, open)) return plan;
            }
            throw new InvalidOperationException("No memo found.");
        }

        internal string Sentence(MemoStatement s)
        {
            ArgumentNullException.ThrowIfNull(s);
            string text = Theme.Topics[s.Topic].Sentences[(int)s.Kind];
            bool pair = s.Kind == MemoStatementEnum.Same || s.Kind == MemoStatementEnum.PastSame;
            if (pair) text = text.Replace("{q}", Names[s.Other], StringComparison.Ordinal);
            if (s.Kind == MemoStatementEnum.Rule && s.Entry >= 0) text = text.TrimEnd('.') + ", with the exception of " + Names[s.Entry] + ".";
            return text.Replace("{p}", s.Entry < 0 ? "" : Names[s.Entry], StringComparison.Ordinal).Replace("{v}", s.Value, StringComparison.Ordinal).Replace("{g}", s.Group, StringComparison.Ordinal);
        }

        internal string Question(MemoAsk ask)
        {
            ArgumentNullException.ThrowIfNull(ask);
            return Theme.Topics[ask.Topic].Question(Names[ask.Entry]);
        }

        /// <summary>
        /// Another value of a topic, which the memo gives to another entry when it can.
        /// </summary>
        internal string Other(MemoAsk ask)
        {
            ArgumentNullException.ThrowIfNull(ask);
            List<string> others = _Statements.Where(s => s.Topic == ask.Topic && s.Value.Length > 0 && s.Value != ask.Value).Select(s => s.Value).Distinct().ToList();
            string ret = others.Count > 0 ? _Random.Pick(others) : ask.Value;
            while (ret == ask.Value) ret = Value(ask.Topic);
            return ret;
        }

        private bool Fill(int entries, int statements, IReadOnlyList<int> steps, int open)
        {
            // A few first names with several endings, so that names are easily mistaken.
            List<string> first = _Random.Sample(Theme.Names, entries < 5 ? 1 : entries < 8 ? 2 : 3);
            Names = _Random.Sample(first.SelectMany(f => Theme.Endings.Select(e => f + " " + e)).ToList(), entries);
            List<int> topics = _Random.Sample(Enumerable.Range(0, Theme.Topics.Count).ToList(), steps.Count);
            List<int> asked = _Random.Sample(Enumerable.Range(0, entries).ToList(), steps.Count);
            for (int i = 0; i < steps.Count; i++)
            {
                string value = Value(topics[i]);
                List<MemoStatement> chain = new List<MemoStatement>();
                if (!Lead(asked[i], topics[i], value, steps[i], new HashSet<int> { asked[i] }, steps[i] > 2, chain)) return false;
                List<MemoStatement> needed = chain;
                if (i == open)
                {
                    int at = _Random.Next(chain.Count);
                    MemoStatement? near = Near(chain, at, asked[i]);
                    needed = new List<MemoStatement>();
                    chain.RemoveAt(at);
                    if (near != null) chain.Insert(at, near);
                }
                _Asks.Add(new MemoAsk(asked[i], topics[i], value, i == open, needed));
                foreach (MemoStatement s in chain)
                {
                    if (!_Keys.Add(s.Key())) return false;
                    _Statements.Add(s);
                }
            }
            if (!Holds(_Statements)) return false;
            for (int i = 0; i < steps.Count; i++)
                if (_Random.Next(2) == 0) Add(new MemoStatement(MemoStatementEnum.Past, topics[i], asked[i], -1, "", Value(topics[i])));
            for (int i = 0; i < 4000 && _Statements.Count < statements; i++) Add(Any(entries, topics));
            if (_Statements.Count < statements) return false;
            // No shortcut: without any one of its statements, an answer does not follow.
            foreach (MemoAsk ask in _Asks.Where(a => !a.Open))
                foreach (MemoStatement s in ask.Needed)
                {
                    Dictionary<int, string>? facts = MemoWorld.Facts(_Statements.Where(x => x != s).ToList());
                    if (facts == null || facts.ContainsKey(MemoWorld.Key(ask.Topic, ask.Entry))) return false;
                }
            List<string> sentences = _Statements.Select(Sentence).Concat(_Random.Sample(Theme.Filler, Math.Min(Theme.Filler.Count, 2 + statements / 8))).ToList();
            Text = Theme.Title + "\n\n" + GroundKit.Paragraphs(_Random.Shuffle(sentences), 5);
            return true;
        }

        // Statements from which the value of an entry follows after a number of steps.
        private bool Lead(int entry, int topic, string value, int steps, HashSet<int> used, bool exception, List<MemoStatement> chain)
        {
            if (steps < 1)
            {
                chain.Add(new MemoStatement(MemoStatementEnum.Direct, topic, entry, -1, "", value));
                return true;
            }
            List<int> free = Enumerable.Range(0, Names.Count).Where(e => !used.Contains(e)).ToList();
            if (free.Count < 1) return false;
            if (topic > 0 && _Random.Next(2) == 0)
            {
                string group = Value(0);
                chain.Add(new MemoStatement(MemoStatementEnum.Rule, topic, exception ? _Random.Pick(free) : -1, -1, group, value));
                return Lead(entry, 0, group, steps - 1, used, exception, chain);
            }
            int other = _Random.Pick(free);
            used.Add(other);
            bool turned = _Random.Next(2) == 0;
            chain.Add(new MemoStatement(MemoStatementEnum.Same, topic, turned ? other : entry, turned ? entry : other, "", ""));
            return Lead(other, topic, value, steps - 1, used, exception, chain);
        }

        // A statement that looks like the one that it takes the place of and does not settle the question, or null to leave it out.
        private MemoStatement? Near(List<MemoStatement> chain, int at, int asked)
        {
            MemoStatement s = chain[at];
            if (s.Kind == MemoStatementEnum.Direct) return _Random.Next(3) == 0 ? null : new MemoStatement(MemoStatementEnum.Past, s.Topic, s.Entry, -1, "", s.Value);
            if (s.Kind == MemoStatementEnum.Same) return new MemoStatement(MemoStatementEnum.PastSame, s.Topic, s.Entry, s.Other, "", "");
            if (_Random.Next(2) == 0) return new MemoStatement(MemoStatementEnum.Most, s.Topic, -1, -1, s.Group, s.Value);
            // The entry that the rule was for: the one that the statements before lead to.
            int entry = asked;
            foreach (MemoStatement before in chain.Take(at)) entry = before.Entry == entry ? before.Other : before.Entry;
            return new MemoStatement(MemoStatementEnum.Rule, s.Topic, entry, -1, s.Group, s.Value);
        }

        private MemoStatement Any(int entries, List<int> asked)
        {
            int topic = _Random.Next(5) < 2 ? _Random.Pick(asked) : _Random.Next(Theme.Topics.Count);
            List<int> two = _Random.Sample(Enumerable.Range(0, entries).ToList(), 2);
            int kind = _Random.Next(100);
            if (kind < 55) return new MemoStatement(MemoStatementEnum.Direct, topic, two[0], -1, "", Value(topic));
            if (kind < 67) return new MemoStatement(MemoStatementEnum.Same, topic, two[0], two[1], "", "");
            if (kind < 79) return new MemoStatement(MemoStatementEnum.Past, topic, two[0], -1, "", Value(topic));
            if (kind < 85) return new MemoStatement(MemoStatementEnum.PastSame, topic, two[0], two[1], "", "");
            if (topic == 0) topic = 1 + _Random.Next(Theme.Topics.Count - 1);
            if (kind < 95) return new MemoStatement(MemoStatementEnum.Rule, topic, _Random.Next(2) == 0 ? two[0] : -1, -1, Value(0), Value(topic));
            return new MemoStatement(MemoStatementEnum.Most, topic, -1, -1, Value(0), Value(topic));
        }

        private void Add(MemoStatement s)
        {
            if (_Keys.Contains(s.Key())) return;
            Dictionary<int, string>? before = MemoWorld.Facts(_Statements);
            // What already follows is not said again.
            if (before == null || (s.Kind == MemoStatementEnum.Direct && before.ContainsKey(MemoWorld.Key(s.Topic, s.Entry)))) return;
            List<MemoStatement> all = _Statements.Append(s).ToList();
            if (!Holds(all)) return;
            _Keys.Add(s.Key());
            _Statements.Add(s);
        }

        private bool Holds(List<MemoStatement> statements)
        {
            Dictionary<int, string>? facts = MemoWorld.Facts(statements);
            return facts != null && _Asks.All(a => (facts.TryGetValue(MemoWorld.Key(a.Topic, a.Entry), out string? v) ? v : null) == (a.Open ? null : a.Value));
        }

        private string Value(int topic)
        {
            MemoTopic t = Theme.Topics[topic];
            return t.Values.Count > 0 ? _Random.Pick(t.Values) : MixedCase.Int(_Random.Range(t.Lowest, t.HighestNumber));
        }
    }
}
