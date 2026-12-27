namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Rolling fair dice: a sum, a sum of at least a value, a difference between highest and lowest, and a product that
    /// is a multiple.
    /// </summary>
    internal sealed class DiceFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "dice"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int faces = random.Pick(new int[] { 6, 8 });
            int dice = level == 1 ? 2 : level == 2 ? 3 : 4;
            long all = ContestMath.Power(faces, dice);
            string roll = (level == 1 ? "Two" : level == 2 ? "Three" : "Four") + " fair dice with faces 1 to " + faces + " are rolled. What is the probability that ";
            if (level == 1)
            {
                int sum = random.Range(4, 2 * faces - 2);
                return new ContestProblem(roll + "the sum is " + sum + "?", Sums(faces, 2)[sum], all, 1, 2 * faces - 1);
            }
            if (level == 2)
            {
                int least = random.Range(faces + 3, 3 * faces - 4);
                long[] sums = Sums(faces, 3);
                long ways = sums.Skip(least).Sum();
                return new ContestProblem(roll + "the sum is at least " + least + "?", ways, all, ways - sums[least], all);
            }
            if (level == 3)
            {
                int gap = random.Range(2, faces - 2);
                // All dice in a window of gap + 1 faces, less those that miss its lowest or its highest face.
                long window = ContestMath.Power(gap + 1, 4) - 2 * ContestMath.Power(gap, 4) + ContestMath.Power(gap - 1, 4);
                return new ContestProblem(roll + "the highest and the lowest number shown differ by exactly " + gap + "?", (faces - gap) * window, all, window, all);
            }
            int k = random.Pick(new int[] { 12, 18, 20, 24, 30 });
            Dictionary<long, long> parts = new Dictionary<long, long> { { 1, 1 } };
            for (int d = 0; d < 4; d++)
            {
                Dictionary<long, long> next = new Dictionary<long, long>();
                foreach (KeyValuePair<long, long> p in parts)
                {
                    for (int f = 1; f <= faces; f++)
                    {
                        long g = ContestMath.Gcd(p.Key * f, k);
                        next[g] = next.GetValueOrDefault(g) + p.Value;
                    }
                }
                parts = next;
            }
            return new ContestProblem(roll + "the product of the four numbers is a multiple of " + k + "?", parts.GetValueOrDefault(k), all, 1, k);
        }

        private static long[] Sums(int faces, int dice)
        {
            long[] ways = new long[] { 1 };
            for (int d = 0; d < dice; d++)
            {
                long[] next = new long[ways.Length + faces];
                for (int s = 0; s < ways.Length; s++)
                    for (int f = 1; f <= faces; f++) next[s + f] += ways[s];
                ways = next;
            }
            return ways;
        }
    }
}
