namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Cheapest route when changing between road and rail costs extra, so the best way to a town depends on how the next
    /// leg goes on. Shortcuts: the cheapest route without the extra cost, and what that route costs with it.
    /// </summary>
    public class RouteFamily : IAlgorithmFamily
    {
        private static readonly int[] _Towns = new int[] { 6, 7, 9, 10, 12 };

        private static readonly string[] _Names = new string[] { "Alden", "Birk", "Corva", "Dorn", "Elmet", "Farrow", "Gale", "Hythe", "Isen", "Jarrow", "Keld", "Lorn" };

        /// <inheritdoc />
        public string Id
        {
            get { return "route"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int count = _Towns[level - 1];
            List<string> towns = random.Sample(_Names, count);
            int change = random.Range(4, 9);
            // Each link is from, to, cost and kind (0 road, 1 rail). Towns two or three apart are linked, so routes have several legs.
            List<int[]> links = new List<int[]>();
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < Math.Min(a + 4, count); b++)
                    if (b == a + 1 || random.Next(3) > 0) links.Add(new int[] { a, b, (b - a) * random.Range(4, 9) + random.Range(0, 4), random.Next(2) });
            StringBuilder sb = new StringBuilder();
            sb.Append("Goods travel between towns by these links. Each link works in both directions at the same cost:\n\n");
            foreach (int[] l in random.Shuffle(links)) sb.Append("- ").Append(towns[l[0]]).Append(" - ").Append(towns[l[1]]).Append(": ").Append(l[3] == 0 ? "road" : "rail").Append(", ").Append(l[2]).Append('\n');
            sb.Append("\nEvery change from road to rail or from rail to road on the way costs ").Append(change).Append(" extra. The first link needs no change. What does the cheapest route from ").Append(towns[0]).Append(" to ").Append(towns[count - 1]).Append(" cost, with all changes?");
            int plain = Cheapest(links, count, 0, 0);
            return new AlgorithmProblem(sb.ToString(), "the cost as a whole number", CodeText.I(Cheapest(links, count, change, change)), CodeText.I(plain), CodeText.I(Cheapest(links, count, 0, change)));
        }

        // Chooses the route by the first cost of a change and returns its price with the second. Among equal routes the
        // lower price counts.
        private static int Cheapest(List<int[]> links, int towns, int chosen, int paid)
        {
            // Costs by town and kind of the last link; both costs of a state are kept together.
            int[,,] best = new int[towns, 2, 2];
            for (int t = 0; t < towns; t++)
                for (int k = 0; k < 2; k++)
                    best[t, k, 0] = best[t, k, 1] = t == 0 ? 0 : 1000000;
            // Every round settles at least one more state, so this many rounds are enough.
            for (int round = 0; round < towns * 2; round++)
            {
                foreach (int[] l in links)
                {
                    for (int way = 0; way < 2; way++)
                    {
                        int from = l[way];
                        int to = l[1 - way];
                        for (int k = 0; k < 2; k++)
                        {
                            bool changes = from != 0 && k != l[3];
                            int a = best[from, k, 0] + l[2] + (changes ? chosen : 0);
                            int b = best[from, k, 1] + l[2] + (changes ? paid : 0);
                            if (to == 0 || a > best[to, l[3], 0] || (a == best[to, l[3], 0] && b >= best[to, l[3], 1])) continue;
                            best[to, l[3], 0] = a;
                            best[to, l[3], 1] = b;
                        }
                    }
                }
            }
            int end = towns - 1;
            bool road = best[end, 0, 0] < best[end, 1, 0] || (best[end, 0, 0] == best[end, 1, 0] && best[end, 0, 1] <= best[end, 1, 1]);
            return best[end, road ? 0 : 1, 1];
        }
    }
}
