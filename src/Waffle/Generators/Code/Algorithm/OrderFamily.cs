namespace Waffle.Generators.Code.Algorithm
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Ordering tasks with prerequisites, where the shortest available task goes first and the later letter wins among
    /// equal ones. Shortcuts: the earlier letter wins, and the longest goes first.
    /// </summary>
    public class OrderFamily : IAlgorithmFamily
    {
        private static readonly int[] _Tasks = new int[] { 6, 8, 10, 13, 15 };

        /// <inheritdoc />
        public string Id
        {
            get { return "order"; }
        }

        /// <inheritdoc />
        public AlgorithmProblem Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            level = Math.Clamp(level, 1, 5);
            int count = _Tasks[level - 1] + random.Next(2);
            List<string> names = "ABCDEFGHJKLMNPQRS".Substring(0, count).Select(c => c.ToString()).ToList();
            // A hidden order keeps the prerequisites free of circles.
            List<string> hidden = random.Shuffle(names);
            Dictionary<string, List<string>> needs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            Dictionary<string, int> hours = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                needs[hidden[i]] = random.Sample(hidden.Take(i).ToList(), Math.Min(i, random.Next(3))).OrderBy(n => n, StringComparer.Ordinal).ToList();
                hours[hidden[i]] = random.Range(1, 4);
            }
            StringBuilder sb = new StringBuilder("One worker does these tasks, one after the other:\n\n");
            foreach (string n in names) sb.Append("- ").Append(n).Append(": ").Append(hours[n]).Append(hours[n] == 1 ? " hour" : " hours").Append(needs[n].Count < 1 ? "" : ", after " + String.Join(" and ", needs[n])).Append('\n');
            sb.Append("\nA task can start only when all tasks named after \"after\" are done. Whenever the worker is free, the next task is the shortest one that can start now. When several of these take equally long, the one whose letter comes last in the alphabet goes first. In which order are the tasks done?");
            string right = Run(names, needs, hours, 1, true);
            return new AlgorithmProblem(sb.ToString(), "the letters in this order, such as " + String.Join(" ", names.Take(3)) + " and so on, separated by spaces", right, Run(names, needs, hours, 1, false), Run(names, needs, hours, -1, true));
        }

        private static string Run(List<string> names, Dictionary<string, List<string>> needs, Dictionary<string, int> hours, int sign, bool last)
        {
            List<string> done = new List<string>();
            while (done.Count < names.Count)
            {
                IOrderedEnumerable<string> ready = names.Where(n => !done.Contains(n) && needs[n].All(done.Contains)).OrderBy(n => sign * hours[n]);
                done.Add((last ? ready.ThenByDescending(n => n, StringComparer.Ordinal) : ready.ThenBy(n => n, StringComparer.Ordinal)).First());
            }
            return String.Join(" ", done);
        }
    }
}
