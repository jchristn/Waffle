namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;
    using Test.Shared.Performance;
    using Touchstone.Core;
    using Waffle.Performance;

    /// <summary>
    /// waffle perf: options, output formats and exit codes, against a loopback server.
    /// </summary>
    public static class CliPerfTests
    {
        private const string _Suite = "Cli-Perf";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Perf", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Text", "Text output shows the measurements and goes to stdout, progress to stderr", TextAsync),
                new TestCaseDescriptor(_Suite, "Json", "JSON output and the output file can be read back, and quiet is quiet", JsonAsync),
                new TestCaseDescriptor(_Suite, "DryRun", "A dry run prints the plan and sends nothing", DryRunAsync),
                new TestCaseDescriptor(_Suite, "Options", "Options reach the requests, and replace the run profile", OptionsAsync),
                new TestCaseDescriptor(_Suite, "UsageErrors", "Invalid options exit 2 and send nothing", UsageErrorsAsync),
                new TestCaseDescriptor(_Suite, "Incomplete", "Reaching a limit exits 3 and still writes the result", IncompleteAsync),
                new TestCaseDescriptor(_Suite, "Canceled", "Canceling exits 130 and still writes the result", CanceledAsync),
                new TestCaseDescriptor(_Suite, "Secrets", "The key and a redacted host are in no output", SecretsAsync),
                new TestCaseDescriptor(_Suite, "Help", "Help lists every option on a readable line", HelpAsync)
            });
        }

        private static PacedModelServer Server()
        {
            return new PacedModelServer(r => r.Method == "GET" || r.Path == "/api/show" ? PacedReply.Json(404, "{}") : PacedReply.Stream("openai", 0, 20, 20, 3, 0));
        }

        private static Task<CliRunResult> RunAsync(PacedModelServer server, string arguments, Action<Waffle.Cli.CliEnvironment>? configure, CancellationToken token)
        {
            List<string> args = new List<string> { "perf", "--model", "m", "--endpoint", server.BaseUrl + "/v1" };
            args.AddRange(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return CliHarness.RunAsync(args.ToArray(), configure, token);
        }

        private static async Task TextAsync(CancellationToken token)
        {
            using (PacedModelServer server = Server())
            {
                CliRunResult r = await RunAsync(server, "--probes context-window,latency --repetitions 2 --input-tokens 1000", null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                foreach (string text in new string[] { "latency/1000", "First output", "Context window", "suggested: request 60 s", "needs 20 samples" })
                    CliHarness.Assert(r.Stdout.Contains(text, StringComparison.OrdinalIgnoreCase), "Missing '" + text + "' in: " + r.Stdout);
                string[] progress = r.Stderr.Trim().Split('\n').Select(l => l.Trim()).ToArray();
                CliHarness.Assert(progress.Length == 4 && progress[0] == "[0/3] latency/1000" && progress[1].StartsWith("[1/3] latency/1000 warm-up: ", StringComparison.Ordinal) && progress[3].StartsWith("[3/3] latency/1000: ", StringComparison.Ordinal) && progress[3].EndsWith(" s", StringComparison.Ordinal), "A line before the first request and one for each iteration expected: " + r.Stderr);
                CliHarness.Assert(server.Requests.Count(q => q.Path == "/v1/chat/completions") == 3, "One warm-up and two measured requests.");
            }
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            try
            {
                string file = Path.Combine(dir, "perf.json");
                using (PacedModelServer server = Server())
                {
                    CliRunResult r = await RunAsync(server, "--probes latency --repetitions 2 --input-tokens 1000 --quiet --format json --output " + file, null, token).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stderr == "", "Quiet wrote: " + r.Stderr);
                    PerformanceResult result = PerformanceJson.Deserialize(r.Stdout);
                    CliHarness.Assert(result.Complete && result.Workloads.Single().Succeeded == 2 && result.Workloads[0].FirstOutput.Minimum >= 15, "Unexpected result.");
                    CliHarness.Assert(File.ReadAllText(file).Trim() == r.Stdout.Trim(), "The file differs from stdout.");
                    r = await RunAsync(server, "--probes latency --repetitions 1 --quiet --output -", null, token).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    PerformanceJson.Deserialize(r.Stdout);
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static async Task DryRunAsync(CancellationToken token)
        {
            using (PacedModelServer server = Server())
            {
                CliRunResult r = await RunAsync(server, "--dry-run --price-input 1 --price-output 10", null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(r.Stdout.Contains("66", StringComparison.Ordinal) && r.Stdout.Contains("concurrency/4", StringComparison.Ordinal), "Plan: " + r.Stdout);
                CliHarness.Assert(server.Requests.Count == 0, "A dry run sent requests.");
            }
        }

        private static async Task OptionsAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            try
            {
                string profile = Path.Combine(dir, "run.json");
                File.WriteAllText(profile, "{\"schemaVersion\":\"1.0\",\"name\":\"p\",\"steps\":{\"performance\":{\"repetitions\":4,\"warmupIterations\":0,\"temperature\":0.5,\"outputTokens\":77}}}");
                using (PacedModelServer server = Server())
                {
                    CliRunResult r = await RunAsync(server, "--probes latency --repetitions 2 --input-tokens 700 --seed 9 --format json --run-profile " + profile, null, token).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(server.Requests.Count == 2, "The option must replace the 4 repetitions of the profile, got " + server.Requests.Count);
                    CliHarness.Assert(server.Requests.All(q => q.Body.Contains("0.5", StringComparison.Ordinal) && q.Body.Contains("77", StringComparison.Ordinal) && q.AsksToStream()), "Body: " + server.Requests[0].Body);
                    CliHarness.Assert(PerformanceJson.Deserialize(r.Stdout).Seed == 9, "Seed.");
                    await RunAsync(server, "--probes latency --repetitions 2 --input-tokens 700 --seed 9 --streaming off --run-profile " + profile, null, token).ConfigureAwait(false);
                    CliHarness.Assert(!server.Requests[2].AsksToStream(), "--streaming off was ignored.");
                }
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static async Task UsageErrorsAsync(CancellationToken token)
        {
            using (PacedModelServer server = Server())
            {
                foreach (string bad in new string[]
                {
                    "--probes speed", "--probes ,", "--repetitions 0", "--repetitions x", "--warmup -1", "--input-tokens 0", "--input-tokens 4000,", "--input-tokens 4e3", "--concurrency-levels 0", "--concurrency-levels 5000",
                    "--streaming maybe", "--temperature 9", "--max-cost-usd 1", "--max-requests 0", "--access harness", "--format xml", "--seed -1", "--unknown", "extra", "--output --quiet"
                })
                {
                    CliRunResult r = await RunAsync(server, bad, null, token).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 2 && r.Stderr.Length > 0 && r.Stdout.Length == 0, "'" + bad + "' gave " + r.ExitCode + ": " + r.Stderr);
                }
                CliRunResult none = await CliHarness.RunAsync(new string[] { "perf" }, null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(none, 2);
                CliHarness.Assert(server.Requests.Count == 0, "An invalid command sent requests.");
            }
        }

        private static async Task IncompleteAsync(CancellationToken token)
        {
            using (PacedModelServer server = Server())
            {
                CliRunResult r = await RunAsync(server, "--probes latency --input-tokens 1000 --max-requests 3 --format json", null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 3);
                PerformanceResult result = PerformanceJson.Deserialize(r.Stdout);
                CliHarness.Assert(!result.Complete && result.Samples.Count == 3 && server.Requests.Count == 3, "Partial result.");
                r = await RunAsync(server, "--probes latency --input-tokens 1000 --max-requests 3", null, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 3);
                CliHarness.Assert(r.Stdout.Contains("limits.maxRequests", StringComparison.Ordinal), "The text must name the limit: " + r.Stdout);
            }
        }

        private static async Task CanceledAsync(CancellationToken token)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (PacedModelServer server = new PacedModelServer(r =>
            {
                PacedReply reply = PacedReply.Stream("openai", 0, 10, 10, 3, 0);
                if (r.Index != 2) return reply;
                reply.Chunks.Insert(1, ScriptedChunk.Text(": wait\n\n", -1));
                cts.CancelAfter(50);
                return reply;
            }))
            {
                CliRunResult r = await RunAsync(server, "--probes latency --input-tokens 1000 --format json", null, cts.Token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 130);
                PerformanceResult result = PerformanceJson.Deserialize(r.Stdout);
                CliHarness.Assert(!result.Complete && result.IncompleteReasons.Contains("canceled") && result.Samples.Count == 2, "Partial result.");
            }
        }

        private static async Task SecretsAsync(CancellationToken token)
        {
            const string secret = "canary-key-987654";
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Json(401, "{\"error\":{\"message\":\"key " + secret + " is not valid at 127.0.0.1\"}}")))
            {
                foreach (string format in new string[] { "text", "json" })
                {
                    CliRunResult r = await RunAsync(server, "--probes context-window,latency --redact-endpoint --api-key-env PERF_KEY --format " + format, env => env.GetEnvironmentVariable = n => n == "PERF_KEY" ? secret : null, token).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 3);
                    CliHarness.Assert(server.Requests.All(q => q.Headers.Contains(secret, StringComparison.Ordinal)), "The key was not sent.");
                    CliHarness.Assert(!(r.Stdout + r.Stderr).Contains(secret, StringComparison.Ordinal), "The key leaked: " + r.Stdout + r.Stderr);
                    CliHarness.Assert(!(r.Stdout + r.Stderr).Contains("127.0.0.1", StringComparison.Ordinal), "The host leaked: " + r.Stdout + r.Stderr);
                }
            }
        }

        private static async Task HelpAsync(CancellationToken token)
        {
            CliRunResult r = await CliHarness.RunAsync(new string[] { "perf", "--help" }, null, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            foreach (string option in new string[] { "--probes", "--run-profile", "--concurrency-levels", "--first-output-timeout <s> ", "--max-cost-usd", "--dry-run", "--redact-endpoint" })
                CliHarness.Assert(r.Stdout.Contains(option, StringComparison.Ordinal), "Help lacks '" + option + "'.");
            CliRunResult all = await CliHarness.RunAsync(new string[] { "--help" }, null, token).ConfigureAwait(false);
            CliHarness.Assert(all.Stdout.Contains("perf", StringComparison.Ordinal), "The command list lacks perf.");
        }
    }
}
