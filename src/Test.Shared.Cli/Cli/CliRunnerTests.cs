namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Runner;
    using Test.Shared.Stub;
    using Test.Shared.Subjects;
    using Touchstone.Core;
    using Waffle.Cli;
    using Waffle.Reporting;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// waffle runner: every action, and the real process killed and stopped during a run. No service is installed.
    /// </summary>
    public static class CliRunnerTests
    {
        private const string _Suite = "CliRunner";
        private const string _Token = "one-time-token-12345";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? noKill = OperatingSystem.IsWindows() ? "SIGTERM does not exist on Windows" : null;
            return new TestSuiteDescriptor(_Suite, "waffle runner", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Usage", "Unknown actions and options that do not apply are refused", UsageAsync),
                new TestCaseDescriptor(_Suite, "Enroll", "Enroll stores the credential, prints no secret and is not repeated by accident", EnrollAsync),
                new TestCaseDescriptor(_Suite, "EnrollInsecure", "Enroll refuses http to another computer unless allowed", EnrollInsecureAsync),
                new TestCaseDescriptor(_Suite, "AllowDeny", "Allow and deny edit the policy of every kind", AllowDenyAsync),
                new TestCaseDescriptor(_Suite, "AllowPack", "Allowing a pack shows its commands plainly, and an invalid pack is refused", AllowPackAsync),
                new TestCaseDescriptor(_Suite, "AllowErrors", "Mistakes in allow and deny change nothing", AllowErrorsAsync),
                new TestCaseDescriptor(_Suite, "Status", "Status as text and JSON, enrolled or not", StatusAsync),
                new TestCaseDescriptor(_Suite, "DryRun", "A dry run shows the service file, writes nothing and copies no keys", DryRunAsync),
                new TestCaseDescriptor(_Suite, "Killed", "The real process is killed during a run, starts again and finishes it", KilledAsync),
                new TestCaseDescriptor(_Suite, "KilledResumes", "A real process that is killed twice continues with the same score and hash, repeats no finished trial and delivers each record once", KilledResumesAsync),
                new TestCaseDescriptor(_Suite, "Terminated", "SIGTERM stops the real process cleanly and keeps the run", TerminatedAsync, null, noKill)
            });
        }

        private static async Task InFolderAsync(Func<string, Func<string[], Task<CliRunResult>>, Task> test, Dictionary<string, string>? variables = null)
        {
            string dir = CliHarness.TempDir();
            try
            {
                await test(dir, args => CliHarness.RunAsync(new string[] { "runner" }.Concat(args).ToArray(), env =>
                {
                    env.CurrentDirectory = dir;
                    env.ConfigDirectory = dir;
                    env.GetEnvironmentVariable = n => variables != null && variables.TryGetValue(n, out string? v) ? v : null;
                }, CancellationToken.None)).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static Task UsageAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                foreach (string line in new string[] { "", "fly", "status extra", "status --token x", "run --server x", "allow", "allow harness", "allow boat x", "allow endpoint a.b --host x", "enroll", "enroll --server https://a.b", "run --max-runs 0", "run --max-runs 65", "allow command x", "allow key K", "install-service --json", "deny key K --host x" })
                {
                    CliRunResult r = await run(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == ExitCodes.Usage && r.Stderr.Contains("Usage: waffle runner", StringComparison.Ordinal), "'" + line + "' gave " + r.ExitCode + ": " + r.Stderr);
                }
                CliHarness.ExpectExit(await run(new string[] { "--help" }).ConfigureAwait(false), 0);
                CliHarness.Assert(Directory.GetFileSystemEntries(dir).Length == 0, "nothing was written");
            });
        }

        private static async Task EnrollAsync(CancellationToken ct)
        {
            using (FakeRunnerServer server = new FakeRunnerServer())
            {
                List<string> bodies = new List<string>();
                server.Enroll = b =>
                {
                    bodies.Add(b);
                    return new KeyValuePair<int, string>(200, "{\"runnerId\":\"rnr_7\",\"credential\":\"" + FakeRunnerServer.Credential + "\"}");
                };
                await InFolderAsync(async (dir, run) =>
                {
                    CliRunResult r = await run(new string[] { "enroll", "--server", server.Url, "--token", _Token, "--name", "office", "--labels", "gpu, office,gpu" }).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    CliHarness.Assert(!(r.Stdout + r.Stderr).Contains("--name", StringComparison.Ordinal), "the server gave no other name: " + r.Stdout + r.Stderr);
                    CliHarness.Assert(r.Stdout.Contains("rnr_7", StringComparison.Ordinal) && !(r.Stdout + r.Stderr).Contains(FakeRunnerServer.Credential, StringComparison.Ordinal) && !(r.Stdout + r.Stderr).Contains(_Token, StringComparison.Ordinal), "output: " + r.Stdout + r.Stderr);
                    CliHarness.Assert(bodies[0].Contains("\"labels\":[\"gpu\",\"office\"]", StringComparison.Ordinal), bodies[0]);
                    CliHarness.Assert(new RunnerPolicyStore(Path.Combine(dir, "runner")).Load().Labels.Count == 2, "labels are kept");
                    if (!OperatingSystem.IsWindows()) CliHarness.Assert(File.GetUnixFileMode(Path.Combine(dir, "runner", "credential.json")) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "file mode");

                    r = await run(new string[] { "enroll", "--server", server.Url, "--token", _Token }).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("--replace", StringComparison.Ordinal) && bodies.Count == 1, "a second time uses no token: " + r.Stderr);
                    using (FileStream held = new FileStream(Path.Combine(dir, "runner", "runner.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    {
                        r = await run(new string[] { "enroll", "--server", server.Url, "--replace" }).ConfigureAwait(false);
                        CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("running", StringComparison.Ordinal) && bodies.Count == 1, "while the runner runs: " + r.Stderr);
                    }
                    CliHarness.ExpectExit(await run(new string[] { "enroll", "--server", server.Url, "--replace" }).ConfigureAwait(false), 0);

                    // The name that was given on the server wins, and the tool says so.
                    server.Enroll = b => new KeyValuePair<int, string>(200, "{\"runnerId\":\"rnr_8\",\"name\":\"given on the server\",\"credential\":\"" + FakeRunnerServer.Credential + "\"}");
                    foreach (string name in new string[] { "mine", "given on the server" })
                    {
                        r = await run(new string[] { "enroll", "--server", server.Url, "--replace", "--name", name }).ConfigureAwait(false);
                        CliHarness.ExpectExit(r, 0);
                        CliHarness.Assert(r.Stdout.Contains("given on the server", StringComparison.Ordinal) && (r.Stdout + r.Stderr).Contains("--name is not used", StringComparison.Ordinal) == (name == "mine"), name + ": " + r.Stdout + r.Stderr);
                    }
                    CliHarness.Assert(bodies[1].Contains(_Token, StringComparison.Ordinal), "the token came from WAFFLE_RUNNER_TOKEN");
                    server.Enroll = b => new KeyValuePair<int, string>(410, "{\"code\":\"tokenInvalid\",\"message\":\"expired\"}");
                    r = await run(new string[] { "enroll", "--server", server.Url, "--replace" }).ConfigureAwait(false);
                    CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("expired (tokenInvalid)", StringComparison.Ordinal), r.Stderr);
                    CliHarness.Assert(File.Exists(Path.Combine(dir, "runner", "credential.json")), "a failed attempt keeps the old credential");
                }, new Dictionary<string, string> { { "WAFFLE_RUNNER_TOKEN", _Token } }).ConfigureAwait(false);
            }
        }

        private static Task EnrollInsecureAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                CliRunResult r = await run(new string[] { "enroll", "--server", "http://waffle.invalid", "--token", _Token }).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("TLS", StringComparison.Ordinal), r.Stderr);
                r = await run(new string[] { "enroll", "--server", "http://waffle.invalid", "--token", _Token, "--allow-insecure" }).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("Could not reach", StringComparison.Ordinal), "allowed, but the name does not exist: " + r.Stderr);
            });
        }

        private static Task AllowDenyAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                RunnerPolicyStore store = new RunnerPolicyStore(Path.Combine(dir, "runner"));
                string hash = new Test.Shared.Packs.PackBuilder().Task("t", "{'type':'command','commands':[" + Test.Shared.Packs.PackBuilder.Sh("true") + "]}").Save(Path.Combine(dir, "pack"));
                File.WriteAllText(Path.Combine(dir, "tool"), "");
                List<string[]> allow = new List<string[]>
                {
                    new string[] { "allow", "harness", "Claude-Code", "--harness-arg=--safe", "--harness-env", "A=B", "--harness-clean-env" },
                    new string[] { "allow", "command", "model", "--command", "./tool", "--command-arg", "x y", "--command-input", "arg" },
                    new string[] { "allow", "pack", "./pack" },
                    new string[] { "allow", "key", "MY_KEY", "--host", "a.example", "--host", "b.example:8443" },
                    new string[] { "allow", "key", "MY_KEY", "--host", "c.example" },
                    new string[] { "deny", "endpoint", "*" },
                    new string[] { "allow", "endpoint", "a.example" }
                };
                // Each of them twice: allowing again replaces the rule.
                foreach (string[] a in allow.Concat(allow.Where(a => a[0] == "allow"))) CliHarness.ExpectExit(await run(a).ConfigureAwait(false), 0);
                RunnerPolicy p = store.Load();
                CliHarness.Assert(p.Harnesses.Count == 1 && p.Harnesses[0].Name == "claude-code" && p.Harnesses[0].Arguments[0] == "--safe" && p.Harnesses[0].CleanEnvironment, "harness");
                CliHarness.Assert(p.Commands.Count == 1 && p.Commands[0].Executable == Path.Combine(dir, "tool") && p.Commands[0].Arguments[0] == "x y" && p.Commands[0].Input == "arg", "command");
                CliHarness.Assert(p.Packs.Count == 1 && p.Packs[0].Name == "pack" && p.Packs[0].Sha256 == hash, "pack");
                CliHarness.Assert(p.Keys.Count == 1 && String.Join(",", p.Keys[0].Hosts) == "a.example,b.example:8443,c.example", "key");
                CliHarness.Assert(String.Join(",", p.Endpoints) == "a.example", "endpoints");
                foreach (string line in new string[] { "harness claude-code", "command model", "pack pack", "key MY_KEY", "endpoint a.example" })
                {
                    CliHarness.ExpectExit(await run(new string[] { "deny" }.Concat(line.Split(' ')).ToArray()).ConfigureAwait(false), 0);
                    CliRunResult again = await run(new string[] { "deny" }.Concat(line.Split(' ')).ToArray()).ConfigureAwait(false);
                    CliHarness.Assert(again.ExitCode == 1 && again.Stderr.Contains("was allowed", StringComparison.Ordinal), "denied twice: " + again.Stderr);
                }
                p = store.Load();
                CliHarness.Assert(p.Harnesses.Count + p.Commands.Count + p.Packs.Count + p.Keys.Count + p.Endpoints.Count == 0, "everything is denied");
            });
        }

        private static Task AllowPackAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                RunnerPolicyStore store = new RunnerPolicyStore(Path.Combine(dir, "runner"));
                string file = Path.Combine(dir, "pack");
                new Test.Shared.Packs.PackBuilder().Task("t", "{'type':'command','commands':[" + Test.Shared.Packs.PackBuilder.Sh("echo one@").Replace("@", "\\u001b[2J\\u202e", StringComparison.Ordinal) + "]}").Save(file);
                CliRunResult allowed = await run(new string[] { "allow", "pack", "./pack" }).ConfigureAwait(false);
                CliHarness.ExpectExit(allowed, 0);
                CliHarness.Assert(allowed.Stdout.Contains("echo one\\u001b[2J\\u202e", StringComparison.Ordinal) && !allowed.Stdout.Contains('\u001b') && !allowed.Stdout.Contains('\u202e'), "the commands are shown plainly: " + allowed.Stdout);
                string rule = store.Load().Packs.Single().Sha256;
                string manifest = Directory.EnumerateFiles(file, "*.json", SearchOption.AllDirectories).OrderBy(n => n.Length).First();
                File.WriteAllText(manifest, "{ damaged");
                CliRunResult refused = await run(new string[] { "allow", "pack", "./pack" }).ConfigureAwait(false);
                CliHarness.Assert(refused.ExitCode != 0 && refused.Stderr.StartsWith("Error: ", StringComparison.Ordinal), "an invalid pack: " + refused.ExitCode + " " + refused.Stderr);
                CliHarness.Assert(store.Load().Packs.Single().Sha256 == rule, "the policy did not change");
            });
        }

        private static Task AllowErrorsAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                foreach (string line in new string[] { "allow harness nope", "allow command x --command ./missing", "allow pack ./missing", "allow endpoint a.example", "deny endpoint a.example", "allow key 1X --host a", "allow key K --host http://a", "allow harness codex --harness-path ./missing", "allow command x --command sh --command-input tape" })
                {
                    CliRunResult r = await run(line.Split(' ')).ConfigureAwait(false);
                    CliHarness.Assert((r.ExitCode == 1 || r.ExitCode == 2) && r.Stderr.StartsWith("Error: ", StringComparison.Ordinal), "'" + line + "' gave " + r.ExitCode + ": " + r.Stderr);
                }
                CliHarness.Assert(!File.Exists(Path.Combine(dir, "runner", "runner.json")), "no policy was written");
                Directory.CreateDirectory(Path.Combine(dir, "runner"));
                File.WriteAllText(Path.Combine(dir, "runner", "runner.json"), "{ damaged");
                CliRunResult bad = await run(new string[] { "allow", "harness", "codex" }).ConfigureAwait(false);
                CliHarness.Assert(bad.ExitCode == 1 && File.ReadAllText(Path.Combine(dir, "runner", "runner.json")) == "{ damaged", "a damaged policy is not overwritten");
            });
        }

        private static async Task StatusAsync(CancellationToken ct)
        {
            await InFolderAsync(async (dir, run) =>
            {
                CliRunResult r = await run(new string[] { "status" }).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && r.Stdout.StartsWith("Not enrolled", StringComparison.Ordinal), r.Stdout);
                r = await run(new string[] { "status", "--json" }).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && JsonNode.Parse(r.Stdout)!["enrolled"]!.GetValue<bool>() == false, r.Stdout);
            }).ConfigureAwait(false);
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("run_5")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => new RunnerStatusStore(f.Folder).Load() is RunnerStatus s && s.Runs.Count == 1 && s.RoundTripMs != null, "a status").ConfigureAwait(false);
                await InFolderAsync(async (dir, run) =>
                {
                    CliRunResult r = await run(new string[] { "status", "--runner-dir", f.Folder }).ConfigureAwait(false);
                    CliHarness.ExpectExit(r, 0);
                    foreach (string part in new string[] { "test runner (rnr_1)", "running, process " + Environment.ProcessId, "connected, round trip", "run_5", "none allowed" }) CliHarness.Assert(r.Stdout.Contains(part, StringComparison.Ordinal), "missing '" + part + "': " + r.Stdout);
                    r = await run(new string[] { "status", "--json", "--runner-dir", f.Folder }).ConfigureAwait(false);
                    JsonNode json = JsonNode.Parse(r.Stdout)!;
                    CliHarness.Assert(json["running"]!.GetValue<bool>() && json["lastStatus"]!["link"]!.GetValue<string>() == "connected", r.Stdout);
                    CliHarness.Assert(!r.Stdout.Contains(FakeRunnerServer.Credential, StringComparison.Ordinal), "the credential is shown");
                    await f.StopAsync().ConfigureAwait(false);
                    r = await run(new string[] { "status", "--runner-dir", f.Folder }).ConfigureAwait(false);
                    CliHarness.Assert(r.Stdout.Contains("not running", StringComparison.Ordinal) && !r.Stdout.Contains("connected", StringComparison.Ordinal), r.Stdout);
                }).ConfigureAwait(false);
            }
        }

        private static Task DryRunAsync(CancellationToken ct)
        {
            return InFolderAsync(async (dir, run) =>
            {
                CliRunResult r = await run(new string[] { "install-service", "--dry-run" }).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(r.Stdout.Contains("runner-dir", StringComparison.Ordinal) && r.Stdout.Contains(Path.Combine(dir, "runner"), StringComparison.Ordinal), r.Stdout);
                CliHarness.Assert(!r.Stdout.Contains("sk-in-the-shell", StringComparison.Ordinal), "a key of the shell was copied");
                CliHarness.ExpectExit(await run(new string[] { "uninstall-service", "--dry-run" }).ConfigureAwait(false), 0);
                CliHarness.Assert(Directory.GetFileSystemEntries(dir).Length == 0, "nothing was written");
                r = await run(new string[] { "install-service" }).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode == 1 && r.Stderr.Contains("not enrolled", StringComparison.Ordinal), "a service without an enrollment is refused before anything is installed: " + r.Stderr);
            }, new Dictionary<string, string> { { "PATH", "/usr/bin" }, { "OPENAI_API_KEY", "sk-in-the-shell" } });
        }

        private static Process Start(string folder)
        {
            ProcessStartInfo info = new ProcessStartInfo("dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
            foreach (string a in new string[] { typeof(WaffleCli).Assembly.Location, "runner", "run", "--runner-dir", folder }) info.ArgumentList.Add(a);
            Process p = Process.Start(info) ?? throw new InvalidOperationException("The process did not start.");
            p.ErrorDataReceived += (s, e) => { };
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            return p;
        }

        private static RunnerFixture SlowCommand(string runId, out RunnerRunOffer offer)
        {
            RunnerFixture f = new RunnerFixture();
            f.Policy(p => p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "echo", Executable = "dotnet", Arguments = new List<string> { FakeHarnessPaths.Dll(), "--behavior", "echo" } } });
            offer = RunnerFixture.Offer(runId);
            offer.Subject = new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "echo" };
            // One process at a time, so the run lasts long enough to be interrupted.
            offer.Settings = new RunnerRunSettings { Dimensions = new List<string> { "reasoning" }, Variants = 8, Trials = 1, Seed = 3, MaxRetries = 0, Concurrency = 1 };
            return f;
        }

        private static async Task KilledAsync(CancellationToken ct)
        {
            RunnerRunOffer offer;
            using (RunnerFixture f = SlowCommand("r1", out offer))
            {
                using (Process first = Start(f.Folder))
                {
                    try
                    {
                        await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Any(), "the process connects").ConfigureAwait(false);
                        await f.SendAsync(offer).ConfigureAwait(false);
                        await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 0, "a trial").ConfigureAwait(false);
                    }
                    finally
                    {
                        first.Kill();
                        await first.WaitForExitAsync(ct).ConfigureAwait(false);
                    }
                }
                CliHarness.Assert(f.Server.End("r1") == null, "the run was interrupted");
                int links = f.Server.Links.Count;
                using (Process second = Start(f.Folder))
                {
                    try
                    {
                        RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                        CliHarness.Assert(end.Outcome == RunnerRunOutcomeEnum.Completed && end.Attempt == 2 && end.HasReport, end.Outcome + " attempt " + end.Attempt + " " + end.Reason);
                        CliHarness.Assert(f.Server.Links.Count > links, "a new link");
                        f.NoViolations();
                    }
                    finally
                    {
                        second.Kill();
                        await second.WaitForExitAsync(ct).ConfigureAwait(false);
                    }
                }
            }
        }

        private static string Scores(EvaluationReport report)
        {
            return report.ConfigurationHash + " " + report.Overall.Score + "\n" + String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).Select(c => c.CaseId + " " + c.Score + " " + String.Join(",", c.Trials.Select(t => t.Status + ":" + t.Score))));
        }

        private static EvaluationReport Report(RunnerFixture f, string runId)
        {
            return JsonReportWriter.Deserialize(f.Server.Records(runId).Single(r => r.Kind == "report").Data!.Value.GetRawText());
        }

        private static List<string> Trials(RunnerFixture f, string runId)
        {
            return f.Server.Records(runId).Where(r => r.Kind == "trial").Select(r => r.Data!.Value.GetProperty("caseId").GetString() + "#" + r.Data!.Value.GetProperty("trial").GetInt32()).ToList();
        }

        private static async Task KilledResumesAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => new StubReply { Content = r.LastUserText.Length % 3 == 0 ? "yes" : r.LastUserText, DelayMs = 60 }))
            using (RunnerFixture f = new RunnerFixture())
            {
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
                offer.Subject.Model = "stub-model-a";
                offer.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output", "reasoning" }, Variants = 1, Trials = 2, Seed = 5, Concurrency = 2, MaxRetries = 0 };
                int[] wanted = new int[] { 6, 20 };
                foreach (int trials in wanted)
                {
                    int heartbeats = f.Server.Messages.OfType<RunnerHeartbeat>().Count();
                    using (Process p = Start(f.Folder))
                    {
                        try
                        {
                            await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Count() > heartbeats, "the process connects").ConfigureAwait(false);
                            if (trials == wanted[0]) await f.SendAsync(offer).ConfigureAwait(false);
                            await RunnerFixture.UntilAsync(() => Trials(f, "r1").Count >= trials, trials + " trials").ConfigureAwait(false);
                        }
                        finally
                        {
                            p.Kill();
                            await p.WaitForExitAsync(ct).ConfigureAwait(false);
                        }
                    }
                    CliHarness.Assert(f.Server.End("r1") == null, "the run was interrupted");
                }
                using (Process last = Start(f.Folder))
                {
                    try
                    {
                        RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                        CliHarness.Assert(end.Outcome == RunnerRunOutcomeEnum.Completed && end.Attempt == 3 && end.TelemetryComplete, end.Outcome + " attempt " + end.Attempt + " " + end.Reason);
                        int requests = model.Requests.Count;
                        offer.RunId = "whole";
                        await f.SendAsync(offer).ConfigureAwait(false);
                        await f.EndAsync("whole").ConfigureAwait(false);
                        int whole = model.Requests.Count - requests;
                        CliHarness.Assert(Scores(Report(f, "r1")) == Scores(Report(f, "whole")), "the scores or the hash differ from an uninterrupted run");
                        List<string> trials = Trials(f, "r1");
                        CliHarness.Assert(trials.Distinct().Count() == trials.Count && trials.OrderBy(t => t, StringComparer.Ordinal).SequenceEqual(Trials(f, "whole").OrderBy(t => t, StringComparer.Ordinal)), "each record arrives once: " + trials.Count + ", " + trials.Distinct().Count());
                        // Each kill interrupts at most two trials, and a trial of these suites has at most a few requests.
                        CliHarness.Assert(requests >= whole && requests <= whole + 8, "requests: " + requests + " instead of " + whole);
                        f.NoViolations();
                    }
                    finally
                    {
                        last.Kill();
                        await last.WaitForExitAsync(ct).ConfigureAwait(false);
                    }
                }
            }
        }

        private static async Task TerminatedAsync(CancellationToken ct)
        {
            RunnerRunOffer offer;
            using (RunnerFixture f = SlowCommand("r1", out offer))
            using (Process p = Start(f.Folder))
            {
                try
                {
                    await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Any(), "the process connects").ConfigureAwait(false);
                    await f.SendAsync(offer).ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 0, "a trial").ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => File.Exists(Path.Combine(f.Folder, "processes.json")), "the first command").ConfigureAwait(false);
                    using (Process kill = Process.Start("kill", "-TERM " + p.Id)) await kill.WaitForExitAsync(ct).ConfigureAwait(false);
                    using (CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(30))) await p.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                    CliHarness.Assert(p.ExitCode == 0, "exit code " + p.ExitCode);
                    CliHarness.Assert(f.Server.Link().ClosedByRunner == System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "close status " + f.Server.Link().ClosedByRunner);
                    CliHarness.Assert(f.Server.End("r1") == null && Directory.EnumerateDirectories(Path.Combine(f.Folder, "runs")).Any(), "the run is kept for the next start: " + f.Server.End("r1")?.Outcome + " " + f.Server.End("r1")?.Reason + ", trials " + f.Server.Records("r1").Count);
                    CliHarness.Assert(File.ReadAllText(Path.Combine(f.Folder, "processes.json")).Trim() == "[]", "no process is left");
                }
                finally
                {
                    if (!p.HasExited) p.Kill(true);
                }
            }
        }
    }
}
