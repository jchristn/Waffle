namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Judges tests by the results of several models. It only points at tests to look at. Leaving a test out because of its results
    /// would fit the test to the models, so nothing here changes a score. Thread safe (stateless).
    /// </summary>
    public static class TestQuality
    {
        /// <summary>
        /// Fewest models that say something about a test. With fewer, no row is returned.
        /// </summary>
        public const int MinModels = 5;

        /// <summary>
        /// A test with a correlation below this counts as discriminating negatively. Around zero the sign is chance.
        /// </summary>
        public const double NegativeBelow = -0.2;

        /// <summary>
        /// Compute the rows for every template and case that at least <see cref="MinModels"/> models have in the same content.
        /// </summary>
        /// <param name="runs">Runs, several of a model included. Not null, without null. The newest run of a model with the most common
        /// suites and seed counts.</param>
        /// <returns>Rows of templates, each followed by those of its cases, in the order of their ids.</returns>
        public static List<TestQualityRow> Compute(IEnumerable<RankingRun> runs)
        {
            IReadOnlyCollection<RankingRun> given = Guard.NoNulls(runs, nameof(runs));
            List<RankingRun> alike = Alike(given);
            List<Dictionary<string, RankingCase>> models = alike.Select(r => r.Cases.Where(c => c.Score != null).GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal)).ToList();
            Dictionary<string, List<int>> having = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int m = 0; m < models.Count; m++)
                foreach (string id in models[m].Keys)
                {
                    if (!having.TryGetValue(id, out List<int>? known)) having[id] = known = new List<int>();
                    known.Add(m);
                }
            Dictionary<string, RestScores> rests = new Dictionary<string, RestScores>(StringComparer.Ordinal);
            List<TestQualityRow> ret = new List<TestQualityRow>();
            foreach (IGrouping<string, string> template in having.Keys.GroupBy(id => models[having[id][0]][id].Template, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                List<TestQualityRow> cases = new List<TestQualityRow>();
                foreach (string id in template.Where(id => having[id].Count >= MinModels).OrderBy(id => models[having[id][0]][id].CaseId.Length).ThenBy(id => id, StringComparer.Ordinal))
                    cases.Add(Row(models, having[id], new List<string> { id }, rests, id));
                if (cases.Count < 1) continue;
                // For the template as a whole, the models that have all of its cases.
                List<string> ids = cases.Select(c => c.CaseId!).ToList();
                List<int> whole = Enumerable.Range(0, models.Count).Where(m => ids.TrueForAll(models[m].ContainsKey)).ToList();
                if (whole.Count >= MinModels) ret.Add(Row(models, whole, ids, rests, null));
                ret.AddRange(cases);
            }
            return ret;
        }

        private static List<RankingRun> Alike(IReadOnlyCollection<RankingRun> runs)
        {
            List<RankingRun> ordered = runs.OrderByDescending(r => r.StartedUtc).ThenByDescending(r => r.Id, StringComparer.Ordinal).ToList();
            // A suite that only some runs used does not separate them. Its cases are counted over the runs that have them.
            Dictionary<string, string> usual = ordered.SelectMany(r => r.Suites.Select(s => new KeyValuePair<string, string>(s.Id, Content(s)))).GroupBy(p => p.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.GroupBy(p => p.Value, StringComparer.Ordinal).OrderByDescending(v => v.Count()).ThenByDescending(v => v.Key, StringComparer.Ordinal).First().Key, StringComparer.Ordinal);
            List<RankingRun> same = ordered.Where(r => r.Suites.TrueForAll(s => usual[s.Id] == Content(s))).ToList();
            int? seed = same.GroupBy(r => r.Seed).OrderByDescending(g => g.Select(r => r.Model).Distinct(StringComparer.Ordinal).Count()).ThenByDescending(g => g.Max(r => r.StartedUtc)).FirstOrDefault()?.Key;
            return same.Where(r => r.Seed == seed).GroupBy(r => r.Model, StringComparer.Ordinal).Select(g => g.First()).OrderBy(r => r.Model, StringComparer.Ordinal).ToList();
        }

        private static string Content(SuiteInfo suite)
        {
            return suite.Version.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + suite.Sha256;
        }

        private static TestQualityRow Row(List<Dictionary<string, RankingCase>> models, List<int> having, List<string> ids, Dictionary<string, RestScores> rests, string? caseId)
        {
            string key = String.Join(',', having);
            if (!rests.TryGetValue(key, out RestScores? rest)) rests[key] = rest = new RestScores(having.Select(m => models[m]).ToList());
            RankingCase first = models[having[0]][ids[0]];
            List<double> own = having.Select(m => ids.Average(id => models[m][id].Score!.Value)).ToList();
            List<RankingCase> all = having.SelectMany(m => ids.Select(id => models[m][id])).ToList();
            TestQualityRow ret = new TestQualityRow
            {
                Template = first.Template, CaseId = caseId, Dimension = first.Dimension, SubDimension = first.SubDimension, Models = having.Count, Cases = ids.Count,
                SolveRate = all.Count(c => c.Solved) / (double)all.Count, MeanScore = own.Average(), Discrimination = Correlation(own, rest.Without(ids))
            };
            if (all.TrueForAll(c => !c.SolvedOnce)) ret.Flags.Add(TestFlags.NobodySolves);
            if (all.TrueForAll(c => c.Solved)) ret.Flags.Add(TestFlags.EverybodySolves);
            if (ret.Discrimination < NegativeBelow) ret.Flags.Add(TestFlags.NegativeDiscrimination);
            ret.Review = caseId == null && ret.Flags.Any(f => f != TestFlags.EverybodySolves);
            return ret;
        }

        /// <summary>
        /// The correlation of Pearson.
        /// </summary>
        /// <param name="first">Values. Not null.</param>
        /// <param name="second">As many values. Not null.</param>
        /// <returns>Correlation, or null when either has no spread.</returns>
        internal static double? Correlation(IReadOnlyList<double> first, IReadOnlyList<double> second)
        {
            Guard.NotNull(first, nameof(first));
            Guard.NotNull(second, nameof(second));
            int n = Math.Min(first.Count, second.Count);
            if (n < 2) return null;
            double a = first.Take(n).Average();
            double b = second.Take(n).Average();
            double both = 0;
            double one = 0;
            double two = 0;
            for (int i = 0; i < n; i++)
            {
                both += (first[i] - a) * (second[i] - b);
                one += (first[i] - a) * (first[i] - a);
                two += (second[i] - b) * (second[i] - b);
            }
            return one < 1e-15 || two < 1e-15 ? null : both / Math.Sqrt(one * two);
        }
    }
}
