namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle.Cli.Commands;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The trace files that waffle run, resume, perf and pack run write.
    /// </summary>
    public static class CliTelemetryTests
    {
        private const string _Suite = "Cli-Telemetry";
        private const string _Profile = "{\"name\":\"small\",\"selection\":[\"output.json\"],\"defaults\":{\"trials\":2},\"steps\":{\"behavior\":{\"variants\":2}}}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.Telemetry", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Run", "run writes a valid trace at every level and the same report", RunAsync),
                new TestCaseDescriptor(_Suite, "Profile", "The run profile sets the level and the option replaces it", ProfileAsync),
                new TestCaseDescriptor(_Suite, "Content", "Content is kept or left out as asked", ContentAsync),
                new TestCaseDescriptor(_Suite, "Resume", "resume adds to the trace of the run it continues, at another level if asked", ResumeAsync),
                new TestCaseDescriptor(_Suite, "Replace", "A new run replaces the trace of an old one", ReplaceAsync),
                new TestCaseDescriptor(_Suite, "Perf", "perf writes a valid trace", PerfAsync),
                new TestCaseDescriptor(_Suite, "Pack", "pack run writes a valid trace", PackAsync),
                new TestCaseDescriptor(_Suite, "Secrets", "Keys and headers given on the command line are in no trace", SecretsAsync),
                new TestCaseDescriptor(_Suite, "DryRun", "A dry run writes no trace", DryRunAsync),
                new TestCaseDescriptor(_Suite, "Errors", "Options that cannot work are refused before anything is sent", ErrorsAsync)
            });
        }

        private static async Task<CliRunResult> InAsync(string dir, ISubject? subject, CancellationToken token, params string[] args)
        {
            return await CliHarness.RunAsync(args, env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                if (subject != null) env.SubjectFactoryOverride = _ => new SubjectBuildResult { Subject = subject };
            }, token).ConfigureAwait(false);
        }

        private static async Task<string> FolderAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            await File.WriteAllTextAsync(Path.Combine(dir, "small.json"), _Profile, token).ConfigureAwait(false);
            return dir;
        }

        // What 'waffle trace check' accepts, as records.
        private static async Task<List<TelemetryRecord>> CheckedAsync(string dir, string name, CancellationToken token)
        {
            CliRunResult r = await InAsync(dir, null, token, "trace", "check", name).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 0, name + " is refused: " + r.Stdout + r.Stderr);
            List<TelemetryRecord> records = await TelemetryAssert.ReadAsync(Path.Combine(dir, name), true, token).ConfigureAwait(false);
            CliHarness.Assert(records.Count > 0 && TelemetryAssert.Final<RunTelemetry>(records).All(x => x.Executor == "cli" && x.TelemetryComplete == true), "run record of " + name);
            return records;
        }

        private static async Task RunAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            string[] run = new[] { "run", "--model", "m", "--run-profile", "small.json", "--seed", "4" };
            EvaluationReport plain = JsonReportWriter.Deserialize((await InAsync(dir, new EchoSubject("m"), token, run).ConfigureAwait(false)).Stdout);
            foreach (string level in new[] { "summary", "standard", "full" })
            {
                // The name does not have to say that the file is compressed.
                string name = Path.Combine("traces", level == "full" ? "full.trace" : level + JsonLinesTelemetrySink.Extension);
                CliRunResult r = await InAsync(dir, new EchoSubject("m"), token, run.Concat(new[] { "--trace", name, "--telemetry-level", level }).ToArray()).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(r.Stderr.Contains("Wrote " + Path.Combine(dir, name), StringComparison.Ordinal), "not announced: " + r.Stderr);
                EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
                CliHarness.Assert(report.ConfigurationHash == plain.ConfigurationHash && report.Overall.Score == plain.Overall.Score && report.Cases.Select(c => c.CaseId + c.Score).SequenceEqual(plain.Cases.Select(c => c.CaseId + c.Score)), "another result at " + level);
                List<TelemetryRecord> records = await CheckedAsync(dir, name, token).ConfigureAwait(false);
                RunTelemetry record = TelemetryAssert.Final<RunTelemetry>(records).Single();
                CliHarness.Assert(record.TelemetryLevel == level && record.RunId == report.RunId && record.CommandLine!.Contains("--trace", StringComparison.Ordinal), "run at " + level);
                CliHarness.Assert(TelemetryAssert.Final<TrialTelemetry>(records).Count == report.Cases.Sum(c => c.Trials.Count(t => t.Status != TrialStatusEnum.NotApplicable)), "trials at " + level);
                CliHarness.Assert(records.Any(x => x is AttemptTelemetry) == (level != "summary"), "attempts at " + level);
            }
            CliRunResult quiet = await InAsync(dir, new EchoSubject("m"), token, run.Concat(new[] { "--trace", "q.gz", "--quiet" }).ToArray()).ConfigureAwait(false);
            CliHarness.Assert(quiet.ExitCode == 0 && quiet.Stderr == "", "quiet wrote " + quiet.Stderr);
        }

        private static async Task ProfileAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            await File.WriteAllTextAsync(Path.Combine(dir, "p.json"), _Profile.Replace("\"trials\":2", "\"trials\":1,\"telemetryLevel\":\"summary\"", StringComparison.Ordinal), token).ConfigureAwait(false);
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "p.json", "--trace", "a.gz").ConfigureAwait(false), 0);
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "p.json", "--trace", "b.gz", "--telemetry-level", "standard").ConfigureAwait(false), 0);
            CliHarness.Assert(TelemetryAssert.Final<RunTelemetry>(await CheckedAsync(dir, "a.gz", token).ConfigureAwait(false)).Single().TelemetryLevel == "summary", "the profile");
            CliHarness.Assert(TelemetryAssert.Final<RunTelemetry>(await CheckedAsync(dir, "b.gz", token).ConfigureAwait(false)).Single().TelemetryLevel == "standard", "the option");
        }

        private static async Task ContentAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            foreach (string mode in new[] { "on", "off" })
            {
                CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "small.json", "--trace", mode + ".gz", "--telemetry-level", "full", "--capture-content", mode).ConfigureAwait(false), 0);
                List<TurnTelemetry> turns = TelemetryAssert.Final<TurnTelemetry>(await CheckedAsync(dir, mode + ".gz", token).ConfigureAwait(false));
                CliHarness.Assert(turns.Count > 0 && turns.All(t => (t.UserText != null) == (mode == "on")), "content " + mode);
            }
        }

        private static async Task ResumeAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            string elsewhere = CliHarness.TempDir();
            EvaluationReport whole = JsonReportWriter.Deserialize((await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "small.json", "--seed", "4").ConfigureAwait(false)).Stdout);
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EchoSubject s = new EchoSubject("m") { CancelSource = cts, CancelAfter = 3 };
                CliHarness.ExpectExit(await InAsync(dir, s, cts.Token, "run", "--model", "m", "--run-profile", "small.json", "--seed", "4", "--journal", "j.jsonl", "--trace", "t.gz", "--telemetry-level", "full").ConfigureAwait(false), 130);
            }
            int before = (await CheckedAsync(dir, "t.gz", token).ConfigureAwait(false)).Count;
            // The trace is found again from another folder.
            CliRunResult r = await CliHarness.RunAsync(new[] { "resume", Path.Combine(dir, "j.jsonl"), "--telemetry-level", "standard" }, env =>
            {
                env.CurrentDirectory = elsewhere;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = _ => new SubjectBuildResult { Subject = new EchoSubject("m") };
            }, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Overall.Score == whole.Overall.Score && report.ConfigurationHash == whole.ConfigurationHash, "the same result");
            List<TelemetryRecord> records = await CheckedAsync(dir, "t.gz", token).ConfigureAwait(false);
            CliHarness.Assert(records.Count > before && records.All(x => x.RunId == report.RunId), "both parts are in the file: " + before + " and " + records.Count);
            CliHarness.Assert(TelemetryAssert.Final<EventTelemetry>(records).Count(e => e.EventType == TelemetryEventEnum.Resumed) == 1, "resumed once");
            List<string> finished = TelemetryAssert.Final<TrialTelemetry>(records).Where(t => t.Status != TelemetryStatusEnum.Canceled).Select(t => t.CaseId + "#" + t.Trial).ToList();
            CliHarness.Assert(finished.Count == finished.Distinct().Count() && finished.Count == whole.Cases.Sum(c => c.Trials.Count(t => t.Status != TrialStatusEnum.NotApplicable)), "every trial once: " + finished.Count);
        }

        private static async Task ReplaceAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            for (int i = 0; i < 2; i++) CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "small.json", "--trace", "t.gz").ConfigureAwait(false), 0);
            CliHarness.Assert((await CheckedAsync(dir, "t.gz", token).ConfigureAwait(false)).Select(r => r.RunId).Distinct().Count() == 1, "records of two runs");
        }

        private static async Task PerfAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            using (PacedModelServer server = new PacedModelServer(r => r.Method == "GET" || r.Path == "/api/show" ? PacedReply.Json(404, "{}") : PacedReply.Stream("openai", 0, 5, 5, 3, 0)))
            {
                foreach (string level in new[] { "summary", "standard", "full" })
                {
                    CliRunResult r = await InAsync(dir, null, token, "perf", "--model", "m", "--endpoint", server.BaseUrl + "/v1", "--api-key", "canary-perf-key", "--probes", "latency", "--repetitions", "2", "--input-tokens", "500", "--trace", level + ".gz", "--telemetry-level", level).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(r.Stderr.Contains("Wrote " + Path.Combine(dir, level + ".gz"), StringComparison.Ordinal), "not announced: " + r.Stderr);
                    List<TelemetryRecord> records = await CheckedAsync(dir, level + ".gz", token).ConfigureAwait(false);
                    CliHarness.Assert(TelemetryAssert.Final<PerformanceSampleTelemetry>(records).Count(s => s.Status == TelemetryStatusEnum.Ok) >= 2, "samples at " + level);
                    CliHarness.Assert(!RecordedRuns.Text(records).Contains("canary-perf-key", StringComparison.Ordinal), "the key is in the trace");
                }
            }
        }

        private static async Task PackAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string packs = Path.Combine(dir, "packs", "small");
            Directory.CreateDirectory(packs);
            PackBuilder pack = RecordedRuns.PackFiles();
            foreach (KeyValuePair<string, byte[]> f in pack.Files)
            {
                string path = Path.Combine(packs, f.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllBytesAsync(path, f.Value, token).ConfigureAwait(false);
            }
            await File.WriteAllTextAsync(Path.Combine(packs, TaskPack.ManifestFileName), pack.Manifest(), token).ConfigureAwait(false);
            foreach (string level in new[] { "summary", "standard", "full" })
            {
                using (FakeAgent agent = RecordedRuns.Agent())
                {
                    CliRunResult r = await InAsync(dir, agent, token, "pack", "run", "small", "--allow-commands", "--access", "harness", "--harness", "claude-code", "--model", "m", "--yes", "--trials", "1", "--trace", level + ".gz", "--telemetry-level", level).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    List<TelemetryRecord> records = await CheckedAsync(dir, level + ".gz", token).ConfigureAwait(false);
                    CliHarness.Assert(TelemetryAssert.Final<TrialTelemetry>(records).Count > 0 && TelemetryAssert.Final<PhaseTelemetry>(records).Any(p => p.Phase == TelemetryPhaseEnum.Packs), "trials at " + level);
                }
            }
        }

        private static async Task SecretsAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Json(200, "{\"model\":\"m\",\"choices\":[{\"message\":{\"content\":\"you sent canary-cli-key and canary-cli-header\"}}],\"usage\":{\"prompt_tokens\":1,\"completion_tokens\":1}}")))
            {
                CliRunResult r = await InAsync(dir, null, token, "run", "--model", "m", "--endpoint", server.BaseUrl + "/v1", "--api-key", "canary-cli-key", "--header", "X-Team: canary-cli-header", "--run-profile", "small.json", "--tag", "note=canary-cli-key",
                    "--trace", "t.gz", "--telemetry-level", "full", "--redact-endpoint").ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                string text = RecordedRuns.Text(await CheckedAsync(dir, "t.gz", token).ConfigureAwait(false));
                CliHarness.Assert(text.Contains("you sent *** and ***", StringComparison.Ordinal), "the replies are not in the trace");
                foreach (string secret in new[] { "canary-cli-key", "canary-cli-header", new Uri(server.BaseUrl).Authority }) CliHarness.Assert(!text.Contains(secret, StringComparison.Ordinal), secret + " is in the trace");
            }
        }

        private static async Task DryRunAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "run", "--model", "m", "--run-profile", "small.json", "--trace", "x/t.gz", "--dry-run").ConfigureAwait(false), 0);
            CliHarness.ExpectExit(await InAsync(dir, new EchoSubject("m"), token, "perf", "--model", "m", "--trace", "x/t.gz", "--dry-run").ConfigureAwait(false), 0);
            CliHarness.Assert(!Directory.Exists(Path.Combine(dir, "x")), "something was created");
        }

        private static async Task ErrorsAsync(CancellationToken token)
        {
            string dir = await FolderAsync(token).ConfigureAwait(false);
            Directory.CreateDirectory(Path.Combine(dir, "folder"));
            string[][] bad = new[]
            {
                new[] { "--telemetry-level", "full" }, new[] { "--capture-content", "on" }, new[] { "--trace", "-" }, new[] { "--trace=" }, new[] { "--trace", "t.gz", "--telemetry-level", "loud" },
                new[] { "--trace", "t.gz", "--capture-content", "maybe" }, new[] { "--trace", "same.json", "--output", "./same.json" }
            };
            foreach (string[] options in bad)
            {
                EchoSubject s = new EchoSubject("m");
                CliRunResult r = await InAsync(dir, s, token, new[] { "run", "--model", "m", "--run-profile", "small.json" }.Concat(options).ToArray()).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2 && s.Calls == 0, String.Join(" ", options) + " gave " + r.ExitCode + ": " + r.Stderr);
                r = await InAsync(dir, s, token, new[] { "perf", "--model", "m" }.Concat(options).ToArray()).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 2 && s.Calls == 0, "perf " + String.Join(" ", options) + " gave " + r.ExitCode + ": " + r.Stderr);
            }
            foreach (string path in new[] { "folder", Path.Combine("small.json", "t.gz") })
            {
                EchoSubject s = new EchoSubject("m");
                CliRunResult r = await InAsync(dir, s, token, "run", "--model", "m", "--run-profile", "small.json", "--trace", path).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode != 0 && s.Calls == 0 && r.Stderr.Contains("trace file", StringComparison.Ordinal), path + " gave " + r.ExitCode + ": " + r.Stderr);
            }
        }
    }
}
