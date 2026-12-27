namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Remainders of large powers: one power, a sum of two, a tower, and a sum of two towers.
    /// </summary>
    internal sealed class RemainderFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "remainder"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            if (level == 1)
            {
                int m = random.Range(7, 19);
                int a = random.Range(2, 9);
                int n = random.Range(20, 60);
                return new ContestProblem("What is the remainder when " + a + "^" + n + " is divided by " + m + "?", ContestMath.Power(a, n, m), (long)a * n % m);
            }
            if (level == 2)
            {
                int m = random.Range(23, 99);
                int a = random.Range(3, 19);
                int b = random.Range(3, 19);
                int n = random.Range(100, 900);
                int k = random.Range(100, 900);
                return new ContestProblem("What is the remainder when " + a + "^" + n + " + " + b + "^" + k + " is divided by " + m + "?", (ContestMath.Power(a, n, m) + ContestMath.Power(b, k, m)) % m, ContestMath.Power(a + b, n, m));
            }
            int c = random.Range(3, 9);
            int d = random.Range(4, 7);
            int first = random.Range(3, 29);
            if (level == 3)
            {
                int m = random.Range(53, 199);
                return new ContestProblem("What is the remainder when " + first + "^(" + c + "^" + d + ") is divided by " + m + "?", ContestMath.Power(first, ContestMath.Power(c, d), m), ContestMath.Power(ContestMath.Power(first, c, m), d, m));
            }
            int modulus = random.Range(301, 999);
            int second = random.Range(3, 29);
            int e = random.Range(3, 9);
            int f = random.Range(4, 7);
            long answer = (ContestMath.Power(first, ContestMath.Power(c, d), modulus) + ContestMath.Power(second, ContestMath.Power(e, f), modulus)) % modulus;
            return new ContestProblem("What is the remainder when " + first + "^(" + c + "^" + d + ") + " + second + "^(" + e + "^" + f + ") is divided by " + modulus + "?", answer, (answer + ContestMath.Power(first, c, modulus)) % modulus);
        }
    }
}
