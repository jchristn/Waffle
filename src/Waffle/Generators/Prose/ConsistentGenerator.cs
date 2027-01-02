namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// ambiguity.consistent: a numbered specification that is tight and can be met. The reply has to give sizes that meet it, and a claim that it
    /// contradicts itself gives none. Option levels: 1 to 5.
    /// </summary>
    public class ConsistentGenerator : ICaseGenerator
    {
        internal const int Lowest = 2;
        private static readonly IReadOnlyList<string> _Pools = new List<string> { "import", "export", "mail", "report", "search", "cleanup", "billing", "image" };

        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "Each pool writes its own log file.",
            "All times in the logs are in UTC.",
            "A worker that crashes is started again.",
            "Every pool reports its load once a minute.",
            "The sizes are read from a configuration file at the start."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.consistent"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            List<string> pools = context.Random.Sample(_Pools, ProseKit.At(level, 2, 3, 4, 5, 6));
            int high = ProseKit.At(level, 10, 12, 12, 14, 14);
            Dictionary<string, int> sizes = new Dictionary<string, int>(StringComparer.Ordinal);
            List<PoolRule> rules = Rules(context, pools, high, ProseKit.At(level, 4, 3, 2, 1, 1), sizes);
            List<string> items = context.Random.Shuffle(rules.Select(r => r.Sentence(pools.Count)).Concat(context.Random.Sample(_Filler, 2)));
            StringBuilder sb = new StringBuilder("Specification for the worker pools of the " + context.Random.Pick(MixedCase.ProjectNames) + " service:\n\n");
            for (int i = 0; i < items.Count; i++) sb.Append(CaseKit.I(i + 1)).Append(". ").Append(items[i]).Append('\n');
            sb.Append("\nThe pools are ").Append(CaseKit.Series(pools)).Append(". Choose the number of workers of each pool for this specification. End with one line for each pool in the form <pool>: <number>.");
            string reference = "These sizes meet all requirements:\n\n" + String.Join("\n", pools.Select(p => p + ": " + CaseKit.I(sizes[p])));
            CaseInstance c = MixedCase.Single(context, null, null, sb.ToString(), reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("sizes", SpecMetChecker.CheckerName, new Dictionary<string, string> { { "pools", String.Join("\n", pools) }, { "rules", String.Join("\n", rules.Select(r => r.Code())) } }))
            });
            ProseKit.Level(c, level);
            c.Parameters["pools"] = CaseKit.I(pools.Count);
            c.Parameters["rules"] = CaseKit.I(rules.Count);
            return new List<CaseInstance> { c };
        }

        // Rules that hold for hidden sizes, added until few other sizes meet them too.
        private static List<PoolRule> Rules(GeneratorContext context, List<string> pools, int high, int solutions, Dictionary<string, int> sizes)
        {
            foreach (string p in pools) sizes[p] = context.Random.Range(Lowest, high);
            List<PoolRule> rules = new List<PoolRule> { new PoolRule("min", pools, Lowest), new PoolRule("max", pools, high) };
            List<PoolRule> candidates = new List<PoolRule>();
            foreach (string a in pools)
            {
                foreach (int n in new int[] { 3, 4, 5 }) if (sizes[a] % n == 0) candidates.Add(new PoolRule("multiple", new List<string> { a }, n));
                foreach (string b in pools.Where(x => x != a))
                {
                    if (sizes[a] > sizes[b]) candidates.Add(new PoolRule("more", new List<string> { a, b }, Math.Max(1, sizes[a] - sizes[b] - context.Random.Next(2))));
                    foreach (int n in new int[] { 2, 3 }) if (sizes[a] == n * sizes[b]) candidates.Add(new PoolRule("times", new List<string> { a, b }, n));
                    if (String.CompareOrdinal(a, b) < 0) candidates.Add(new PoolRule("summax", new List<string> { a, b }, sizes[a] + sizes[b] + context.Random.Next(2)));
                }
            }
            if (pools.Count > 2 && sizes.Values.Distinct().Count() == pools.Count) rules.Add(new PoolRule("different", pools, 0));
            rules.Add(new PoolRule("sum", pools, sizes.Values.Sum()));
            foreach (PoolRule next in context.Random.Shuffle(candidates))
            {
                if (PoolSolver.Count(pools, rules, Lowest, high, solutions + 1) <= solutions) break;
                rules.Add(next);
            }
            // The sizes themselves as sums of two pools leave one solution where the candidates were not enough.
            for (int i = 1; i < pools.Count && PoolSolver.Count(pools, rules, Lowest, high, solutions + 1) > solutions; i++) rules.Add(new PoolRule(pools.Count == 2 ? "more" : "sum", Pair(pools[0], pools[i], sizes), pools.Count == 2 ? Math.Abs(sizes[pools[0]] - sizes[pools[i]]) : sizes[pools[0]] + sizes[pools[i]]));
            // Rules that the others make superfluous go, so that the specification is as short as it can be. The two limits for every pool stay.
            for (int i = rules.Count - 1; i > 1; i--)
            {
                PoolRule rule = rules[i];
                rules.RemoveAt(i);
                if (PoolSolver.Count(pools, rules, Lowest, high, solutions + 1) > solutions) rules.Insert(i, rule);
            }
            return rules;
        }

        private static List<string> Pair(string a, string b, Dictionary<string, int> sizes)
        {
            return sizes[a] >= sizes[b] ? new List<string> { a, b } : new List<string> { b, a };
        }
    }
}
