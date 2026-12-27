namespace Test.Shared.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Hashing;
    using Waffle.Ranking;
    using Waffle.Reporting;

    /// <summary>
    /// Runs made up for tests of the ranking.
    /// </summary>
    public static class RankingData
    {
        /// <summary>
        /// Templates of each dimension of the ranking selection, in its order, as the built-in suites had them when the design was chosen.
        /// </summary>
        public static IReadOnlyList<int> Templates { get; } = new int[] { 7, 8, 9, 4, 7, 10, 12, 7, 11, 3 };

        /// <summary>
        /// A run with a score for every case.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <param name="dimensions">Dimensions.</param>
        /// <param name="templates">Templates of each dimension.</param>
        /// <param name="cases">Cases of each template.</param>
        /// <param name="score">Score of a case by dimension, template and case, counted from 0.</param>
        /// <returns>Run.</returns>
        public static RankingRun Run(string model, IReadOnlyList<string> dimensions, int templates, int cases, Func<int, int, int, double> score)
        {
            RankingRun ret = new RankingRun { Id = "run of " + model, Model = model, Seed = 7, Trials = 3, MaxContextTokens = 32768, MaxToolIterations = 10, StartedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
            for (int d = 0; d < dimensions.Count; d++)
            {
                ret.Suites.Add(new SuiteInfo { Id = dimensions[d], Version = 99, Sha256 = "abc" });
                for (int t = 0; t < templates; t++)
                    for (int c = 0; c < cases; c++)
                        ret.Cases.Add(Case(dimensions[d], t, c, score(d, t, c)));
            }
            return ret;
        }

        /// <summary>
        /// A graded case.
        /// </summary>
        /// <param name="dimension">Dimension.</param>
        /// <param name="template">Number of its template.</param>
        /// <param name="number">Number of the case in its template.</param>
        /// <param name="score">Score.</param>
        /// <returns>Case.</returns>
        public static RankingCase Case(string dimension, int template, int number, double score)
        {
            string name = dimension + ".t" + template.ToString(CultureInfo.InvariantCulture);
            return new RankingCase { CaseId = name + "/" + number.ToString(CultureInfo.InvariantCulture), Template = name, Dimension = dimension, SubDimension = dimension + ".x", Score = score, Solved = score >= 1, SolvedOnce = score > 0, Trials = 3 };
        }

        /// <summary>
        /// Models that answer at random with a chance that depends on the case, on the template, and on how well each template suits the model.
        /// </summary>
        /// <param name="models">Number of models.</param>
        /// <param name="number">Number of the simulated leaderboard. Each has other tests.</param>
        /// <param name="taste">Standard deviation, in logits, of how differently a template suits two models. 0 for models that are the same in every test.</param>
        /// <param name="lead">Advantage of the first model in every case, in logits.</param>
        /// <param name="trials">Trials of each case.</param>
        /// <returns>Runs, named m0 and on.</returns>
        public static List<RankingRun> Simulate(int models, int number, double taste, double lead, int trials = 3)
        {
            SeededRandom random = SeededRandom.From(number, "simulated leaderboard");
            List<string> dimensions = DimensionCatalog.GetPreset("ranking")!;
            List<RankingRun> ret = Enumerable.Range(0, models).Select(m => Run("m" + m.ToString(CultureInfo.InvariantCulture), dimensions, 0, 0, (d, t, c) => 0)).ToList();
            for (int d = 0; d < dimensions.Count; d++)
            {
                int cases = (int)Math.Round(60.0 / Templates[d]);
                for (int t = 0; t < Templates[d]; t++)
                {
                    double template = 1.2 + Normal(random);
                    double[] suits = new double[models];
                    for (int m = 0; m < models; m++) suits[m] = taste * Normal(random) / Math.Sqrt(2) + (m == 0 ? lead : 0);
                    for (int c = 0; c < cases; c++)
                    {
                        double hard = template + 1.2 * Normal(random);
                        for (int m = 0; m < models; m++)
                        {
                            double chance = 1 / (1 + Math.Exp(-hard - suits[m]));
                            ret[m].Cases.Add(Case(dimensions[d], t, c, Enumerable.Range(0, trials).Count(i => random.NextDouble() < chance) / (double)trials));
                        }
                    }
                }
            }
            return ret;
        }

        private static double Normal(SeededRandom random)
        {
            return Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        }
    }
}
