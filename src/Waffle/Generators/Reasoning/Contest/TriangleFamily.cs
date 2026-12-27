namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Triangles with whole side lengths: possible third sides, a given longest side, a given perimeter, and different
    /// sides with a given perimeter.
    /// </summary>
    internal sealed class TriangleFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "triangles"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            if (level == 1)
            {
                int a = random.Range(5, 30);
                int b = a + random.Range(1, 20);
                return new ContestProblem("Two sides of a triangle have the lengths " + a + " and " + b + ". The length of the third side is a whole number. How many lengths are possible?", 2L * a - 1, 2L * a + 1);
            }
            if (level == 2)
            {
                int longest = random.Range(8, 25);
                long half = (longest + 1L) / 2;
                return new ContestProblem("How many triangles with whole side lengths have a longest side of length " + longest + "? Triangles with the same three lengths count once, and other sides may be as long as the longest.", longest % 2 == 1 ? half * half : longest / 2L * (longest / 2L + 1), (long)longest * longest / 2);
            }
            int perimeter = random.Range(24, level == 3 ? 40 : 90);
            if (level == 3) return new ContestProblem("How many different triangles with whole side lengths have the perimeter " + perimeter + "? Triangles with the same three lengths count once.", Count(perimeter), Count(perimeter + 1));
            // Taking 1, 2 and 3 from the sides of a triangle with three different lengths leaves any triangle, by perimeter less 6.
            return new ContestProblem("How many triangles have three different whole side lengths and the perimeter " + perimeter + "? Triangles with the same three lengths count once.", Count(perimeter - 6), Count(perimeter));
        }

        // Alcuin's sequence: the nearest whole number to n^2 / 48, or to (n + 3)^2 / 48 for an odd n.
        private static long Count(long n)
        {
            long x = n % 2 == 0 ? n : n + 3;
            return (2 * x * x + 48) / 96;
        }
    }
}
