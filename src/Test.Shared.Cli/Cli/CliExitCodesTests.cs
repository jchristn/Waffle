namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cli.Commands;
    using Waffle.Reporting;

    /// <summary>
    /// Cli.ExitCodes: 0, 1, 2, 3 and 130.
    /// </summary>
    public static class CliExitCodesTests
    {
        private const string _Suite = "Cli-ExitCodes";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.ExitCodes", new List<TestCaseDescriptor>
            {
                Case("FailUnderCheck", "--fail-under thresholds are checked against dimension, sub-dimension and overall scores", ct =>
                {
                    EvaluationReport report = ReportSamples.Make("m", new List<double> { 1.0, 0.5 });
                    Dictionary<string, double> t = new Dictionary<string, double> { { "output", 0.7 }, { "output.json", 0.8 }, { "overall", 0.7 } };
                    CliHarness.Assert(RunCommand.CheckFailUnder(report, t).Count == 1, "Only output.json (0.75 under 0.8) should miss.");
                    CliHarness.Assert(RunCommand.CheckFailUnder(report, new Dictionary<string, double> { { "honesty", 0.1 } }).Count == 1, "A dimension that was not evaluated misses.");
                    CliHarness.Assert(RunCommand.CheckFailUnder(report, new Dictionary<string, double> { { "output", 0.75 } }).Count == 0, "Equal to the threshold passes.");
                    return Task.CompletedTask;
                }, null),
                Case("CompleteRunZero", "A complete run exits 0", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "echo", "--dimensions", "output", "--depth", "quick", "--quiet" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                }, CliIntegration.SkipReason),
                Case("FailUnderMissedOne", "A missed --fail-under exits 1", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "echo", "--dimensions", "output", "--depth", "quick", "--quiet", "--fail-under", "output=1,output.json=0.5" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("Below threshold"), "Expected the missed threshold named.");
                }, CliIntegration.SkipReason),
                Case("FlakyIncomplete", "Too many errors exits 3 and still writes the report", async ct =>
                {
                    EchoSubject flaky = new EchoSubject("flaky") { FailEvery = 3 };
                    string dir = CliHarness.TempDir();
                    string json = Path.Combine(dir, "r.json");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "flaky", "--dimensions", "output", "--depth", "quick", "--max-retries", "0", "--output", json, "--quiet" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(flaky, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 3);
                    CliHarness.Assert(File.Exists(json), "The report must still be written.");
                    using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(json)))
                    {
                        CliHarness.Assert(!doc.RootElement.GetProperty("complete").GetBoolean(), "The report must be marked incomplete.");
                    }
                }, CliIntegration.SkipReason),
                Case("CanceledPartial", "Cancellation writes a partial report and exits 130", async ct =>
                {
                    using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        EchoSubject subject = new EchoSubject("cancel") { CancelSource = cts, CancelAfter = 2 };
                        StringWriter stdout = new StringWriter();
                        StringWriter stderr = new StringWriter();
                        Waffle.Cli.CliEnvironment env = CliHarness.Env(stdout, stderr, null);
                        env.SubjectFactoryOverride = CliHarness.Echo(subject, null);
                        int code = await Waffle.Cli.WaffleCli.RunAsync(new[] { "run", "--model", "cancel", "--dimensions", "quick", "--concurrency", "1", "--quiet" }, env, cts.Token).ConfigureAwait(false);
                        CliHarness.Assert(code == 130, "Expected 130, got " + code + ": " + stderr.ToString());
                        using (JsonDocument doc = JsonDocument.Parse(stdout.ToString()))
                        {
                            CliHarness.Assert(!doc.RootElement.GetProperty("complete").GetBoolean(), "The partial report must be marked incomplete.");
                        }
                    }
                }, CliIntegration.SkipReason),
                Case("CompareRegression", "compare exits 1 on a regression and 0 on identical reports, writing .md and .json", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    List<double> good = new List<double>();
                    List<double> bad = new List<double>();
                    for (int i = 0; i < 40; i++)
                    {
                        good.Add(1.0);
                        bad.Add(i % 2 == 0 ? 0.2 : 0.4);
                    }
                    string a = Path.Combine(dir, "a.json");
                    string b = Path.Combine(dir, "b.json");
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("base", good), a, ct).ConfigureAwait(false);
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("cand", bad), b, ct).ConfigureAwait(false);
                    CliRunResult same = await CliHarness.RunAsync(new[] { "compare", "--baseline", a, "--candidate", a }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(same, 0);
                    string outBase = Path.Combine(dir, "cmp");
                    CliRunResult worse = await CliHarness.RunAsync(new[] { "compare", "--baseline", a, "--candidate", b, "--output", outBase }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(worse, 1);
                    CliHarness.Assert(worse.Stdout.TrimEnd().EndsWith("RESULT: REGRESSION", StringComparison.Ordinal), "Expected a final RESULT line.");
                    CliHarness.Assert(File.Exists(outBase + ".md") && File.Exists(outBase + ".json"), "Expected .md and .json.");
                }, CliIntegration.SkipReason),
                Case("ReportMissingFile", "report with a missing file exits 1 with a short error", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "report", "does-not-exist.json" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("Report not found", StringComparison.Ordinal) && !r.Stderr.Contains("Options:", StringComparison.Ordinal), "Expected a short not-found error.");
                }, null),
                Case("CompareMissingArgs", "compare without --candidate exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "compare", "--baseline", "a.json" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }, null)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, new[] { "cli" }, skip);
        }
    }
}
