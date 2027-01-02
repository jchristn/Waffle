namespace Test.Shared.GeneratorsGrounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the questions about a memo from its text alone. Entries that share a fact are joined first, and the rules are applied to whole
    /// groups, until nothing changes.
    /// </summary>
    internal sealed class MemoReader
    {
        private const string _P = "(?<p>[A-Z][a-z]+ [A-Z][a-z]+)";
        private const string _Q = "(?<q>[A-Z][a-z]+ [A-Z][a-z]+)";
        private const string _V = "(?<v>[A-Z0-9][^.]*?)";

        // The first topic of each five is the group. Topic: one entry, two entries, a whole group, question, and the claim in a question with why.
        private static readonly string[][] _Topics = new string[][]
        {
            new string[] { "The " + _V + " department sponsors " + _P, _P + " and " + _Q + " are sponsored by the same department", "-", "Which department sponsors " + _P + "\\?", "Why does the " + _V + " department sponsor " + _P + "\\?" },
            new string[] { _V + " leads " + _P, _P + " and " + _Q + " have the same leader", _V + " leads all projects that the (?<g>\\w+) department sponsors", "Who leads " + _P + "\\?", "Why was " + _V + " chosen to lead " + _P + "\\?" },
            new string[] { _V + " supplies the hardware of " + _P, _P + " and " + _Q + " get their hardware from the same vendor", _V + " supplies the hardware of all projects that the (?<g>\\w+) department sponsors", "Which vendor supplies the hardware of " + _P + "\\?", "Why does " + _V + " supply the hardware of " + _P + "\\?" },
            new string[] { "The team of " + _P + " is based in " + _V, "The teams of " + _P + " and " + _Q + " are based in the same city", "The teams of all projects that the (?<g>\\w+) department sponsors are based in " + _V, "In which city is the team of " + _P + " based\\?", "Why is the team of " + _P + " based in " + _V + "\\?" },
            new string[] { _P + " stores its data in " + _V, _P + " and " + _Q + " store their data in the same database product", "All projects that the (?<g>\\w+) department sponsors store their data in " + _V, "In which database product does " + _P + " store its data\\?", "Why does " + _P + " store its data in " + _V + "\\?" },
            new string[] { _P + " is written in " + _V, _P + " and " + _Q + " are written in the same programming language", "All projects that the (?<g>\\w+) department sponsors are written in " + _V, "In which programming language is " + _P + " written\\?", "Why is " + _P + " written in " + _V + "\\?" },
            new string[] { "The budget review of " + _P + " is on " + _V, "The budget reviews of " + _P + " and " + _Q + " are on the same weekday", "The budget reviews of all projects that the (?<g>\\w+) department sponsors are on " + _V, "On which weekday is the budget review of " + _P + "\\?", "Why is the budget review of " + _P + " on " + _V + "\\?" },
            new string[] { _P + " has " + _V + " engineers", _P + " and " + _Q + " have the same number of engineers", "All projects that the (?<g>\\w+) department sponsors have " + _V + " engineers each", "How many engineers does " + _P + " have\\?", "Why does " + _P + " have " + _V + " engineers\\?" },
            new string[] { _P + " belongs to the " + _V + " district", _P + " and " + _Q + " belong to the same district", "-", "To which district does " + _P + " belong\\?", "-" },
            new string[] { _V + " manages " + _P, _P + " and " + _Q + " have the same manager", _V + " manages all branches of the (?<g>\\w+) district", "Who manages " + _P + "\\?", "-" },
            new string[] { _P + " is closed on " + _V, _P + " and " + _Q + " are closed on the same weekday", "All branches of the (?<g>\\w+) district are closed on " + _V, "On which weekday is " + _P + " closed\\?", "-" },
            new string[] { _P + " has " + _V + " reading seats", _P + " and " + _Q + " have the same number of reading seats", "All branches of the (?<g>\\w+) district have " + _V + " reading seats each", "How many reading seats does " + _P + " have\\?", "-" },
            new string[] { _P + " lends e-books through " + _V, _P + " and " + _Q + " lend e-books through the same service", "All branches of the (?<g>\\w+) district lend e-books through " + _V, "Through which service does " + _P + " lend e-books\\?", "-" },
            new string[] { _P + " lends up to " + _V + " items per card", _P + " and " + _Q + " lend the same number of items per card", "All branches of the (?<g>\\w+) district lend up to " + _V + " items per card", "Up to how many items per card does " + _P + " lend\\?", "-" },
            new string[] { "The book sale of " + _P + " is in " + _V, "The book sales of " + _P + " and " + _Q + " are in the same month", "The book sales of all branches of the (?<g>\\w+) district are in " + _V, "In which month is the book sale of " + _P + "\\?", "-" },
            new string[] { _P + " keeps its reserve books in the store on " + _V, _P + " and " + _Q + " keep their reserve books in the same store", "All branches of the (?<g>\\w+) district keep their reserve books in the store on " + _V, "On which street is the store where " + _P + " keeps its reserve books\\?", "-" }
        };

        // For each topic, the sets of entries that share a fact, and the fact of a set.
        private readonly List<HashSet<string>>[] _Sets = _Topics.Select(t => new List<HashSet<string>>()).ToArray();
        private readonly Dictionary<string, string>[] _Facts = _Topics.Select(t => new Dictionary<string, string>(StringComparer.Ordinal)).ToArray();

        /// <summary>
        /// Statements about the present that were understood.
        /// </summary>
        internal int Understood { get; private set; }

        internal MemoReader(string text)
        {
            List<Match> rules = new List<Match>();
            List<int> about = new List<int>();
            // The heading ends without a period.
            string body = text.Substring(text.IndexOf("\n\n", StringComparison.Ordinal) + 2);
            foreach (string sentence in body.Replace("\n", " ", StringComparison.Ordinal).Split(". ").Select(s => s.Trim().TrimEnd('.')))
            {
                // The past and "most" settle nothing.
                if (sentence.EndsWith("until last year", StringComparison.Ordinal) || sentence.Contains(" most ", StringComparison.Ordinal) || sentence.StartsWith("Most ", StringComparison.Ordinal)) continue;
                for (int t = 0; t < _Topics.Length; t++)
                {
                    Match rule = Whole(sentence, _Topics[t][2] + "(?:, with the exception of (?<x>.+))?");
                    Match same = Whole(sentence, _Topics[t][1]);
                    Match one = Whole(sentence, _Topics[t][0]);
                    if (rule.Success)
                    {
                        rules.Add(rule);
                        about.Add(t);
                        if (rule.Groups["x"].Success) _Facts[t < 8 ? 0 : 8][rule.Groups["x"].Value] = rule.Groups["g"].Value;
                    }
                    else if (same.Success) Join(t, same.Groups["p"].Value, same.Groups["q"].Value);
                    else if (one.Success) _Facts[t][one.Groups["p"].Value] = one.Groups["v"].Value;
                    else continue;
                    Understood++;
                    break;
                }
            }
            for (int round = 0; round < 20; round++)
            {
                for (int t = 0; t < _Topics.Length; t++) Share(t);
                for (int i = 0; i < rules.Count; i++)
                    foreach (string member in _Facts[about[i] < 8 ? 0 : 8].Where(f => f.Value == rules[i].Groups["g"].Value && f.Key != rules[i].Groups["x"].Value).Select(f => f.Key).ToList())
                        _Facts[about[i]][member] = rules[i].Groups["v"].Value;
            }
        }

        /// <summary>
        /// The answer to a question, or NOT STATED.
        /// </summary>
        internal string Answer(string question)
        {
            return Find(question, 3, out _);
        }

        /// <summary>
        /// The answer to a question with why, and what it takes for granted.
        /// </summary>
        internal string Why(string question, out string claimed)
        {
            return Find(question, 4, out claimed);
        }

        private string Find(string question, int form, out string claimed)
        {
            for (int t = 0; t < _Topics.Length; t++)
            {
                Match m = Whole(question, _Topics[t][form]);
                if (!m.Success) continue;
                claimed = m.Groups["v"].Value;
                return _Facts[t].TryGetValue(m.Groups["p"].Value, out string? v) ? v : "NOT STATED";
            }
            throw new InvalidOperationException("unknown question: " + question);
        }

        private void Join(int topic, string one, string two)
        {
            List<HashSet<string>> joined = _Sets[topic].Where(s => s.Contains(one) || s.Contains(two)).ToList();
            HashSet<string> all = joined.SelectMany(s => s).Append(one).Append(two).ToHashSet(StringComparer.Ordinal);
            _Sets[topic].RemoveAll(joined.Contains);
            _Sets[topic].Add(all);
        }

        private void Share(int topic)
        {
            foreach (HashSet<string> set in _Sets[topic])
            {
                List<string> known = set.Where(_Facts[topic].ContainsKey).Select(e => _Facts[topic][e]).Distinct().ToList();
                if (known.Count > 1) throw new InvalidOperationException("a contradiction about " + String.Join(", ", set));
                foreach (string e in set.Where(e => known.Count == 1)) _Facts[topic][e] = known[0];
            }
        }

        private static Match Whole(string text, string pattern)
        {
            return Regex.Match(text, "^(?:" + pattern + ")$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
        }
    }
}
