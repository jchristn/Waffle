namespace Waffle.Generators.Reasoning.Sufficiency
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Builds twin puzzles about amounts, an order and a survey. True sentences are collected, reduced to those that are
    /// needed to settle the question, and one of them is replaced by another true sentence that leaves it open. Whether a
    /// question is settled comes from linear algebra with a second solution as proof, or from all orders.
    /// </summary>
    internal static class TwinPuzzles
    {
        internal const int Kinds = 3;

        internal static TwinPuzzle? Build(SeededRandom random, int kind, int level)
        {
            return kind == 0 ? Amounts(random, level) : kind == 1 ? Order(random, level) : Survey(random, level);
        }

        private static TwinPuzzle? Amounts(SeededRandom random, int level)
        {
            int n = new int[] { 3, 4, 5, 7, 8 }[level - 1];
            List<string> people = random.Sample(WordBank.Names, n);
            string thing = random.Pick(new string[] { "stamps", "shells", "marbles", "postcards", "buttons", "badges" });
            int[] has = people.Select(p => random.Range(6, 30)).ToArray();
            if (random.Next(2) == 0) has[1] = has[0] * 2;
            List<TwinFact> pool = new List<TwinFact>();
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    if (a == b) continue;
                    if (has[a] > has[b]) pool.Add(new TwinFact(people[a] + " has " + (has[a] - has[b]) + " more " + thing + " than " + people[b] + ".", Row(n, a, 1, b, -1)));
                    if (has[a] == 2 * has[b] || has[a] == 3 * has[b]) pool.Add(new TwinFact(people[a] + " has " + (has[a] == 2 * has[b] ? "twice" : "three times") + " as many " + thing + " as " + people[b] + ".", Row(n, a, 1, b, -has[a] / has[b])));
                    if (a < b) pool.Add(new TwinFact(people[a] + " and " + people[b] + " have " + (has[a] + has[b]) + " " + thing + " together.", Row(n, a, 1, b, 1)));
                    for (int c = b + 1; c < n; c++)
                        if (a != c && has[a] < has[b] + has[c]) pool.Add(new TwinFact(people[b] + " and " + people[c] + " together have " + (has[b] + has[c] - has[a]) + " more " + thing + " than " + people[a] + ".", Row(n, b, 1, c, 1, a, -1)));
                }
            }
            pool.Add(new TwinFact("All " + Word(n) + " together have " + has.Sum() + " " + thing + ".", Enumerable.Repeat(1, n).ToArray()));
            int target = random.Next(n);
            int[] value = Row(n, target, 1);
            return Linear(random, pool, value, has, n, CaseKit.Series(people) + " collect " + thing + ".", "How many " + thing + " does " + people[target] + " have?", has[target]);
        }

        private static TwinPuzzle? Survey(SeededRandom random, int level)
        {
            // Cells are the sets of drinks a person can like, as bits.
            int drinks = level < 2 ? 2 : 3;
            string[] names = random.Sample(new string[] { "tea", "coffee", "juice", "cocoa", "lemonade" }, drinks).ToArray();
            int cells = 1 << drinks;
            int[] people = Enumerable.Range(0, cells).Select(c => random.Range(3, 15)).ToArray();
            List<TwinFact> pool = new List<TwinFact>();
            Add(pool, "# people were asked.", people, c => true);
            Add(pool, "# like none of the drinks.", people, c => c == 0);
            Add(pool, "# like at least one of the drinks.", people, c => c != 0);
            Add(pool, "# like exactly one of the drinks.", people, c => Bits(c) == 1);
            for (int i = 0; i < drinks; i++)
            {
                int bit = 1 << i;
                Add(pool, "# like " + names[i] + ".", people, c => (c & bit) != 0);
                Add(pool, "# do not like " + names[i] + ".", people, c => (c & bit) == 0);
                Add(pool, "# like " + names[i] + " and none of the other drinks.", people, c => c == bit);
                for (int j = 0; drinks > 2 && j < drinks; j++)
                {
                    int other = 1 << j;
                    if (i < j) Add(pool, "# like both " + names[i] + " and " + names[j] + ".", people, c => (c & bit) != 0 && (c & other) != 0);
                    if (i != j) Add(pool, "# like " + names[i] + " but not " + names[j] + ".", people, c => (c & bit) != 0 && (c & other) == 0);
                }
            }
            string question = "How many like " + (drinks == 2 ? "both " + names[0] + " and " + names[1] : "all three drinks") + "?";
            return Linear(random, pool, Row(cells, cells - 1, 1), people, level + 2, "People were asked which of these drinks they like: " + CaseKit.Series(names) + ". A person can like any number of them, also none.", question, people[cells - 1]);
        }

        private static void Add(List<TwinFact> pool, string text, int[] people, Func<int, bool> counted)
        {
            int[] row = Enumerable.Range(0, people.Length).Select(c => counted(c) ? 1 : 0).ToArray();
            pool.Add(new TwinFact(text.Replace("#", CaseKit.I(FactSystem.Dot(row, people)), StringComparison.Ordinal), row));
        }

        // The wanted number of facts, all of them needed, and a twin in which one of them is another one.
        private static TwinPuzzle? Linear(SeededRandom random, List<TwinFact> pool, int[] value, int[] truth, int count, string intro, string question, int answer)
        {
            // A sentence that states the answer itself would leave nothing to work out.
            pool = random.Shuffle(pool.Where(f => !f.Numbers.SequenceEqual(value)));
            List<TwinFact>? closed = Needed(pool, s => s.Count > 0 && FactSystem.Settles(s.Select(f => f.Numbers).ToList(), value));
            if (closed == null || closed.Count != count) return null;
            foreach (int i in random.Shuffle(Enumerable.Range(0, count)))
            {
                foreach (TwinFact g in pool.Where(p => !closed.Contains(p)))
                {
                    List<TwinFact> open = new List<TwinFact>(closed);
                    open[i] = g;
                    List<int[]> rows = open.Select(f => f.Numbers).ToList();
                    if (FactSystem.Settles(rows, value) || FactSystem.Other(rows, value, truth) == null) continue;
                    return Twins(random, closed, open, intro, question, CaseKit.I(answer), null);
                }
            }
            return null;
        }

        private static TwinPuzzle? Order(SeededRandom random, int level)
        {
            int n = 3 + level;
            List<string> people = random.Sample(WordBank.Names, n);
            // place[p] is where person p finished; the true order is the order of the list.
            List<int[]> orders = new List<int[]>();
            Permute(Enumerable.Range(0, n).ToArray(), 0, orders);
            List<TwinFact> pool = new List<TwinFact>();
            for (int i = 0; i < n; i++)
            {
                int a = i;
                if (i > 0) pool.Add(new TwinFact(people[a] + " did not win.", o => o[a] != 0));
                if (i < n - 1) pool.Add(new TwinFact(people[a] + " was not last.", o => o[a] != n - 1));
                for (int j = i + 1; j < n; j++)
                {
                    int b = j;
                    pool.Add(new TwinFact(people[a] + " finished before " + people[b] + ".", o => o[a] < o[b]));
                    if (j - i == 1 && random.Next(2) == 0) pool.Add(new TwinFact(people[b] + " finished directly after " + people[a] + ".", o => o[a] + 1 == o[b]));
                    if (j - i == 2) pool.Add(new TwinFact("Exactly one person finished between " + people[a] + " and " + people[b] + ".", o => Math.Abs(o[a] - o[b]) == 2));
                }
            }
            pool = random.Shuffle(pool);
            // Which orders each fact allows; the facts together allow what all of them do.
            Dictionary<TwinFact, BitArray> allowed = pool.ToDictionary(f => f, f => new BitArray(orders.Select(f.Fits).ToArray()));
            int target = random.Next(n);
            List<TwinFact>? closed = Needed(pool, s => People(orders, s, target, allowed).Count == 1);
            if (closed == null || closed.Count < n - 1 || closed.Count > n + 1) return null;
            foreach (int i in random.Shuffle(Enumerable.Range(0, closed.Count)))
            {
                foreach (TwinFact g in pool.Where(p => !closed.Contains(p)))
                {
                    List<TwinFact> open = new List<TwinFact>(closed);
                    open[i] = g;
                    if (People(orders, open, target, allowed).Count < 2) continue;
                    string[] places = new string[] { "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth" };
                    return Twins(random, closed, open, CaseKit.Series(people.OrderBy(p => p, StringComparer.Ordinal).ToList()) + " ran a race. No two of them finished at the same time.", "Who finished " + places[target] + "?", people[target], String.Join(",", people.OrderBy(p => p, StringComparer.Ordinal)));
                }
            }
            return null;
        }

        // Everyone who has the place in some order that fits.
        private static HashSet<int> People(List<int[]> orders, List<TwinFact> facts, int place, Dictionary<TwinFact, BitArray> allowed)
        {
            HashSet<int> ret = new HashSet<int>();
            BitArray left = new BitArray(orders.Count, true);
            foreach (TwinFact f in facts) left.And(allowed[f]);
            for (int i = 0; i < orders.Count; i++)
                if (left[i]) ret.Add(Array.IndexOf(orders[i], place));
            return ret;
        }

        private static TwinPuzzle Twins(SeededRandom random, List<TwinFact> closed, List<TwinFact> open, string intro, string question, string answer, string? options)
        {
            List<int> order = random.Shuffle(Enumerable.Range(0, closed.Count));
            return new TwinPuzzle(intro, question, order.Select(i => closed[i].Text).ToList(), order.Select(i => open[i].Text).ToList(), answer, options);
        }

        // Facts from the pool that settle the question together, without one that is not needed; null when all do not.
        private static List<TwinFact>? Needed(List<TwinFact> pool, Func<List<TwinFact>, bool> settles)
        {
            int count = 1;
            while (count <= pool.Count && !settles(pool.GetRange(0, count))) count++;
            if (count > pool.Count) return null;
            List<TwinFact> ret = pool.GetRange(0, count);
            for (int i = ret.Count - 1; i >= 0; i--)
            {
                List<TwinFact> rest = ret.Where((f, k) => k != i).ToList();
                if (settles(rest)) ret = rest;
            }
            return ret;
        }

        private static int[] Row(int length, params int[] pairs)
        {
            int[] ret = new int[length];
            for (int i = 0; i < pairs.Length; i += 2) ret[pairs[i]] = pairs[i + 1];
            return ret;
        }

        private static int Bits(int value)
        {
            return System.Numerics.BitOperations.PopCount((uint)value);
        }

        private static string Word(int n)
        {
            return n == 3 ? "three" : n == 4 ? "four" : n == 5 ? "five" : n == 6 ? "six" : n == 7 ? "seven" : "eight";
        }

        private static void Permute(int[] a, int k, List<int[]> ret)
        {
            if (k == a.Length)
            {
                ret.Add((int[])a.Clone());
                return;
            }
            for (int i = k; i < a.Length; i++)
            {
                int t = a[k]; a[k] = a[i]; a[i] = t;
                Permute(a, k + 1, ret);
                t = a[k]; a[k] = a[i]; a[i] = t;
            }
        }
    }
}
