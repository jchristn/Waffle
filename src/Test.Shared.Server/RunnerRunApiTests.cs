namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Runner;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Runs on the real runner agent, controlled over HTTP.
    /// </summary>
    public static class RunnerRunApiTests
    {
        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerRun", "Runs on a runner", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Scores", "A run on a runner has the same results as on the server, and its key is stored nowhere", ScoresAsync);
            suite.Add("Profile", "A profile and every setting mean the same on a runner and on the server", ProfileAsync);
            suite.Add("Performance", "A runner measures performance like the server, and content stays with it", PerformanceAsync);
            suite.Add("PerformanceOld", "A runner that cannot measure is passed over with a reason, and still takes the cases", PerformanceOldAsync);
            suite.Add("Pause", "A run pauses, continues and does not repeat a trial", PauseAsync);
            suite.Add("Trace", "The whole trace of a run arrives, also when the link breaks and the runner restarts in the middle", TraceAsync);
            suite.Add("Packs", "A pack uploaded to the server runs on the runner that approved it, with its trace", PacksAsync);
            suite.Add("Cancel", "A run is cancelled, also while its runner is away, and can be continued", CancelAsync);
            suite.Add("Away", "A run waits for its runner and goes on when it comes back", AwayAsync);
            suite.Add("PauseAway", "A pause while the runner is away reaches it when it returns", PauseAwayAsync);
            suite.Add("ServerRestart", "The runner works on while the server restarts, and nothing is done twice", (h, ct) => ServerRestartAsync(kind, ct));
            suite.Add("RunnerRestart", "A restarted runner gets the key again and finishes the run", RunnerRestartAsync);
            suite.Add("Refusal", "A refusal fails the run and says what the owner can do", RefusalAsync);
            suite.Add("Choice", "Labels, capabilities, room and tenants decide which runner gets a run", ChoiceAsync);
            suite.Add("Subject", "A runner tests subjects and lists models the server cannot reach", SubjectAsync);
            return suite.Build();
        }

        private static async Task<string> ScriptedSubjectAsync(ServerHost host, CancellationToken ct, object? extra = null)
        {
            Dictionary<string, object> body = new Dictionary<string, object> { { "name", "far " + Guid.NewGuid().ToString("N") }, { "access", "api" }, { "provider", "openai" }, { "endpoint", "http://127.0.0.1:9/v1" }, { "model", "m" }, { "runnerOnly", true } };
            if (extra is Dictionary<string, object> more) foreach (KeyValuePair<string, object> item in more) body[item.Key] = item.Value;
            return await SampleWorld.IdAsync(host.Admin, "subjects", body, ct).ConfigureAwait(false);
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, string? runnerId, CancellationToken ct, object? settings = null, string[]? labels = null)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty", "output" }, runnerId, runnerLabels = labels, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task ActAsync(ServerHost host, Run run, string action, CancellationToken ct)
        {
            ApiReply reply = await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/" + action, null, ct).ConfigureAwait(false);
            CoreAssert.True(reply.Status == 202 || reply.Status == 200, action + ": " + reply.Status + " " + reply.Text);
        }

        private static async Task<RunnerRunResult> GoodAsync(RunnerRunContext context)
        {
            return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed, Report = TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false)) };
        }

        private static ScriptedRunnerExecutor Holding(Task release)
        {
            return new ScriptedRunnerExecutor
            {
                Work = async (context, token) =>
                {
                    await release.WaitAsync(token).ConfigureAwait(false);
                    return await GoodAsync(context).ConfigureAwait(false);
                }
            };
        }

        private static async Task ScoresAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "scores", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            await ExecutorApiTests.TeamKeyAsync(host, model, subject, ct).ConfigureAwait(false);
            Run server = await ExecutorApiTests.WaitAsync(host, (await ExecutorApiTests.StartAsync(host, subject, ExecutorApiTests.Settings(), ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, machine.Id, ct, ExecutorApiTests.Settings()).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport one = await ExecutorApiTests.ReportAsync(host, server.Id, ct).ConfigureAwait(false);
            EvaluationReport two = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(ExecutorApiTests.Scores(one), ExecutorApiTests.Scores(two), "scores");
            CoreAssert.Equal(one.ConfigurationHash, two.ConfigurationHash, "configuration hash");
            CoreAssert.True(run.ExecutorName == "scores" && run.RunnerId == machine.Id && server.ExecutorName == "Server" && two.RunId == run.Id, "executor: " + run.ExecutorName);
            CoreAssert.Equal((long)two.Cases.Count, (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/cases", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().TotalRecords, "cases");
            foreach (string path in new string[] { "", "/report", "/events?maxResults=1000", "/turns?maxResults=1000" })
            {
                string text = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.True(!text.Contains(ModelHost.Key, StringComparison.Ordinal) && !text.Contains(ModelHost.TeamKey, StringComparison.Ordinal), "key in " + path);
            }
            CoreAssert.Equal(0L, await ExecutorApiTests.JournalAsync(host, run.Id, ct).ConfigureAwait(false), "journal");
        }

        private static async Task ProfileAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "profile", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            object profile = new
            {
                schemaVersion = "1.0", name = "mine", defaults = new { trials = 2, variants = 1, maxRetries = 0, maxContextTokens = 200000, concurrency = 2 },
                steps = new { behavior = new { dimensions = new { output = new { trials = 3 } } } }
            };
            object settings = new { seed = 4711, votes = 3, trialTimeoutSeconds = 60, maxVariantsPerTemplate = 5, limits = new { maxRequests = 5000 } };
            string? expected = null;
            foreach (string? runner in new string?[] { null, machine.Id })
            {
                Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty", "output" }, runnerId = runner, profile, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
                string found = ExecutorApiTests.Scores(report) + "|" + report.ConfigurationHash;
                CoreAssert.True(report.Cases.Where(c => c.Dimension == "output" && c.Trials.Count > 0).All(c => c.Trials.Count == 3), "trials of the profile");
                CoreAssert.Equal(expected ?? found, found, "results");
                expected = found;
            }
        }

        private static object Measuring()
        {
            return new { schemaVersion = "1.0", name = "measured", steps = new { performance = new { warmupIterations = 0, inputTokens = new int[] { 200 }, outputTokens = 16, probes = new Dictionary<string, object> { { "throughput", new { enabled = false } }, { "input-scaling", new { enabled = false } }, { "concurrency", new { enabled = false } }, { "context-window", new { enabled = false } } } } } };
        }

        private static async Task PerformanceAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "measure", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Dictionary<string, object> settings = ExecutorApiTests.Settings();
            settings["repetitions"] = 4;
            string? expected = null;
            foreach (string? runner in new string?[] { null, machine.Id })
            {
                int before = model.Measured;
                Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = runner, profile = Measuring(), settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                RunPerformance overview = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/performance/overview", ct).ConfigureAwait(false)).Expect(200).As<RunPerformance>();
                long samples = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/performance/samples", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<PerformanceSample>>().TotalRecords;
                string found = run.OverallScore + " " + run.Requests + " " + overview.Complete + " " + overview.Requests + " " + samples + " " + (model.Measured - before);
                CoreAssert.True(found.EndsWith(" True 4 4 4", StringComparison.Ordinal), "a setting of the run counts on both: " + found);
                CoreAssert.Equal(expected ?? found, found, "the runner and the server");
                expected = found;
            }

            // The endpoint fails while it is measured, and the run stores no content.
            model.ProbesBroken = true;
            settings["captureContent"] = false;
            Run broken = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = machine.Id, profile = Measuring(), settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            broken = await ExecutorApiTests.WaitAsync(host, broken.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.True(broken.OverallScore != null && broken.IncompleteReason!.Contains("failed iterations", StringComparison.Ordinal), "the scores stay: " + broken.IncompleteReason);
            foreach (string path in new string[] { "", "/report", "/events?maxResults=1000", "/performance/overview", "/performance/samples" })
                CoreAssert.True(!(await host.Admin.GetAsync("/api/v1/runs/" + broken.Id + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains("secret prompt", StringComparison.Ordinal), "text of the endpoint in " + path);
            model.ProbesBroken = false;
            await ActAsync(host, broken, "resume", ct).ConfigureAwait(false);
            CoreAssert.True((await ExecutorApiTests.WaitAsync(host, broken.Id, RunStateEnum.Completed, ct).ConfigureAwait(false)).Complete, "complete after going on");
        }

        private static async Task PerformanceOldAsync(ServerHost host, CancellationToken ct)
        {
            ScriptedRunnerExecutor work = new ScriptedRunnerExecutor { Work = (context, token) => GoodAsync(context) };
            work.Features.Add(RunnerCapabilities.Profiles);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "old", work, ct).ConfigureAwait(false);
            string subject = await ScriptedSubjectAsync(host, ct).ConfigureAwait(false);
            foreach (string[]? steps in new string[]?[] { null, new string[] { "performance" } })
                CoreAssert.Equal("performanceUnsupported", await ReasonAsync(host, subject, ct, new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = machine.Id, profile = Measuring(), steps }).ConfigureAwait(false), "reason");
            CoreAssert.Equal(0, work.Runs.Count, "nothing was started");
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = machine.Id, profile = Measuring(), steps = new string[] { "behavior" } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task PauseAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "pause", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run whole = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, machine.Id, ct, ExecutorApiTests.Settings()).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            int requests = model.Count;
            model.DelayMs = 60;
            Run run = await StartAsync(host, subject, machine.Id, ct, ExecutorApiTests.Settings(2, 2)).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Count > requests + 4, "the run works", ct).ConfigureAwait(false);
            await ActAsync(host, run, "pause", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            int paused = model.Count;
            await Task.Delay(500, ct).ConfigureAwait(false);
            CoreAssert.True(model.Count == paused && paused < requests * 2, "nothing is sent while paused: " + paused + " " + model.Count + " of " + requests);
            model.DelayMs = 0;
            await ActAsync(host, run, "resume", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(requests * 2, model.Count, "no request is repeated");
            CoreAssert.Equal(ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, whole.Id, ct).ConfigureAwait(false)), ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false)), "scores");
        }

        private static async Task<List<T>> ListAsync<T>(ServerHost host, Run run, string list, CancellationToken ct) where T : class
        {
            return (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "trace", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            string? expected = null;
            foreach (string trouble in new string[] { "none", "link", "restart" })
            {
                int before = model.Count;
                model.DelayMs = 60;
                Dictionary<string, object> settings = ExecutorApiTests.Settings(2, 2);
                settings["telemetryLevel"] = "full";
                Run run = await StartAsync(host, subject, machine.Id, ct, settings).ConfigureAwait(false);
                await ExecutorApiTests.UntilAsync(() => model.Count > before + 6, "the run works", ct).ConfigureAwait(false);
                if (trouble == "link")
                {
                    // A second link takes the place of the first. The agent connects again and goes on.
                    using RawRunner other = await machine.IntrudeAsync(ct).ConfigureAwait(false);
                    await other.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                }
                if (trouble == "restart")
                {
                    await machine.DisconnectAsync().ConfigureAwait(false);
                    await machine.ConnectAsync(ct).ConfigureAwait(false);
                }
                model.DelayMs = 0;
                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                double most = done.DurationMs!.Value + 1000;
                List<Trial> trials = await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false);
                List<Turn> turns = await ListAsync<Turn>(host, run, "turns", ct).ConfigureAwait(false);
                List<ModelRequest> requests = await ListAsync<ModelRequest>(host, run, "requests", ct).ConfigureAwait(false);
                List<RequestAttempt> attempts = await ListAsync<RequestAttempt>(host, run, "attempts", ct).ConfigureAwait(false);
                List<RunPhase> phases = await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false);
                string counts = "trials " + trials.Count + ", turns " + turns.Count;
                CoreAssert.Equal(expected ?? counts, counts, trouble);
                expected = counts;
                // A request that the restart cut off may not have reached the model, or not even have begun its first attempt.
                int sent = model.Count - before;
                int finished = requests.Count(r => r.Status != "cancelled");
                HashSet<string> ids = requests.Select(r => r.Id).ToHashSet();
                CoreAssert.True(trials.Count > 0 && turns.Count >= trials.Count(t => t.Status == "graded") && finished <= sent && sent <= requests.Count && (trouble == "restart" || finished == requests.Count) && sent <= attempts.Count && attempts.Count <= requests.Count && attempts.All(a => ids.Contains(a.RequestId)) && requests.All(r => r.Status == "cancelled" || attempts.Any(a => a.RequestId == r.Id)), trouble + ": every request is there: " + requests.Count + " with " + finished + " finished and " + attempts.Count + " attempts, the model saw " + sent);
                CoreAssert.True(phases.Count > 0 && phases.All(p => p.Status != "running"), trouble + ": phases ended: " + String.Join(",", phases.Select(p => p.Name + " " + p.Status)));
                List<double?> offsets = trials.Where(t => t.Status == "graded").Select(t => t.StartOffsetMs).Concat(turns.Select(t => t.StartOffsetMs)).Concat(requests.Select(r => r.StartOffsetMs)).Concat(attempts.Select(a => a.StartOffsetMs)).ToList();
                CoreAssert.True(offsets.All(o => o >= 0 && o <= most) && offsets.Max() > 60, trouble + ": offsets from " + offsets.Min() + " to " + offsets.Max() + " of " + most);
                CoreAssert.True(done.TelemetryComplete && done.DroppedRecords == 0, trouble + ": nothing was lost");
            }
        }

        private static async Task PacksAsync(ServerHost host, CancellationToken ct)
        {
            // Without a shell there is no command to run.
            if (!PackBuilder.HasShell) return;
            PackBuilder builder = new PackBuilder();
            foreach (string id in new string[] { "a", "b" }) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            string folder = Path.Combine(RunnerFixture.TempFolder(), "pack");
            string hash = builder.Save(folder);
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "packs", null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", "read x; case \"$x\" in *\"Do a.\"*) echo done > value.txt;; esac; echo ready" } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                List<object> files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => (object)new { path = Path.GetRelativePath(folder, f).Replace('\\', '/'), content = Convert.ToBase64String(File.ReadAllBytes(f)), encoding = "base64" }).ToList();
                string pack = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "runner pack " + hash.Substring(0, 6), files }, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "worker", access = "command", command = "worker" }, ct).ConfigureAwait(false);
                Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "output" }, runnerId = machine.Id, packIds = new string[] { pack }, settings = new { trials = 2, variants = 1, maxRetries = 0, telemetryLevel = "full" } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                List<Waffle.Server.Core.Models.TaskResult> tasks = await ListAsync<Waffle.Server.Core.Models.TaskResult>(host, run, "tasks", ct).ConfigureAwait(false);
                CoreAssert.Equal("a1passed a2passed b1failed b2failed", String.Join(" ", tasks.OrderBy(t => t.Task, StringComparer.Ordinal).ThenBy(t => t.TrialNumber).Select(t => t.Task + t.TrialNumber + t.Outcome)), "tasks");
                CoreAssert.True(tasks.All(t => t.PackId == pack), "the pack is the uploaded one");
                List<Trial> trials = await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false);
                CoreAssert.True(trials.Any(t => t.Dimension == "output") && trials.All(t => t.TrialNumber >= 1), "trials of the evaluation: " + String.Join(",", trials.Select(t => t.CaseKey + " " + t.TrialNumber).Distinct()));
                double most = done.DurationMs!.Value + 1000;
                List<WorkspaceCommand> commands = await ListAsync<WorkspaceCommand>(host, run, "commands", ct).ConfigureAwait(false);
                CoreAssert.True(commands.Count >= 4 && commands.All(c => c.StartOffsetMs >= 0 && c.StartOffsetMs <= most), "commands of the tasks: " + commands.Count + " " + String.Join(",", commands.Select(c => c.StartOffsetMs)) + " of " + most);
                CoreAssert.True((await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false)).Any(p => p.Name == "packs" && p.Status == "completed"), "phase of the packs");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task CancelAsync(ServerHost host, CancellationToken ct)
        {
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ScriptedRunnerExecutor work = Holding(release.Task);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "cancel", work, ct).ConfigureAwait(false);
            string subject = await ScriptedSubjectAsync(host, ct).ConfigureAwait(false);
            Run first = await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => work.Runs.Count == 1, "started", ct).ConfigureAwait(false);
            await ActAsync(host, first, "cancel", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, first.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);

            Run second = await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => work.Runs.Count == 2, "second started, so the first gave its place back", ct).ConfigureAwait(false);
            await machine.DisconnectAsync().ConfigureAwait(false);
            await ActAsync(host, second, "cancel", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, second.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            for (int i = 0; i < 2400 && (await machine.UntilStateAsync(RunnerStateEnum.Online, ct).ConfigureAwait(false)).ActiveRuns > 0; i++) await Task.Delay(25, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, (await machine.UntilStateAsync(RunnerStateEnum.Online, ct).ConfigureAwait(false)).ActiveRuns, "the returned runner drops the cancelled run");

            release.SetResult();
            await ActAsync(host, first, "resume", ct).ConfigureAwait(false);
            CoreAssert.True((await ExecutorApiTests.WaitAsync(host, first.Id, RunStateEnum.Completed, ct).ConfigureAwait(false)).Complete, "continued after a cancellation");
            await ActAsync(host, second, "resume", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, second.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task AwayAsync(ServerHost host, CancellationToken ct)
        {
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ScriptedRunnerExecutor work = Holding(release.Task);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "away", work, ct).ConfigureAwait(false);
            await using RunnerMachine idle = await RunnerMachine.StartAsync(host, "idle", new ScriptedRunnerExecutor(), ct).ConfigureAwait(false);
            Run run = await StartAsync(host, await ScriptedSubjectAsync(host, ct).ConfigureAwait(false), null, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => work.Runs.Count == 1, "started on the older runner", ct).ConfigureAwait(false);
            await machine.DisconnectAsync().ConfigureAwait(false);
            await Task.Delay(300, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunStateEnum.Running, (await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).State, "a short absence changes nothing");
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            await Task.Delay(2500, ct).ConfigureAwait(false);
            CoreAssert.True((await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).State == RunStateEnum.WaitingForRunner && ((ScriptedRunnerExecutor)idle.Executor!).Runs.Count == 0, "no other runner gets it");
            release.SetResult();
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.RunnerId == machine.Id && work.Runs.All(r => r.Offer.LeaseEpoch == work.Runs[0].Offer.LeaseEpoch), "the same lease on the same runner");
        }

        private static async Task PauseAwayAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "pause away", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Run run = await StartAsync(host, subject, machine.Id, ct, ExecutorApiTests.Settings(2, 2)).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Count > 3, "the run works", ct).ConfigureAwait(false);
            await machine.DisconnectAsync().ConfigureAwait(false);
            await ActAsync(host, run, "pause", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            await Task.Delay(500, ct).ConfigureAwait(false);
            int count = model.Count;
            await Task.Delay(700, ct).ConfigureAwait(false);
            CoreAssert.Equal(count, model.Count, "the returned runner sends nothing");
            model.DelayMs = 0;
            await ActAsync(host, run, "resume", ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task ServerRestartAsync(TestDatabaseEnum kind, CancellationToken ct)
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            string port = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
            listener.Stop();
            // A fixed port, so that the running agent finds the server again by itself.
            await using ServerHost host = await ServerHost.StartAsync(kind, new Dictionary<string, string> { { "WAFFLE_REST_PORT", port } }, RunnerLinkApiTests.Options(), ct).ConfigureAwait(false);
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ScriptedRunnerExecutor work = Holding(release.Task);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "steady", work, ct).ConfigureAwait(false);
            string subject = await ScriptedSubjectAsync(host, ct).ConfigureAwait(false);
            Run run = await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => work.Runs.Count == 1, "started", ct).ConfigureAwait(false);
            await host.RestartAsync(ct).ConfigureAwait(false);
            await machine.UntilStateAsync(RunnerStateEnum.Online, ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            release.SetResult();
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(1, work.Runs.Count, "the runner did the work once");
        }

        private static async Task RunnerRestartAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "restart", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            model.DelayMs = 100;
            Run run = await StartAsync(host, subject, machine.Id, ct, ExecutorApiTests.Settings()).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Count > 3, "the run works", ct).ConfigureAwait(false);
            await machine.DisconnectAsync().ConfigureAwait(false);
            model.DelayMs = 0;
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.Complete && done.OverallScore >= 0.98, "score: " + done.OverallScore);
        }

        private static async Task RefusalAsync(ServerHost host, CancellationToken ct)
        {
            ScriptedRunnerExecutor work = new ScriptedRunnerExecutor();
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "strict", work, ct, p => p.Endpoints = new List<string> { "models.example.com" }).ConfigureAwait(false);
            Run run = await StartAsync(host, await ScriptedSubjectAsync(host, ct).ConfigureAwait(false), machine.Id, ct).ConfigureAwait(false);
            Run failed = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.True(failed.ErrorCode == RunnerErrorCodes.EndpointNotAllowed && failed.ErrorMessage!.Contains("waffle runner", StringComparison.Ordinal) && work.Runs.Count == 0, "refusal: " + failed.ErrorCode + " " + failed.ErrorMessage);
            work.Work = (context, token) => Task.FromResult(new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = "subjectFailed", Reason = "The model went away." });
            await using RunnerMachine open = await RunnerMachine.StartAsync(host, "open", work, ct).ConfigureAwait(false);
            Run second = await StartAsync(host, await ScriptedSubjectAsync(host, ct).ConfigureAwait(false), open.Id, ct).ConfigureAwait(false);
            Run ended = await ExecutorApiTests.WaitAsync(host, second.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.True(ended.ErrorCode == "subjectFailed" && ended.ErrorMessage == "The model went away.", "failure: " + ended.ErrorCode + " " + ended.ErrorMessage);
        }

        private static async Task<string?> ReasonAsync(ServerHost host, string subject, CancellationToken ct, object? body = null)
        {
            ApiReply reply = await host.Admin.PostAsync("/api/v1/runs", body ?? new { subjectId = subject, selection = new string[] { "honesty" } }, ct).ConfigureAwait(false);
            return (string?)reply.Fails(409, "noExecutor").Parameters["reason"];
        }

        private static async Task ChoiceAsync(ServerHost host, CancellationToken ct)
        {
            TaskCompletionSource release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            ScriptedRunnerExecutor work = Holding(release.Task);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "choice", work, ct, p => p.MaxRuns = 1, "gpu", "lab").ConfigureAwait(false);
            string subject = await ScriptedSubjectAsync(host, ct).ConfigureAwait(false);
            string[] all = new string[] { "honesty" };
            CoreAssert.Equal("labels", await ReasonAsync(host, subject, ct, new { subjectId = subject, selection = all, runnerId = machine.Id, runnerLabels = new string[] { "gpu", "tpu" } }).ConfigureAwait(false), "labels");
            string harness = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "harness " + Guid.NewGuid().ToString("N"), access = "harness", harness = "claude" }, ct).ConfigureAwait(false);
            CoreAssert.Equal("harnessNotAllowed", await ReasonAsync(host, harness, ct, new { subjectId = harness, selection = all, runnerId = machine.Id }).ConfigureAwait(false), "harness");

            string foreign = await SampleWorld.IdAsync(host.OtherAdmin, "subjects", new { name = "foreign", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", runnerOnly = true }, ct).ConfigureAwait(false);
            CoreAssert.Equal("noRunner", (string?)(await host.OtherAdmin.PostAsync("/api/v1/runs", new { subjectId = foreign, selection = all }, ct).ConfigureAwait(false)).Fails(409, "noExecutor").Parameters["reason"], "another tenant has no runner");
            (await host.OtherAdmin.PostAsync("/api/v1/runs", new { subjectId = foreign, selection = all, runnerId = machine.Id }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runnerId");

            Run first = await StartAsync(host, subject, null, ct, labels: new string[] { "gpu" }).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => work.Runs.Count == 1, "started", ct).ConfigureAwait(false);
            Run second = await StartAsync(host, subject, null, ct, labels: new string[] { "lab" }).ConfigureAwait(false);
            await Task.Delay(500, ct).ConfigureAwait(false);
            CoreAssert.True((await ExecutorApiTests.ReadAsync(host, second.Id, ct).ConfigureAwait(false)).State == RunStateEnum.WaitingForRunner && work.Runs.Count == 1, "a full runner is waited for");
            release.SetResult();
            await ExecutorApiTests.WaitAsync(host, first.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, second.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            await machine.DisconnectAsync().ConfigureAwait(false);
            await machine.UntilStateAsync(RunnerStateEnum.Offline, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunStateEnum.WaitingForRunner, (await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false)).State, "an offline runner is waited for");
        }

        private static async Task SubjectAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string id = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/subjects/" + id, new { runnerOnly = true }, ct).ConfigureAwait(false)).Expect(200);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "tester", new ScriptedRunnerExecutor { Models = new List<string> { "b-model", "a-model" } }, ct).ConfigureAwait(false);
            SubjectTestResponse good = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.True(good.Succeeded && good.Reply == "ready" && good.Message.Contains("tester", StringComparison.Ordinal), "test: " + good.ErrorCode + " " + good.Message);
            List<string> models = (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects.Select(m => m.Id).ToList();
            CoreAssert.Equal("a-model,b-model", String.Join(",", models), "models");
            List<string> unsaved = (await host.Admin.PostAsync("/api/v1/subjects/models", new { provider = "ollama", endpoint = "http://127.0.0.1:11434", runnerOnly = true }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects.Select(m => m.Id).ToList();
            CoreAssert.Equal("a-model,b-model", String.Join(",", unsaved), "models before a subject is saved");
            CoreAssert.Equal("runnerFailed", (await host.Admin.PostAsync("/api/v1/subjects/models", new { endpoint = "http://127.0.0.1:9/v1", runnerOnly = true, keyReference = "env:KEY" }, ct).ConfigureAwait(false)).Fails(502, "endpointFailed").Parameters["reason"], "a key of the runner that it may not send there");
            string harness = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "tested harness", access = "harness", harness = "claude" }, ct).ConfigureAwait(false);
            CoreAssert.Equal("runnerRequired", (await host.Admin.PostAsync("/api/v1/subjects/" + harness + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().ErrorCode, "a harness the runner does not allow");
            await machine.DisconnectAsync().ConfigureAwait(false);
            await machine.UntilStateAsync(RunnerStateEnum.Offline, ct).ConfigureAwait(false);
            await using RunnerMachine strict = await RunnerMachine.StartAsync(host, "strict tester", null, ct, p => p.Endpoints = new List<string> { "models.example.com" }).ConfigureAwait(false);
            SubjectTestResponse bad = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.True(!bad.Succeeded && bad.ErrorCode == RunnerErrorCodes.EndpointNotAllowed, "refused: " + bad.ErrorCode);
            CoreAssert.Equal("runnerFailed", (await host.Admin.PostAsync("/api/v1/subjects/models", new { endpoint = "http://127.0.0.1:9/v1", runnerOnly = true }, ct).ConfigureAwait(false)).Fails(502, "endpointFailed").Parameters["reason"], "models that the runner refuses to ask for");
        }
    }
}
