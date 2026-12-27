namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Sums of powers of the roots of a polynomial, from its coefficients.
    /// </summary>
    internal sealed class RootFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "roots"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int s = random.Range(2, 7);
            int p = random.Range(1, 9);
            if (level < 3)
            {
                int power = level == 1 ? 2 : 4;
                return new ContestProblem("The equation x^2 - " + s + "x + " + p + " = 0 has the roots r and s, which may be complex numbers. What is r^" + power + " + s^" + power + "?", Sum(s, p, 0, 2, power), ContestMath.Power(s, power));
            }
            int c = random.Range(1, 9);
            int high = level == 3 ? 3 : 5;
            return new ContestProblem("The equation x^3 - " + s + "x^2 + " + p + "x - " + c + " = 0 has the roots r, s and t, which may be complex numbers. What is r^" + high + " + s^" + high + " + t^" + high + "?", Sum(s, p, c, 3, high), ContestMath.Power(s, high));
        }

        // Newton's identities, with the third root zero for a quadratic.
        private static long Sum(long e1, long e2, long e3, int roots, int power)
        {
            long[] sums = new long[power + 1];
            sums[0] = roots;
            for (int k = 1; k <= power; k++)
            {
                if (k == 1) sums[k] = e1;
                else if (k == 2) sums[k] = e1 * sums[1] - 2 * e2;
                else sums[k] = e1 * sums[k - 1] - e2 * sums[k - 2] + e3 * (k == 3 ? 3 : sums[k - 3]);
            }
            return sums[power];
        }
    }
}
