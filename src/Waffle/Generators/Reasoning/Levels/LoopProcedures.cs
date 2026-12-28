namespace Waffle.Generators.Reasoning.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of reasoning.trace.procedure: a loop over two to four numbers that change each other.
    /// </summary>
    internal static class LoopProcedures
    {
        // Numbers, steps in the loop, and the fewest and the most passes.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 2, 6, 7 }, new int[] { 3, 3, 8, 9 }, new int[] { 3, 4, 11, 13 }, new int[] { 4, 5, 15, 18 } };
        private static readonly string[] _Names = new string[] { "a", "b", "c", "d" };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                int passes = random.Range(size[2], size[3]);
                long[] start = Enumerable.Range(0, size[0]).Select(i => (long)random.Range(5, 60)).ToArray();
                List<int[]> steps = Enumerable.Range(0, size[1]).Select(i => Step(random, size[0])).ToList();
                // Every number is changed by a step, and no two steps are of the same kind for the same number.
                if (Enumerable.Range(0, size[0]).Any(r => !steps.Any(s => s[1] == r || (s[0] == 2 && s[2] == r))) || steps.Select(s => s[0] * 10 + s[1]).Distinct().Count() < steps.Count || steps.Count(s => s[0] == 2) > 1) continue;
                long[] now = (long[])start.Clone();
                List<string> trace = new List<string>();
                HashSet<string> branches = new HashSet<string>(StringComparer.Ordinal);
                List<long> seen = new List<long>();
                for (int p = 1; p <= passes; p++)
                {
                    for (int i = 0; i < steps.Count; i++) branches.Add(i + (Run(steps[i], now, p) ? "+" : "-"));
                    trace.Add("pass " + p + ": " + String.Join(", ", now.Select((v, i) => _Names[i] + "=" + v)));
                    if (now.Any(v => v < 0 || v > 999)) break;
                }
                int asked = random.Next(size[0]);
                bool both = Enumerable.Range(0, steps.Count).All(i => steps[i][0] > 2 || (branches.Contains(i + "+") && branches.Contains(i + "-")));
                if (!both || now.Any(v => v < 0 || v > 999) || trace.Select(t => t.Split(": ")[1]).Distinct().Count() < passes || trace.Select(t => t.Split(", ")[asked].Split('=')[1]).Distinct().Count() < passes / 2) continue;

                StringBuilder sb = new StringBuilder("Follow this procedure exactly.\n\n1. Set ");
                sb.Append(CaseKit.Series(start.Select((v, i) => _Names[i] + " to " + v).Append("n to 0").ToList())).Append(".\n2. Add 1 to n.\n");
                for (int i = 0; i < steps.Count; i++) sb.Append(i + 3).Append(". ").Append(Tell(steps[i])).Append('\n');
                sb.Append(steps.Count + 3).Append(". If n is less than ").Append(passes).Append(", go back to step 2.\n").Append(steps.Count + 4).Append(". Stop.\n\nWhat is the value of ").Append(_Names[asked]).Append(" when the procedure stops? Give it on a final line in the form ANSWER: <number>.");
                CaseInstance ret = LevelKit.Answered(context, level, sb.ToString(), String.Join("\n", trace) + "\nANSWER: " + now[asked], "number", CaseKit.I(now[asked]), null);
                ret.Parameters["passes"] = CaseKit.I(passes);
                ret.Parameters["work"] = CaseKit.I(passes * steps.Count);
                return ret;
            }
            throw new InvalidOperationException("trace procedure: no suitable procedure found.");
        }

        private static int[] Step(SeededRandom random, int numbers)
        {
            List<int> two = random.Sample(Enumerable.Range(0, numbers).ToList(), 2);
            int kind = random.Next(6);
            return new int[] { kind, two[0], two[1], kind == 4 ? random.Range(23, 97) : random.Range(3, 29) };
        }

        // Carries a step out and tells whether its condition was true.
        private static bool Run(int[] s, long[] now, int pass)
        {
            long x = now[s[1]];
            long y = now[s[2]];
            bool yes = s[0] == 0 ? x % 2 == 0 : x > y;
            switch (s[0])
            {
                case 0: now[s[1]] = yes ? x / 2 : x + s[3]; break;
                case 1: now[s[1]] = yes ? x - y : x + s[3]; break;
                case 2:
                    if (!yes) break;
                    now[s[1]] = y;
                    now[s[2]] = x;
                    break;
                case 3: now[s[1]] = x + pass; break;
                case 4: now[s[1]] = (x + y) % s[3]; break;
                default: now[s[1]] = Math.Abs(x - y); break;
            }
            return yes;
        }

        private static string Tell(int[] s)
        {
            string x = _Names[s[1]];
            string y = _Names[s[2]];
            switch (s[0])
            {
                case 0: return "If " + x + " is even, set " + x + " to " + x + " divided by 2. Otherwise, add " + s[3] + " to " + x + ".";
                case 1: return "If " + x + " is greater than " + y + ", subtract " + y + " from " + x + ". Otherwise, add " + s[3] + " to " + x + ".";
                case 2: return "If " + x + " is greater than " + y + ", swap the values of " + x + " and " + y + ". Otherwise, change nothing.";
                case 3: return "Add n to " + x + ".";
                case 4: return "Set " + x + " to the remainder when " + x + " plus " + y + " is divided by " + s[3] + ".";
                default: return "Set " + x + " to the difference between " + x + " and " + y + ": the larger minus the smaller.";
            }
        }
    }
}
