namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle.Catalog;
    using Waffle.Cli;
    using Waffle.Cli.Console;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Cli.Output: what goes to stdout, stderr and files.
    /// </summary>
    public static class CliOutputTests
    {
        private const string _Suite = "Cli-Output";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Output", new List<TestCaseDescriptor>
            {
                Case("ReportTableOnTerminal", "report prints a bordered table on a terminal and Markdown when redirected", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string path = Path.Combine(dir, "r.json");
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("table-model", new List<double> { 1, 0.5 }), path, ct).ConfigureAwait(false);
                    CliRunResult tty = await CliHarness.RunAsync(new[] { "report", path }, env => { env.StdoutRedirected = false; env.NoColor = true; }, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(tty, 0);
                    CliHarness.Assert(tty.Stdout.Contains("\u256d") && tty.Stdout.Contains("\u2502 Dimension"), "Expected a rounded table on a terminal: " + tty.Stdout);
                    CliHarness.Assert(tty.Stdout.Contains("overall") && tty.Stdout.Contains("table-model"), "Expected the overall row and the model.");
                    CliHarness.Assert(!tty.Stdout.Contains("\u001b["), "NO_COLOR means no escapes.");
                    CliHarness.Assert(tty.Stdout.Split('\n').All(l => l.Length <= 120), "Lines fit the default width.");
                    CliRunResult piped = await CliHarness.RunAsync(new[] { "report", path }, null, ct).ConfigureAwait(false);
                    CliHarness.Assert(piped.Stdout.StartsWith("#", StringComparison.Ordinal) && !piped.Stdout.Contains("\u256d"), "Expected Markdown when redirected.");
                    CliRunResult forced = await CliHarness.RunAsync(new[] { "report", path, "--format", "table" }, null, ct).ConfigureAwait(false);
                    CliHarness.Assert(forced.Stdout.Contains("\u256d") && !forced.Stdout.Contains("\u001b["), "--format table works when redirected, without colors.");
                }, null),
                Case("CompareTable", "compare --format table prints the dimension deltas and ends with the RESULT line", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string a = Path.Combine(dir, "a.json");
                    string b = Path.Combine(dir, "b.json");
                    List<double> good = Enumerable.Repeat(1.0, 8).ToList();
                    List<double> bad = Enumerable.Repeat(0.0, 8).ToList();
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("base", good), a, ct).ConfigureAwait(false);
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("cand", bad), b, ct).ConfigureAwait(false);
                    CliRunResult r = await CliHarness.RunAsync(new[] { "compare", "--baseline", a, "--candidate", b, "--format", "table" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 1);
                    CliHarness.Assert(r.Stdout.Contains("\u2502 Dimension") && r.Stdout.Contains("regression"), "Expected the table with a regression row: " + r.Stdout);
                    CliHarness.Assert(r.Stdout.TrimEnd().EndsWith("RESULT: REGRESSION", StringComparison.Ordinal), "Expected a final RESULT line.");
                }, null),
                Case("Rank", "rank shows ranges, groups and reasons, and with --tests the quality of the tests", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    List<string> paths = new List<string>();
                    for (int m = 0; m < 5; m++)
                    {
                        // Models 0 and 1 are equally good, and the others solve fewer cases.
                        EvaluationReport report = ReportSamples.Make("model-" + m, Enumerable.Range(0, 60).Select(i => i % 10 < 10 - 2 * Math.Max(1, m) ? 1.0 : 0.0).ToList());
                        report.Settings.Trials = 3;
                        for (int i = 0; i < report.Cases.Count; i++) report.Cases[i].Template = "t" + (i / 5);
                        string path = Path.Combine(dir, m + ".json");
                        await JsonReportWriter.WriteFileAsync(report, path, ct).ConfigureAwait(false);
                        paths.Add(path);
                    }
                    string dimension = (await JsonReportWriter.ReadFileAsync(paths[0], ct).ConfigureAwait(false)).Cases[0].Dimension;
                    CliRunResult all = await CliHarness.RunAsync(new[] { "rank" }.Concat(paths).ToArray(), null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(all, 0);
                    CliHarness.Assert(all.Stdout.Contains("Without a rank", StringComparison.Ordinal) && all.Stdout.Contains("Dimensions that count were not measured", StringComparison.Ordinal), "Expected reasons: " + all.Stdout);
                    CliRunResult one = await CliHarness.RunAsync(new[] { "rank", "--dimension", dimension }.Concat(paths).ToArray(), null, ct).ConfigureAwait(false);
                    CliHarness.Assert(one.Stdout.Contains("| 1 to 2 | model-0 |", StringComparison.Ordinal) && one.Stdout.Contains("| 1 to 2 | model-1 |", StringComparison.Ordinal) && one.Stdout.Contains("| 5 | model-4 |", StringComparison.Ordinal), "Expected a shared range: " + one.Stdout);
                    CliRunResult json = await CliHarness.RunAsync(new[] { "rank", "--format", "json", "--dimension", dimension }.Concat(paths).ToArray(), null, ct).ConfigureAwait(false);
                    CliHarness.Assert(json.Stdout.Contains("\"adjustedPValue\"", StringComparison.Ordinal) && json.Stdout.Contains("\"rankTo\": 2", StringComparison.Ordinal), "Expected pairs: " + json.Stdout);
                    CliRunResult tests = await CliHarness.RunAsync(new[] { "rank", "--tests", "--output", Path.Combine(dir, "tests.md") }.Concat(paths).ToArray(), null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(tests, 0);
                    CliHarness.Assert((await File.ReadAllTextAsync(Path.Combine(dir, "tests.md"), ct).ConfigureAwait(false)).Contains("| t0 | 5 | 5 |", StringComparison.Ordinal), "Expected the templates.");
                    CliHarness.ExpectExit(await CliHarness.RunAsync(new[] { "rank", paths[0] }, null, ct).ConfigureAwait(false), 2);
                    CliHarness.ExpectExit(await CliHarness.RunAsync(new[] { "rank", paths[0], paths[1], "--dimension", "nothing" }, null, ct).ConfigureAwait(false), 2);
                }, null),
                Case("CompareTooFew", "compare says when there are too few cases to tell, and the exit code stays 0", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string a = Path.Combine(dir, "a.json");
                    string b = Path.Combine(dir, "b.json");
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("base", Enumerable.Repeat(1.0, 5).ToList()), a, ct).ConfigureAwait(false);
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("cand", Enumerable.Repeat(0.0, 5).ToList()), b, ct).ConfigureAwait(false);
                    foreach (string format in new[] { "table", "md", "json" })
                    {
                        CliRunResult r = await CliHarness.RunAsync(new[] { "compare", "--baseline", a, "--candidate", b, "--format", format }, null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        CliHarness.Assert(r.Stdout.Contains(format == "json" ? "\"tooFewCases\": true" : "too few cases to tell", StringComparison.Ordinal) && r.Stdout.Contains("At least 6 matched cases are needed", StringComparison.Ordinal), format + ": " + r.Stdout);
                    }
                }, null),
                Case("CompareNotCertain", "compare calls a large fall that can be chance not certain, and the exit code stays 0", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string a = Path.Combine(dir, "a.json");
                    string b = Path.Combine(dir, "b.json");
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("base", Enumerable.Repeat(1.0, 9).ToList()), a, ct).ConfigureAwait(false);
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("cand", new List<double> { 0, 0, 0, 0, 1, 1, 1, 1, 1 }), b, ct).ConfigureAwait(false);
                    foreach (string format in new[] { "table", "md", "json" })
                    {
                        CliRunResult r = await CliHarness.RunAsync(new[] { "compare", "--baseline", a, "--candidate", b, "--format", format }, null, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        CliHarness.Assert(r.Stdout.Contains(format == "json" ? "\"uncertain\": true" : "not certain", StringComparison.Ordinal), format + ": " + r.Stdout);
                    }
                }, null),
                Case("SummaryTableAscii", "The summary table falls back to ASCII when the output cannot show box drawing", ct =>
                {
                    EvaluationReport report = ReportSamples.Make("m", new List<double> { 1, 0.5 });
                    string ascii = SummaryTable.Render(report, new ConsoleStyle(false), new TableRenderOptions { Unicode = false });
                    CliHarness.Assert(ascii.All(ch => ch < 128), "Expected ASCII only: " + ascii);
                    CliHarness.Assert(ascii.Contains("Dimension") && ascii.Contains("overall") && ascii.Contains("#"), "Expected the columns and a # bar.");
                    string color = SummaryTable.Render(report, new ConsoleStyle(true), new TableRenderOptions { Color = true });
                    CliHarness.Assert(color.Contains("\u001b[") && color.Contains("\u2588"), "Expected colors and block bars.");
                    return Task.CompletedTask;
                }, null),
                Case("SummaryStrengths", "The summary shows each strength and weakness label once and ends with a blank line", ct =>
                {
                    EvaluationReport report = ReportSamples.Make("m", new List<double> { 1, 0.5 });
                    report.Strengths.Add("Strong: output. 24 of 24 cases fully compliant (Medium).");
                    report.Weaknesses.Add("Weak: grounding. Score 0.42; 3 of 15 cases fully compliant (Medium).");
                    report.Weaknesses.Add("writing: an older report without the label");
                    string text = SummaryTable.Render(report, new ConsoleStyle(false), new TableRenderOptions { Unicode = false });
                    CliHarness.Assert(!text.Contains("Strong: Strong:") && !text.Contains("Weak: Weak:"), "Labels must not repeat: " + text);
                    CliHarness.Assert(text.Contains("Strong: output. 24 of 24") && text.Contains("Weak: grounding.") && text.Contains("Weak: writing: an older"), "Expected one label per line: " + text);
                    CliHarness.Assert(text.EndsWith("\n\n", StringComparison.Ordinal) || text.EndsWith("\r\n\r\n", StringComparison.Ordinal), "Expected a blank line at the end.");
                    string color = SummaryTable.Render(report, new ConsoleStyle(true), new TableRenderOptions { Color = true });
                    CliHarness.Assert(!System.Text.RegularExpressions.Regex.Replace(color, "\u001b\\[[0-9;]*m", "").Contains("Strong: Strong:"), "Labels must not repeat in color.");
                    return Task.CompletedTask;
                }, null),
                Case("NoArgsRedirected", "No arguments when redirected prints usage to stderr and exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new string[0], null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                    CliHarness.Assert(r.Stderr.Contains("Usage: waffle") && r.Stdout.Length == 0, "Expected usage on stderr only.");
                }, null),
                Case("NoArgsInteractive", "No arguments on an interactive terminal opens the TUI", async ct =>
                {
                    bool launched = false;
                    CliRunResult r = await CliHarness.RunAsync(new string[0], env =>
                    {
                        env.StdinRedirected = false;
                        env.StdoutRedirected = false;
                        env.TuiLauncher = (e, o, t) =>
                        {
                            launched = o.ReportPath == null;
                            return Task.FromResult(0);
                        };
                    }, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(launched, "Expected the TUI launcher to be called for the home screen.");
                }, null),
                Case("TuiNotInteractive", "waffle tui when not interactive exits 2", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "tui" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }, null),
                Case("ListDimensions", "list dimensions writes dimensions and presets to stdout", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "list", "dimensions" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    foreach (Dimension d in DimensionCatalog.Dimensions)
                        CliHarness.Assert(r.Stdout.Contains(d.Id), "Missing dimension " + d.Id + ".");
                    foreach (string p in DimensionCatalog.PresetNames)
                        CliHarness.Assert(r.Stdout.Contains(p), "Missing preset " + p + ".");
                }, null),
                Case("ListHarnesses", "list harnesses writes every adapter to stdout", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "list", "harnesses" }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    foreach (string h in new[] { "claude-code", "codex", "gemini", "cursor", "opencode", "pi", "mux" })
                        CliHarness.Assert(r.Stdout.Contains(h), "Missing harness " + h + ".");
                }, null),
                Case("NoColorsRedirected", "No ANSI colors when stderr is redirected or --no-color is given", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "m", "--dimensions", "nope" }, null, ct).ConfigureAwait(false);
                    CliHarness.Assert(!r.Stderr.Contains("\u001b["), "Redirected stderr must have no ANSI codes.");
                    CliEnvironment env = new CliEnvironment { StderrRedirected = true };
                    CliHarness.Assert(!ConsoleStyle.ForStderr(env, false).Enabled, "Redirected stderr must disable colors.");
                    env.StderrRedirected = false;
                    CliHarness.Assert(ConsoleStyle.ForStderr(env, false).Enabled, "A terminal enables colors.");
                    CliHarness.Assert(!ConsoleStyle.ForStderr(env, true).Enabled, "--no-color disables colors.");
                    env.NoColor = true;
                    CliHarness.Assert(!ConsoleStyle.ForStderr(env, false).Enabled, "NO_COLOR disables colors.");
                }, null),
                Case("CheckToStdout", "check reports model, served model and latency on stdout", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "check", "--model", "probe-model" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Contains("probe-model") && r.Stdout.Contains("Latency") && r.Stdout.Contains("ready"), "Expected the probe result: " + r.Stdout);
                }, null),
                Case("CheckEmpty", "check fails with an explanation when the reply is empty", async ct =>
                {
                    using (RecordingSubject silent = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = " " })))
                    {
                        CliRunResult r = await CliHarness.RunAsync(new[] { "check", "--model", "m" }, env => env.SubjectFactoryOverride = spec => new SubjectBuildResult { Subject = silent }, ct).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 1);
                        CliHarness.Assert(r.Stderr.Contains("FAILED", StringComparison.Ordinal) && r.Stderr.Contains("reply was empty", StringComparison.Ordinal), "Expected the explanation: " + r.Stderr);
                    }
                }, null),
                Case("JsonOnlyOnStdout", "A run writes the JSON report to stdout and nothing else", async ct =>
                {
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "echo", "--dimensions", "output", "--depth", "quick", "--seed", "7" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 0 || r.ExitCode == 3, "Unexpected exit " + r.ExitCode + ": " + r.Stderr);
                    using (JsonDocument doc = JsonDocument.Parse(r.Stdout))
                    {
                        CliHarness.Assert(doc.RootElement.GetProperty("subject").GetProperty("model").GetString() == "echo", "Expected the report on stdout.");
                    }
                    CliHarness.Assert(r.Stderr.Length > 0, "Expected progress or summary on stderr.");
                }, CliIntegration.SkipReason),
                Case("OutputAndMarkdownFiles", "--output and --markdown write files and keep stdout empty", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string json = Path.Combine(dir, "r.json");
                    string md = Path.Combine(dir, "r.md");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "echo", "--dimensions", "output", "--depth", "quick", "--output", json, "--markdown", md, "--quiet" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    CliHarness.Assert(File.Exists(json) && File.Exists(md), "Expected both files.");
                    CliHarness.Assert(r.Stdout.Length == 0, "stdout must be empty when --output is a file.");
                    byte[] bytes = File.ReadAllBytes(json);
                    CliHarness.Assert(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), "No BOM allowed.");
                }, CliIntegration.SkipReason),
                Case("ResultsDirNaming", "--results-dir names files by the convention", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "Echo/Model:1", "--dimensions", "output", "--depth", "quick", "--results-dir", dir, "--label", "nightly", "--quiet" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                    List<string> files = Directory.GetFiles(dir).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
                    CliHarness.Assert(files.Count == 2, "Expected two files, got " + files.Count + ".");
                    CliHarness.Assert(files.All(f => f.Contains("-nightly.")) && files[0].EndsWith(".json", StringComparison.Ordinal) && files[1].EndsWith(".md", StringComparison.Ordinal), "Unexpected names: " + String.Join(", ", files));
                    CliHarness.Assert(System.Text.RegularExpressions.Regex.IsMatch(files[0], @"^\d{8}-\d{6}-"), "Expected the UTC timestamp prefix: " + files[0]);
                }, CliIntegration.SkipReason),
                Case("DryRunNoRequests", "--dry-run prints an estimate and sends no requests", async ct =>
                {
                    EchoSubject subject = new EchoSubject("echo");
                    CliRunResult r = await CliHarness.RunAsync(new[] { "run", "--model", "echo", "--dimensions", "quick", "--dry-run" },
                        env => env.SubjectFactoryOverride = CliHarness.Echo(subject, null), ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(subject.Calls == 0, "Dry run sent " + subject.Calls + " requests.");
                    CliHarness.Assert(r.Stdout.Contains("Cases:") && r.Stdout.Contains("Requests (est.)"), "Expected the estimate.");
                }, CliIntegration.SkipReason),
                Case("ViewNotInteractive", "view prints Markdown when not interactive", async ct =>
                {
                    string dir = CliHarness.TempDir();
                    string path = Path.Combine(dir, "r.json");
                    await JsonReportWriter.WriteFileAsync(ReportSamples.Make("m", new List<double> { 1, 0.5 }), path, ct).ConfigureAwait(false);
                    CliRunResult r = await CliHarness.RunAsync(new[] { "view", path }, null, ct).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Contains("output"), "Expected Markdown on stdout.");
                }, CliIntegration.SkipReason)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, new[] { "cli" }, skip);
        }
    }
}
