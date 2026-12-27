namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Whole numbers with given remainders: the smallest one for two or three divisors, the smallest above a bound, and
    /// how many meet a condition of three divisors.
    /// </summary>
    internal sealed class CongruenceFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "congruence"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int[] primes = level == 1 ? new int[] { 3, 4, 5, 7, 9, 11 } : new int[] { 7, 8, 9, 11, 13, 17, 19, 23 };
            List<int> m;
            do m = random.Sample(primes, level == 1 ? 2 : 3);
            while (ContestMath.Gcd(m[0], m[1]) != 1 || (m.Count > 2 && (ContestMath.Gcd(m[0], m[2]) != 1 || ContestMath.Gcd(m[1], m[2]) != 1)));
            List<int> r = m.Select(x => random.Range(1, x - 1)).ToList();
            if (level == 4)
            {
                int limit = random.Range(2000, 9000);
                string counted = "How many whole numbers from 1 to " + limit + " leave remainder " + r[0] + " when divided by " + m[0] + " or remainder " + r[1] + " when divided by " + m[1] + " (or both), but do not leave remainder " + r[2] + " when divided by " + m[2] + "?";
                long a = Count(limit, m, r, 0);
                long b = Count(limit, m, r, 1);
                long ab = Count(limit, m, r, 0, 1);
                long answer = a + b - ab - Count(limit, m, r, 0, 2) - Count(limit, m, r, 1, 2) + Count(limit, m, r, 0, 1, 2);
                return new ContestProblem(counted, answer, a + b - Count(limit, m, r, 2));
            }
            long product = m.Aggregate(1L, (x, y) => x * y);
            long least = Solve(m, r);
            string remainders = String.Join(level == 1 ? " and " : ", ", m.Select((x, i) => (i == 2 ? "and " : "") + "remainder " + r[i] + " when divided by " + x));
            if (level < 3) return new ContestProblem("What is the smallest positive whole number that leaves " + remainders + "?", least, least + product);
            long above = random.Range(5000, 20000);
            long next = least + (above - least) / product * product;
            while (next <= above) next += product;
            return new ContestProblem("What is the smallest whole number greater than " + above + " that leaves " + remainders + "?", next, least);
        }

        // The one solution below the product of the divisors, by the Chinese remainder theorem.
        private static long Solve(IReadOnlyList<int> m, IReadOnlyList<int> r)
        {
            long product = m.Aggregate(1L, (x, y) => x * y);
            long sum = 0;
            for (int i = 0; i < m.Count; i++)
            {
                long rest = product / m[i];
                long inverse = 1;
                while (rest % m[i] * inverse % m[i] != 1 % m[i]) inverse++;
                sum = (sum + r[i] * rest % product * inverse) % product;
            }
            return sum;
        }

        private static long Count(long limit, List<int> m, List<int> r, params int[] which)
        {
            List<int> divisors = which.Select(i => m[i]).ToList();
            long least = Solve(divisors, which.Select(i => r[i]).ToList());
            return limit < least ? 0 : (limit - least) / divisors.Aggregate(1L, (x, y) => x * y) + 1;
        }
    }
}
