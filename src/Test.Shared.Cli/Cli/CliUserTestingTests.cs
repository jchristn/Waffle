namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Test.Shared.Tui;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Console;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Cli.UserTesting: regression tests for the CLI findings of the 2026-12-13 simulated user testing session
    /// (user-testing/2026-12-13-0.1.0.md). Case ids carry the finding id.
    /// </summary>
    public static class CliUserTestingTests
    {
        private const string _Suite = "Cli-UserTesting";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.UserTesting", new List<TestCaseDescriptor>
            {
                Case("UT002-OptionSwallowsFlag", "UT-002: --output followed by --dry-run is bad usage and builds no subject", async ct =>
                {
                    List<SubjectSpec> seen = new List<SubjectSpec>();
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--output", "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, seen), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(seen.Count == 0, "No subject may be built.");
                    CliHarness.Assert(r.Stderr.Contains("--output=--dry-run", StringComparison.Ordinal), "Expected the --name=value hint.");
                }),
                Case("UT002-StrayAfterDoubleDash", "UT-002: an argument after -- on run is bad usage", async ct =>
                {
                    List<SubjectSpec> seen = new List<SubjectSpec>();
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--", "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, seen), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(seen.Count == 0 && r.Stderr.Contains("Unexpected argument", StringComparison.Ordinal), "Expected an unexpected-argument error.");
                }),
                Case("UT002-StrayWord", "UT-002: a stray word on run is bad usage", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--dimensions", "output", "strayword" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("strayword", StringComparison.Ordinal), "Expected the stray word named.");
                }),
                Case("UT002-LabelSwallowsQuiet", "UT-002: --label followed by --quiet is bad usage; --label=--quiet is accepted", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--label", "--quiet" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    ParsedArguments p = ArgumentParser.Parse(new List<string> { "--label=--quiet" }, OptionTables.Run(), 0);
                    CliHarness.Assert(p.GetString("--label") == "--quiet", "The inline form must still work.");
                }),
                Case("UT012-HelpAfterTwoWordCommand", "UT-012: --help after judge calibrate and profile save prints usage", async ct =>
                {
                    foreach (string[] args in new[] { new[] { "judge", "calibrate", "--help" }, new[] { "judge calibrate", "--help" }, new[] { "profile", "save", "--help" }, new[] { "profile list", "--help" } })
                    {
                        CliRunResult r = await CliHarness.RunAsync(args, null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        CliHarness.Assert(r.Stdout.Contains("Usage: waffle", StringComparison.Ordinal), "Expected usage for " + String.Join(" ", args) + ".");
                    }
                }),
                Case("UT017-ShortUsageError", "UT-017: a usage error prints the error, the usage line and a --help pointer only", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    string[] lines = r.Stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    CliHarness.Assert(lines.Length <= 3, "Expected at most 3 lines, got " + lines.Length + ".");
                    CliHarness.Assert(r.Stderr.Contains("waffle run --help", StringComparison.Ordinal), "Expected a pointer to --help.");
                }),
                Case("UT003-CheckToolProbeFails", "UT-003, UT1-26: check notes that tools are not supported, and exits 0 because the model can be evaluated", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "check", "--model", "notools" }, env => env.SubjectFactoryOverride = spec => new SubjectBuildResult { Subject = new ToolRejectingSubject() }, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Contains("does not support tools", StringComparison.Ordinal) && r.Stdout.Contains("not applicable", StringComparison.Ordinal) && !r.Stdout.Contains("FAILED", StringComparison.Ordinal) && r.Stderr.Length < 1, "Expected a note with its consequence: " + r.Stdout + r.Stderr);
                    // A model that does not answer at all still fails.
                    r = await CliHarness.RunAsync(new[] { "check", "--model", "dead" }, env => env.SubjectFactoryOverride = CliHarness.Echo(new EchoSubject("dead") { FailEvery = 1 }, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("FAILED", StringComparison.Ordinal), r.Stderr);
                }),
                Case("UT007-RedactEndpointCommandLine", "UT-007: --redact-endpoint hides endpoint hosts in the recorded command line", ct =>
                {
                    List<string> args = new List<string> { "run", "--model", "m", "--endpoint", "http://10.20.30.40:11434/v1", "--judge-endpoint=https://gateway.internal.example/v1", "--redact-endpoint" };
                    string line = CommandLineRedactor.Build(args, OptionTables.Run(), new List<string>(), true);
                    CliHarness.Assert(!line.Contains("10.20.30.40", StringComparison.Ordinal) && !line.Contains("gateway.internal", StringComparison.Ordinal), "Host leaked: " + line);
                    CliHarness.Assert(line.Contains("http://***:11434/v1", StringComparison.Ordinal), "Expected the redacted endpoint: " + line);
                    string plain = CommandLineRedactor.Build(args, OptionTables.Run(), new List<string>(), false);
                    CliHarness.Assert(plain.Contains("10.20.30.40", StringComparison.Ordinal), "Without redaction the host stays.");
                    return Task.CompletedTask;
                }),
                Case("EndpointCredentialsCommandLine", "The recorded command line never holds credentials from an endpoint", ct =>
                {
                    List<string> args = new List<string> { "run", "--endpoint", "https://u:pw-1@h.test/v1?key=k-2", "--judge-endpoint=https://j.test/v1?key=k-3", "--model", "m" };
                    foreach (bool redact in new[] { false, true })
                    {
                        string line = CommandLineRedactor.Build(args, OptionTables.Run(), new List<string>(), redact);
                        CliHarness.Assert(!line.Contains("pw-1", StringComparison.Ordinal) && !line.Contains("k-2", StringComparison.Ordinal) && !line.Contains("k-3", StringComparison.Ordinal), "Credential leaked: " + line);
                        CliHarness.Assert(line.Contains(redact ? "https://***/v1" : "https://h.test/v1", StringComparison.Ordinal) && line.EndsWith("--model m", StringComparison.Ordinal), "Wrong line: " + line);
                    }
                    return Task.CompletedTask;
                }),
                Case("UT008-DryRunSendsNothing", "UT-008: a dry run against a loopback endpoint sends no prompt and states the context limit", async ct =>
                {
                    using (StubModelServer server = new StubModelServer(null))
                    {
                        CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "fake", "--endpoint", server.OpenAiEndpoint.ToString(), "--dimensions", "context", "--dry-run" }, null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        CliHarness.Assert(server.Requests.All(q => q.Provider == "models"), "The dry run sent more than a question about the context window.");
                        CliHarness.Assert(r.Stdout.Contains("Context limit:     32768 tokens", StringComparison.Ordinal), "Expected the context limit line.");
                    }
                }),
                Case("UT009-AllRequestsFailExplained", "UT-009: when every request fails the console names the error and shows no 0.00 scores", async ct =>
                {
                    EchoSubject failing = new EchoSubject("missing") { FailEvery = 1 };
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "missing", "--dimensions", "output", "--depth", "quick", "--seed", "3", "--max-retries", "0" }, env => env.SubjectFactoryOverride = CliHarness.Echo(failing, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 3);
                    CliHarness.Assert(r.Stderr.Contains("Stub failure on request", StringComparison.Ordinal), "Expected the error text on stderr.");
                    CliHarness.Assert(r.Stderr.Contains("not graded", StringComparison.Ordinal) && !r.Stderr.Contains("0.00 to 0.00", StringComparison.Ordinal), "Expected - instead of 0.00 scores.");
                }),
                Case("UT013-EmptyLabels", "UT-013: judge calibrate with no labels exits 1 and says why", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string labels = Path.Combine(dir, "labels.json");
                    File.WriteAllText(labels, "{ \"schemaVersion\": 1, \"labels\": [] }");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "judge", "calibrate", "--labels", labels, "--judge-model", "j" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("holds no labels", StringComparison.Ordinal) && r.Stderr.Contains("labels/README.md", StringComparison.Ordinal), "Expected the no-labels message.");
                }),
                Case("UT013-CalibrationWithoutKappa", "UT-013: run refuses a calibration file that records no kappa", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string cal = Path.Combine(dir, "cal.json");
                    File.WriteAllText(cal, "{ \"judgeModel\": \"j\", \"labels\": 0, \"kappa\": null }");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--dimensions", "output", "--judge-model", "j", "--judge-calibration", cal, "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("records no kappa", StringComparison.Ordinal), "Expected the no-kappa message.");
                }),
                Case("UT014-EmptyObjectIsNotAReport", "UT-014: {} is rejected by report, view, replay and compare with exit 1", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string empty = Path.Combine(dir, "empty.json");
                    File.WriteAllText(empty, "{}");
                    foreach (string[] args in new[] { new[] { "report", empty }, new[] { "view", empty }, new[] { "replay", empty }, new[] { "compare", "--baseline", empty, "--candidate", empty } })
                    {
                        CliRunResult r = await CliHarness.RunAsync(args, null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 1);
                        CliHarness.Assert(r.Stderr.Contains("not a Waffle report", StringComparison.OrdinalIgnoreCase), "Expected 'not a Waffle report' for " + args[0] + ": " + r.Stderr);
                    }
                }),
                Case("UT016-EmptySuiteFolder", "UT-016: validate on a folder with no suite is invalid", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    File.WriteAllText(Path.Combine(dir, "notes.txt"), "not a suite");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "validate", "--suite-dir", dir }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stderr.Contains("INVALID", StringComparison.Ordinal) && r.Stdout.Length == 0, "Expected INVALID on stderr and nothing on stdout.");
                }),
                Case("UT019-RedirectedProgressLines", "UT-019: redirected progress prints plain periodic lines and explains the score so far", ct =>
                {
                    StringWriter w = new StringWriter();
                    ProgressPrinter p = new ProgressPrinter(w, false, new ConsoleStyle(false), 0);
                    EvaluationProgress e = new EvaluationProgress { Phase = EvaluationPhaseEnum.Running, TotalTrials = 1, CompletedTrials = 0 };
                    e.Dimensions.Add(new DimensionProgress { Dimension = "output", TotalTrials = 1 });
                    p.Report(e);
                    p.Report(e);
                    string text = w.ToString();
                    CliHarness.Assert(text.Contains("Running 1 trial across 1 dimension.", StringComparison.Ordinal), "Expected singular nouns: " + text);
                    CliHarness.Assert(text.Contains("progress 0/1 trials", StringComparison.Ordinal), "Expected a plain progress line: " + text);
                    CliHarness.Assert(text.Contains("score so far, computed as in the final table", StringComparison.Ordinal), "Expected the live score explained: " + text);
                    return Task.CompletedTask;
                }),
                Case("UT021-DetailColumnsAt120", "UT-021: at 120 columns the detail tables keep whole headers and separate Cases from Confidence", ct =>
                {
                    using (TuiTestHost host = new TuiTestHost(120, 40))
                    {
                        EvaluationReport report = TuiSampleData.Report();
                        SubDimensionResult sub = report.Dimensions[0].SubDimensions[0];
                        sub.Indicative = true;
                        string text = host.Show(new DimensionDetailScreen(host.Shell, report, report.Dimensions[0]));
                        TuiAssert.Contains(text, "Trap / control", "Sub-dimension header");
                        TuiAssert.Contains(text, "pass^k / pass@k", "Case header");
                        TuiAssert.Contains(text, "(indicative)", "Cases column keeps the indicative mark");
                        CliHarness.Assert(!text.Contains("(indicative[", StringComparison.Ordinal) && !text.Contains("(indicative [", StringComparison.Ordinal), "Cases runs into Confidence.");
                    }
                    return Task.CompletedTask;
                }),
                Case("UT021-ComparePickerLeadsWithScore", "UT-021: report picker entries put the overall score first", ct =>
                {
                    ReportSummary s = new ReportSummary { Model = "gemma3:4b", Label = "env key", StartedUtc = new DateTime(2026, 12, 13, 19, 25, 0, DateTimeKind.Utc), Overall = 0.13 };
                    CliHarness.Assert(s.Describe().StartsWith("0.13", StringComparison.Ordinal), "Got: " + s.Describe());
                    return Task.CompletedTask;
                }),
                Case("UT022-HelpText", "UT-022: help has no 'Range any to any', no doubled 'Repeatable', and calibrate does not list --judge-calibration", ct =>
                {
                    string run = UsageText.For(new RunCommand());
                    CliHarness.Assert(!run.Contains("Range any to any", StringComparison.Ordinal), "Range any to any.");
                    CliHarness.Assert(!run.Contains("Repeatable. Repeatable.", StringComparison.Ordinal) && !run.Contains("repeatable. Repeatable.", StringComparison.Ordinal), "Doubled Repeatable.");
                    CliHarness.Assert(!OptionTables.JudgeCalibrate().Any(o => o.Name == "--judge-calibration"), "calibrate lists --judge-calibration.");
                    return Task.CompletedTask;
                }),
                Case("UT022-Messages", "UT-022: one --api-key warning, no .NET parameter names, clear judge action errors", async ct =>
                {
                    CliRunResult key = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--api-key", "waffle-test-key-not-real", "--dimensions", "output", "--dry-run" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.Assert(key.Stderr.Split('\n').Count(l => l.Contains("shell history", StringComparison.Ordinal)) <= 1, "The --api-key warning appears more than once.");
                    CliRunResult bad = await CliHarness.RunAsync(new[] { "profile", "save", "bad name!", "--model", "m" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(bad, 2);
                    CliHarness.Assert(!bad.Stderr.Contains("(Parameter", StringComparison.Ordinal), "Leaked a .NET parameter name: " + bad.Stderr);
                    CliRunResult frob = await CliHarness.RunAsync(new[] { "judge", "frob" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(frob, 2);
                    CliHarness.Assert(frob.Stderr.Contains("Unknown judge action 'frob'", StringComparison.Ordinal), "Expected a clear judge action error: " + frob.Stderr);
                    CliRunResult list = await CliHarness.RunAsync(new[] { "profile", "list" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(list, 0);
                    CliHarness.Assert(list.Stderr.Contains("No saved profiles", StringComparison.Ordinal), "Expected a note when there are no profiles.");
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, new[] { "cli" }, null);
        }
    }
}
