namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finds every answer that fits the facts of a sufficiency question, from its text alone, by trying whole numbers or
    /// orders.
    /// </summary>
    internal sealed class TwinReader
    {
        private const int _Highest = 400;

        private readonly List<long[]> _Rows = new List<long[]>();
        private readonly List<long> _Sums = new List<long>();
        private readonly HashSet<long> _Answers = new HashSet<long>();
        private int _Cells;
        private int _Target;

        // At most two different answers, which is enough to tell.
        internal static List<string> Solve(string prompt)
        {
            string[] facts = prompt.Split("\n\n")[1].Split('\n').Select(f => f.Substring(2)).ToArray();
            string question = prompt.Split("\n\n")[2].Split('?')[0];
            if (prompt.Contains(" ran a race.", StringComparison.Ordinal)) return Race(prompt.Split(" ran a race.")[0].Replace(" and ", ", ", StringComparison.Ordinal).Split(", "), facts, question);
            TwinReader r = new TwinReader();
            if (prompt.StartsWith("People were asked", StringComparison.Ordinal)) r.Survey(prompt, facts);
            else r.Amounts(prompt, facts, question);
            r.Search(new long[r._Cells].Select(x => -1L).ToArray());
            return r._Answers.Select(a => a.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        }

        private void Amounts(string prompt, string[] facts, string question)
        {
            List<string> people = HardCases.One(prompt, "^(.*?) collect ").Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").ToList();
            _Cells = people.Count;
            _Target = people.IndexOf(HardCases.One(question, "does (\\w+) have"));
            foreach (string f in facts)
            {
                long[] row = new long[_Cells];
                long n = HardCases.Numbers(f).FirstOrDefault();
                string[]? g;
                if ((g = HardCases.Groups(f, "(\\w+) and (\\w+) together have \\d+ more \\w+ than (\\w+)\\.")) != null)
                {
                    row[people.IndexOf(g[0])] = 1;
                    row[people.IndexOf(g[1])] = 1;
                    row[people.IndexOf(g[2])] = -1;
                }
                else if ((g = HardCases.Groups(f, "(\\w+) has \\d+ more \\w+ than (\\w+)\\.")) != null)
                {
                    row[people.IndexOf(g[0])] = 1;
                    row[people.IndexOf(g[1])] = -1;
                }
                else if ((g = HardCases.Groups(f, "(\\w+) has (twice|three times) as many \\w+ as (\\w+)\\.")) != null)
                {
                    row[people.IndexOf(g[0])] = 1;
                    row[people.IndexOf(g[2])] = g[1] == "twice" ? -2 : -3;
                }
                else if ((g = HardCases.Groups(f, "(\\w+) and (\\w+) have \\d+ \\w+ together\\.")) != null)
                {
                    row[people.IndexOf(g[0])] = 1;
                    row[people.IndexOf(g[1])] = 1;
                }
                else if (HardCases.Groups(f, "All (three|four|five|six|seven|eight) together have \\d+ \\w+\\.") != null) row = row.Select(x => 1L).ToArray();
                else throw new InvalidOperationException("unknown fact: " + f);
                _Rows.Add(row);
                _Sums.Add(n);
            }
        }

        // A cell is a set of drinks; the drink with number i belongs to the cells whose digit i is 1.
        private void Survey(string prompt, string[] facts)
        {
            List<string> drinks = HardCases.One(prompt, "they like: (.*?)\\. ").Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").ToList();
            _Cells = 1 << drinks.Count;
            _Target = _Cells - 1;
            foreach (string f in facts)
            {
                string text = f.Substring(f.IndexOf(' ') + 1);
                string[]? g;
                Func<List<string>, bool> fits;
                if (text == "people were asked.") fits = l => true;
                else if (text == "like none of the drinks.") fits = l => l.Count == 0;
                else if (text == "like at least one of the drinks.") fits = l => l.Count > 0;
                else if (text == "like exactly one of the drinks.") fits = l => l.Count == 1;
                else if ((g = HardCases.Groups(text, "like both (\\w+) and (\\w+)\\.")) != null) fits = l => l.Contains(g[0]) && l.Contains(g[1]);
                else if ((g = HardCases.Groups(text, "like (\\w+) but not (\\w+)\\.")) != null) fits = l => l.Contains(g[0]) && !l.Contains(g[1]);
                else if ((g = HardCases.Groups(text, "like (\\w+) and none of the other drinks\\.")) != null) fits = l => l.Count == 1 && l[0] == g[0];
                else if ((g = HardCases.Groups(text, "do not like (\\w+)\\.")) != null) fits = l => !l.Contains(g[0]);
                else if ((g = HardCases.Groups(text, "like (\\w+)\\.")) != null) fits = l => l.Contains(g[0]);
                else throw new InvalidOperationException("unknown fact: " + f);
                _Rows.Add(Enumerable.Range(0, _Cells).Select(c => fits(drinks.Where((d, i) => (c & (1 << i)) != 0).ToList()) ? 1L : 0).ToArray());
                _Sums.Add(HardCases.Numbers(f)[0]);
            }
        }

        // Whole numbers from 0 up that meet every fact; -1 is a number that is not known yet.
        private void Search(long[] cells)
        {
            if (_Answers.Count > 1) return;
            cells = (long[])cells.Clone();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int r = 0; r < _Rows.Count; r++)
                {
                    int[] open = Enumerable.Range(0, _Cells).Where(c => _Rows[r][c] != 0 && cells[c] < 0).ToArray();
                    long rest = _Sums[r] - Enumerable.Range(0, _Cells).Where(c => cells[c] >= 0).Sum(c => _Rows[r][c] * cells[c]);
                    if (open.Length == 0 && rest != 0) return;
                    if (open.Length > 0 && rest < 0 && open.All(c => _Rows[r][c] > 0)) return;
                    if (open.Length != 1) continue;
                    long value = rest / _Rows[r][open[0]];
                    if (value * _Rows[r][open[0]] != rest || value < 0) return;
                    cells[open[0]] = value;
                    changed = true;
                }
            }
            if (cells[_Target] >= 0 && _Answers.Contains(cells[_Target])) return;
            List<int> free = Enumerable.Range(0, _Cells).Where(c => cells[c] < 0 && _Rows.Any(r => r[c] != 0)).ToList();
            if (free.Count == 0)
            {
                if (cells[_Target] >= 0) _Answers.Add(cells[_Target]);
                else _Answers.UnionWith(new long[] { 0, 1 });
                return;
            }
            // No number is larger than a sum that it is part of.
            Dictionary<int, long> limits = free.ToDictionary(c => c, c => _Rows.Select((r, i) => r[c] > 0 && r.All(x => x >= 0) ? _Sums[i] : _Highest).Min());
            int next = free.OrderBy(c => limits[c]).ThenByDescending(c => _Rows.Count(r => r[c] != 0)).First();
            for (long v = 0; v <= limits[next]; v++)
            {
                cells[next] = v;
                Search(cells);
            }
        }

        private static List<string> Race(string[] people, string[] facts, string question)
        {
            int place = Array.IndexOf(new string[] { "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth" }, HardCases.One(question, "Who finished (\\w+)"));
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal);
            void Finish(List<string> order)
            {
                if (order.Count == people.Length)
                {
                    if (facts.All(f => Fits(f, order))) ret.Add(order[place]);
                    return;
                }
                foreach (string p in people.Except(order)) Finish(order.Append(p).ToList());
            }
            Finish(new List<string>());
            return ret.ToList();
        }

        private static bool Fits(string fact, List<string> order)
        {
            string[]? g;
            if ((g = HardCases.Groups(fact, "(\\w+) did not win\\.")) != null) return order[0] != g[0];
            if ((g = HardCases.Groups(fact, "(\\w+) was not last\\.")) != null) return order[^1] != g[0];
            if ((g = HardCases.Groups(fact, "(\\w+) finished before (\\w+)\\.")) != null) return order.IndexOf(g[0]) < order.IndexOf(g[1]);
            if ((g = HardCases.Groups(fact, "(\\w+) finished directly after (\\w+)\\.")) != null) return order.IndexOf(g[0]) == order.IndexOf(g[1]) + 1;
            if ((g = HardCases.Groups(fact, "Exactly one person finished between (\\w+) and (\\w+)\\.")) != null) return Math.Abs(order.IndexOf(g[0]) - order.IndexOf(g[1])) == 2;
            throw new InvalidOperationException("unknown fact: " + fact);
        }
    }
}
