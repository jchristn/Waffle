namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle.Telemetry;

    /// <summary>
    /// waffle trace: summary, list, export and check.
    /// </summary>
    public static class CliTraceTests
    {
        private const string _Suite = "Cli-Trace";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Trace", new List<TestCaseDescriptor>
            {
                Case("Summary", "Summary shows totals, stages, timings and dimensions; a report path finds its trace", async (path, ct) =>
                {
                    foreach (string given in new string[] { path, path.Replace(".trace.jsonl.gz", ".json"), path.Replace(".trace.jsonl.gz", "") })
                    {
                        CliRunResult r = await RunAsync(ct, "trace", given).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        foreach (string text in new string[] { "run_test", "model-a", "2 Failed, 2 Ok", "22, 2 repeated, errors: 2 HttpStatus", "modelMs", "firstOutputMs", "output", "Telemetry   complete" })
                            CliHarness.Assert(r.Stdout.Contains(text, StringComparison.Ordinal), "'" + text + "' is not in:\n" + r.Stdout);
                    }
                }),
                Case("SummaryJson", "The JSON summary can be read back", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "summary", path, "--format", "json").ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    TraceSummary s = JsonSerializer.Deserialize(r.Stdout, TelemetryJsonContext.Default.TraceSummary)!;
                    CliHarness.Assert(s.RunId == "run_test" && s.Attempts == 22 && s.Retries == 2 && s.ToolCalls == 8 && s.Trials["Ok"] == 2 && s.Dimensions.Single().Failed == 2 && s.Timings["firstOutputMs"].Median == 9, "Wrong totals: " + r.Stdout);
                }),
                Case("SummaryFiltered", "A filter applies to the summary", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "summary", path, "--trial", "1", "--case", "BASIC#0", "--format", "json").ConfigureAwait(false);
                    TraceSummary s = JsonSerializer.Deserialize(r.Stdout, TelemetryJsonContext.Default.TraceSummary)!;
                    CliHarness.Assert(s.Trials.Count == 1 && s.Trials["Ok"] == 1 && s.Attempts == 6, "Wrong totals: " + r.Stdout);
                }),
                Case("List", "List filters by kind, status, dimension, trial and place in the tree", async (path, ct) =>
                {
                    CliHarness.Assert(await CountAsync(path, ct, "--kind", "Trial").ConfigureAwait(false) == 4, "kind");
                    CliHarness.Assert(await CountAsync(path, ct, "--kind", "Trial", "--failed").ConfigureAwait(false) == 2, "failed");
                    CliHarness.Assert(await CountAsync(path, ct, "--kind", "Trial", "--kind", "Case").ConfigureAwait(false) == 6, "two kinds");
                    CliHarness.Assert(await CountAsync(path, ct, "--status", "Error").ConfigureAwait(false) == 2, "status");
                    CliHarness.Assert(await CountAsync(path, ct, "--kind", "Check", "--dimension", "output").ConfigureAwait(false) == 8, "dimension");
                    CliHarness.Assert(await CountAsync(path, ct, "--kind", "Check", "--dimension", "tools").ConfigureAwait(false) == 0, "another dimension");
                    CliHarness.Assert(await CountAsync(path, ct, "--below", "case:output.json.basic#1/t2", "--kind", "Check").ConfigureAwait(false) == 2, "below");
                    CliHarness.Assert(await CountAsync(path, ct, "--limit", "3").ConfigureAwait(false) == 3, "limit");
                }),
                Case("ListTable", "The table has the chosen columns and shows reasons for missing values", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "list", path, "--kind", "Attempt", "--fields", "id,totalMs,reasoningTokens", "--limit", "2").ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Contains("reasoningTokens", StringComparison.Ordinal) && (r.Stdout.Contains("(NotReportedByProvider)", StringComparison.Ordinal) || r.Stdout.Contains("(NoResponse)", StringComparison.Ordinal)) && r.Stdout.Contains("110", StringComparison.Ordinal), r.Stdout);
                    CliHarness.Assert(r.Stderr.Contains("Showing 2 of 22", StringComparison.Ordinal), "No note about the rest: " + r.Stderr);
                    foreach (string kind in Enum.GetNames<TelemetryRecordKindEnum>())
                    {
                        r = await RunAsync(ct, "trace", "list", path, "--kind", kind).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                    }
                    r = await RunAsync(ct, "trace", "list", path, "--kind", "Turn", "--status", "Error").ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 0 && r.Stdout.Contains("No records", StringComparison.Ordinal), "nothing found");
                }),
                Case("Slowest", "The slowest records come first", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "list", path, "--slowest", "5", "--format", "jsonl").ConfigureAwait(false);
                    List<double?> times = Parse(r.Stdout).Select(x => x.DurationMs).ToList();
                    CliHarness.Assert(times.Count == 5 && times.SequenceEqual(times.OrderByDescending(t => t)), "Order: " + String.Join(",", times));
                }),
                Case("Export", "Export writes JSON lines, compressed by name, that trace can read", async (path, ct) =>
                {
                    string file = Path.Combine(Path.GetDirectoryName(path)!, "sub", "out.jsonl.gz");
                    CliRunResult r = await RunAsync(ct, "trace", "export", path, "--output", file).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliRunResult a = await RunAsync(ct, "trace", "summary", path, "--format", "json").ConfigureAwait(false);
                    CliRunResult b = await RunAsync(ct, "trace", "summary", file, "--format", "json").ConfigureAwait(false);
                    CliHarness.Assert(a.Stdout == b.Stdout, "The export has other totals.");
                    CliHarness.ExpectExit(await RunAsync(ct, "trace", "check", file).ConfigureAwait(false), 0);
                    r = await RunAsync(ct, "trace", "export", path, "--failed", "--kind", "Trial").ConfigureAwait(false);
                    CliHarness.Assert(Parse(r.Stdout).Count == 2, "Failed trials: " + r.Stdout);
                    r = await RunAsync(ct, "trace", "export", path, "--output", path).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 2);
                }),
                Case("Csv", "CSV has every field of one kind and is quoted", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "export", path, "--kind", "FileChange", "--format", "csv").ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stdout.Split('\n')[0].Contains("hashBefore", StringComparison.Ordinal), "Header: " + r.Stdout.Split('\n')[0]);
                    CliHarness.Assert(TraceTablesCsv("a,\"b\"\nc") == "\"a,\"\"b\"\"\nc\"" && TraceTablesCsv("=1+1") == "'=1+1", "Quoting");
                }),
                Case("Control", "Control characters from a model do not reach the terminal", async (path, ct) =>
                {
                    string bad = Path.Combine(Path.GetDirectoryName(path)!, "bad.jsonl");
                    await File.WriteAllTextAsync(bad, TelemetryJson.ToText(new EventTelemetry { Id = "e\u001b[2J", Message = "a\u001b]0;x\u0007\nb" }) + "\n", ct).ConfigureAwait(false);
                    CliRunResult r = await RunAsync(ct, "trace", "list", bad, "--fields", "id,message").ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 0 && !r.Stdout.Contains('\u001b') && !r.Stdout.Contains('\u0007'), "An escape sequence was printed.");
                    r = await RunAsync(ct, "trace", "check", bad).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && !r.Stderr.Contains('\u001b'), "An escape sequence was printed by check.");
                }),
                Case("Check", "Check accepts a good trace and refuses a cut or damaged one", async (path, ct) =>
                {
                    CliRunResult r = await RunAsync(ct, "trace", "check", path).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 0 && r.Stdout.StartsWith("VALID", StringComparison.Ordinal), r.Stdout + r.Stderr);
                    string summary = (await RunAsync(ct, "trace", path).ConfigureAwait(false)).Stdout;
                    string records = System.Text.RegularExpressions.Regex.Match(summary, @"Records\s+(\d+)").Groups[1].Value;
                    CliHarness.Assert(records.Length > 0 && r.Stdout.Contains("VALID: " + records + " records in ", StringComparison.Ordinal), "summary counts " + records + ", check says " + r.Stdout);
                    string cut = Path.Combine(Path.GetDirectoryName(path)!, "cut.gz");
                    byte[] all = await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false);
                    await File.WriteAllBytesAsync(cut, all.AsSpan(0, all.Length / 2).ToArray(), ct).ConfigureAwait(false);
                    r = await RunAsync(ct, "trace", "check", cut).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stdout.Contains("did not finish", StringComparison.Ordinal), r.Stdout);
                    summary = (await RunAsync(ct, "trace", cut).ConfigureAwait(false)).Stdout;
                    records = System.Text.RegularExpressions.Regex.Match(summary, @"Records\s+(\d+)").Groups[1].Value;
                    CliHarness.Assert(records.Length > 0 && r.Stdout.Contains("INVALID: " + records + " records", StringComparison.Ordinal), "a cut trace: summary counts " + records + ", check says " + r.Stdout);
                    await File.WriteAllTextAsync(cut, "garbage\n", ct).ConfigureAwait(false);
                    r = await RunAsync(ct, "trace", cut).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("no records", StringComparison.Ordinal), "Garbage gave " + r.ExitCode + ": " + r.Stderr);
                }),
                Case("Usage", "Wrong arguments exit with 2, absent files with 1", async (path, ct) =>
                {
                    foreach (string[] args in new string[][]
                    {
                        new string[] { "trace" }, new string[] { "trace", "explain", path }, new string[] { "trace", path, "--kind", "Nothing" }, new string[] { "trace", path, "--format", "csv" },
                        new string[] { "trace", "list", path, "--fields", "nothing" }, new string[] { "trace", "export", path, "--limit", "3" }, new string[] { "trace", "list", path, "--limit", "0" },
                        new string[] { "trace", "check", path, "--failed" }, new string[] { "trace", "list", path, "--trial", "0" }, new string[] { "trace", "check", path, "--format", "json" }, new string[] { "trace", path, "--fields", "id" }
                    })
                        CliHarness.Assert((await RunAsync(ct, args).ConfigureAwait(false)).ExitCode == 2, "Accepted: " + String.Join(" ", args));
                    CliRunResult r = await RunAsync(ct, "trace", path + "x").ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("No such file", StringComparison.Ordinal), r.Stderr);
                    string lone = Path.Combine(Path.GetDirectoryName(path)!, "lone.json");
                    await File.WriteAllTextAsync(lone, "{}", ct).ConfigureAwait(false);
                    r = await RunAsync(ct, "trace", lone).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("no trace next to it", StringComparison.Ordinal), r.Stderr);
                    r = await RunAsync(ct, "trace", "--help").ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 0 && (r.Stdout + r.Stderr).Contains("--slowest", StringComparison.Ordinal), "Help");
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<string, CancellationToken, Task> test)
        {
            return new TestCaseDescriptor(_Suite, id, name, async ct =>
            {
                string path = Path.Combine(CliHarness.TempDir(), "run.trace.jsonl.gz");
                await TelemetryScript.RunAsync(null, new JsonLinesTelemetrySink(path)).ConfigureAwait(false);
                await test(path, ct).ConfigureAwait(false);
            });
        }

        private static string TraceTablesCsv(string message)
        {
            return Waffle.Cli.Console.TraceTables.Csv(new EventTelemetry { Message = message }, new List<string> { "message" });
        }

        private static Task<CliRunResult> RunAsync(CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, null, token);
        }

        private static async Task<int> CountAsync(string path, CancellationToken token, params string[] options)
        {
            CliRunResult r = await RunAsync(token, new string[] { "trace", "list", path, "--format", "jsonl" }.Concat(options).ToArray()).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            return Parse(r.Stdout).Count;
        }

        private static List<TelemetryRecord> Parse(string lines)
        {
            return lines.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => TelemetryJson.Deserialize(System.Text.Encoding.UTF8.GetBytes(l))!).ToList();
        }
    }
}
