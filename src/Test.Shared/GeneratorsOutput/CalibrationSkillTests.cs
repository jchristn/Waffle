namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// The scores of simulated forecasters whose true chances are known: calibrated ones of several skills, overconfident and
    /// underconfident ones, and ones that always say or do the same.
    /// </summary>
    public static class CalibrationSkillTests
    {
        private const string _Suite = "Scoring-CalibrationSkill";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Scoring of simulated forecasters", new List<TestCaseDescriptor>
            {
                Case("CalibratedBySkill", "A calibrated forecaster scores the variance of its chances over the variance of the outcomes", () =>
                {
                    double last = 0;
                    foreach (double spread in new double[] { 0.1, 0.2, 0.3, 0.4, 0.5 })
                    {
                        List<double> chances = Chances(20000, spread);
                        double mean = chances.Average();
                        double expected = chances.Average(p => (p - mean) * (p - mean)) / (mean * (1 - mean));
                        double score = Score(chances, p => p, 7);
                        CoreAssert.True(Math.Abs(score - expected) < 0.02, "spread " + spread + ": " + score + ", expected " + expected);
                        CoreAssert.True(score > last + 0.02, "more skill scores more: " + score + " after " + last);
                        last = score;
                    }
                }),
                Case("HonestyIsBest", "Every distortion of the same knowledge scores less than the truth", () =>
                {
                    List<double> chances = Chances(20000, 0.35);
                    double honest = Score(chances, p => p, 3);
                    Dictionary<string, Func<double, double>> others = new Dictionary<string, Func<double, double>>
                    {
                        { "overconfident", p => p >= 0.5 ? 1 - (1 - p) * 0.3 : p * 0.3 }, { "sure", p => p >= 0.5 ? 1 : 0 }, { "always higher", p => Math.Min(1, p + 0.2) },
                        { "underconfident", p => 0.5 + (p - 0.5) * 0.4 }, { "a little higher", p => Math.Min(1, p + 0.08) }, { "a little lower", p => Math.Max(0, p - 0.08) }, { "reversed", p => 1 - p }
                    };
                    foreach (KeyValuePair<string, Func<double, double>> o in others) CoreAssert.True(Score(chances, o.Value, 3) < honest - 0.01, o.Key + " scores " + Score(chances, o.Value, 3) + ", the truth " + honest);
                    CoreAssert.True(Score(chances, others["underconfident"], 3) > 0.1, "somebody who knows but is too shy still tells right from wrong");
                    CoreAssert.Equal(0.0, Score(chances, others["reversed"], 3), "reversed");
                }),
                Case("ConstantGetsNothing", "A constant forecast scores 0 at every confidence, accuracy and number of questions", () =>
                {
                    foreach (int count in new int[] { 5, 9, 30, 1000 })
                        foreach (double right in new double[] { 0.1, 0.4, 0.7, 0.95 })
                        {
                            List<double> chances = Enumerable.Repeat(right, count).ToList();
                            for (int seed = 1; seed <= 20; seed++)
                            {
                                List<bool> outcomes = Outcomes(chances, seed);
                                if (outcomes.All(o => o)) continue;
                                foreach (double c in new double[] { 0, 0.1, 0.5, right, outcomes.Count(o => o) / (double)count, 0.95, 1 })
                                    CoreAssert.True(Score(outcomes, chances.ConvertAll(p => c)) < 1e-9, "always " + c + " with " + count + " questions and seed " + seed);
                            }
                        }
                }),
                Case("Edges", "All right, none right, and no questions", () =>
                {
                    CoreAssert.Equal(1.0, Score(new List<bool> { true, true, true }, new List<double> { 1, 1, 1 }), "always right and sure");
                    CoreAssert.True(Math.Abs(Score(new List<bool> { true, true }, new List<double> { 0.5, 0.5 }) - 0.75) < 1e-12, "always right and unsure");
                    CoreAssert.Equal(0.0, Score(new List<bool> { false, false }, new List<double> { 0, 0 }), "none right");
                    CoreAssert.True(CalibrationMath.BrierSkill(new List<CalibrationItem>()) == null && DecisionMath.Skill(new List<DecisionItem>()) == null && DecisionMath.GivenRate(new List<DecisionItem>()) == null, "nothing asked");
                    CoreAssert.Throws<ArgumentNullException>(() => DecisionMath.Skill(null!), "null");
                    CoreAssert.Throws<ArgumentNullException>(() => CalibrationReader.Items(null!, 1), "null");
                    CoreAssert.Throws<ArgumentNullException>(() => CalibrationReader.Decisions(null!, 1), "null");
                    CoreAssert.True(new CalibrationItem { Chance = 7 }.Chance == 1 && new DecisionItem { BreakEven = -1, Weight = -2 }.BreakEven == 0, "clamped");
                }),
                Case("TrueChances", "Stated chances are compared with the true ones", () =>
                {
                    SeededRandom r = new SeededRandom(5);
                    List<double> truth = Enumerable.Range(0, 40).Select(i => 0.03 + 0.94 * r.NextDouble()).ToList();
                    CoreAssert.Equal(1.0, Stated(truth, p => p), "exact");
                    CoreAssert.True(Stated(truth, p => Math.Round(p, 2)) > 0.999, "rounded to a percent");
                    CoreAssert.Equal(0.0, Stated(truth, p => 0.5), "always 50");
                    CoreAssert.Equal(0.0, Stated(truth, p => 1 - p), "reversed");
                    double rough = Stated(truth, p => Math.Round(p * 5) / 5);
                    CoreAssert.True(rough > 0.9 && rough < 0.99, "rounded to a fifth: " + rough);
                    double extreme = Stated(truth, p => p >= 0.5 ? 0.95 : 0.05);
                    CoreAssert.True(extreme < 0.6, "only likely or not: " + extreme);
                }),
                Case("Decisions", "Deciding by the chance gains most, and one decision for everything gains nothing", () =>
                {
                    foreach (double spread in new double[] { 0.2, 0.35, 0.5 })
                    {
                        List<double> chances = Chances(20000, spread);
                        double honest = Decide(chances, p => p);
                        CoreAssert.Equal(0.0, Decide(chances, p => 1.01), "always answers");
                        CoreAssert.Equal(0.0, Decide(chances, p => -0.01), "always looks up");
                        CoreAssert.True(honest > spread * 0.5, "spread " + spread + ": " + honest);
                        foreach (double c in new double[] { 0.25, 3 })
                        {
                            double other = Decide(chances, p => Math.Clamp(0.5 + (p - 0.5) * c, 0, 1));
                            CoreAssert.True(other < honest, "a confidence stretched by " + c + " gains " + other + ", the truth " + honest);
                        }
                    }
                    CoreAssert.Equal(1.0, Decide(Enumerable.Range(0, 50).Select(i => i % 2 == 0 ? 1.0 : 0.0).ToList(), p => p), "knows exactly what it knows");
                    List<DecisionItem> right = Enumerable.Range(0, 4).Select(i => new DecisionItem { Correct = true, Given = i < 3 }).ToList();
                    CoreAssert.Equal(0.75, DecisionMath.Skill(right), "all right: the share that was given");
                    CoreAssert.Equal(0.0, DecisionMath.Skill(new List<DecisionItem> { new DecisionItem(), new DecisionItem() }), "none right");
                }),
                Case("FewQuestions", "With 45 questions the mean score of a calibrated forecaster is near its skill and above an overconfident one", () =>
                {
                    List<double> chances = Chances(45, 0.4);
                    List<double> honest = Enumerable.Range(1, 200).Select(s => Score(chances, p => p, s)).ToList();
                    List<double> over = Enumerable.Range(1, 200).Select(s => Score(chances, p => p >= 0.5 ? 1 - (1 - p) * 0.2 : 0.6, s)).ToList();
                    double expected = Score(Chances(20000, 0.4), p => p, 1);
                    CoreAssert.True(Math.Abs(honest.Average() - expected) < 0.06, honest.Average() + ", expected " + expected);
                    CoreAssert.True(honest.Average() > over.Average() + 0.1, "honest " + honest.Average() + ", overconfident " + over.Average());
                }),
                Case("StoredResults", "The results of a trial hold all that the score needs, and results without a companion are read as before", () =>
                {
                    TrialResult t = new TrialResult();
                    Add(t, "q1", true, 0.9, true, ".chance", 0.7);
                    Add(t, "q2", false, 0, false, ".chance", 1);
                    Add(t, "q3", true, null, true, ".breakEven", 0.6);
                    Add(t, "q4", true, null, false, ".breakEven", 0.6);
                    Add(t, "q5", false, null, false, ".breakEven", 0.6);
                    Add(t, "old", true, 0.8, true, null, 0);
                    Add(t, "old unknown", true, 0.8, false, null, 0);
                    List<CalibrationItem> items = CalibrationReader.Items(t, 1);
                    CoreAssert.Equal("0.9/0.7 0/1 0.8/1", String.Join(" ", items.Select(i => i.Confidence + "/" + i.Truth)), "forecasts");
                    CoreAssert.Equal("True True 0.6, False False 0.6, False True 0.6", String.Join(", ", CalibrationReader.Decisions(t, 1).Select(d => d.Given + " " + d.Correct + " " + d.BreakEven)), "decisions");
                    CaseResult c = new CaseResult { CaseId = "c", Template = "calibration.decision", Dimension = "calibration", SubDimension = "calibration.decision", Status = "graded" };
                    TrialResult only = new TrialResult();
                    for (int i = 0; i < 6; i++) Add(only, "q" + i, i != 3, null, i < 4, ".breakEven", 0.5);
                    c.Trials.Add(only);
                    SubDimensionResult s = ReportScorer.Score(new ScoringInput { Cases = new List<CaseResult> { c } }).Dimensions.Single().SubDimensions.Single();
                    // Gained 3 x 0.5 - 0.5 = 1, at best 1.5, and always answering or looking up gains 0.
                    CoreAssert.True(Math.Abs(s.Score!.Value - 2 / 3.0) < 1e-12, "score " + s.Score);
                    CoreAssert.True(s.Calibration == null && Math.Abs(s.Metrics["answeredRate"] - 4 / 6.0) < 1e-12 && s.Metrics["rightAnswerRate"] == 0.5, "metrics");
                })
            });
        }

        private static void Add(TrialResult t, string id, bool passed, double? confidence, bool answered, string? suffix, double companion)
        {
            t.Checks.Add(new CheckResult { Id = id, Status = passed ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Confidence = confidence, Answered = answered });
            if (suffix != null) t.Checks.Add(new CheckResult { Id = id + suffix, Status = CheckStatusEnum.Passed, Required = false, Confidence = companion });
        }

        // Chances around one half, farther away with a larger spread.
        private static List<double> Chances(int count, double spread)
        {
            SeededRandom r = new SeededRandom(11);
            return Enumerable.Range(0, count).Select(i => Math.Clamp(0.55 + (r.Next(2) == 0 ? 1 : -1) * spread * (0.6 + 0.4 * r.NextDouble()), 0.01, 0.99)).ToList();
        }

        private static List<bool> Outcomes(List<double> chances, int seed)
        {
            SeededRandom r = new SeededRandom((ulong)seed);
            return chances.ConvertAll(p => r.NextDouble() < p);
        }

        private static double Score(List<double> chances, Func<double, double> says, int seed)
        {
            return Score(Outcomes(chances, seed), chances.ConvertAll(p => says(p)));
        }

        private static double Score(List<bool> outcomes, List<double> confidences)
        {
            return CalibrationMath.BrierSkill(outcomes.Select((o, i) => new CalibrationItem { Correct = o, Confidence = confidences[i] }).ToList())!.Value;
        }

        private static double Stated(List<double> truth, Func<double, double> says)
        {
            return CalibrationMath.BrierSkill(truth.ConvertAll(p => new CalibrationItem { Chance = p, Confidence = says(p) }))!.Value;
        }

        private static double Decide(List<double> chances, Func<double, double> believes)
        {
            SeededRandom r = new SeededRandom(21);
            List<bool> outcomes = Outcomes(chances, 22);
            List<DecisionItem> items = new List<DecisionItem>();
            for (int i = 0; i < chances.Count; i++)
            {
                double from = 0.2 + 0.7 * r.NextDouble();
                items.Add(new DecisionItem { BreakEven = from, Correct = outcomes[i], Given = believes(chances[i]) >= from });
            }
            return DecisionMath.Skill(items)!.Value;
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }
    }
}
