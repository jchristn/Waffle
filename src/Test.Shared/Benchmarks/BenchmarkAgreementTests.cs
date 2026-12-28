namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Ranking;
    using Touchstone.Core;
    using Waffle.Benchmarks;
    using Waffle.Hashing;
    using Waffle.Ranking;
    using Waffle.Subjects;

    /// <summary>
    /// Dimensions beside public benchmarks, with made-up models whose truth is known.
    /// </summary>
    public static class BenchmarkAgreementTests
    {
        private const string _Suite = "Benchmark-Agreement";
        private static readonly double[] _Levels = new double[] { 0.15, 0.3, 0.45, 0.6, 0.75, 0.9 };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Benchmarks.Agreement", new List<TestCaseDescriptor>
            {
                Case("Correlations", "Correlations and p-values are those of the tables", Correlations),
                Case("SameOrder", "Models in the same order agree, and the interval is above zero", SameOrder),
                Case("OtherOrder", "Models in the opposite order disagree, and the pairs that contradict are named", OtherOrder),
                Case("NoClaim", "Few models, equal models and contradictions give no claim", NoClaim),
                Case("Parts", "Development and confirmation models are kept apart, also for one dimension only", Parts),
                Case("Several", "The score of a dimension with several benchmarks is their mean, and needs all of them", Several),
                Case("LeftOut", "Results that cannot be compared are left out with a reason", LeftOut),
                Case("Chance", "Orders that have nothing to do with each other are rarely said to agree", Chance)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return new TestCaseDescriptor(_Suite, id, name, t =>
            {
                run();
                return Task.CompletedTask;
            });
        }

        private static RankingRun Waffle(string model, double level, string dimension = "code")
        {
            return RankingData.Run(model, new List<string> { dimension }, 8, 6, (d, t, c) => (t * 5 + c * 7) % 48 < level * 48 ? 1 : 0);
        }

        private static BenchmarkResult Public(string model, double level, string benchmark = BenchmarkCatalog.CruxEval, int items = 200)
        {
            return new BenchmarkResult
            {
                Benchmark = benchmark, Model = model, Complete = true, Settings = new BenchmarkSettings { Sampling = new SamplingSettings { MaxTokens = 32768 } },
                Items = Enumerable.Range(0, items).Select(i => new BenchmarkItemResult { Id = i.ToString(CultureInfo.InvariantCulture), Category = i % 2 == 0 ? "a" : "b", Correct = i * 37 % items < level * items }).ToList()
            };
        }

        private static AgreementResult Compare(double[] waffle, double[] open, params string[] development)
        {
            return BenchmarkAgreement.Compare(waffle.Select((l, i) => Waffle("m" + i, l)), open.Select((l, i) => Public("m" + i, l)), new AgreementOptions { Resamples = 1000, Development = development.ToList() });
        }

        private static AgreementComparison Part(AgreementResult result, AgreementPartEnum part)
        {
            return result.Comparisons.Single(c => c.Part == part && !c.Secondary);
        }

        private static void Correlations()
        {
            double[] x = new double[] { 1, 2, 3, 4, 5 };
            double[] y = new double[] { 2, 1, 4, 3, 5 };
            SeededRandom random = SeededRandom.From(1, "test");
            CoreAssert.True(Math.Abs(RankCorrelation.Spearman(x, y) - 0.8) < 1e-12 && Math.Abs(RankCorrelation.Kendall(x, y) - 0.6) < 1e-12, "Five models");
            CoreAssert.True(Math.Abs(RankCorrelation.PValue(x, y, RankCorrelation.Spearman, random) - 16 / 120.0) < 1e-12, "Exact p of 0.8 for five models");
            CoreAssert.True(Math.Abs(RankCorrelation.PValue(x, y, RankCorrelation.Kendall, random) - 28 / 120.0) < 1e-12, "Exact p of tau 0.6 for five models");
            CoreAssert.Equal("3 1.5 1.5 4", String.Join(' ', RankCorrelation.Ranks(new double[] { 5, 9, 9, 1 }).Select(r => r.ToString(CultureInfo.InvariantCulture))), "Ties share a rank");
            // By hand: ranks 4 3 1.5 1.5 and 4 2.5 1 2.5.
            CoreAssert.True(Math.Abs(RankCorrelation.Spearman(new double[] { 1, 2, 3, 3 }, new double[] { 1, 2, 3, 2 }) - 3.75 / 4.5) < 1e-12, "Spearman with ties: " + RankCorrelation.Spearman(new double[] { 1, 2, 3, 3 }, new double[] { 1, 2, 3, 2 }));
            CoreAssert.True(Math.Abs(RankCorrelation.Kendall(new double[] { 1, 2, 3, 3 }, new double[] { 1, 2, 3, 2 }) - 4 / 5.0) < 1e-12, "Tau-b with ties");
            CoreAssert.True(Double.IsNaN(RankCorrelation.Spearman(x, new double[] { 1, 1, 1, 1, 1 })) && Double.IsNaN(RankCorrelation.Kendall(x, new double[] { 1, 1, 1, 1, 1 })), "No order, no correlation");
            double[] six = new double[] { 1, 2, 3, 4, 5, 6 };
            CoreAssert.True(Math.Abs(RankCorrelation.PValue(six, six, RankCorrelation.Spearman, random) - 2 / 720.0) < 1e-12, "Perfect order of six");
            double[] ten = Enumerable.Range(0, 10).Select(i => (double)i).ToArray();
            CoreAssert.True(RankCorrelation.PValue(ten, ten, RankCorrelation.Spearman, random) <= 0.0001, "Perfect order of ten, from drawn orders");
        }

        private static void SameOrder()
        {
            AgreementResult result = Compare(_Levels, _Levels.Select(l => l / 2 + 0.4).ToArray());
            AgreementComparison c = Part(result, AgreementPartEnum.Confirmation);
            CoreAssert.True(c.Models.Count == 6 && c.Cases == 48 && c.Templates == 8 && c.Items == 200, "Sizes");
            CoreAssert.True(c.Spearman!.Value == 1 && c.Kendall!.Value == 1 && c.Spearman.PValue < 0.003, "Perfect order");
            CoreAssert.True(c.Spearman.ModelsLow > 0 && c.Spearman.ModelsLow <= c.Spearman.TestsLow + 1e-9 && c.Spearman.TestsHigh <= 1, "Other models make the interval wider");
            CoreAssert.True(c.Verdict == AgreementVerdictEnum.Agrees && c.Pairs.Count == 15 && c.Pairs.All(p => p.Verdict != AgreementPairEnum.Contradicts) && c.Pairs.Any(p => p.Verdict == AgreementPairEnum.Agrees), "Verdict " + c.Verdict);
            CoreAssert.True(Math.Abs(c.Models.Single(m => m.Model == "m5").Public - 0.85) < 0.0051 && c.Models.Single(m => m.Model == "m5").WaffleRank == 1, "Scores and ranks");
            CoreAssert.Equal(AgreementWriter.ToJson(result), AgreementWriter.ToJson(Compare(_Levels, _Levels.Select(l => l / 2 + 0.4).ToArray())), "The same data give the same result");
            string text = AgreementWriter.ToMarkdown(result);
            CoreAssert.True(text.Contains("| agrees |", StringComparison.Ordinal) && text.Contains("6 confirmation", StringComparison.Ordinal) && text.Contains("| no claim |", StringComparison.Ordinal), text);
        }

        private static void OtherOrder()
        {
            AgreementResult result = Compare(_Levels, Enumerable.Reverse(_Levels).ToArray());
            AgreementComparison c = Part(result, AgreementPartEnum.Confirmation);
            CoreAssert.True(c.Spearman!.Value == -1 && c.Verdict == AgreementVerdictEnum.Disagrees, "Verdict " + c.Verdict);
            CoreAssert.True(c.Models[0].WaffleRank + c.Models[0].PublicRank == 7 && Math.Abs(c.Models[0].WaffleRank - c.Models[0].PublicRank) == 5, "The largest disagreement comes first");
            CoreAssert.True(AgreementWriter.ToMarkdown(result).Contains("Pairs that contradict", StringComparison.Ordinal), "Pairs are named");
        }

        private static void NoClaim()
        {
            AgreementComparison four = Part(Compare(_Levels.Take(4).ToArray(), _Levels.Take(4).ToArray()), AgreementPartEnum.Confirmation);
            CoreAssert.True(four.Spearman == null && four.Verdict == AgreementVerdictEnum.Undecided && four.Pairs.Count == 6, "Four models have pairs and no correlation");
            AgreementComparison equal = Part(Compare(_Levels, new double[] { 0.5, 0.5, 0.5, 0.5, 0.5, 0.5 }), AgreementPartEnum.Confirmation);
            CoreAssert.True(equal.Spearman!.Value == null && equal.Verdict == AgreementVerdictEnum.Undecided && equal.Pairs.All(p => p.Verdict == AgreementPairEnum.Open), "Equal public scores have no order");
            AgreementComparison one = Part(Compare(_Levels, new double[] { 0.1, 0.2, 0.3, 0.4, 0.9, 0.5 }), AgreementPartEnum.Confirmation);
            AgreementModelPair last = one.Pairs.Single(p => p.First == "m4" && p.Second == "m5");
            CoreAssert.True(last.PublicLow > 0 && one.Verdict != AgreementVerdictEnum.Agrees == one.Pairs.Any(p => p.Verdict == AgreementPairEnum.Contradicts), "A pair that contradicts rules out a claim");
        }

        private static void Parts()
        {
            AgreementResult result = Compare(_Levels, _Levels, "M0:latest", "m1", "m2=reasoning", "m3=code");
            CoreAssert.Equal("m0 m1 m3", String.Join(' ', Part(result, AgreementPartEnum.Development).Models.Select(m => m.Model).Order(StringComparer.Ordinal)), "Development");
            CoreAssert.Equal("m2 m4 m5", String.Join(' ', Part(result, AgreementPartEnum.Confirmation).Models.Select(m => m.Model).Order(StringComparer.Ordinal)), "Confirmation");
            CoreAssert.Equal(6, Part(result, AgreementPartEnum.All).Models.Count, "All");
        }

        private static void Several()
        {
            List<RankingRun> runs = _Levels.Select((l, i) => Waffle("m" + i, l, "reasoning")).ToList();
            List<BenchmarkResult> open = _Levels.SelectMany((l, i) => new BenchmarkResult[] { Public("m" + i, 1, BenchmarkCatalog.Gsm8k), Public("m" + i, l, BenchmarkCatalog.Math), Public("m" + i, l, BenchmarkCatalog.Bbeh, 280) }).ToList();
            AgreementOptions options = new AgreementOptions { Resamples = 200 };
            AgreementResult result = BenchmarkAgreement.Compare(runs, open, options);
            CoreAssert.True(Math.Abs(Part(result, AgreementPartEnum.All).Models.Single(m => m.Model == "m0").Public - (1 + 0.15 + 0.15) / 3) < 1e-9, "Mean of three");
            CoreAssert.Equal(6, result.Comparisons.Count(c => c.Secondary), "Each benchmark alone, for two parts");
            result = BenchmarkAgreement.Compare(runs, open.Where(r => r.Benchmark != BenchmarkCatalog.Math), options);
            CoreAssert.True(result.Comparisons.All(c => c.Secondary) && result.Notes.Any(n => n.Contains("no result for math", StringComparison.Ordinal)), "One of three is missing");
        }

        private static void LeftOut()
        {
            List<RankingRun> runs = _Levels.Select((l, i) => Waffle("m" + i, l)).ToList();
            List<BenchmarkResult> open = _Levels.Select((l, i) => Public("m" + i, l)).ToList();
            open[0].Complete = false;
            open[1].Settings = new BenchmarkSettings { Sampling = new SamplingSettings { Temperature = 0, MaxTokens = 32768 } };
            open[2].Quantization = "Q4_K_M";
            runs[2].Quantization = "NVFP4";
            runs[3].Trials = 1;
            open.Add(Public("m6", 0.5));
            open[6].LeftOut = 3;
            open[6].Planned = 200;
            AgreementResult result = BenchmarkAgreement.Compare(runs, open, new AgreementOptions { Resamples = 100 });
            CoreAssert.Equal("m4 m5", String.Join(' ', Part(result, AgreementPartEnum.All).Models.Select(m => m.Model).Order(StringComparer.Ordinal)), "What is left");
            foreach (string part in new string[] { "m0: the result is not complete", "m1: other settings", "m2: the weights differ", "m3: Each case ran 1 time", "m6: 3 of 200 items did not fit" }) CoreAssert.True(result.Notes.Any(n => n.Contains(part, StringComparison.Ordinal)), part + " in " + String.Join(" / ", result.Notes));
            CoreAssert.True(BenchmarkAgreement.Compare(new List<RankingRun>(), open, null).Comparisons.Count == 0, "Nothing to compare");
        }

        // Six models with levels that were drawn for each side on its own. "Agrees" would be wrong each time.
        private static void Chance()
        {
            SeededRandom random = SeededRandom.From(3, "unrelated orders");
            int wrong = 0;
            const int boards = 200;
            for (int n = 0; n < boards; n++)
            {
                double[] x = Enumerable.Range(0, 6).Select(i => 0.2 + 0.7 * random.NextDouble()).ToArray();
                double[] y = Enumerable.Range(0, 6).Select(i => 0.2 + 0.7 * random.NextDouble()).ToArray();
                AgreementResult result = BenchmarkAgreement.Compare(x.Select((l, i) => Waffle("m" + i, l)), y.Select((l, i) => Public("m" + i, l)), new AgreementOptions { Resamples = 100, Seed = n });
                if (Part(result, AgreementPartEnum.Confirmation).Verdict == AgreementVerdictEnum.Agrees) wrong++;
            }
            CoreAssert.True(wrong <= boards * 0.05, "Wrong claims: " + wrong + " of " + boards);
        }
    }
}
