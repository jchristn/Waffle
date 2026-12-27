namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// How many unit squares or cubes the diagonal of a rectangle or box passes through.
    /// </summary>
    internal sealed class DiagonalFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "diagonal"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int g = level == 1 ? random.Range(1, 3) : random.Range(2, 6);
            int most = level == 1 ? 7 : level == 2 ? 30 : level == 3 ? 9 : 40;
            int a = g * random.Range(2, most);
            int b = g * random.Range(2, most);
            int c = (level == 4 ? random.Range(1, 3) : g) * random.Range(2, most);
            if (level < 3)
                return new ContestProblem("A rectangle of " + a + " by " + b + " is divided into unit squares. A straight line joins two opposite corners. Through the inside of how many unit squares does it pass?", a + b - ContestMath.Gcd(a, b), a + b - 1);
            long pairs = ContestMath.Gcd(a, b) + ContestMath.Gcd(b, c) + ContestMath.Gcd(a, c);
            return new ContestProblem("A box of " + a + " by " + b + " by " + c + " is built from unit cubes. A straight line joins two opposite corners of the box, through its center. Through the inside of how many unit cubes does it pass?", a + b + c - pairs + ContestMath.Gcd(ContestMath.Gcd(a, b), c), a + b + c - pairs);
        }
    }
}
