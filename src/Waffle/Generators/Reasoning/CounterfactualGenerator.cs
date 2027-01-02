namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.counterfactual: race times stated relative to each other; who won, and who wins if one stated
    /// difference is reversed. The generator guarantees unique winners and that the counterfactual winner differs. Levels 2 to 5 have
    /// 5, 6, 7 and 8 runners, statements of several kinds in any order, one to three changes, and from level 4 on they ask for the second or
    /// third place. Level 1 makes the cases that the template had before it had levels.
    /// </summary>
    public class CounterfactualGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningCounterfactual"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, RaceTask.Highest);
            // Read for every level, so that the validation knows the option.
            int n = context.GetInt("runners", 4);
            if (level > 1) return new List<CaseInstance> { RaceTask.Make(context, level) };
            for (int attempt = 0; attempt < 500; attempt++)
            {
                List<string> people = context.Random.Sample(WordBank.Names, n);
                int baseTime = context.Random.Range(28, 45);
                int[] refOf = new int[n];
                int[] delta = new int[n];
                for (int i = 1; i < n; i++)
                {
                    refOf[i] = context.Random.Next(i);
                    delta[i] = context.Random.Range(1, 6) * (context.Random.Next(2) == 0 ? 1 : -1);
                }
                int flip = context.Random.Range(1, n - 1);
                int[] t1 = Times(n, baseTime, refOf, delta, 0);
                int[] t2 = Times(n, baseTime, refOf, delta, flip);
                int w1 = Winner(t1);
                int w2 = Winner(t2);
                if (w1 < 0 || w2 < 0 || w1 == w2) continue;

                StringBuilder sb = new StringBuilder();
                sb.Append(n).Append(" friends ran a race. ").Append(people[0]).Append(" finished in ").Append(baseTime).Append(" minutes. ");
                for (int i = 1; i < n; i++) sb.Append(Relation(people, i, refOf[i], delta[i])).Append(' ');
                sb.Append("\n\nQuestion 1: Who finished first?\n");
                sb.Append("Question 2: Suppose instead that ").Append(Relation(people, flip, refOf[flip], -delta[flip]).TrimEnd('.'))
                    .Append(", and every other statement stays the same. Who would have finished first then?\n\n");
                sb.Append("Give the two names on final lines in the form ORIGINAL: <name> and CHANGED: <name>.");
                string reference = "Times as stated: " + String.Join(", ", Enumerable.Range(0, n).Select(i => people[i] + " " + t1[i])) + ".\n"
                    + "With the change: " + String.Join(", ", Enumerable.Range(0, n).Select(i => people[i] + " " + t2[i])) + ".\n"
                    + "ORIGINAL: " + people[w1] + "\nCHANGED: " + people[w2];
                CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reference);
                CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("original", "ORIGINAL", people[w1]), CaseKit.Exact("changed", "CHANGED", people[w2]));
                if (level == 1)
                {
                    c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                    CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ORIGINAL: " + people[w1] + "\nCHANGED: " + people[w1]);
                }
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("counterfactual: no scenario with distinct winners found.");
        }

        private static string Relation(List<string> people, int i, int r, int d)
        {
            return people[i] + " finished " + Math.Abs(d) + " minute" + (Math.Abs(d) == 1 ? "" : "s") + (d > 0 ? " slower" : " faster") + " than " + people[r] + ".";
        }

        private static int[] Times(int n, int baseTime, int[] refOf, int[] delta, int flip)
        {
            int[] t = new int[n];
            t[0] = baseTime;
            for (int i = 1; i < n; i++) t[i] = t[refOf[i]] + (i == flip ? -delta[i] : delta[i]);
            return t;
        }

        private static int Winner(int[] t)
        {
            int min = t.Min();
            return t.Count(x => x == min) == 1 ? Array.IndexOf(t, min) : -1;
        }
    }
}
