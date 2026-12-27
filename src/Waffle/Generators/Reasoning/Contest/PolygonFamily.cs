namespace Waffle.Generators.Reasoning.Contest
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Polygons with whole coordinates: twice the area of a triangle, grid points on the edges, and grid points inside
    /// a triangle or quadrilateral.
    /// </summary>
    internal sealed class PolygonFamily : IContestFamily
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "polygon"; }
        }

        /// <inheritdoc />
        public ContestProblem Build(SeededRandom random, int level)
        {
            Guard.Range(level, 1, 4, nameof(level));
            int size = level < 3 ? 14 : level == 3 ? 16 : 30;
            while (true)
            {
                // One corner near each side of a square keeps the corners in order around it.
                List<int[]> p = new List<int[]>
                {
                    new int[] { random.Range(0, size / 3), random.Range(0, size / 3) },
                    new int[] { random.Range(size * 2 / 3, size), random.Range(0, size / 3) },
                    new int[] { random.Range(size * 2 / 3, size), random.Range(size * 2 / 3, size) },
                    new int[] { random.Range(0, size / 3), random.Range(size * 2 / 3, size) }
                };
                if (level != 4) p.RemoveAt(random.Next(4));
                long twice = 0;
                long edge = 0;
                for (int i = 0; i < p.Count; i++)
                {
                    int[] a = p[i];
                    int[] b = p[(i + 1) % p.Count];
                    twice += (long)a[0] * b[1] - (long)b[0] * a[1];
                    edge += ContestMath.Gcd(Math.Abs(a[0] - b[0]), Math.Abs(a[1] - b[1]));
                }
                if (twice <= 0 || !Convex(p)) continue;
                string shape = "A " + (p.Count == 3 ? "triangle" : "quadrilateral") + " has the corners " + String.Join(p.Count == 3 ? ", " : ", ", p.Select(c => "(" + c[0] + ", " + c[1] + ")")) + (p.Count == 3 ? "." : ", in this order.") + " ";
                // Pick's theorem: twice the area = 2 * inside + edge - 2.
                long inside = (twice - edge + 2) / 2;
                if (level == 1) return new ContestProblem(shape + "What is twice its area?", twice, twice / 2);
                if (level == 2) return new ContestProblem(shape + "How many points with whole coordinates lie on its boundary, corners included?", edge, p.Count);
                return new ContestProblem(shape + "How many points with whole coordinates lie strictly inside it?", inside, inside + edge);
            }
        }

        private static bool Convex(List<int[]> p)
        {
            for (int i = 0; i < p.Count; i++)
            {
                int[] a = p[i];
                int[] b = p[(i + 1) % p.Count];
                int[] c = p[(i + 2) % p.Count];
                if ((long)(b[0] - a[0]) * (c[1] - b[1]) - (long)(b[1] - a[1]) * (c[0] - b[0]) <= 0) return false;
            }
            return true;
        }
    }
}
