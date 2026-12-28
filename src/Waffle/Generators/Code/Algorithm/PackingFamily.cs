namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Packing with a limit on weight and a second limit on fragile things. Shortcuts: taking the best value per kilogram
    /// first, and the best packing without the limit on fragile things.
    /// </summary>
    public class PackingFamily : IAlgorithmFamily
    {
        private static readonly int[] _Count = new int[] { 7, 8, 10, 11, 13 };

        private static readonly string[] _Things = new string[] { "lamp", "clock", "vase", "radio", "globe", "mirror", "teapot", "camera", "violin", "easel", "kettle", "lantern", "trophy" };

        /// <inheritdoc />
        public string Id
        {
            get { return "packing"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int count = _Count[level - 1];
            int fragile = random.Range(1, level < 4 ? 2 : 3);
            List<string> names = random.Sample(_Things, count);
            // Weight, value and 1 for fragile.
            List<int[]> things = new List<int[]>();
            for (int i = 0; i < count; i++)
            {
                int weight = random.Range(2, 11);
                things.Add(new int[] { weight, weight * random.Range(3, 7) + random.Range(0, 6), i < fragile + 2 ? 1 : 0 });
            }
            things = random.Shuffle(things);
            int limit = things.Sum(t => t[0]) * random.Range(40, 60) / 100;
            StringBuilder sb = new StringBuilder("A box is packed from these things, each available once:\n\n");
            for (int i = 0; i < count; i++) sb.Append("- ").Append(names[i]).Append(": ").Append(things[i][0]).Append(" kg, value ").Append(things[i][1]).Append(things[i][2] > 0 ? ", fragile" : "").Append('\n');
            sb.Append("\nThe box carries ").Append(limit).Append(" kg at most, and at most ").Append(fragile).Append(fragile == 1 ? " fragile thing" : " fragile things").Append(" may be in it. Things cannot be divided. What is the highest total value that fits?");
            return new AlgorithmProblem(sb.ToString(), "the total value as a whole number", Best(things, limit, fragile), Greedy(things, limit, fragile), Best(things, limit, count));
        }

        private static string Best(List<int[]> things, int limit, int fragile)
        {
            // Highest value by weight and number of fragile things used at most.
            int[,] best = new int[limit + 1, fragile + 1];
            foreach (int[] t in things)
                for (int w = limit; w >= t[0]; w--)
                    for (int f = fragile; f >= t[2]; f--)
                        best[w, f] = Math.Max(best[w, f], best[w - t[0], f - t[2]] + t[1]);
            return CodeText.I(best[limit, fragile]);
        }

        private static string Greedy(List<int[]> things, int limit, int fragile)
        {
            int value = 0;
            foreach (int[] t in things.OrderByDescending(t => t[1] * 1000 / t[0]))
            {
                if (t[0] > limit || t[2] > fragile) continue;
                limit -= t[0];
                fragile -= t[2];
                value += t[1];
            }
            return CodeText.I(value);
        }
    }
}
