namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Hashing;
    using Waffle.Reporting;

    /// <summary>
    /// Ranks models with ties. Models are compared in pairs on the same cases. The standard error of a difference comes from resamples of
    /// whole templates, its p-value from the t distribution, and the p-values are corrected for all pairs after Holm. A rank is a range,
    /// because models that cannot be told apart share it. The same input gives the same result. Thread safe (stateless).
    /// </summary>
    public static class ModelRanker
    {
        /// <summary>
        /// Rank models by their runs.
        /// </summary>
        /// <param name="runs">Runs, several of a model included. Not null, without null.</param>
        /// <param name="options">Options, or null for defaults.</param>
        /// <returns>Every model once, with a rank or the reasons why it has none.</returns>
        public static RankingResult Rank(IEnumerable<RankingRun> runs, RankingOptions? options)
        {
            IReadOnlyCollection<RankingRun> given = Guard.NoNulls(runs, nameof(runs));
            RankingOptions opt = options ?? new RankingOptions();
            List<string> dimensions = opt.Dimensions.Distinct(StringComparer.Ordinal).ToList();
            List<RankingEntrant> all = given.OrderByDescending(r => r.StartedUtc).ThenByDescending(r => r.Id, StringComparer.Ordinal).Select(r => new RankingEntrant(r, dimensions, opt)).ToList();
            List<RankingEntrant> chosen = Choose(all, dimensions);

            RankingResult ret = new RankingResult();
            List<List<RankingEntrant>> pools = chosen.Where(e => e.Reasons.Count < 1).GroupBy(e => String.Join('\n', e.Measured), StringComparer.Ordinal).Select(g => g.OrderBy(e => e.Run.Model, StringComparer.Ordinal).ToList())
                .OrderByDescending(p => p[0].Measured.Count).ThenByDescending(p => p.Count).ThenBy(p => String.Join('\n', p[0].Measured), StringComparer.Ordinal).ToList();
            int number = 0;
            foreach (List<RankingEntrant> pool in pools)
            {
                if (pool.Count > 1) Pool(pool, ++number, opt, ret);
                else pool[0].Reasons.Add(new ReportMessage(RankingReasonCodes.NothingToCompare, "No other model has scores that cover the same dimensions."));
            }
            ret.Models.AddRange(chosen.Where(e => e.Reasons.Count > 0).OrderBy(e => e.Run.Model, StringComparer.Ordinal).Select(e => new RankedModel
            {
                Model = e.Run.Model, RunId = e.Run.Id, Dimensions = e.Measured.ToList(), NotMeasured = e.NotMeasured.ToList(), CasesTooLong = e.CasesTooLong, Reasons = e.Explained()
            }));
            return ret;
        }

        /// <summary>
        /// The run that counts for each model: the newest that qualifies and was made like most others, or else the newest.
        /// </summary>
        private static List<RankingEntrant> Choose(List<RankingEntrant> all, List<string> dimensions)
        {
            List<RankingEntrant> able = all.Where(e => e.Reasons.Count < 1).ToList();
            RankingEntrant? pattern = Common(able, e => e.Setup);
            if (pattern == null) return all.GroupBy(e => e.Run.Model, StringComparer.Ordinal).Select(g => g.First()).ToList();
            foreach (RankingEntrant e in all) if (!ReferenceEquals(e, pattern)) e.CompareSetup(pattern);
            List<RankingEntrant> alike = able.Where(e => e.Reasons.Count < 1).ToList();
            foreach (string dimension in dimensions)
            {
                // The whole dimension is that of the runs that could be given the most of it.
                List<RankingEntrant> having = alike.Where(e => e.Has(dimension)).ToList();
                int fewest = having.Count < 1 ? 0 : having.Min(e => e.NotGiven(dimension));
                RankingEntrant? cases = Common(having.Where(e => e.NotGiven(dimension) == fewest).ToList(), e => e.CasesOf(dimension));
                if (cases == null) continue;
                string expected = cases.CasesOf(dimension);
                foreach (RankingEntrant e in having) e.CompareCases(dimension, expected);
            }
            foreach (RankingEntrant e in alike) e.EndCases();
            return all.GroupBy(e => e.Run.Model, StringComparer.Ordinal).Select(g => g.FirstOrDefault(e => e.Reasons.Count < 1) ?? g.First()).ToList();
        }

        // The key that most models have. Among equals that of the newest run.
        private static RankingEntrant? Common(List<RankingEntrant> entrants, Func<RankingEntrant, string> key)
        {
            return entrants.GroupBy(key, StringComparer.Ordinal).OrderByDescending(g => g.Select(e => e.Run.Model).Distinct(StringComparer.Ordinal).Count())
                .ThenByDescending(g => g.Max(e => e.Run.StartedUtc)).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault()?.First();
        }

        private static void Pool(List<RankingEntrant> pool, int number, RankingOptions opt, RankingResult result)
        {
            List<string> measured = pool[0].Measured;
            List<ScoreStratum> strata = new List<ScoreStratum>();
            int cases = 0;
            foreach (string dimension in measured)
            {
                // A case that could not be graded for one model is left out for all, so that every score rests on the same cases.
                HashSet<string> shared = new HashSet<string>(pool[0].Scored(dimension).Keys, StringComparer.Ordinal);
                foreach (RankingEntrant e in pool.Skip(1)) shared.IntersectWith(e.Scored(dimension).Keys);
                List<string> ids = shared.Order(StringComparer.Ordinal).ToList();
                if (ids.Count < 1) continue;
                cases += ids.Count;
                strata.Add(ScoreStratum.From(pool.Select(e => (IReadOnlyList<RankingCase>)ids.Select(id => e.Scored(dimension)[id]).ToList()).ToList()));
            }
            ClusterBootstrap bootstrap = new ClusterBootstrap(strata, pool.Count, opt.Resamples, SeededRandom.From(opt.Seed, "ranking", String.Join(",", measured)));

            List<RankingPair> pairs = new List<RankingPair>();
            bool[,] apart = new bool[pool.Count, pool.Count];
            List<int[]> indexes = new List<int[]>();
            for (int a = 0; a < pool.Count; a++)
                for (int b = a + 1; b < pool.Count; b++)
                    indexes.Add(bootstrap.Scores[a] >= bootstrap.Scores[b] ? new int[] { a, b } : new int[] { b, a });
            List<double> values = indexes.Select(i => bootstrap.PValue(i[0], i[1])).ToList();
            List<double> adjusted = HolmCorrection.Adjust(values);
            List<double> smallest = new List<double>();
            for (int i = 0; i < indexes.Count; i++)
            {
                int first = indexes[i][0];
                int second = indexes[i][1];
                RankingPair pair = new RankingPair
                {
                    First = pool[first].Run.Model, Second = pool[second].Run.Model, Difference = bootstrap.Scores[first] - bootstrap.Scores[second], Error = bootstrap.Error(first, second),
                    PValue = values[i], AdjustedPValue = adjusted[i], Separable = adjusted[i] <= opt.Alpha
                };
                pairs.Add(pair);
                apart[first, second] = apart[second, first] = pair.Separable;
                // The first step of the correction, which the largest difference has to pass, is the strictest.
                smallest.Add(RankingPower.SmallestDifference(pair.Error, bootstrap.Freedom(first, second), Math.Max(1e-12, opt.Alpha / indexes.Count), opt.Power));
            }
            smallest.Sort();
            double middle = Scoring.BootstrapInterval.Percentile(smallest, 0.5);

            List<int> order = Enumerable.Range(0, pool.Count).OrderByDescending(m => Math.Round(bootstrap.Scores[m], 12)).ThenBy(m => m).ToList();
            List<List<int>> groups = RankGroups.Find(order, apart);
            foreach (int m in order)
            {
                double score = bootstrap.Scores[m];
                double half = StudentT.Critical(0.05, bootstrap.Freedom(m, -1)) * bootstrap.Error(m, -1);
                result.Models.Add(new RankedModel
                {
                    Model = pool[m].Run.Model, RunId = pool[m].Run.Id, Score = score, Low = score - half, High = score + half, Pool = number, PoolModels = pool.Count, Cases = cases, SmallestDifference = middle,
                    RankFrom = 1 + order.Count(o => apart[m, o] && bootstrap.Scores[o] > score), RankTo = pool.Count - order.Count(o => apart[m, o] && bootstrap.Scores[o] < score),
                    Groups = Enumerable.Range(0, groups.Count).Where(g => groups[g].Contains(m)).Select(g => g + 1).ToList(), Dimensions = measured.ToList(), NotMeasured = pool[m].NotMeasured.ToList(), CasesTooLong = pool[m].CasesTooLong
                });
            }
            result.Pairs.AddRange(pairs.OrderByDescending(p => p.Difference).ThenBy(p => p.First, StringComparer.Ordinal).ThenBy(p => p.Second, StringComparer.Ordinal));
        }

        internal static string Percent(double value)
        {
            return (value * 100).ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
