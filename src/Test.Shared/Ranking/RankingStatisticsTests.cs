namespace Test.Shared.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Hashing;
    using Waffle.Ranking;

    /// <summary>
    /// The statistics of the ranking against other ways to compute them, and against simulated leaderboards whose truth is known.
    /// </summary>
    public static class RankingStatisticsTests
    {
        private const string _Suite = "Ranking-Statistics";
        private const int _Leaderboards = 400;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Statistics of the ranking", new List<TestCaseDescriptor>
            {
                Case("StudentTables", "The t distribution has the values of printed tables", Tables),
                Case("StudentIntegral", "The t distribution agrees with the integral of its density", Integral),
                Case("Holm", "The correction of Holm agrees with its definition", Holm),
                Case("Score", "A score is the mean of dimensions, sub-dimensions and kinds", Score),
                Case("StandardError", "The bootstrap agrees with the formula for clustered ratios", StandardError),
                Case("IdenticalModels", "Identical models share a group in at least 95% of simulated leaderboards", () => Identical(0, 5)),
                Case("EquallyGoodModels", "Models that are equally good and strong in other tests share a group in at least 95% of simulated leaderboards", () => Identical(1, 5)),
                Case("ManyIdenticalModels", "Eleven identical models share a group in at least 95% of simulated leaderboards", () => Identical(0.5, 11)),
                Case("Power", "A true difference of the size that is claimed is found in 80% of simulated leaderboards", Power)
            });
        }

        private static void Tables()
        {
            foreach (double[] row in new double[][] { new double[] { 1, 0.05, 12.7062 }, new double[] { 2, 0.05, 4.30265 }, new double[] { 10, 0.05, 2.22814 }, new double[] { 29, 0.05, 2.04523 }, new double[] { 29, 0.4, 0.85419 }, new double[] { 5, 0.01, 4.03214 }, new double[] { 1e7, 0.05, 1.95996 } })
            {
                CoreAssert.True(Math.Abs(StudentT.Critical(row[1], row[0]) - row[2]) < 1e-4 * row[2], "critical value for " + row[0] + " and " + row[1] + ": " + StudentT.Critical(row[1], row[0]));
                CoreAssert.True(Math.Abs(StudentT.TwoSided(row[2], row[0]) - row[1]) < 1e-4, "probability for " + row[0]);
            }
            CoreAssert.True(StudentT.TwoSided(0, 5) == 1 && StudentT.TwoSided(Double.PositiveInfinity, 5) == 0 && StudentT.TwoSided(Double.NaN, 5) == 1, "ends of the range");
        }

        private static void Integral()
        {
            foreach (double freedom in new double[] { 1, 2.5, 6, 29.3 })
                foreach (double t in new double[] { 0.3, 1, 2.2, 5 })
                {
                    // The substitution x = sqrt(v) tan(a) makes the range finite and the integrand cos(a)^(v-1).
                    double end = Math.Atan(t / Math.Sqrt(freedom));
                    double inside = Simpson(a => Math.Pow(Math.Cos(a), freedom - 1), 0, end);
                    double all = Simpson(a => Math.Pow(Math.Cos(a), freedom - 1), 0, end) + Simpson(a => Math.Pow(Math.Sin(a), freedom - 1), 0, Math.PI / 2 - end);
                    CoreAssert.True(Math.Abs(StudentT.TwoSided(t, freedom) - (1 - inside / all)) < 1e-5, "t " + t + " with " + freedom + ": " + StudentT.TwoSided(t, freedom) + " and " + (1 - inside / all));
                }
        }

        private static double Simpson(Func<double, double> f, double from, double to)
        {
            const int steps = 20000;
            double width = (to - from) / steps;
            double sum = f(from) + f(to);
            for (int i = 1; i < steps; i++) sum += f(from + i * width) * (i % 2 == 0 ? 2 : 4);
            return sum * width / 3;
        }

        private static void Holm()
        {
            CoreAssert.Equal("0.03 0.06 0.06 0.02", String.Join(" ", HolmCorrection.Adjust(new List<double> { 0.01, 0.04, 0.03, 0.005 }).Select(p => FormattableString.Invariant($"{p:0.####}"))), "the usual example");
            SeededRandom random = SeededRandom.From(1, "holm");
            for (int round = 0; round < 200; round++)
            {
                List<double> values = Enumerable.Range(0, 1 + random.Next(12)).Select(i => Math.Round(random.NextDouble() * random.NextDouble(), 2)).ToList();
                List<double> adjusted = HolmCorrection.Adjust(values);
                foreach (double alpha in new double[] { 0.0101, 0.0501, 0.2001 })
                {
                    // The definition: reject the smallest while it is below alpha over the number that is left, and then stop.
                    List<int> left = Enumerable.Range(0, values.Count).ToList();
                    HashSet<int> rejected = new HashSet<int>();
                    while (left.Count > 0)
                    {
                        int least = left.MinBy(i => values[i]);
                        if (values[least] > alpha / left.Count) break;
                        rejected.Add(least);
                        left.Remove(least);
                    }
                    CoreAssert.True(Enumerable.Range(0, values.Count).All(i => rejected.Contains(i) == adjusted[i] <= alpha), "round " + round);
                }
            }
            CoreAssert.Equal(0, HolmCorrection.Adjust(new List<double>()).Count, "no values");
        }

        private static RankingOptions Options(params string[] dimensions)
        {
            return new RankingOptions { Dimensions = dimensions.ToList(), MinCasesPerDimension = 1 };
        }

        private static void Score()
        {
            SeededRandom random = SeededRandom.From(3, "score");
            List<RankingRun> runs = new List<RankingRun>();
            foreach (string model in new string[] { "a", "b" })
            {
                RankingRun run = RankingData.Run(model, new List<string> { "code", "output" }, 6, 7, (d, t, c) => random.Next(4) / 3.0);
                foreach (RankingCase c in run.Cases)
                {
                    int template = c.Template[c.Template.Length - 1] - '0';
                    c.SubDimension = c.Dimension + (template < 2 ? ".one" : ".two");
                    c.Kind = template == 3 ? "trap" : template == 4 ? "control" : "standard";
                }
                runs.Add(run);
            }
            RankingResult result = ModelRanker.Rank(runs, Options("code", "output"));
            foreach (RankingRun run in runs)
            {
                double expected = run.Cases.GroupBy(c => c.Dimension).Average(d => d.GroupBy(c => c.SubDimension).Average(s => s.GroupBy(c => c.Kind).Average(k => k.Average(c => c.Score!.Value))));
                RankedModel model = result.Models.Single(m => m.Model == run.Model);
                CoreAssert.True(Math.Abs(model.Score!.Value - expected) < 1e-12, "score of " + run.Model);
                CoreAssert.True(model.Low < model.Score && model.High > model.Score, "interval of " + run.Model);
            }
        }

        private static void StandardError()
        {
            for (int number = 0; number < 5; number++)
            {
                List<RankingRun> runs = RankingData.Simulate(2, number, 1, 0.3);
                RankingPair pair = ModelRanker.Rank(runs, new RankingOptions { Resamples = 20000 }).Pairs.Single();
                double sign = pair.First == "m0" ? 1 : -1;
                List<IGrouping<string, int>> dimensions = Enumerable.Range(0, runs[0].Cases.Count).GroupBy(i => runs[0].Cases[i].Dimension).ToList();
                double difference = 0;
                double variance = 0;
                foreach (IGrouping<string, int> dimension in dimensions)
                {
                    List<double> means = dimension.GroupBy(i => runs[0].Cases[i].Template).Select(t => t.Average(i => runs[0].Cases[i].Score!.Value - runs[1].Cases[i].Score!.Value)).ToList();
                    double mean = means.Average();
                    difference += mean / dimensions.Count;
                    variance += means.Sum(m => (m - mean) * (m - mean)) / (means.Count - 1) / means.Count / dimensions.Count / dimensions.Count;
                }
                CoreAssert.True(Math.Abs(pair.Difference - sign * difference) < 1e-12, "difference " + pair.Difference + " and " + difference);
                CoreAssert.True(Math.Abs(pair.Error / Math.Sqrt(variance) - 1) < 0.02, "standard error " + pair.Error + " and " + Math.Sqrt(variance));
            }
        }

        private static void Identical(double taste, int models)
        {
            double share = SharedGroup(taste, models, _Leaderboards);
            // 400 leaderboards leave the share uncertain by about one point.
            CoreAssert.True(share >= 0.95 - 0.02, "share of leaderboards with one group: " + share);
        }

        private static void Power()
        {
            foreach (double lead in new double[] { 0.45, 0.6 })
            {
                double[] found = PowerAt(lead, 2, _Leaderboards);
                CoreAssert.True(found[2] >= found[3] - 0.05, "found " + found[2] + " and claimed " + found[3] + " for a difference of " + found[0]);
            }
        }

        /// <summary>
        /// Share of simulated leaderboards on which models that are equally good all share one group.
        /// </summary>
        /// <param name="taste">How differently a template suits two models, in logits.</param>
        /// <param name="models">Number of models.</param>
        /// <param name="leaderboards">Number of leaderboards.</param>
        /// <returns>Share, 0 to 1.</returns>
        public static double SharedGroup(double taste, int models, int leaderboards)
        {
            int[] shared = new int[leaderboards];
            Parallel.For(0, leaderboards, i => shared[i] = ModelRanker.Rank(RankingData.Simulate(models, i, taste, 0), new RankingOptions { Resamples = 1000 }).Models.All(m => m.RankFrom == 1 && m.RankTo == models) ? 1 : 0);
            return shared.Average();
        }

        /// <summary>
        /// How often a true lead of the first of some models over the second one is found.
        /// </summary>
        /// <param name="lead">Lead in logits.</param>
        /// <param name="models">Number of models.</param>
        /// <param name="leaderboards">Number of leaderboards.</param>
        /// <returns>True difference, mean difference that is claimed to be found with 80% power, share in which it was found, and the share that the standard errors promise for the true difference.</returns>
        public static double[] PowerAt(double lead, int models, int leaderboards)
        {
            double[][] rows = new double[leaderboards][];
            Parallel.For(0, leaderboards, i =>
            {
                RankingResult result = ModelRanker.Rank(RankingData.Simulate(models, i, 0.5, lead), new RankingOptions { Resamples = 1000 });
                RankingPair pair = result.Pairs.Single(p => (p.First == "m0" && p.Second == "m1") || (p.First == "m1" && p.Second == "m0"));
                rows[i] = new double[] { pair.First == "m0" ? pair.Difference : -pair.Difference, result.Models[0].SmallestDifference!.Value, pair.Separable && pair.First == "m0" ? 1 : 0 };
            });
            double truth = rows.Average(r => r[0]);
            // The claim is made for one size. For another the normal curve tells how much more or less is found.
            double claimed = rows.Average(r => r[1]);
            double critical = StudentT.Critical(0.05 / (models * (models - 1) / 2), 30);
            double power = StudentT.Critical(0.4, 30);
            double promised = 1 - StudentT.TwoSided(Math.Abs(truth / claimed * (critical + power) - critical), 30) / 2;
            if (truth / claimed * (critical + power) < critical) promised = 1 - promised;
            return new double[] { truth, claimed, rows.Average(r => r[2]), promised };
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                run();
                return Task.CompletedTask;
            });
        }
    }
}
