namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Arrangements of letters with repetition: all, with one letter never beside itself, and with no equal neighbors
    /// at all.
    /// </summary>
    internal sealed class ArrangementFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "arrangements"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int[] counts;
            switch (level)
            {
                case 1: counts = new int[] { random.Range(2, 3), random.Range(1, 3), random.Range(1, 2) }; break;
                case 2: counts = new int[] { random.Range(2, 3), random.Range(2, 3), random.Range(1, 2) }; break;
                case 3: counts = new int[] { random.Range(2, 3), 2, random.Range(1, 3), 1 }; break;
                default: counts = new int[] { 3, random.Range(2, 3), 2, random.Range(1, 2) }; break;
            }
            List<string> letters = random.Sample(new string[] { "A", "B", "C", "D", "E", "F", "K", "L", "M", "N", "P", "R", "S", "T" }, counts.Length);
            string word = String.Concat(random.Shuffle(counts.SelectMany((c, i) => Enumerable.Repeat(letters[i], c))));
            // How many of the letters, from the first on, must not stand beside themselves.
            int apart = level == 1 ? 0 : level == 2 ? 1 : level == 3 ? 2 : counts.Length;
            string rule = level == 1 ? "" : level == 2 ? " if no two " + letters[0] + "s stand next to each other" : level == 3 ? " if no two " + letters[0] + "s stand next to each other and the two " + letters[1] + "s do not stand next to each other either" : " if no two equal letters stand next to each other";
            return new ContestProblem("How many different arrangements of all the letters " + String.Join(" ", word.ToCharArray()) + " are there" + rule + "?", Count(counts, -1, apart, new Dictionary<string, long>(StringComparer.Ordinal)),
                level == 1 ? Enumerable.Range(1, word.Length).Aggregate(1L, (x, y) => x * y) : Count(counts, -1, 0, new Dictionary<string, long>(StringComparer.Ordinal)));
        }

        private static long Count(int[] left, int last, int apart, Dictionary<string, long> known)
        {
            if (left.All(c => c == 0)) return 1;
            string key = last + ":" + String.Join(",", left);
            long ret;
            if (known.TryGetValue(key, out ret)) return ret;
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] == 0 || (i == last && i < apart)) continue;
                int[] next = (int[])left.Clone();
                next[i]--;
                ret += Count(next, i, apart, known);
            }
            known[key] = ret;
            return ret;
        }
    }
}
