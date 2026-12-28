namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Merging intervals: runs of a machine belong together when the pause between them is short enough, and the pause
    /// itself is paid. Shortcuts: merging only runs that touch, and merging at a pause of exactly the limit too.
    /// </summary>
    public class BlocksFamily : IAlgorithmFamily
    {
        private static readonly int[] _Runs = new int[] { 6, 9, 12, 16, 20 };

        /// <inheritdoc />
        public string Id
        {
            get { return "blocks"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int pause = random.Range(5, 15);
            int start = random.Range(20, 60);
            List<int[]> runs = new List<int[]>();
            int at = random.Range(0, 30);
            int count = _Runs[level - 1] + random.Next(3);
            for (int i = 0; i < count; i++)
            {
                int length = random.Range(8, 40);
                runs.Add(new int[] { at, at + length });
                // Overlaps, touching runs, short pauses, pauses of exactly the limit, and long ones.
                int[] gaps = new int[] { -random.Range(1, 7), 0, random.Range(1, pause - 1), pause, pause + random.Range(1, 20) };
                at += length + gaps[i % 2 == 0 ? random.Next(5) : 2 + random.Next(3)];
            }
            StringBuilder sb = new StringBuilder();
            sb.Append("A machine has these runs, given as start and end in minutes after midnight:\n\n");
            foreach (int[] r in random.Shuffle(runs)) sb.Append("- ").Append(r[0]).Append(" to ").Append(r[1]).Append('\n');
            sb.Append("\nRuns can overlap. Two runs belong to the same block when they overlap, when they touch, or when the pause between them is shorter than ").Append(pause).Append(" minutes. A pause of exactly ").Append(pause)
                .Append(" minutes separates two blocks. Runs that are linked through other runs are in the same block too.\n\nEach block costs ").Append(start).Append(" for the start, plus 1 per minute from the start of its first run to its latest end. Pauses inside a block are paid as well. What do all blocks cost together?");
            return new AlgorithmProblem(sb.ToString(), "the total cost as a whole number", Cost(runs, pause - 1, start), Cost(runs, 0, start), Cost(runs, pause, start));
        }

        private static string Cost(List<int[]> runs, int longest, int start)
        {
            int total = 0;
            int end = Int32.MinValue / 2;
            foreach (int[] r in runs.OrderBy(r => r[0]))
            {
                if (r[0] - end > longest)
                {
                    total += start + r[1] - r[0];
                    end = r[1];
                }
                else if (r[1] > end)
                {
                    total += r[1] - end;
                    end = r[1];
                }
            }
            return CodeText.I(total);
        }
    }
}
