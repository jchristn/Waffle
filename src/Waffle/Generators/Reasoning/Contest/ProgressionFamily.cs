namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Arithmetic progressions: a sum, the terms that two have in common, their sum, and the sum of the terms in
    /// exactly one.
    /// </summary>
    internal sealed class ProgressionFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "progressions"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int a = random.Range(2, 9);
            int d = random.Pick(new int[] { 4, 6, 7, 9 });
            if (level == 1)
            {
                int n = random.Range(18, 45);
                long last = a + (n - 1L) * d;
                return new ContestProblem("What is the sum of the first " + n + " terms of the sequence " + a + ", " + (a + d) + ", " + (a + 2 * d) + ", ... in which every term is " + d + " more than the one before?", n * (a + last) / 2, n * (a + last + d) / 2);
            }
            int e = random.Pick(new int[] { 5, 8, 10, 11, 15 }.Where(x => ContestMath.Gcd(x, d) == 1).ToArray());
            int b = random.Range(1, 9);
            int limit = random.Range(600, level == 2 ? 1500 : 4000);
            long step = (long)d * e;
            long common = Math.Max(a, b);
            while ((common - a) % d != 0 || (common - b) % e != 0) common++;
            long count = common > limit ? 0 : (limit - common) / step + 1;
            long shared = count * (2 * common + (count - 1) * step) / 2;
            string both = "One sequence is " + a + ", " + (a + d) + ", " + (a + 2 * d) + ", ... with steps of " + d + ". Another is " + b + ", " + (b + e) + ", " + (b + 2 * e) + ", ... with steps of " + e + ". ";
            if (level == 2) return new ContestProblem(both + "How many numbers up to and including " + limit + " are in both sequences?", count, limit / step);
            if (level == 3) return new ContestProblem(both + "What is the sum of all numbers up to and including " + limit + " that are in both sequences?", shared, shared + common + count * step);
            long separate = Sum(a, d, limit) + Sum(b, e, limit);
            return new ContestProblem(both + "What is the sum of all numbers up to and including " + limit + " that are in exactly one of the two sequences?", separate - 2 * shared, separate - shared);
        }

        private static long Sum(long first, long step, long limit)
        {
            long count = (limit - first) / step + 1;
            return count * (2 * first + (count - 1) * step) / 2;
        }
    }
}
