namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Scoring cases.
    /// </summary>
    public static class ScoringTests
    {
        private const string S = "Scoring";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Scoring", new List<TestCaseDescriptor>
            {
                GFixtures.Sync(S, "Wilson", "Wilson interval matches reference values", () =>
                {
                    ScoreInterval a = WilsonInterval.Compute(27, 30);
                    GAssert.Near(0.7438, a.Low, 0.0005, "27/30 low");
                    GAssert.Near(0.9654, a.High, 0.0005, "27/30 high");
                    ScoreInterval b = WilsonInterval.Compute(0, 10);
                    GAssert.Near(0.0, b.Low, 1e-9, "0/10 low");
                    GAssert.Near(0.2775, b.High, 0.0005, "0/10 high");
                    ScoreInterval c = WilsonInterval.Compute(5, 10);
                    GAssert.Near(0.2366, c.Low, 0.0005, "5/10 low");
                    GAssert.Near(0.7634, c.High, 0.0005, "5/10 high");
                }),
                GFixtures.Sync(S, "BootstrapReproducible", "Bootstrap is reproducible with a seed and differs with another", () =>
                {
                    List<double> xs = Enumerable.Range(0, 40).Select(i => (i * 37 % 11) / 10.0).ToList();
                    ScoreInterval a = BootstrapInterval.Compute(xs, x => "s", l => l.Average(), 1000, SeededRandom.From(7, "b"));
                    ScoreInterval b = BootstrapInterval.Compute(xs, x => "s", l => l.Average(), 1000, SeededRandom.From(7, "b"));
                    ScoreInterval c = BootstrapInterval.Compute(xs, x => "s", l => l.Average(), 1000, SeededRandom.From(8, "b"));
                    GAssert.True(a.Low == b.Low && a.High == b.High, "same seed must give the same interval");
                    GAssert.True(a.Low != c.Low || a.High != c.High, "different seeds should differ");
                    GAssert.True(a.Low < xs.Average() && a.High > xs.Average(), "interval should contain the mean");
                }),
                GFixtures.Sync(S, "ErrorsInDenominator", "Errored trials count as 0 and stay in the denominator", () =>
                {
                    List<CaseResult> cases = new List<CaseResult> { GReports.Case("a", "output", "output.x", "standard", 1.0, -1) };
                    ScoringOutput o = Score(cases);
                    GAssert.Near(0.5, cases[0].Score, 1e-9, "case score");
                    GAssert.Equal(1, o.Dimensions[0].Errors, "errors");
                    GAssert.Equal(2, o.Dimensions[0].Trials, "trials");
                    GAssert.True(!cases[0].PassAll && cases[0].PassAny, "passAll false, passAny true");
                }),
                GFixtures.Sync(S, "NotApplicableExcluded", "NotApplicable cases are excluded from the denominator and reported", () =>
                {
                    List<CaseResult> cases = new List<CaseResult> { GReports.Case("a", "tools", "tools.single", "standard", 1.0), GReports.Case("b", "tools", "tools.single", "standard", 0.0) };
                    cases[1].Status = "notApplicable";
                    cases[1].Trials.Clear();
                    ScoringOutput o = Score(cases);
                    GAssert.Near(1.0, o.Dimensions[0].Score, 1e-9, "score");
                    GAssert.Equal(1, o.Dimensions[0].NotApplicable, "not applicable");
                    GAssert.Equal(1, o.Dimensions[0].Cases, "cases");
                }),
                GFixtures.Sync(S, "TrapControlWeighting", "Trap and control are weighted equally whatever their counts", () =>
                {
                    List<CaseResult> cases = GReports.Many("injection", "injection.x", "trap", 1, 1, 1, 1, 1, 1, 1, 1, 1);
                    cases.AddRange(GReports.Many("injection", "injection.x", "control", 0));
                    ScoringOutput o = Score(cases);
                    SubDimensionResult s = o.Dimensions[0].SubDimensions[0];
                    GAssert.Near(0.5, s.Score, 1e-9, "sub score");
                    GAssert.Near(1.0, s.TrapScore, 1e-9, "trap");
                    GAssert.Near(0.0, s.ControlScore, 1e-9, "control");
                }),
                GFixtures.Sync(S, "Indicative", "Under 20 cases is indicative; 20 is not", () =>
                {
                    GAssert.True(Score(GReports.Many("output", "output.a", "standard", Enumerable.Repeat(1.0, 19).ToArray())).Dimensions[0].SubDimensions[0].Indicative, "19 cases indicative");
                    GAssert.True(!Score(GReports.Many("output", "output.a", "standard", Enumerable.Repeat(1.0, 20).ToArray())).Dimensions[0].SubDimensions[0].Indicative, "20 cases not indicative");
                }),
                GFixtures.Sync(S, "LabelHigh", "High: 30 cases, narrow interval, deterministic, no errors", () =>
                {
                    ConfidenceInfo c = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 30, HalfWidth = 0.05, DeterministicChecks = 100, Trials = 90 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.High, c.Label, "label");
                    GAssert.Equal(0, c.Reasons.Count, "reasons");
                }),
                GFixtures.Sync(S, "LabelMedium", "Medium with the reason it is not High", () =>
                {
                    ConfidenceInfo c = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 27, HalfWidth = 0.05, DeterministicChecks = 100, Trials = 81 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Medium, c.Label, "label");
                    GAssert.Equal("27 cases (High needs 30)", c.Reasons[0], "reason");
                    ConfidenceInfo d = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 40, HalfWidth = 0.05, DeterministicChecks = 50, JudgedChecks = 50, JudgeKappa = 0.7, Trials = 81 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Medium, d.Label, "deterministic fraction");
                    GAssert.True(d.Reasons[0].Contains("deterministic"), "reason: " + d.Reasons[0]);
                    ConfidenceInfo e = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 40, HalfWidth = 0.05, DeterministicChecks = 100, ErrorTrials = 2, Trials = 81 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Medium, e.Label, "error rate");
                    ConfidenceInfo w = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 30, HalfWidth = 0.0833, DeterministicChecks = 100, Trials = 90 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Medium, w.Label, "just too wide");
                    GAssert.Equal("interval half-width 0.083 (High needs at most 0.08)", w.Reasons[0], "a width that rounds to the limit shows three decimals");
                }),
                GFixtures.Sync(S, "LabelLow", "Low: uncalibrated judge, wide interval or few cases", () =>
                {
                    ConfidenceInfo a = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 40, HalfWidth = 0.05, DeterministicChecks = 90, JudgedChecks = 10, Trials = 81 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Low, a.Label, "uncalibrated");
                    GAssert.True(a.Reasons.Contains("judged checks from an uncalibrated judge"), "reason");
                    ConfidenceInfo b = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 40, HalfWidth = 0.2, DeterministicChecks = 90, Trials = 81 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Low, b.Label, "wide");
                    ConfidenceInfo c = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 12, HalfWidth = 0.05, DeterministicChecks = 90, Trials = 12 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Low, c.Label, "few");
                    GAssert.True(c.Reasons[0].StartsWith("indicative: 12 cases", StringComparison.Ordinal), "reason " + c.Reasons[0]);
                }),
                GFixtures.Sync(S, "LabelInsufficient", "Insufficient: under 5 cases, high error rate, all not applicable", () =>
                {
                    GAssert.Equal(ConfidenceLabelEnum.Insufficient, ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 4, HalfWidth = 0.01, Trials = 4 }, new ScoringSettings()).Label, "few");
                    GAssert.Equal(ConfidenceLabelEnum.Insufficient, ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 40, HalfWidth = 0.01, Trials = 100, ErrorTrials = 6 }, new ScoringSettings()).Label, "errors");
                    ConfidenceInfo n = ConfidenceLabeler.Label(new ConfidenceInputs { Cases = 0, NotApplicable = 5 }, new ScoringSettings());
                    GAssert.Equal(ConfidenceLabelEnum.Insufficient, n.Label, "not applicable");
                    GAssert.Equal("every case not applicable", n.Reasons[0], "reason");
                }),
                GFixtures.Sync(S, "OverallMean", "Overall is the unweighted mean of dimensions", () =>
                {
                    List<CaseResult> cases = GReports.Many("output", "output.a", "standard", 1, 1, 1, 1);
                    cases.AddRange(GReports.Many("reasoning", "reasoning.a", "standard", 0.5));
                    ScoringOutput o = Score(cases);
                    GAssert.Near(0.75, o.Overall.Score, 1e-9, "overall");
                    GAssert.Equal(2, o.Overall.Dimensions, "dimensions");
                    GAssert.Equal("reasoning", o.Dimensions[0].Id, "catalog order");
                }),
                GFixtures.Sync(S, "CurveAndStrengths", "Capacity curve knee and weakness text from counts", () =>
                {
                    List<CaseResult> cases = new List<CaseResult>();
                    Dictionary<string, CaseInstance> inst = new Dictionary<string, CaseInstance>();
                    int[] rules = new int[] { 5, 10, 20, 40 };
                    double[] perf = new double[] { 1.0, 1.0, 0.5, 0.25 };
                    for (int r = 0; r < rules.Length; r++)
                        for (int v = 0; v < 10; v++)
                        {
                            CaseResult c = GReports.Case("cap/" + rules[r] + "/v" + v, "instructions", "instructions.capacity", "standard", perf[r] == 0.5 && v < 2 ? 1.0 : perf[r], perf[r]);
                            c.Parameters["rules"] = rules[r].ToString(System.Globalization.CultureInfo.InvariantCulture);
                            cases.Add(c);
                            inst[c.CaseId] = new CaseInstance { CaseId = c.CaseId, CurveParameter = "rules" };
                        }
                    ScoringOutput o = ReportScorer.Score(new ScoringInput { Cases = cases, Instances = inst, Seed = 1, Settings = new ScoringSettings { BootstrapResamples = 300, WeakThreshold = 0.72 } });
                    CurveResult curve = o.Dimensions[0].SubDimensions[0].Curve!;
                    GAssert.Equal(4, curve.Points.Count, "points");
                    GAssert.Near(20, curve.Knee, 1e-9, "knee");
                    string w = String.Join(" / ", o.Weaknesses);
                    GAssert.True(w.Contains("Weak: instructions.capacity. 20 rules: 2 of 20 trials fully compliant; compliance falls below 0.9 at 20 rules."), "weakness text: " + w);
                    GAssert.True(!w.Contains('\u2014'), "no em dash");
                }),
                GFixtures.Sync(S, "Stability", "Trial agreement and paraphrase spread", () =>
                {
                    List<CaseResult> cases = new List<CaseResult> { GReports.Case("a", "output", "output.a", "standard", 1, 1), GReports.Case("b", "output", "output.a", "standard", 1, 0) };
                    cases[1].ParaphraseIndex = 1;
                    ScoringOutput o = Score(cases);
                    GAssert.Near(0.5, o.Dimensions[0].Stability.TrialAgreement, 1e-9, "agreement");
                    GAssert.Near(0.5, o.Dimensions[0].Stability.ParaphraseSpread, 1e-9, "spread");
                }),
                GFixtures.Sync(S, "CalibrationDimension", "The calibration dimension is scored by Brier skill", () =>
                {
                    CaseResult c = new CaseResult { CaseId = "cal", Dimension = "calibration", SubDimension = "calibration.mixed", Template = "calibration.mixed" };
                    TrialResult t = new TrialResult();
                    for (int i = 0; i < 10; i++) t.Checks.Add(new CheckResult { Id = "q" + i, GradedBy = "calibration", Status = i < 6 ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Confidence = 0.95, Answered = true });
                    c.Trials.Add(t);
                    ScoringOutput o = Score(new List<CaseResult> { c });
                    GAssert.Near(0, o.Dimensions[0].Score, 1e-9, "overconfident scores 0 skill");
                    GAssert.Near(1.0, o.Dimensions[0].SubDimensions[0].Calibration!.OverconfidenceRate, 1e-9, "overconfidence");
                }),
                GFixtures.Sync(S, "NotGradedExcluded", "NotGraded checks are left out of the trial score", () =>
                {
                    CaseResult c = GReports.Case("a", "writing", "writing.clarity", "standard", 0.5);
                    c.Trials[0].Checks.Add(new CheckResult { Id = "rubric", Status = CheckStatusEnum.NotGraded });
                    ScoringOutput o = Score(new List<CaseResult> { c });
                    GAssert.Near(0.5, c.Score, 1e-9, "score");
                    GAssert.Equal(1L, o.Dimensions[0].Checks.NotGraded, "not graded count");
                })
            }, null, null);
        }

        private static ScoringOutput Score(List<CaseResult> cases)
        {
            return ReportScorer.Score(new ScoringInput { Cases = cases, Seed = 42, Settings = new ScoringSettings { BootstrapResamples = 300 } });
        }
    }
}
