namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Colorings in which neighbors differ: a row, a ring, a ladder, and a ring in which two colors must not meet.
    /// </summary>
    internal sealed class ColoringFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "colorings"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int n = level == 1 ? random.Range(5, 7) : level == 3 ? random.Range(4, 6) : random.Range(6, 9);
            int k = level == 4 ? random.Range(4, 5) : random.Range(3, 5);
            long row = k * ContestMath.Power(k - 1, n - 1);
            if (level == 1) return new ContestProblem(n + " beads lie in a row. Each bead gets one of " + k + " colors, and neighboring beads must have different colors. How many colorings are there?", row, ContestMath.Power(k, n));
            if (level == 2) return new ContestProblem(n + " chairs stand in a circle at fixed, numbered places. Each chair gets one of " + k + " colors, and neighboring chairs must have different colors. How many colorings are there?", ContestMath.Power(k - 1, n) + (n % 2 == 0 ? 1 : -1) * (k - 1), row);
            if (level == 3)
            {
                // A column of two different colors can be followed by k^2 - 3k + 3 others.
                long ladder = k * (k - 1L) * ContestMath.Power(k * k - 3 * k + 3, n - 1);
                return new ContestProblem("A wall has 2 rows of " + n + " tiles. Each tile gets one of " + k + " colors, and tiles that share an edge must have different colors. How many colorings are there?", ladder, row * row);
            }
            return new ContestProblem(n + " chairs stand in a circle at fixed, numbered places. Each chair gets one of " + k + " colors, among them red and blue. Neighboring chairs must have different colors, and a red chair must never be next to a blue one. How many colorings are there?", Ring(n, k), ContestMath.Power(k - 1, n) + (n % 2 == 0 ? 1 : -1) * (k - 1));
        }

        // Closed walks on the graph of colors that may be neighbors; 0 is red and 1 is blue.
        private static long Ring(int n, int k)
        {
            long ret = 0;
            for (int first = 0; first < k; first++)
            {
                long[] ways = new long[k];
                ways[first] = 1;
                for (int i = 1; i <= n; i++)
                {
                    long[] next = new long[k];
                    for (int a = 0; a < k; a++)
                        for (int b = 0; b < k; b++)
                            if (a != b && a + b != 1) next[b] += ways[a];
                    ways = next;
                }
                ret += ways[first];
            }
            return ret;
        }
    }
}
