namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Counting divisors: all of them, the multiples of a number, the perfect squares that are multiples, and ordered
    /// pairs with a given least common multiple.
    /// </summary>
    internal sealed class DivisorFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "divisors"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            List<int> primes = random.Sample(new int[] { 2, 3, 5, 7 }, level == 1 ? 2 : 3).OrderBy(p => p).ToList();
            List<int> e = primes.Select(p => random.Range(1, level == 1 ? 4 : level == 4 ? 3 : 7)).ToList();
            if (level == 1 || level == 4)
            {
                long n = 1;
                for (int i = 0; i < primes.Count; i++) n *= ContestMath.Power(primes[i], e[i]);
                long divisors = e.Aggregate(1L, (x, y) => x * (y + 1));
                if (level == 1) return new ContestProblem("How many positive divisors does " + n + " have, counting 1 and the number itself?", divisors, e.Sum() + 1);
                return new ContestProblem("How many ordered pairs (a, b) of positive whole numbers have least common multiple " + n + "?", e.Aggregate(1L, (x, y) => x * (2 * y + 1)), divisors);
            }
            List<int> f = e.Select(x => random.Range(0, Math.Min(x, 2))).ToList();
            if (f.All(x => x == 0)) f[0] = 1;
            long k = 1;
            for (int i = 0; i < primes.Count; i++) k *= ContestMath.Power(primes[i], f[i]);
            string number = String.Join(" * ", primes.Select((p, i) => p + "^" + e[i]));
            long multiples = 1;
            long squares = 1;
            for (int i = 0; i < primes.Count; i++)
            {
                multiples *= e[i] - f[i] + 1;
                squares *= e[i] / 2 - (f[i] + 1) / 2 + 1;
            }
            if (level == 2) return new ContestProblem("Let N = " + number + ". How many positive divisors of N are multiples of " + k + "?", multiples, e.Aggregate(1L, (x, y) => x * (y + 1)));
            return new ContestProblem("Let N = " + number + ". How many positive divisors of N are multiples of " + k + " but not perfect squares?", multiples - squares, multiples);
        }
    }
}
