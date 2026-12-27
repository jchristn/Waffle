namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Drawing marbles without replacement: two of one color, one of each color, at least two of a color, and a
    /// conditional probability.
    /// </summary>
    internal sealed class UrnFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "urn"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int r = random.Range(3, 7);
            int g = random.Range(3, 7);
            int b = random.Range(2, 6);
            if (level == 1)
            {
                long pairs = ContestMath.Choose(r + g, 2);
                return new ContestProblem("A bag holds " + r + " red and " + g + " green marbles. Two marbles are drawn at random without putting the first one back. What is the probability that both have the same color?", ContestMath.Choose(r, 2) + ContestMath.Choose(g, 2), pairs, (long)r * r + (long)g * g, (long)(r + g) * (r + g));
            }
            int n = r + g + b;
            string bag = "A bag holds " + r + " red, " + g + " green and " + b + " blue marbles. ";
            if (level == 2)
                return new ContestProblem(bag + "Three marbles are drawn at random without replacement. What is the probability that all three have different colors?", (long)r * g * b, ContestMath.Choose(n, 3), (long)r * g * b, (long)n * (n - 1) * (n - 2));
            if (level == 3)
            {
                long some = Enumerable.Range(2, 3).Sum(k => ContestMath.Choose(r, k) * ContestMath.Choose(n - r, 4 - k));
                return new ContestProblem(bag + "Four marbles are drawn at random without replacement. What is the probability that at least two of them are red?", some, ContestMath.Choose(n, 4), ContestMath.Choose(r, 2) * ContestMath.Choose(n - r, 2), ContestMath.Choose(n, 4));
            }
            // Exactly two red, given at least one red and at least one blue among five.
            long condition = ContestMath.Choose(n, 5) - ContestMath.Choose(n - r, 5) - ContestMath.Choose(n - b, 5) + ContestMath.Choose(g, 5);
            long both = ContestMath.Choose(r, 2) * (ContestMath.Choose(n - r, 3) - ContestMath.Choose(g, 3));
            return new ContestProblem(bag + "Five marbles are drawn at random without replacement. Given that at least one of them is red and at least one is blue, what is the probability that exactly two of them are red?", both, condition, both, ContestMath.Choose(n, 5));
        }
    }
}
