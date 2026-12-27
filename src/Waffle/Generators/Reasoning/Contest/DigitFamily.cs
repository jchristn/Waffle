namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Counting numbers by their digits: a digit sum, a digit sum and evenness, a digit that must occur in a multiple,
    /// and a digit sum that is a multiple without a digit.
    /// </summary>
    internal sealed class DigitFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "digits"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            if (level < 3)
            {
                int length = level == 1 ? 3 : 4;
                int sum = level == 1 ? random.Range(5, 20) : random.Range(9, 28);
                long all = Count(length, 10 * 40, new HashSet<int>(), (value, total, last) => total == sum);
                if (level == 1) return new ContestProblem("How many three-digit numbers have the digit sum " + sum + "?", all, ContestMath.Choose(sum + 2, 2));
                return new ContestProblem("How many even four-digit numbers have the digit sum " + sum + "?", Count(length, 400, new HashSet<int>(), (value, total, last) => total == sum && last % 2 == 0), all / 2);
            }
            int k = level == 3 ? random.Pick(new int[] { 3, 9 }) : random.Pick(new int[] { 7, 11, 13 });
            int digit = random.Range(1, 9);
            if (level == 3)
            {
                long multiples = Count(4, k, new HashSet<int>(), (value, total, last) => value == 0);
                return new ContestProblem("How many four-digit multiples of " + k + " contain the digit " + digit + " at least once?", multiples - Count(4, k, new HashSet<int> { digit }, (value, total, last) => value == 0), multiples);
            }
            int other = digit % 9 + 1;
            long free = Count(5, k, new HashSet<int>(), (value, total, last) => value == 0);
            long without = Count(5, k, new HashSet<int> { digit }, (value, total, last) => value == 0) + Count(5, k, new HashSet<int> { other }, (value, total, last) => value == 0);
            return new ContestProblem("How many five-digit multiples of " + k + " contain both the digit " + digit + " and the digit " + other + " at least once?", free - without + Count(5, k, new HashSet<int> { digit, other }, (value, total, last) => value == 0), free - without);
        }

        // Digit by digit over (value modulo k, digit sum, last digit), without the digits that are left out.
        private static long Count(int length, int modulus, HashSet<int> without, Func<int, int, int, bool> wanted)
        {
            Dictionary<int, long> states = new Dictionary<int, long> { { 0, 1 } };
            for (int i = 0; i < length; i++)
            {
                Dictionary<int, long> next = new Dictionary<int, long>();
                foreach (KeyValuePair<int, long> s in states)
                {
                    for (int d = i == 0 ? 1 : 0; d < 10; d++)
                    {
                        if (without.Contains(d)) continue;
                        int key = (s.Key / 1000 * 10 + d) % modulus * 1000 + (s.Key % 1000 / 10 + d) * 10 + d;
                        next[key] = next.GetValueOrDefault(key) + s.Value;
                    }
                }
                states = next;
            }
            return states.Where(s => wanted(s.Key / 1000, s.Key % 1000 / 10, s.Key % 10)).Sum(s => s.Value);
        }
    }
}
