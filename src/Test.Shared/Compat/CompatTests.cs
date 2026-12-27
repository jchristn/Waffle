namespace Test.Shared.Compat
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Runs recorded with the published 0.1.0 package, repeated with the current code.
    /// </summary>
    public static class CompatTests
    {
        private const string _Suite = "Compat010";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Compatibility with 0.1.0", CompatRuns.Names.Select(name =>
                new TestCaseDescriptor(_Suite, name, "The 0.1.0 run '" + name + "' has the same hash, cases and scores", ct => CompareAsync(root!, name, ct), null, skip)).ToList());
        }

        private static async Task CompareAsync(string root, string name, CancellationToken token)
        {
            string path = Path.Combine(root, "src", "Test.Shared", "Data", "reports-0.1.0", name + ".json");
            EvaluationReport old = JsonReportWriter.Deserialize(await File.ReadAllTextAsync(path, token).ConfigureAwait(false));
            CoreAssert.Equal("0.1.0", old.Tool.Version, "recorded version");
            EvaluationReport now = await CompatRuns.RunAsync(name, old.Cases.Where(c => c.Trials.Count > 0).ToDictionary(c => c.CaseId, c => c.Trials[0].Score), token).ConfigureAwait(false);
            CoreAssert.Equal(old.ConfigurationHash, now.ConfigurationHash, "configuration hash");
            CoreAssert.Equal(Describe(old), Describe(now), "cases");
            CoreAssert.Equal(old.Usage.InputTokens, now.Usage.InputTokens, "input tokens");
            CoreAssert.Equal(old.Usage.OutputTokens, now.Usage.OutputTokens, "output tokens");
            CoreAssert.Equal(old.Usage.Requests, now.Usage.Requests, "requests");
            bool reworked = old.Cases.Any(c => CompatReworked.Templates.Contains(c.Template));
            CompareScores(reworked ? Rescore(old) : old, reworked ? Rescore(now) : now);
        }

        private static void CompareScores(EvaluationReport old, EvaluationReport now)
        {
            CoreAssert.Equal(old.Overall.Score, now.Overall.Score, "overall score");
            CoreAssert.Equal(old.Overall.Low, now.Overall.Low, "overall low");
            CoreAssert.Equal(old.Overall.High, now.Overall.High, "overall high");
            CoreAssert.Equal(old.Dimensions.Count, now.Dimensions.Count, "dimensions");
            for (int i = 0; i < old.Dimensions.Count; i++)
            {
                CoreAssert.Equal(old.Dimensions[i].Id, now.Dimensions[i].Id, "dimension");
                CoreAssert.Equal(old.Dimensions[i].Score, now.Dimensions[i].Score, old.Dimensions[i].Id + " score");
                CoreAssert.Equal(old.Dimensions[i].Confidence.Label, now.Dimensions[i].Confidence.Label, old.Dimensions[i].Id + " confidence");
            }
        }

        // The scores of the cases whose templates are as they were in 0.1.0.
        private static EvaluationReport Rescore(EvaluationReport report)
        {
            ScoringInput input = new ScoringInput { Cases = report.Cases.Where(c => !CompatReworked.Templates.Contains(c.Template)).ToList(), Seed = report.Settings.Seed };
            input.Settings.BootstrapResamples = report.Settings.BootstrapResamples;
            ScoringOutput scored = ReportScorer.Score(input);
            return new EvaluationReport { Overall = scored.Overall, Dimensions = scored.Dimensions };
        }

        private static string Describe(EvaluationReport report)
        {
            return string.Join("\n", report.Cases.Select(c => c.CaseId + " " + c.Status + " " + (CompatReworked.Templates.Contains(c.Template) ? "reworked" : string.Join(",", c.Trials.Select(t => t.Status + ":" + t.Score.ToString("R", System.Globalization.CultureInfo.InvariantCulture))))));
        }
    }
}
