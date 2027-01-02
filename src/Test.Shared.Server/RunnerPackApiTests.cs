namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Runner;
    using Test.Shared.Server.Support;
    using Test.Shared.Subjects;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Pack runs on the real runner agent while links break and either side restarts.
    /// </summary>
    public static class RunnerPackApiTests
    {
        private static readonly string[] _Tasks = new string[] { "a", "b", "c", "d" };

        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerPack", "Packs on a runner", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Link", "A pack run whose link breaks in the middle does every task once", (host, ct) => TroubleAsync(host, "link", ct));
            suite.Add("RunnerRestart", "A pack run whose runner restarts repeats only what was cut off", (host, ct) => TroubleAsync(host, "runner", ct));
            suite.Add("ServerRestart", "A pack run whose server restarts does every task once", (host, ct) => ServerRestartAsync(kind, ct));
            suite.Add("Harness", "A harness of the runner works on a pack, with and without content", HarnessAsync);
            suite.Add("Only", "A run of task packs alone plans and sends no case, counts its tasks live, and lists its step while it runs", OnlyAsync);
            suite.Add("Steps", "Steps, settings and the profile decide what a run with packs does, and impossible requests are refused", StepsAsync);
            return suite.Build();
        }

        private static async Task ServerRestartAsync(TestDatabaseEnum kind, CancellationToken ct)
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            string port = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
            listener.Stop();
            // A fixed port, so that the running agent finds the server again by itself.
            await using ServerHost host = await ServerHost.StartAsync(kind, new Dictionary<string, string> { { "WAFFLE_REST_PORT", port } }, RunnerLinkApiTests.Options(), ct).ConfigureAwait(false);
            await TroubleAsync(host, "server", ct).ConfigureAwait(false);
        }

        private static async Task<List<T>> ListAsync<T>(ServerHost host, Run run, string list, CancellationToken ct) where T : class
        {
            return (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        internal static async Task<string> UploadAsync(ServerHost host, string folder, string hash, CancellationToken ct)
        {
            List<object> files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(f => (object)new { path = Path.GetRelativePath(folder, f).Replace('\\', '/'), content = Convert.ToBase64String(File.ReadAllBytes(f)), encoding = "base64" }).ToList();
            // Finder leaves such files in a folder. They are no part of a pack, on a disk or uploaded.
            files.Add(new { path = ".DS_Store", content = Convert.ToBase64String(new byte[] { 1 }), encoding = "base64" });
            string id = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "pack " + hash.Substring(0, 6) + " " + Guid.NewGuid().ToString("N"), files }, ct).ConfigureAwait(false);
            Pack pack = (await host.Admin.GetAsync("/api/v1/packs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Pack>();
            CoreAssert.Equal(hash, pack.Hash, "the hash that a runner approves");
            return id;
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, string runner, string pack, bool content, CancellationToken ct)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "output" }, runnerId = runner, packIds = new string[] { pack }, settings = new { trials = 2, variants = 1, maxRetries = 0, telemetryLevel = "full", captureContent = content } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<List<Trial>> PackTrialsAsync(ServerHost host, Run run, CancellationToken ct)
        {
            return (await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false)).Where(t => t.Dimension != "output").ToList();
        }

        private static string Outcomes(IEnumerable<TaskResult> tasks)
        {
            return String.Join(" ", tasks.OrderBy(t => t.Task, StringComparer.Ordinal).ThenBy(t => t.TrialNumber).Select(t => t.Task + t.TrialNumber + t.Outcome));
        }

        private static async Task TroubleAsync(ServerHost host, string trouble, CancellationToken ct)
        {
            // Without a shell there is no command to run.
            if (!PackBuilder.HasShell) return;
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            Directory.CreateDirectory(root);
            string log = Path.Combine(root, "work.log");
            PackBuilder builder = new PackBuilder();
            foreach (string id in _Tasks) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            string hash = builder.Save(folder);
            string go = Path.Combine(root, "go");
            // Once four tasks are through, the others wait until the trouble is over, however slow the computer is.
            string hold = "while [ ! -e '" + go + "' ] && [ \"$(grep -c ^end '" + log + "')\" -ge 4 ]; do sleep 0.05; done; ";
            // Writes a line when it begins a task and when it is through, so that repeated work can be counted. Task d is never solved.
            string script = "read x; for t in a b c d; do case \"$x\" in *\"Do $t.\"*) echo begin $t >> '" + log + "'; " + hold + "sleep 0.3; [ $t = d ] || echo done > value.txt; echo end $t >> '" + log + "';; esac; done; echo ready";
            Func<string, int> lines = start => File.Exists(log) ? File.ReadAllLines(log).Count(l => l.StartsWith(start, StringComparison.Ordinal)) : 0;
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "packs " + trouble, null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", script } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string pack = await UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "worker " + trouble, access = "command", command = "worker" }, ct).ConfigureAwait(false);
                Run run = await StartAsync(host, subject, machine.Id, pack, true, ct).ConfigureAwait(false);
                // Seen by the server while the run is running, so these are finished for the runner too.
                int finished = 0;
                for (int i = 0; i < 1200 && finished < 2; i++)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                    finished = (await PackTrialsAsync(host, run, ct).ConfigureAwait(false)).Count(t => t.Status == "graded");
                }
                CoreAssert.True(finished >= 2, "tasks are done");
                Run counted = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(counted.CompletedTrials <= (await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false)).Count(t => t.Dimension == "output"), "tasks of packs are not counted as trials of the cases: " + counted.CompletedTrials);
                CoreAssert.True(lines("end") < 8, "the trouble comes in the middle");
                int cut = 0;
                if (trouble == "link")
                {
                    using RawRunner other = await machine.IntrudeAsync(ct).ConfigureAwait(false);
                    await other.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                }
                else if (trouble == "server")
                {
                    await host.RestartAsync(ct).ConfigureAwait(false);
                }
                else
                {
                    await machine.DisconnectAsync().ConfigureAwait(false);
                    cut = lines("begin") - finished;
                    CoreAssert.True(lines("end") < 8, "the runner stopped in the middle");
                    await machine.ConnectAsync(ct).ConfigureAwait(false);
                }
                await File.WriteAllTextAsync(go, "", ct).ConfigureAwait(false);

                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                List<TaskResult> tasks = await ListAsync<TaskResult>(host, run, "tasks", ct).ConfigureAwait(false);
                CoreAssert.Equal("a1passed a2passed b1passed b2passed c1passed c2passed d1failed d2failed", Outcomes(tasks), "tasks");
                CoreAssert.True(tasks.All(t => t.PackId == pack), "the pack is the uploaded one");
                CoreAssert.True(done.Complete && done.TelemetryComplete && done.DroppedRecords == 0, "whole: " + done.Complete + " " + done.TelemetryComplete + " " + done.DroppedRecords);
                // A trial that was not graded yet is done again as a whole.
                CoreAssert.True(lines("begin") >= 8 && lines("begin") <= 8 + cut, "work that was done is not done again: " + lines("begin") + " with " + cut + " cut off and " + finished + " finished");

                // The results of tasks are in their own list. Their trials stay, so that their trace belongs to something.
                List<Trial> trials = (await PackTrialsAsync(host, run, ct).ConfigureAwait(false)).ToList();
                CoreAssert.Equal(8, trials.Count, "trials of tasks after the report");
                CoreAssert.True(tasks.All(t => trials.Single(x => x.Id == t.TrialId).CaseKey.EndsWith("/" + t.Task, StringComparison.Ordinal) && trials.Single(x => x.Id == t.TrialId).TrialNumber == t.TrialNumber), "every result names its trial");
                List<Trial> all = await ListAsync<Trial>(host, run, "trials", ct).ConfigureAwait(false);
                CoreAssert.Equal(all.Count, all.Select(t => t.Position).Distinct().Count(), "every trial has its own place");
                CoreAssert.Equal(all.Count - 8, done.TrialCount, "the run counts only trials of cases");
                List<Check> checks = await ListAsync<Check>(host, run, "checks", ct).ConfigureAwait(false);
                foreach (Trial trial in trials)
                {
                    CoreAssert.Equal(1, checks.Count(c => c.TrialId == trial.Id), "the check of a task");
                    CoreAssert.True((await host.Admin.GetAsync("/api/v1/trials/" + trial.Id + "/timeline", ct).ConfigureAwait(false)).Expect(200).Text.Contains("\"command\"", StringComparison.Ordinal), "timeline of a task");
                }
                // Scores and analytics do not change.
                CoreAssert.True((await ListAsync<RunCase>(host, run, "cases", ct).ConfigureAwait(false)).All(c => !c.CaseKey.StartsWith("pack:", StringComparison.Ordinal)), "cases are those of the report");
                CoreAssert.True(!(await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).Text.Contains("pack:", StringComparison.Ordinal), "usage counts no task");
                JsonElement latency = (await host.Admin.GetAsync("/api/v1/analytics/latency?subjectId=" + subject, ct).ConfigureAwait(false)).Expect(200).Json;
                CoreAssert.Equal(all.Count(t => t.Status == "graded") - 8, latency.GetProperty("objects").EnumerateArray().Where(g => g.GetProperty("source").GetString() == "trials").Sum(g => g.GetProperty("count").GetInt32()), "response times count no task");
                CoreAssert.Equal(hash, (await host.Admin.GetAsync("/api/v1/packs/" + pack, ct).ConfigureAwait(false)).Expect(200).As<Pack>().Hash, "the pack shows the hash that runners approve");
                List<WorkspaceCommand> commands = await ListAsync<WorkspaceCommand>(host, run, "commands", ct).ConfigureAwait(false);
                CoreAssert.Equal("8 8", commands.Count + " " + commands.Select(c => c.TrialId).Distinct().Count(), "one grading command for each trial of a task");
                List<RunPhase> phases = await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false);
                CoreAssert.True(phases.Any(p => p.Name == "packs" && p.Status == "completed") && phases.All(p => p.Status != "running"), "phases: " + String.Join(",", phases.Select(p => p.Name + " " + p.Status)));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static string Counts(Run run)
        {
            return run.CompletedPackTrials + "/" + run.PackTrials + " passed " + run.PassedPackTrials;
        }

        private static async Task OnlyAsync(ServerHost host, CancellationToken ct)
        {
            if (!PackBuilder.HasShell) return;
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            Directory.CreateDirectory(root);
            string log = Path.Combine(root, "asked.log");
            string go = Path.Combine(root, "go");
            PackBuilder builder = new PackBuilder();
            foreach (string id in new string[] { "a", "b" }) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            string hash = builder.Save(folder);
            // Task a is solved, task b is not. Every prompt is counted, and the second one waits until the test has looked.
            string script = "read x; echo asked >> '" + log + "'; [ $(grep -c asked '" + log + "') -lt 2 ] || while [ ! -e '" + go + "' ]; do sleep 0.05; done; case \"$x\" in *\"Do a.\"*) echo done > value.txt;; esac; echo ready";
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "only packs", null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", script } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string pack = await UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "worker only", access = "command", command = "worker" }, ct).ConfigureAwait(false);
                object body = new { subjectId = subject, steps = new string[] { "packs" }, runnerId = machine.Id, packIds = new string[] { pack }, settings = new { trials = 2, concurrency = 1, maxRetries = 0, limits = new { maxRequests = 100 } } };
                RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", body, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
                CoreAssert.Equal("0 0 0 0", plan.Cases + " " + plan.Trials + " " + plan.EstimatedRequests + " " + plan.Dimensions.Count, "no case is planned");
                CoreAssert.Equal("2 4 1 2 4", plan.Packs!.Tasks + " " + plan.Packs.Trials + " " + plan.Packs.Packs.Count + " " + plan.Packs.Packs[0].Tasks + " " + plan.Packs.Packs[0].Trials, "tasks and trials");
                CoreAssert.Equal(RunMessageCodes.PackTasksLeftOut, String.Join(" ", plan.Messages.Select(m => m.Code)), "warnings: nothing about cases or a judge");
                CoreAssert.True(plan.Executors.Single(o => o.RunnerId == machine.Id).Eligible, "the runner can take it");
                CoreAssert.True(plan.Settings.Any(s => s.Step == "packs" && s.Name == "trials" && s.Value == "2"), "settings of the step");

                Run run = (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                CoreAssert.True(run.CaseCount == 0 && run.TrialCount == 0 && run.PackTrials == 4 && run.Trials == 2 && run.MaxRequests == 100 && run.Name.StartsWith("worker only pack ", StringComparison.Ordinal), "the run: " + run.CaseCount + " " + run.TrialCount + " " + run.PackTrials + " " + run.Trials + " " + run.Name);
                CoreAssert.True(String.Join(",", run.Steps) == "packs" && run.RecordNames[pack].StartsWith("pack ", StringComparison.Ordinal) && run.RecordNames.ContainsKey(machine.Id), "what runs, and with what: " + String.Join(",", run.Steps) + " " + String.Join(",", run.RecordNames.Values));
                Run live = run;
                for (int i = 0; i < 1200 && live.CompletedPackTrials < 1; i++)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                    live = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
                }
                CoreAssert.Equal("1/4 passed 1", Counts(live), "counted while it runs");
                // The trace comes in messages of its own, a moment after the heartbeat.
                List<RunPhase> phases = new List<RunPhase>();
                for (int i = 0; i < 2400 && phases.Count < 1; i++)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                    phases = await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false);
                }
                CoreAssert.Equal("packs running 4", String.Join(",", phases.Select(p => p.Name + " " + p.Status + " " + p.ItemCount)), "the step is listed while it runs");
                await File.WriteAllTextAsync(go, "", ct).ConfigureAwait(false);

                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.Equal("a1passed a2passed b1failed b2failed", Outcomes(await ListAsync<TaskResult>(host, run, "tasks", ct).ConfigureAwait(false)), "tasks");
                CoreAssert.Equal("4/4 passed 2", Counts(done), "counted at the end");
                CoreAssert.Equal("packs " + ReplayProblems.NoCases, String.Join(",", done.Steps) + " " + done.ReplayBlockedBy, "still only tasks at the end");
                CoreAssert.True(!done.HasReport, "nothing to export");
                (await host.Admin.PostAsync("/api/v1/exports", new { runIds = new string[] { done.Id } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runIds", "noReport", "name", done.Name);
                CoreAssert.True(done.Complete && done.OverallScore == null && done.CompletedTrials == 0 && done.ReportHash == null, "no score");
                CoreAssert.Equal(4, File.ReadAllLines(log).Length, "prompts: only those of the tasks");
                CoreAssert.Equal("packs completed", String.Join(",", (await ListAsync<RunPhase>(host, run, "phases", ct).ConfigureAwait(false)).Select(p => p.Name + " " + p.Status)), "steps at the end");

                // A clone keeps the choice.
                Run clone = (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/clone", new { name = "again" }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                CoreAssert.Equal("4/4 passed 2", Counts(await ExecutorApiTests.WaitAsync(host, clone.Id, RunStateEnum.Completed, ct).ConfigureAwait(false)), "the clone runs only the packs too");
                CoreAssert.Equal(8, File.ReadAllLines(log).Length, "and sends no case");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static async Task StepsAsync(ServerHost host, CancellationToken ct)
        {
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            PackBuilder builder = new PackBuilder();
            foreach (string id in new string[] { "a", "b" }) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}");
            string hash = builder.Save(folder);
            try
            {
                string pack = await UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string agent = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "agent", access = "harness", harness = "claude" }, ct).ConfigureAwait(false);
                string model = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "endpoint", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
                string[] packs = new string[] { pack };
                string[] only = new string[] { "packs" };
                foreach (string path in new string[] { "/api/v1/runs", "/api/v1/runs/plan" })
                {
                    (await host.Admin.PostAsync(path, new { subjectId = agent, steps = only }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packIds");
                    (await host.Admin.PostAsync(path, new { subjectId = model, steps = only, packIds = packs }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "steps");
                    (await host.Admin.PostAsync(path, new { subjectId = agent, steps = only, packIds = packs, profile = Profile(new { a = new { enabled = false }, b = new { enabled = false } }, true) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "packIds");
                }
                async Task<string> Plan(object body)
                {
                    RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", body, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
                    return (plan.Cases > 0 ? "cases" : "none") + " " + (plan.Packs == null ? "-" : plan.Packs.Tasks + "x" + plan.Packs.Trials) + (plan.Messages.Any(m => m.Code == "noJudge") ? " noJudge" : "") + (plan.Messages.Any(m => m.Code == "nothingEnabled") ? " nothing" : "");
                }
                string[] selection = new string[] { "output" };
                CoreAssert.Equal("cases - noJudge", await Plan(new { subjectId = agent, selection = new string[] { "summarization" } }).ConfigureAwait(false), "cases that need a judge");
                CoreAssert.Equal("cases -", await Plan(new { subjectId = agent, selection }).ConfigureAwait(false), "without packs");
                CoreAssert.Equal("cases 2x6", await Plan(new { subjectId = agent, selection, packIds = packs }).ConfigureAwait(false), "packs beside the cases");
                CoreAssert.Equal("cases 2x6", await Plan(new { subjectId = agent, selection, packIds = packs, steps = new string[] { "behavior", "packs" } }).ConfigureAwait(false), "both named");
                CoreAssert.Equal("cases 2x6", await Plan(new { subjectId = agent, selection, packIds = packs, profile = Profile(new { }, false) }).ConfigureAwait(false), "a pack that the request names runs although the profile turns the step off");
                CoreAssert.Equal("none 1x5", await Plan(new { subjectId = agent, packIds = packs, steps = only, profile = Profile(new { a = new { trials = 5 }, b = new { enabled = false } }, true) }).ConfigureAwait(false), "settings of single tasks");
                object off = new { schemaVersion = "1.0", name = "no cases", defaults = new { }, steps = new { behavior = new { enabled = false } } };
                CoreAssert.Equal("none 2x6", await Plan(new { subjectId = agent, packIds = packs, profile = off, settings = new { trials = 3 } }).ConfigureAwait(false), "a profile without cases");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static object Profile(object tasks, bool enabled)
        {
            string text = ServerJson.Serialize(tasks).Replace("\"a\":", "\"PACK/a\":", StringComparison.Ordinal).Replace("\"b\":", "\"PACK/b\":", StringComparison.Ordinal).Replace("PACK", "small", StringComparison.Ordinal);
            return new { schemaVersion = "1.0", name = "tasks", defaults = new { }, steps = new { packs = new { enabled, tasks = JsonDocument.Parse(text).RootElement.Clone() } } };
        }

        private static async Task HarnessAsync(ServerHost host, CancellationToken ct)
        {
            if (!PackBuilder.HasShell) return;
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            // The fake harness writes the prompt to a file in its folder. The second task asks for something else.
            string hash = new PackBuilder().Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q Do.a fake-output.txt") + "]}").Task("b", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q Do.a fake-output.txt") + "]}").Save(folder);
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "harness", null, ct, p =>
                {
                    p.Harnesses = new List<RunnerHarnessRule> { new RunnerHarnessRule { Name = "fake", ExecutablePath = FakeHarnessPaths.Dll(), Arguments = new List<string> { "--behavior", "write-file" } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string pack = await UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "fake harness", access = "harness", harness = "fake", model = "m" }, ct).ConfigureAwait(false);
                foreach (bool content in new bool[] { true, false })
                {
                    Run run = await StartAsync(host, subject, machine.Id, pack, content, ct).ConfigureAwait(false);
                    Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                    List<TaskResult> tasks = await ListAsync<TaskResult>(host, run, "tasks", ct).ConfigureAwait(false);
                    CoreAssert.Equal("a1passed a2passed b1failed b2failed", Outcomes(tasks), "tasks");
                    CoreAssert.True(done.TelemetryComplete && done.DroppedRecords == 0, "whole");
                    List<FileChange> changes = await ListAsync<FileChange>(host, run, "file-changes", ct).ConfigureAwait(false);
                    CoreAssert.True(changes.Count(c => c.Path == "fake-output.txt") >= 4, "what the harness wrote: " + String.Join(",", changes.Select(c => c.Path)));
                    CoreAssert.True((await ListAsync<WorkspaceCommand>(host, run, "commands", ct).ConfigureAwait(false)).Count >= 4, "commands of the graders");
                }

                // A harness that the owner did not allow.
                string unknown = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "other harness", access = "harness", harness = "codex", model = "m" }, ct).ConfigureAwait(false);
                ApiReply reply = await host.Admin.PostAsync("/api/v1/runs", new { subjectId = unknown, selection = new string[] { "output" }, runnerId = machine.Id, packIds = new string[] { pack } }, ct).ConfigureAwait(false);
                ErrorResponse refusal = reply.Fails(409, "noExecutor");
                CoreAssert.Equal("harnessNotAllowed|waffle runner allow harness codex|" + (string?)refusal.Parameters["runner"], (string?)refusal.Parameters["reason"] + "|" + (string?)refusal.Parameters["remedy"] + "|" + (string?)refusal.Parameters["runner"], "reason and remedy");
                CoreAssert.True(refusal.Message.EndsWith("waffle runner allow harness codex", StringComparison.Ordinal), refusal.Message);
                string evil = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "evil", access = "command", command = "x; rm -rf ~" }, ct).ConfigureAwait(false);
                reply = await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = evil, selection = new string[] { "output" }, runnerId = machine.Id }, ct).ConfigureAwait(false);
                RunExecutorOption option = reply.Expect(200).As<RunPlanResponse>().Executors.Single(o => o.Executor == "runner");
                CoreAssert.Equal("commandNotAllowed|waffle runner allow command <name> --command <file>", option.Reason + "|" + option.Remedy, "a name cannot add a command");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
