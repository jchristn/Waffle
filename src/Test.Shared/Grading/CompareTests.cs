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
                GFixtures.Sync(S, "NotCertain", "A large fall that is not significant is not certain, not unchanged", NotCertain),
                GFixtures.Sync(S, "ChangedCases", "Every case that changed is listed with both scores", ChangedCases),
                GFixtures.Sync(S, "MarkdownText", "Names in the Markdown cannot add HTML, links, images or table cells", MarkdownText),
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

        private static EvaluationReport Of(string model, params double[] scores)
        {
            return GReports.Report(GReports.Many("output", "output.a", "standard", scores), model);
        }

        private static void NotCertain()
        {
            // Four of nine cases fell: the interval excludes zero, and the sign test gives 0.125.
            ComparisonReport c = ReportComparer.Compare(Of("a", 1, 1, 1, 1, 1, 1, 1, 1, 1), Of("b", 0, 0, 0, 0, 1, 1, 1, 1, 1), null);
            foreach (DimensionComparison d in c.Dimensions.Concat(c.SubDimensions))
            {
                GAssert.Near(0.125, d.SignTestP, 1e-12, "sign test");
                GAssert.True(d.High < 0 && d.Discordant == 4 && !d.Significant && !d.TooFewCases && d.Uncertain, "a fall of 44 points");
            }
            GAssert.True(c.Result == "PASS" && !c.Regression && c.NeededChanges == 6, "the result does not change");
            string md = ComparisonWriter.ToMarkdown(c);
            GAssert.True(md.Contains("| not certain |", StringComparison.Ordinal) && !md.Contains("no significant change", StringComparison.Ordinal) && md.Contains("At least 6 cases have to change in one direction", StringComparison.Ordinal), md);
            ComparisonReport back = ComparisonWriter.FromJson(ComparisonWriter.ToJson(c));
            GAssert.True(back.Dimensions[0].Uncertain && back.NeededChanges == 6, "JSON");

            // The same number of changes in both directions, within the tolerance, is no change that anybody measured.
            DimensionComparison level = ReportComparer.Compare(Of("a", 1, 0, 1, 1, 1, 1), Of("b", 0, 1, 1, 1, 1, 1), null).Dimensions.Single();
            GAssert.True(!level.Uncertain && level.Discordant == 2, "no delta");
            DimensionComparison tolerated = ReportComparer.Compare(Of("a", 1, 1, 1, 1, 1, 1, 1, 1, 1), Of("b", 0, 0, 0, 0, 1, 1, 1, 1, 1), new ComparisonOptions { Tolerance = 0.5 }).Dimensions.Single();
            GAssert.True(!tolerated.Uncertain, "within the tolerance");
            DimensionComparison certain = ReportComparer.Compare(Few(6, 1), Few(6, 0), null).Dimensions.Single();
            GAssert.True(certain.Significant && !certain.Uncertain, "a certain change");
            // Alpha 0 can never be reached, so there is no number to name.
            ComparisonReport never = ReportComparer.Compare(Few(6, 1), Few(6, 0), new ComparisonOptions { Alpha = 0 });
            GAssert.True(never.NeededChanges == 0 && never.Dimensions[0].Uncertain && !ComparisonWriter.ToMarkdown(never).Contains("have to change in one direction", StringComparison.Ordinal), "no number");
            foreach (double alpha in new double[] { 1, 0.5, 0.2, 0.05, 0.01, 0.001 })
            {
                int needed = ReportComparer.Compare(Few(2, 1), Few(2, 1), new ComparisonOptions { Alpha = alpha }).NeededChanges;
                GAssert.True(ReportComparer.SignTest(needed, 0) < alpha && (needed == 1 || ReportComparer.SignTest(needed - 1, 0) >= alpha), "alpha " + alpha + " needs " + needed);
            }
        }

        private static void ChangedCases()
        {
            EvaluationReport b = Of("a", 1, 0, 0.5, 1), c = Of("b", 0, 1, 0.5, 1);
            ComparisonReport r = ReportComparer.Compare(b, c, null);
            GAssert.Equal(2, r.ChangedCases.Count, "changed cases");
            GAssert.Equal(r.Dimensions.Sum(d => d.Discordant), r.ChangedCases.Count, "as many as the rows say");
            GAssert.True(r.ChangedCases.Select(x => x.CaseId).SequenceEqual(new[] { b.Cases[0].CaseId, b.Cases[1].CaseId }), "in order");
            ChangedCase first = ComparisonWriter.FromJson(ComparisonWriter.ToJson(r)).ChangedCases[0];
            GAssert.True(first.Baseline == 1 && first.Candidate == 0 && first.Dimension == "output" && first.SubDimension == "output.a" && first.Kind == "standard", "both scores");
            GAssert.True(ComparisonWriter.ToMarkdown(r).Contains("| " + first.CaseId + " | 1.000 | 0.000 | -1.000 |", StringComparison.Ordinal), "Markdown");
            GAssert.Equal(0, ReportComparer.Compare(b, b, null).ChangedCases.Count, "equal reports");
            GAssert.Equal(0, ComparisonWriter.FromJson("{\"changedCases\":null,\"neededChanges\":-3}").NeededChanges, "values out of range");
        }

        private static void MarkdownText()
        {
            const string name = "m|1 <img src=x onerror=alert(1)> ![x](http://a.example/p.png) [a]: http://a.example\n# title";
            string compared = ComparisonWriter.ToMarkdown(ReportComparer.Compare(Of(name, 1, 1), Of(name, 0, 1), null));
            string[] lines = MarkdownReportWriter.Render(Of(name, 1, 1)).Split('\n');
            // A code span shows its text as it is, so the command line keeps its characters.
            string command = lines.Single(l => l.StartsWith("| Command line |", StringComparison.Ordinal));
            GAssert.True(command.StartsWith("| Command line | `waffle", StringComparison.Ordinal) && command.EndsWith("` |", StringComparison.Ordinal) && command.Contains("m\\|1", StringComparison.Ordinal), command);
            string report = String.Join('\n', lines.Where(l => l != command));
            foreach (string md in new[] { compared, report })
                GAssert.True(!md.Contains("<img", StringComparison.Ordinal) && !md.Contains("](", StringComparison.Ordinal) && !md.Contains("[a]:", StringComparison.Ordinal) && !md.Contains("\n# title", StringComparison.Ordinal) && md.Contains("&lt;img", StringComparison.Ordinal), md);
            GAssert.True(report.Contains("| Model | m\\|1 ", StringComparison.Ordinal), "a pipe in a table");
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
