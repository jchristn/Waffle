namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Shortest walks on a grid of streets: all, around closed crossings, and with a given number of turns.
    /// </summary>
    internal sealed class PathFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "paths"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int w = level == 1 ? random.Range(3, 5) : random.Range(5, 7);
            int h = level == 1 ? random.Range(3, 5) : random.Range(4, 6);
            string walk = "A walker goes from (0, 0) to (" + w + ", " + h + ") on a grid. Each step goes one unit to the right or one unit up. ";
            if (level == 1) return new ContestProblem(walk + "How many different walks are there?", ContestMath.Choose(w + h, h), (long)w * h);
            if (level == 4)
            {
                int turns = random.Range(4, 6);
                // With t turns there are t + 1 straight pieces, which alternate between right and up.
                int more = turns / 2 + 1;
                int fewer = turns + 1 - more;
                long ways = ContestMath.Choose(w - 1, more - 1) * ContestMath.Choose(h - 1, fewer - 1) + ContestMath.Choose(h - 1, more - 1) * ContestMath.Choose(w - 1, fewer - 1);
                return new ContestProblem(walk + "How many different walks change direction exactly " + turns + " times?", ways, ContestMath.Choose(w - 1, more - 1) * ContestMath.Choose(h - 1, fewer - 1));
            }
            List<string> closed = new List<string>();
            HashSet<int> blocked = new HashSet<int>();
            while (closed.Count < (level == 2 ? 1 : 3))
            {
                int x = random.Range(1, w - 1);
                int y = random.Range(1, h - 1);
                if (blocked.Add(y * 100 + x)) closed.Add("(" + x + ", " + y + ")");
            }
            long[,] ways2 = new long[w + 1, h + 1];
            for (int x = 0; x <= w; x++)
                for (int y = 0; y <= h; y++)
                    ways2[x, y] = blocked.Contains(y * 100 + x) ? 0 : x == 0 && y == 0 ? 1 : (x > 0 ? ways2[x - 1, y] : 0) + (y > 0 ? ways2[x, y - 1] : 0);
            return new ContestProblem(walk + "The walk must not pass through " + (level == 2 ? "the point " + closed[0] : "any of the points " + closed[0] + ", " + closed[1] + " and " + closed[2]) + ". How many different walks are there?", ways2[w, h], ContestMath.Choose(w + h, h));
        }
    }
}
