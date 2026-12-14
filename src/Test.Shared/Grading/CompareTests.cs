namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Touchstone.Core;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// Compare cases.
    /// </summary>
    public static class CompareTests
    {
        private const string S = "Compare";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Compare", new List<TestCaseDescriptor>
            {
                GFixtures.Sync(S, "Identical", "Identical reports show no regression", () =>
                {
                    ComparisonReport c = ReportComparer.Compare(Make(0.75, 0), Make(0.75, 0), null);
                    GAssert.True(!c.Regression && c.Result == "PASS", "regression on identical reports");
                    GAssert.Near(0, c.Dimensions[0].Delta, 1e-12, "delta");
                }),
                GFixtures.Sync(S, "RealDrop", "A real, significant drop beyond tolerance is a regression", () =>
                {
                    ComparisonReport c = ReportComparer.Compare(Make(1.0, 0), Make(0.5, 0), null);
                    GAssert.True(c.Regression && c.Dimensions[0].Significant && c.Result == "REGRESSION", "expected regression");
                }),
                GFixtures.Sync(S, "WithinTolerance", "A drop within tolerance is not a regression", () =>
                {
                    ComparisonReport c = ReportComparer.Compare(Make(1.0, 0), Make(1.0, 1), new ComparisonOptions { Tolerance = 0.05 });
                    GAssert.True(!c.Regression, "drop of 1/40 should be within tolerance");
                    GAssert.True(c.Dimensions[0].Delta < 0, "delta should be negative");
                }),
                GFixtures.Sync(S, "TinySignificant", "A significant but tiny drop is not a regression", () =>
                {
                    ComparisonReport c = ReportComparer.Compare(Make(1.0, 0), Make(0.75, 0, 0.99), new ComparisonOptions { Tolerance = 0.02 });
                    GAssert.True(c.Dimensions[0].Significant, "should be significant");
                    GAssert.True(!c.Regression, "tiny drop is not a regression");
                }),
                GFixtures.Sync(S, "Mismatched", "Mismatched case sets fail without AllowPartial", () =>
                {
                    EvaluationReport b = Make(1.0, 0);
                    EvaluationReport c = Make(1.0, 0);
                    c.Cases.RemoveAt(0);
                    try
                    {
                        ReportComparer.Compare(b, c, null);
                        throw new InvalidOperationException("Expected WaffleConfigurationException.");
                    }
                    catch (WaffleConfigurationException) { }
                    ComparisonReport ok = ReportComparer.Compare(b, c, new ComparisonOptions { AllowPartial = true });
                    GAssert.Equal(1, ok.UnmatchedCases.Count, "unmatched");
                }),
                GFixtures.Sync(S, "Outputs", "Markdown ends with the RESULT line and JSON round-trips", () =>
                {
                    ComparisonReport c = ReportComparer.Compare(Make(1.0, 0), Make(0.5, 0), null);
                    string md = ComparisonWriter.ToMarkdown(c);
                    GAssert.True(md.TrimEnd().EndsWith("RESULT: REGRESSION", StringComparison.Ordinal), "final line");
                    ComparisonReport back = ComparisonWriter.FromJson(ComparisonWriter.ToJson(c));
                    GAssert.True(back.Regression && back.Dimensions.Count == c.Dimensions.Count, "json round trip");
                    GAssert.True(!md.Contains('\u2014'), "no em dash");
                })
            }, null, null);
        }

        private static EvaluationReport Make(double score, int failures, double tinyScore = -1)
        {
            List<double> scores = Enumerable.Repeat(score, 40).ToList();
            for (int i = 0; i < failures; i++) scores[i] = 0;
            if (tinyScore >= 0)
            {
                scores = Enumerable.Repeat(1.0, 40).ToList();
                for (int i = 0; i < 40; i++) scores[i] = 1.0;
            }
            List<CaseResult> cases = GReports.Many("output", "output.a", "standard", scores.ToArray());
            if (tinyScore >= 0)
            {
                foreach (CaseResult c in cases)
                {
                    TrialResult t = c.Trials[0];
                    t.Checks.Clear();
                    for (int k = 0; k < 100; k++) t.Checks.Add(new Waffle.Graders.CheckResult { Id = "k" + k, Status = k == 0 ? Waffle.Graders.CheckStatusEnum.Failed : Waffle.Graders.CheckStatusEnum.Passed });
                }
            }
            return GReports.Report(cases, "m" + score);
        }
    }
}
