namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Terms of a sequence given by a rule: a near one, and the remainder of a far one.
    /// </summary>
    internal sealed class RecurrenceFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "recurrence"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int p = random.Range(2, 4);
            int q = random.Range(1, 5);
            int first = random.Range(1, 5);
            if (level == 1)
            {
                int n = random.Range(6, 8);
                long a = first;
                long before = a;
                for (int i = 1; i < n; i++)
                {
                    before = a;
                    a = p * a + q;
                }
                return new ContestProblem("A sequence starts with a(1) = " + first + ", and a(n) = " + p + " * a(n-1) + " + q + " for every n above 1. What is a(" + n + ")?", a, before);
            }
            int second = random.Range(1, 9);
            int m = level == 2 ? random.Range(7, 13) : level == 3 ? random.Range(11, 29) : random.Range(31, 97);
            int far = level == 2 ? random.Range(25, 60) : level == 3 ? random.Range(1000, 9999) : random.Range(100000, 999999);
            int plus = level == 4 ? random.Range(1, 9) : 0;
            long answer = Far(p, q, plus, first, second, far, m);
            return new ContestProblem("A sequence starts with a(1) = " + first + " and a(2) = " + second + ", and a(n) = " + p + " * a(n-1) + " + q + " * a(n-2)" + (plus > 0 ? " + " + plus : "") + " for every n above 2. What is the remainder when a(" + far + ") is divided by " + m + "?", answer, Far(p, q, plus, first, second, far + 1, m));
        }

        // The power of the step matrix on (a(n), a(n-1), 1).
        private static long Far(int p, int q, int plus, int first, int second, long n, int m)
        {
            long[,] step = new long[,] { { p, q, plus }, { 1, 0, 0 }, { 0, 0, 1 } };
            long[,] power = new long[,] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (long e = n - 2; e > 0; e >>= 1)
            {
                if ((e & 1) == 1) power = Multiply(power, step, m);
                step = Multiply(step, step, m);
            }
            return (power[0, 0] * second + power[0, 1] * first + power[0, 2]) % m;
        }

        private static long[,] Multiply(long[,] a, long[,] b, int m)
        {
            long[,] ret = new long[3, 3];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    for (int k = 0; k < 3; k++) ret[i, j] = (ret[i, j] + a[i, k] * b[k, j]) % m;
            return ret;
        }
    }
}
