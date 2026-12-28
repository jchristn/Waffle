namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Benchmarks;

    /// <summary>
    /// waffle benchmark: actions, options, files and exit codes. Runs use a GPQA file with own questions, since the other data is pinned.
    /// </summary>
    public static class CliBenchmarkTests
    {
        private const string _Suite = "Cli-Benchmark";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Benchmark", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "List", "The list names source, license and citation of each benchmark", ListAsync),
                new TestCaseDescriptor(_Suite, "Run", "A run writes its result, removes its journal and never shows a question", RunAsync),
                new TestCaseDescriptor(_Suite, "Incomplete", "Failed items exit 3 and keep the journal, and the same command continues", IncompleteAsync),
                new TestCaseDescriptor(_Suite, "Compare", "Compare shows the published scores with their sources and notes", CompareAsync),
                new TestCaseDescriptor(_Suite, "Correlate", "Correlate reads reports and results and keeps the parts apart", CorrelateAsync),
                new TestCaseDescriptor(_Suite, "Missing", "Data that is not downloaded is named with the command that gets it", MissingAsync),
                new TestCaseDescriptor(_Suite, "UsageErrors", "Invalid arguments exit 2 and send nothing", UsageErrorsAsync)
            });
        }

        private static async Task<string> DataAsync(string dir, int rows, CancellationToken token)
        {
            string file = Path.Combine(dir, "own.csv");
            StringBuilder sb = new StringBuilder("Question,Correct Answer,Incorrect Answer 1,Incorrect Answer 2,Incorrect Answer 3,Record ID\n");
            for (int i = 0; i < rows; i++) sb.Append("Secret knot ").Append(i).Append("?,yes,no,maybe,never,own").Append(i).Append('\n');
            await File.WriteAllTextAsync(file, sb.ToString(), token).ConfigureAwait(false);
            return file;
        }

        private static string[] Args(StubModelServer server, string data, params string[] more)
        {
            return new string[] { "benchmark", "run", "gpqa-diamond", "--model", "gpt-oss:20b", "--endpoint", server.OpenAiEndpoint.ToString(), "--dataset-file", data }.Concat(more).ToArray();
        }

        // Finds the correct option in the prompt.
        private static StubReply Right(StubRequest request)
        {
            string line = request.LastUserText.Split('\n').First(l => l.EndsWith(") yes", StringComparison.Ordinal));
            return StubReply.Text("The knot holds.\nAnswer: " + line.Substring(0, 1));
        }

        private static async Task ListAsync(CancellationToken token)
        {
            CliRunResult r = await CliHarness.RunAsync(new string[] { "benchmark", "list" }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            foreach (BenchmarkDefinition b in BenchmarkCatalog.All()) CliHarness.Assert(r.Stdout.Contains(b.Id, StringComparison.Ordinal) && r.Stdout.Contains(b.License, StringComparison.Ordinal) && r.Stdout.Contains(b.Citation, StringComparison.Ordinal), b.Id + " in " + r.Stdout);
        }

        private static async Task RunAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string output = Path.Combine(dir, "result.json");
            using (StubModelServer server = new StubModelServer(Right))
            {
                CliRunResult r = await CliHarness.RunAsync(Args(server, await DataAsync(dir, 12, token).ConfigureAwait(false), "--output", output, "--redact-endpoint", "--max-tokens", "55", "--reasoning-effort", "low"), null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(r.Stdout.Contains("100.0%", StringComparison.Ordinal) && r.Stdout.Contains("(12 of 12)", StringComparison.Ordinal), r.Stdout);
                CliHarness.Assert(r.Stderr.Contains("[12/12] correct 12", StringComparison.Ordinal), r.Stderr);
                string json = await File.ReadAllTextAsync(output, token).ConfigureAwait(false);
                CliHarness.Assert(!(json + r.Stdout + r.Stderr).Contains("knot", StringComparison.OrdinalIgnoreCase), "A question or a reply is shown.");
                CliHarness.Assert(!json.Contains("127.0.0.1", StringComparison.Ordinal), "The address is hidden.");
                CliHarness.Assert(!File.Exists(output + ".journal"), "The journal of a complete run is removed.");
                BenchmarkResult result = BenchmarkJson.Deserialize(json);
                CliHarness.Assert(result.Settings.Sampling.MaxTokens == 55 && result.Settings.Sampling.Temperature == 0 && result.Settings.Sampling.ReasoningEffort == "low", "Settings");
                CliHarness.Assert(server.Requests.Where(q => q.Messages.Count > 0).All(q => q.RawBody.Contains("\"temperature\":0", StringComparison.Ordinal) && q.System == null && q.Messages.Count == 1), "One message without a system prompt.");
            }
        }

        private static async Task IncompleteAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string output = Path.Combine(dir, "result.json");
            string data = await DataAsync(dir, 12, token).ConfigureAwait(false);
            bool broken = true;
            using (StubModelServer server = new StubModelServer(q => broken && q.LastUserText.Contains("knot 5?", StringComparison.Ordinal) ? new StubReply { StatusCode = 400, RawBody = "{}" } : Right(q)))
            {
                CliRunResult r = await CliHarness.RunAsync(Args(server, data, "--output", output, "--quiet"), null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 3);
                CliHarness.Assert(r.Stdout.Contains("INCOMPLETE", StringComparison.Ordinal) && r.Stderr.Trim().Length == 0 && File.Exists(output + ".journal"), r.Stdout + r.Stderr);
                broken = false;
                int before = server.Requests.Count(q => q.Messages.Count > 0);
                r = await CliHarness.RunAsync(Args(server, data, "--output", output, "--format", "json"), null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(server.Requests.Count(q => q.Messages.Count > 0) == before + 1, "Only the failed item is asked again: " + (server.Requests.Count(q => q.Messages.Count > 0) - before));
                CliHarness.Assert(JsonNode.Parse(r.Stdout)!["answered"]!.GetValue<int>() == 12, r.Stdout);
            }
        }

        private static async Task CorrelateAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            List<string> files = new List<string>();
            foreach (string model in new string[] { "ada", "ben" })
            {
                BenchmarkResult result = new BenchmarkResult { Benchmark = "cruxeval", Model = model, Complete = true, Items = Enumerable.Range(0, 50).Select(i => new BenchmarkItemResult { Id = i.ToString(System.Globalization.CultureInfo.InvariantCulture), Correct = model == "ada" || i < 10 }).ToList() };
                files.Add(Path.Combine(dir, model + "-public.json"));
                await File.WriteAllTextAsync(files[^1], BenchmarkJson.Serialize(result), token).ConfigureAwait(false);
            }
            using (StubModelServer server = new StubModelServer(q => StubReply.Text("no")))
                foreach (string model in new string[] { "ada", "ben" })
                {
                    files.Add(Path.Combine(dir, model + ".json"));
                    await CliHarness.RunAsync(new string[] { "run", "--dimensions", "code", "--seed", "5", "--tools", "off", "--depth", "standard", "--model", model, "--provider", "openai", "--endpoint", server.OpenAiEndpoint.ToString(), "--output", files[^1], "--quiet", "--max-tokens", "32768" }, null, token).ConfigureAwait(false);
                }
            CliRunResult r = await CliHarness.RunAsync(new string[] { "benchmark", "correlate" }.Concat(files).Concat(new string[] { "--development", "ada", "--development", "ben=code" }).ToArray(), null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(r.Stdout.Contains("2 development", StringComparison.Ordinal) && r.Stdout.Contains("| ada | 0.0 | 100.0 |", StringComparison.Ordinal) && !r.Stdout.Contains("confirmation |", StringComparison.Ordinal), r.Stdout);
            r = await CliHarness.RunAsync(new string[] { "benchmark", "correlate", files[0], files[2], "--format", "json" }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 2);
        }

        private static async Task CompareAsync(CancellationToken token)
        {
            string file = Path.Combine(CliHarness.TempDir(), "r.json");
            BenchmarkResult result = new BenchmarkResult
            {
                Benchmark = "ifeval",
                Model = "phi4:14b",
                Complete = true,
                Planned = 541,
                Answered = 541,
                Truncated = 20,
                Metrics = new List<BenchmarkMetric> { new BenchmarkMetric { Name = "promptStrict", Accuracy = 0.68, Low = 0.64, High = 0.72, Total = 541, Correct = 368 } }
            };
            await File.WriteAllTextAsync(file, BenchmarkJson.Serialize(result), token).ConfigureAwait(false);
            CliRunResult r = await CliHarness.RunAsync(new string[] { "benchmark", "compare", file }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            foreach (string part in new string[] { "published 63.0%", "https://arxiv.org/abs/2412.08905", "20 replies were cut off", "does not say which metric", "official", "independent", "AGREES" }) CliHarness.Assert(r.Stdout.Contains(part, StringComparison.Ordinal), part + " in " + r.Stdout);
            r = await CliHarness.RunAsync(new string[] { "benchmark", "compare", file, "--published-as", "gemma3:4b", "--format", "json" }, null, token).ConfigureAwait(false);
            using (JsonDocument doc = JsonDocument.Parse(r.Stdout)) CliHarness.Assert(doc.RootElement[0].GetProperty("agreement").GetString() == "Deviates", r.Stdout);
            r = await CliHarness.RunAsync(new string[] { "benchmark", "compare", file, "--published-as", "nobody" }, null, token).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 0 && r.Stdout.Contains("No published score", StringComparison.Ordinal), r.Stdout);
        }

        private static async Task MissingAsync(CancellationToken token)
        {
            using (StubModelServer server = new StubModelServer(Right))
            {
                CliRunResult r = await CliHarness.RunAsync(new string[] { "benchmark", "run", "ifeval", "--model", "m", "--endpoint", server.OpenAiEndpoint.ToString(), "--data-dir", CliHarness.TempDir() }, null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 1);
                CliHarness.Assert(r.Stderr.Contains("waffle benchmark download ifeval", StringComparison.Ordinal) && server.Requests.Count == 0, r.Stderr);
            }
        }

        private static async Task UsageErrorsAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string data = await DataAsync(dir, 2, token).ConfigureAwait(false);
            using (StubModelServer server = new StubModelServer(Right))
            {
                List<string[]> cases = new List<string[]>
                {
                    new string[] { "benchmark" },
                    new string[] { "benchmark", "play" },
                    new string[] { "benchmark", "list", "ifeval" },
                    new string[] { "benchmark", "download" },
                    new string[] { "benchmark", "download", "nothing" },
                    new string[] { "benchmark", "run" },
                    new string[] { "benchmark", "run", "gpqa-diamond", "--dataset-file", data },
                    new string[] { "benchmark", "run", "gpqa-diamond", "--model", "m", "--endpoint", server.OpenAiEndpoint.ToString() },
                    new string[] { "benchmark", "score", Path.Combine(dir, "none.json") },
                    new string[] { "benchmark", "compare" },
                    Args(server, data, "--sample", "1", "--all-items"),
                    Args(server, data, "--temperature", "1", "--provider-sampling"),
                    Args(server, data, "--shots", "3"),
                    Args(server, data, "--sample", "0"),
                    Args(server, data, "--access", "harness")
                };
                foreach (string[] args in cases)
                {
                    CliRunResult r = await CliHarness.RunAsync(args, null, token).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 2 && r.Stderr.Trim().Length > 0, String.Join(' ', args) + ": " + r.ExitCode + " " + r.Stderr);
                }
                CliHarness.Assert(server.Requests.Count == 0, "Nothing is sent.");
            }
        }
    }
}
