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
                GFixtures.Sync(S, "TooFew", "A drop that no test could call significant says that there are too few cases", TooFew),
                GFixtures.Sync(S, "TooFewOptions", "The cases that are needed follow the options", TooFewOptions),
                GFixtures.Sync(S, "Seeds", "Different seeds are named with what they mean for the cases", () =>
                {
                    EvaluationReport b = Few(5, 1);
                    EvaluationReport c = Few(5, 0);
                    c.Settings.Seed = b.Settings.Seed + 1;
                    ComparisonReport r = ReportComparer.Compare(b, c, null);
                    ReportMessage seeds = r.Messages.Single(m => m.Code == ReportMessageCodes.CompareSeeds);
                    GAssert.True(r.Warnings.Contains(seeds.Text) && seeds.Text.Contains("different content", StringComparison.Ordinal), seeds.Text);
                    GAssert.True(r.Messages.Any(m => m.Code == ReportMessageCodes.CompareTooFewCases), "beside the number of cases");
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

        private static EvaluationReport Few(int cases, double score)
        {
            return GReports.Report(GReports.Many("output", "output.a", "standard", Enumerable.Repeat(score, cases).ToArray()), "m" + score);
        }

        private static void TooFew()
        {
            foreach (int cases in new[] { 1, 4, 5 })
            {
                ComparisonReport c = ReportComparer.Compare(Few(cases, 1), Few(cases, 0), null);
                DimensionComparison d = c.Dimensions.Single();
                GAssert.True(d.TooFewCases && !d.Significant && !d.Regression && d.Delta == -1 && c.SubDimensions.All(s => s.TooFewCases), "cases " + cases);
                GAssert.True(c.Result == "PASS" && !c.Regression, "the result does not change");
                ReportMessage message = c.Messages.Single(m => m.Code == ReportMessageCodes.CompareTooFewCases);
                GAssert.True(c.Warnings.Contains(message.Text) && message.Parameters["few"] == "1" && message.Parameters["dimensions"] == "1" && message.Parameters["needed"] == "6", message.Text);
                string md = ComparisonWriter.ToMarkdown(c);
                GAssert.True(md.Contains("too few cases to tell", StringComparison.Ordinal) && !md.Contains("no significant change", StringComparison.Ordinal), md);
                GAssert.True(ComparisonWriter.FromJson(ComparisonWriter.ToJson(c)).Dimensions[0].TooFewCases, "JSON");
            }
            ComparisonReport six = ReportComparer.Compare(Few(6, 1), Few(6, 0), null);
            GAssert.True(six.Regression && !six.Dimensions[0].TooFewCases && six.Messages.Count == 0, "six cases are enough");
            ComparisonReport same = ReportComparer.Compare(Few(6, 1), Few(6, 1), null);
            GAssert.True(!same.Dimensions[0].TooFewCases && ComparisonWriter.ToMarkdown(same).Contains("no significant change", StringComparison.Ordinal), "enough cases that did not change");
        }

        private static void TooFewOptions()
        {
            // needed, minimum of matched cases, alpha; 0 needed means that the number of cases is not the reason.
            foreach (double[] o in new[] { new double[] { 10, 10, 0.05 }, new double[] { 8, 1, 0.01 }, new double[] { 2, 1, 1 }, new double[] { 0, 5, 0 }, new double[] { 5, 5, 0.5 } })
            {
                ComparisonOptions options = new ComparisonOptions { MinMatchedCases = (int)o[1], Alpha = o[2] };
                for (int cases = 1; cases <= 12; cases++)
                {
                    DimensionComparison d = ReportComparer.Compare(Few(cases, 1), Few(cases, 0), options).Dimensions.Single();
                    GAssert.True(d.TooFewCases == cases < o[0] && d.Significant == (o[0] > 0 && cases >= o[0]), cases + " cases of " + o[0] + " at " + o[2]);
                }
            }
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
