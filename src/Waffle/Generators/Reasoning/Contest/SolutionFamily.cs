namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Counting solutions of a sum in whole numbers: free, with an upper bound, with lower bounds and one upper bound,
    /// and in increasing order.
    /// </summary>
    internal sealed class SolutionFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "solutions"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int n;
            switch (level)
            {
                case 1:
                    n = random.Range(7, 16);
                    return new ContestProblem("How many ordered triples (x, y, z) of whole numbers, each at least 0, satisfy x + y + z = " + n + "?", ContestMath.Choose(n + 2, 2), ContestMath.Choose(n - 1, 2));
                case 2:
                    int cap = random.Range(6, 9);
                    n = random.Range(cap + 4, 3 * cap - 3);
                    return new ContestProblem("How many ordered triples (x, y, z) of whole numbers, each at least 1 and at most " + cap + ", satisfy x + y + z = " + n + "?", Bounded(n - 3, 3, cap - 1), ContestMath.Choose(n - 1, 2));
                case 3:
                    int a = random.Range(2, 5);
                    int b = random.Range(1, 4);
                    int most = random.Range(4, 8);
                    n = random.Range(a + b + 10, a + b + 18);
                    int left = n - a - b;
                    // The last number has a cap; the others are free after their lower bounds.
                    return new ContestProblem("How many ordered quadruples (w, x, y, z) of whole numbers satisfy w + x + y + z = " + n + " with w at least " + a + ", x at least " + b + ", y at least 0, and z at least 0 but at most " + most + "?",
                        ContestMath.Choose(left + 3, 3) - ContestMath.Choose(left - most - 1 + 3, 3), ContestMath.Choose(left + 3, 3));
                default:
                    n = random.Range(22, 40);
                    return new ContestProblem("In how many ways can " + n + " be written as a sum of four different positive whole numbers, when the order of the numbers does not matter?", Partitions(n - 10, 4), ContestMath.Choose(n - 1, 3) / 24);
            }
        }

        private static long Bounded(int n, int parts, int cap)
        {
            long ret = 0;
            for (int j = 0; j <= parts; j++) ret += (j % 2 == 0 ? 1 : -1) * ContestMath.Choose(parts, j) * ContestMath.Choose(n - j * (cap + 1) + parts - 1, parts - 1);
            return ret;
        }

        // Partitions into at most the given number of parts, which are as many as those with no part above it.
        private static long Partitions(int n, int largest)
        {
            long[] ways = new long[n + 1];
            ways[0] = 1;
            for (int p = 1; p <= largest; p++)
                for (int s = p; s <= n; s++) ways[s] += ways[s - p];
            return ways[n];
        }
    }
}
