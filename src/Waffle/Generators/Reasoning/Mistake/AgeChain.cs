namespace Waffle.Generators.Reasoning.Mistake
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Statements about the ages of buildings, each joined from two earlier ones. A wrong step claims more than follows: a sum
    /// that is off, a limit from above taken for one from below, or the two buildings the wrong way round.
    /// </summary>
    internal static class AgeChain
    {
        private static readonly string[] _Buildings = new string[] { "barn", "bakery", "chapel", "customs house", "forge", "granary", "harbor office", "inn", "library", "lighthouse", "mill", "museum", "school", "stable", "theater", "tower" };
        private static readonly int[] _Counts = new int[] { 6, 7, 9, 11, 13 };

        internal static MistakeChain? Build(SeededRandom random, int level, int count, int wrong, int second)
        {
            List<string> names = random.Sample(_Buildings, _Counts[level - 1]);
            List<int> ages = names.Select(n => random.Range(20, 220)).ToList();
            List<AgeClaim> known = new List<AgeClaim>();
            // Every building after the first is compared with an earlier one, and some pairs more are.
            for (int i = 1; i < names.Count + 1 + level; i++)
            {
                int a = i < names.Count ? i : random.Next(names.Count);
                int b = i < names.Count ? random.Next(i) : random.Next(names.Count);
                if (a == b || known.Any(k => (k.First == a && k.Second == b) || (k.First == b && k.Second == a))) return null;
                AgeClaim claim = random.Next(2) == 0 ? Loose(random, a, b, ages) : Loose(random, b, a, ages);
                if (claim.Years == 0) return null;
                known.Add(claim);
            }
            known = random.Shuffle(known);
            int facts = known.Count;
            int?[,] most = Tightest(known, names.Count);
            List<string> steps = new List<string>();
            for (int step = 1; step <= count; step++)
            {
                bool slip = step == wrong || step == second;
                // Two claims that join, as places in the list.
                List<int[]> joins = new List<int[]>();
                for (int i = 0; i < known.Count; i++)
                    for (int j = 0; j < known.Count; j++)
                        if (known[i].Second == known[j].First && known[i].First != known[j].Second) joins.Add(new int[] { i, j });
                AgeClaim? claim = null;
                int[] from = new int[2];
                for (int attempt = 0; attempt < 40 && claim == null; attempt++)
                {
                    if (joins.Count < 1) return null;
                    from = random.Pick(joins);
                    AgeClaim c = Join(random, known[from[0]], known[from[1]], slip, level);
                    // Every claim is about another pair, or says more than the earlier one.
                    if (c.Years == 0 || Math.Abs(c.Years) > 250 || known.Any(k => k.First == c.First && k.Second == c.Second && k.Years >= c.Years)) continue;
                    if (slip && most[c.First, c.Second] >= c.Years) continue;
                    claim = c;
                }
                if (claim == null) return null;
                known.Add(claim);
                if (slip) most = Tightest(known, names.Count);
                steps.Add(Say(claim, names) + (level < 3 ? " (from " + Source(from[0], facts) + " and " + Source(from[1], facts) + ")." : "."));
            }
            StringBuilder sb = new StringBuilder("These facts are known about the ages of ").Append(names.Count).Append(" buildings:\n\n");
            for (int i = 0; i < facts; i++) sb.Append("Fact ").Append(i + 1).Append(": ").Append(Say(known[i], names)).Append(".\n");
            sb.Append("\n\"At least 5 years older\" means that the difference is 5 years or more. \"At most 5 years older\" means that the difference is not more than 5 years; the building can also be as old as the other one, or younger."
                + "\n\nEach step draws a conclusion. A step is right when it must be true if the facts and all steps before it are true. Otherwise it is wrong, also when it could be true. A step that follows from a wrong step before it is not wrong itself.");
            return new MistakeChain(sb.ToString(), steps, wrong);
        }

        // A true claim about two buildings that leaves some room.
        private static AgeClaim Loose(SeededRandom random, int a, int b, List<int> ages)
        {
            return new AgeClaim(a, b, ages[a] - ages[b] - random.Range(0, 12));
        }

        private static AgeClaim Join(SeededRandom random, AgeClaim a, AgeClaim b, bool slip, int level)
        {
            int years = a.Years + b.Years;
            if (!slip) return new AgeClaim(a.First, b.Second, years);
            // On higher levels most wrong claims are close to the right one.
            switch (level > 2 && random.Next(2) == 0 ? 0 : random.Next(4))
            {
                case 0:
                    return new AgeClaim(a.First, b.Second, years + random.Pick(new int[] { 1, 2, 10 }));
                case 1:
                    // The number of a limit from above is added instead of taken away.
                    return new AgeClaim(a.First, b.Second, Math.Abs(a.Years) + Math.Abs(b.Years));
                case 2:
                    // At most becomes at least, or the other way round.
                    return new AgeClaim(b.Second, a.First, -years);
                default:
                    return new AgeClaim(b.Second, a.First, years);
            }
        }

        // The strongest claim that follows for every two buildings; null when nothing does.
        private static int?[,] Tightest(List<AgeClaim> known, int count)
        {
            int?[,] ret = new int?[count, count];
            foreach (AgeClaim k in known)
                if (!(ret[k.First, k.Second] >= k.Years)) ret[k.First, k.Second] = k.Years;
            for (int m = 0; m < count; m++)
                for (int a = 0; a < count; a++)
                    for (int b = 0; b < count; b++)
                    {
                        int? years = ret[a, m] + ret[m, b];
                        if (a != b && years != null && !(ret[a, b] >= years)) ret[a, b] = years;
                    }
            return ret;
        }

        private static string Say(AgeClaim claim, List<string> names)
        {
            string years = CaseKit.I(Math.Abs(claim.Years)) + (Math.Abs(claim.Years) == 1 ? " year" : " years");
            return claim.Years > 0
                ? "The " + names[claim.First] + " is at least " + years + " older than the " + names[claim.Second]
                : "The " + names[claim.Second] + " is at most " + years + " older than the " + names[claim.First];
        }

        private static string Source(int index, int facts)
        {
            return index < facts ? "fact " + CaseKit.I(index + 1) : "step " + CaseKit.I(index - facts + 1);
        }
    }
}
