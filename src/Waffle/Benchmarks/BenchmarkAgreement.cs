namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Hashing;
    using Waffle.Ranking;
    using Waffle.Scoring;

    /// <summary>
    /// Compares the order of models in a dimension of Waffle with their order in public benchmarks, as docs/BENCHMARK_PLAN.md fixes it. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkAgreement
    {
        /// <summary>
        /// Fewest models for a correlation.
        /// </summary>
        public const int MinModels = 5;

        private const double _Clear = 1.959963984540054;
        private const int _Attempts = 100;

        /// <summary>
        /// The public benchmarks of each dimension that has any. A new copy.
        /// </summary>
        /// <returns>Names of benchmarks by dimension.</returns>
        public static Dictionary<string, List<string>> Pairs()
        {
            return new Dictionary<string, List<string>>(StringComparer.Ordinal)
            {
                ["instructions"] = new List<string> { BenchmarkCatalog.IfEval },
                ["reasoning"] = new List<string> { BenchmarkCatalog.Gsm8k, BenchmarkCatalog.Math, BenchmarkCatalog.Bbeh },
                ["tools"] = new List<string> { BenchmarkCatalog.Bfcl },
                ["context"] = new List<string> { BenchmarkCatalog.GraphWalks },
                ["grounding"] = new List<string> { BenchmarkCatalog.Squad },
                ["code"] = new List<string> { BenchmarkCatalog.CruxEval }
            };
        }

        /// <summary>
        /// Compare runs of Waffle with results of public benchmarks. Models are matched by name, without the tag latest.
        /// </summary>
        /// <param name="runs">Runs. Not null, no null entries.</param>
        /// <param name="results">Results. Not null, no null entries.</param>
        /// <param name="options">Options, or null for the defaults.</param>
        /// <returns>Comparisons, and what was left out.</returns>
        public static AgreementResult Compare(IEnumerable<RankingRun> runs, IEnumerable<BenchmarkResult> results, AgreementOptions? options)
        {
            List<RankingRun> given = Guard.NoNulls(runs, nameof(runs)).ToList();
            List<BenchmarkResult> all = Guard.NoNulls(results, nameof(results)).ToList();
            AgreementOptions opt = options ?? new AgreementOptions();
            AgreementResult ret = new AgreementResult();
            Dictionary<string, Dictionary<string, BenchmarkResult>> usable = Usable(all, ret.Notes);
            foreach (KeyValuePair<string, List<string>> pair in Pairs())
            {
                List<string> benchmarks = pair.Value.Where(usable.ContainsKey).ToList();
                if (benchmarks.Count < 1 || !given.Any(r => r.Cases.Any(c => c.Dimension == pair.Key))) continue;
                Dictionary<string, RankingRun> ranked = Ranked(given, pair.Key, ret.Notes);
                // The score of a dimension with several benchmarks needs all of them.
                if (benchmarks.Count == pair.Value.Count) ret.Comparisons.AddRange(One(pair.Key, benchmarks, false, ranked, usable, opt, ret.Notes));
                else ret.Notes.Add(pair.Key + ": no result for " + String.Join(", ", pair.Value.Except(benchmarks)) + ", so there is no comparison with all benchmarks of the dimension.");
                if (pair.Value.Count > 1)
                    foreach (string benchmark in benchmarks) ret.Comparisons.AddRange(One(pair.Key, new List<string> { benchmark }, true, ranked, usable, opt, ret.Notes));
            }
            return ret;
        }

        internal static string NameOf(string model)
        {
            ArgumentNullException.ThrowIfNull(model);
            string name = model.Trim().ToLowerInvariant();
            return name.EndsWith(":latest", StringComparison.Ordinal) ? name.Substring(0, name.Length - 7) : name;
        }

        // Complete results by benchmark and model, the newest of each, all with the settings that most of them have.
        private static Dictionary<string, Dictionary<string, BenchmarkResult>> Usable(List<BenchmarkResult> results, List<string> notes)
        {
            Dictionary<string, Dictionary<string, BenchmarkResult>> ret = new Dictionary<string, Dictionary<string, BenchmarkResult>>(StringComparer.Ordinal);
            foreach (IGrouping<string, BenchmarkResult> group in results.GroupBy(r => r.Benchmark, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                if (BenchmarkCatalog.Find(group.Key) == null)
                {
                    notes.Add(group.Key + " is not a benchmark that Waffle knows.");
                    continue;
                }
                foreach (BenchmarkResult r in group.Where(r => !r.Complete)) notes.Add(group.Key + " with " + r.Model + ": the result is not complete.");
                // Without its long prompts a set is another, often easier one.
                foreach (BenchmarkResult r in group.Where(r => r.Complete && r.LeftOut > 0)) notes.Add(group.Key + " with " + r.Model + ": " + r.LeftOut + " of " + r.Planned + " items did not fit the context window of the model.");
                List<BenchmarkResult> complete = group.Where(r => r.Complete && r.LeftOut < 1).ToList();
                if (complete.Count < 1) continue;
                string settings = complete.GroupBy(Settings, StringComparer.Ordinal).OrderByDescending(g => g.Select(r => NameOf(r.Model)).Distinct(StringComparer.Ordinal).Count()).ThenByDescending(g => g.Max(r => r.StartedUtc)).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
                foreach (BenchmarkResult r in complete.Where(r => Settings(r) != settings)) notes.Add(group.Key + " with " + r.Model + ": other settings (" + Settings(r) + ") than the other models (" + settings + ").");
                ret[group.Key] = complete.Where(r => Settings(r) == settings).GroupBy(r => NameOf(r.Model), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.StartedUtc).First(), StringComparer.Ordinal);
            }
            return ret;
        }

        private static string Settings(BenchmarkResult result)
        {
            string Text(IFormattable? value) => value?.ToString(null, CultureInfo.InvariantCulture) ?? "default";
            return "temperature " + Text(result.Settings.Sampling.Temperature) + ", top-p " + Text(result.Settings.Sampling.TopP) + ", max tokens " + Text(result.Settings.Sampling.MaxTokens) + ", shots " + Text(result.Settings.Shots);
        }

        // Runs that the ranking accepts for this dimension.
        private static Dictionary<string, RankingRun> Ranked(List<RankingRun> runs, string dimension, List<string> notes)
        {
            RankingResult ranking = ModelRanker.Rank(runs, new RankingOptions { Dimensions = new List<string> { dimension }, Resamples = 100 });
            Dictionary<string, RankingRun> ret = new Dictionary<string, RankingRun>(StringComparer.Ordinal);
            foreach (RankedModel m in ranking.Models)
            {
                if (m.RankFrom == null) notes.Add(dimension + " with " + m.Model + ": " + String.Join(" ", m.Reasons.Select(r => r.Text)));
                else ret[NameOf(m.Model)] = runs.First(r => r.Id == m.RunId && r.Model == m.Model);
            }
            return ret;
        }

        private static List<AgreementComparison> One(string dimension, List<string> benchmarks, bool secondary, Dictionary<string, RankingRun> runs, Dictionary<string, Dictionary<string, BenchmarkResult>> results, AgreementOptions opt, List<string> notes)
        {
            List<AgreementComparison> ret = new List<AgreementComparison>();
            List<string> models = new List<string>();
            foreach (string model in runs.Keys.Order(StringComparer.Ordinal))
            {
                List<string> missing = benchmarks.Where(b => !results[b].ContainsKey(model)).ToList();
                BenchmarkResult? other = benchmarks.Except(missing).Select(b => results[b][model]).FirstOrDefault(r => r.Quantization != null && runs[model].Quantization != null && r.Quantization != runs[model].Quantization);
                if (missing.Count > 0) notes.Add(dimension + " with " + model + ": no result for " + String.Join(", ", missing) + ".");
                else if (other != null) notes.Add(dimension + " with " + model + ": the weights differ, " + runs[model].Quantization + " and " + other.Quantization + ".");
                else models.Add(model);
            }
            if (models.Count < 2) return ret;

            List<PublicItems> items = benchmarks.Select(b => new PublicItems(BenchmarkCatalog.Find(b)!, models.Select(m => results[b][m]).ToList())).ToList();
            if (items.Any(i => i.Items < 1))
            {
                notes.Add(dimension + ": the models have no items of " + String.Join(", ", benchmarks) + " in common.");
                return ret;
            }
            List<Dictionary<string, RankingCase>> cases = models.Select(m => runs[m].Cases.Where(c => c.Dimension == dimension && c.Score != null).GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal)).ToList();
            List<string> ids = cases[0].Keys.Where(id => cases.TrueForAll(c => c.ContainsKey(id))).Order(StringComparer.Ordinal).ToList();
            ScoreStratum stratum = ScoreStratum.From(cases.Select(c => (IReadOnlyList<RankingCase>)ids.Select(id => c[id]).ToList()).ToList());
            string key = dimension + " " + String.Join(",", benchmarks);
            ClusterBootstrap waffle = new ClusterBootstrap(new List<ScoreStratum> { stratum }, models.Count, 4000, SeededRandom.From(opt.Seed, "agreement-pairs", key));
            double[] scores = waffle.Scores.ToArray();
            double[] publicly = new double[models.Count];
            foreach (PublicItems i in items)
            {
                double[] part = i.Scores();
                for (int m = 0; m < models.Count; m++) publicly[m] += part[m] / items.Count;
            }

            List<double[]> drawnWaffle = new List<double[]>();
            List<double[]> drawnPublic = new List<double[]>();
            SeededRandom random = SeededRandom.From(opt.Seed, "agreement-tests", key);
            for (int r = 0; r < opt.Resamples; r++)
            {
                drawnWaffle.Add(Draw(stratum, scores, random));
                double[] sums = new double[models.Count];
                foreach (PublicItems i in items) i.Draw(random, 1.0 / items.Count, sums);
                drawnPublic.Add(sums);
            }

            foreach (AgreementPartEnum part in new AgreementPartEnum[] { AgreementPartEnum.Confirmation, AgreementPartEnum.Development, AgreementPartEnum.All })
            {
                List<int> chosen = Enumerable.Range(0, models.Count).Where(m => part == AgreementPartEnum.All || IsDevelopment(models[m], dimension, opt) == (part == AgreementPartEnum.Development)).ToList();
                if (chosen.Count < 2) continue;
                AgreementComparison c = new AgreementComparison { Dimension = dimension, Benchmarks = benchmarks.ToList(), Part = part, Secondary = secondary, Cases = ids.Count, Templates = stratum.Weights.Length, Items = items.Sum(i => i.Items) };
                double[] x = chosen.Select(m => scores[m]).ToArray();
                double[] y = chosen.Select(m => publicly[m]).ToArray();
                double[] ranksX = RankCorrelation.Ranks(x);
                double[] ranksY = RankCorrelation.Ranks(y);
                c.Models = chosen.Select((m, i) => new AgreementModel { Model = models[m], Waffle = x[i], Public = y[i], WaffleRank = ranksX[i], PublicRank = ranksY[i] })
                    .OrderByDescending(m => Math.Abs(m.WaffleRank - m.PublicRank)).ThenBy(m => m.WaffleRank).ThenBy(m => m.Model, StringComparer.Ordinal).ToList();
                foreach (int a in chosen)
                    foreach (int b in chosen.Where(b => b > a)) c.Pairs.Add(Pair(models, a, b, waffle, scores, publicly, items));
                if (chosen.Count >= MinModels)
                {
                    c.Spearman = Correlation(RankCorrelation.Spearman, chosen, x, y, drawnWaffle, drawnPublic, SeededRandom.From(opt.Seed, "agreement-models", key, part.ToString()));
                    c.Kendall = Correlation(RankCorrelation.Kendall, chosen, x, y, drawnWaffle, drawnPublic, SeededRandom.From(opt.Seed, "agreement-models", key, part.ToString()));
                }
                c.Verdict = VerdictOf(c);
                ret.Add(c);
            }
            return ret;
        }

        private static bool IsDevelopment(string model, string dimension, AgreementOptions opt)
        {
            return opt.Development.Any(d =>
            {
                int at = d.LastIndexOf('=');
                return at < 0 ? NameOf(d) == model : NameOf(d.Substring(0, at)) == model && String.Equals(d.Substring(at + 1).Trim(), dimension, StringComparison.OrdinalIgnoreCase);
            });
        }

        // Templates drawn again. Resamples of few templates are too alike, so their distance from the score is stretched as in the ranking.
        private static double[] Draw(ScoreStratum stratum, double[] scores, SeededRandom random)
        {
            int templates = stratum.Weights.Length;
            if (templates < 2) return scores;
            double[] ret = new double[scores.Length];
            double weight = 0;
            for (int i = 0; i < templates; i++)
            {
                int drawn = random.Next(templates);
                weight += stratum.Weights[drawn];
                for (int m = 0; m < ret.Length; m++) ret[m] += stratum.Sums[m][drawn];
            }
            double stretch = Math.Sqrt(templates / (templates - 1.0));
            for (int m = 0; m < ret.Length; m++) ret[m] = scores[m] + (ret[m] / weight - scores[m]) * stretch;
            return ret;
        }

        private static AgreementModelPair Pair(List<string> models, int a, int b, ClusterBootstrap waffle, double[] scores, double[] publicly, List<PublicItems> items)
        {
            double difference = scores[a] - scores[b];
            double half = StudentT.Critical(0.05, waffle.Freedom(a, b)) * waffle.Error(a, b);
            double other = publicly[a] - publicly[b];
            double otherHalf = _Clear * Math.Sqrt(items.Sum(i => i.Variance(a, b)) / items.Count / items.Count);
            bool clear = waffle.PValue(a, b) <= 0.05 && Math.Abs(other) > otherHalf + 1e-12;
            return new AgreementModelPair
            {
                First = models[a], Second = models[b], WaffleDifference = difference, WaffleLow = difference - half, WaffleHigh = difference + half, PublicDifference = other, PublicLow = other - otherHalf, PublicHigh = other + otherHalf,
                Verdict = !clear ? AgreementPairEnum.Open : Math.Sign(difference) == Math.Sign(other) ? AgreementPairEnum.Agrees : AgreementPairEnum.Contradicts
            };
        }

        private static AgreementCorrelation Correlation(Func<IReadOnlyList<double>, IReadOnlyList<double>, double> measure, List<int> chosen, double[] x, double[] y, List<double[]> drawnWaffle, List<double[]> drawnPublic, SeededRandom random)
        {
            AgreementCorrelation ret = new AgreementCorrelation();
            double value = measure(x, y);
            if (Double.IsNaN(value)) return ret;
            ret.Value = value;
            List<double> tests = new List<double>();
            List<double> models = new List<double>();
            for (int r = 0; r < drawnWaffle.Count; r++)
            {
                double fixedModels = measure(chosen.Select(m => drawnWaffle[r][m]).ToArray(), chosen.Select(m => drawnPublic[r][m]).ToArray());
                if (!Double.IsNaN(fixedModels)) tests.Add(fixedModels);
                for (int attempt = 0; attempt < _Attempts; attempt++)
                {
                    // One or two different models have no order to speak of.
                    int[] drawn = chosen.Select(m => chosen[random.Next(chosen.Count)]).ToArray();
                    if (drawn.Distinct().Count() < 3) continue;
                    double other = measure(drawn.Select(m => drawnWaffle[r][m]).ToArray(), drawn.Select(m => drawnPublic[r][m]).ToArray());
                    if (Double.IsNaN(other)) continue;
                    models.Add(other);
                    break;
                }
            }
            tests.Sort();
            models.Sort();
            if (tests.Count > 0)
            {
                ret.TestsLow = BootstrapInterval.Percentile(tests, 0.025);
                ret.TestsHigh = BootstrapInterval.Percentile(tests, 0.975);
            }
            if (models.Count > 0)
            {
                ret.ModelsLow = BootstrapInterval.Percentile(models, 0.025);
                ret.ModelsHigh = BootstrapInterval.Percentile(models, 0.975);
            }
            ret.PValue = RankCorrelation.PValue(x, y, measure, random);
            return ret;
        }

        private static AgreementVerdictEnum VerdictOf(AgreementComparison c)
        {
            if (c.Spearman == null) return AgreementVerdictEnum.Undecided;
            int agree = c.Pairs.Count(p => p.Verdict == AgreementPairEnum.Agrees);
            int contradict = c.Pairs.Count(p => p.Verdict == AgreementPairEnum.Contradicts);
            if (c.Spearman.ModelsHigh < 0.5 || contradict > agree) return AgreementVerdictEnum.Disagrees;
            return c.Spearman.ModelsLow > 0 && c.Spearman.PValue <= 0.05 && contradict < 1 ? AgreementVerdictEnum.Agrees : AgreementVerdictEnum.Undecided;
        }
    }
}
