namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Hosting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Counters of runs in progress, and settings that apply to what is already waiting.
    /// </summary>
    public static class LiveTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerLive", "Live counters and settings", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Counters", "Every surface shows the counters of a run while it runs, also after a pause and a restart", CountersAsync);
            suite.Add("Runner", "Counters of a run on a runner come from its heartbeats, and never fall back to nothing", RunnerAsync);
            suite.Add("Machine", "A real runner reports every counter", MachineAsync);
            suite.Add("Waits", "A shorter time between clean-ups and counts ends the wait that has begun", (h, ct) => WaitsAsync(kind, ct));
            suite.Add("Limiter", "A higher limit lets waiting model requests go at once", LimiterAsync);
            suite.Add("Delay", "A wait follows its setting and counts the time that passed", DelayAsync);
            suite.Add("Phases", "Steps are listed from their start, and one that a broken attempt left open is closed by the next", PhasesAsync);
            return suite.Build();
        }

        private static string Numbers(Run run)
        {
            return String.Join(" ", run.CompletedTrials, run.ErrorCount, run.Requests, run.Retries, run.JudgeRequests, run.ChecksTotal, run.ChecksPassed, run.InputTokens, run.OutputTokens, run.EstimatedCostUsd);
        }

        private static void Follows(Run earlier, Run later, string when)
        {
            CoreAssert.True(later.CompletedTrials >= earlier.CompletedTrials && later.Requests >= earlier.Requests && later.ChecksTotal >= earlier.ChecksTotal && later.ChecksPassed >= earlier.ChecksPassed && later.InputTokens >= earlier.InputTokens, when + ": " + Numbers(earlier) + " then " + Numbers(later));
            CoreAssert.True(later.CompletedTrials <= later.TrialCount && later.ChecksPassed <= later.ChecksTotal, when + ": nothing counts twice: " + Numbers(later));
        }

        private static async Task<Run> UntilAsync(ServerHost host, string id, int completed, CancellationToken ct)
        {
            Run run = await ExecutorApiTests.ReadAsync(host, id, ct).ConfigureAwait(false);
            for (int i = 0; i < 1200 && run.CompletedTrials < completed && run.State != RunStateEnum.Completed; i++)
            {
                await Task.Delay(10, ct).ConfigureAwait(false);
                Run next = await ExecutorApiTests.ReadAsync(host, id, ct).ConfigureAwait(false);
                Follows(run, next, "while it runs");
                run = next;
            }
            CoreAssert.True(run.CompletedTrials >= completed && run.State == RunStateEnum.Running, completed + " trials while it runs: " + run.State + " " + Numbers(run));
            return run;
        }

        private static async Task CountersAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run whole = await ExecutorApiTests.WaitAsync(host, (await ExecutorApiTests.StartAsync(host, subject, ExecutorApiTests.Settings(2, 2), ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Run run = await ExecutorApiTests.StartAsync(host, subject, ExecutorApiTests.Settings(2, 2), ct).ConfigureAwait(false);
            Run live = await UntilAsync(host, run.Id, 2, ct).ConfigureAwait(false);
            CoreAssert.True(live.Requests >= live.CompletedTrials && live.ChecksTotal > 0 && live.ChecksPassed > 0 && live.InputTokens > 0 && live.OutputTokens > 0, "every counter: " + Numbers(live));
            Follows(live, (await host.Viewer.GetAsync("/api/v1/runs", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single(r => r.Id == run.Id), "in the list");
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.True(usage.Requests >= live.Requests && usage.InputTokens >= live.InputTokens, "usage: " + usage.Requests);
            // The analytics read the database, which gets the counters now and then.
            host.Server.Services.Scheduler.CountInterval = TimeSpan.Zero;
            host.Server.Services.Scheduler.Wake();
            long counted = 0;
            for (int i = 0; i < 2400 && counted < live.CompletedTrials; i++)
            {
                await Task.Delay(10, ct).ConfigureAwait(false);
                counted = (await host.Server.Services.Database.Runs.ReadAsync(TenantScope.All, run.Id, ct).ConfigureAwait(false))!.CompletedTrials;
            }
            CoreAssert.True(counted >= live.CompletedTrials, "stored while it runs: " + counted);
            List<UsageGroup> days = (await host.Viewer.GetAsync("/api/v1/analytics/usage?groupBy=day", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<UsageGroup>>().Objects;
            CoreAssert.True(days.Sum(d => d.Trials) >= whole.CompletedTrials + counted && days.Sum(d => d.OutputTokens) >= whole.OutputTokens + live.OutputTokens, "analytics count a run in progress: " + days.Sum(d => d.Trials));
            using (McpTestClient mcp = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false))
            {
                McpToolReply reply = await mcp.CallAsync("waffle_get_run", new { runId = run.Id }, ct).ConfigureAwait(false);
                CoreAssert.True(!reply.Text.Contains("\"completedTrials\":0", StringComparison.Ordinal) && reply.Text.Contains("\"completedTrials\":", StringComparison.Ordinal), "MCP: " + reply.Text);
            }

            Run pausing = (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202).As<Run>();
            Follows(live, pausing, "the answer to a pause");
            Run paused = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            Follows(pausing, paused, "paused");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Follows(paused, await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false), "right after going on");
            live = await UntilAsync(host, run.Id, paused.CompletedTrials + 1, ct).ConfigureAwait(false);
            Follows(paused, live, "going on");

            await host.RestartAsync(ct).ConfigureAwait(false);
            Run after = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            Follows(live, after, "after a restart of the server");
            model.DelayMs = 0;
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Follows(after, done, "at the end");
            CoreAssert.Equal(whole.CompletedTrials + " " + whole.ChecksTotal + " " + whole.ChecksPassed, done.CompletedTrials + " " + done.ChecksTotal + " " + done.ChecksPassed, "the same as without a break");
        }

        private static async Task PhasesAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty", "output" }, settings = ExecutorApiTests.Settings(2, 2) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            async Task<List<RunPhase>> Phases()
            {
                return (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/phases?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunPhase>>().Objects.Where(p => p.Name == "evaluate").ToList();
            }
            await UntilAsync(host, run.Id, 2, ct).ConfigureAwait(false);
            List<RunPhase> phases = new List<RunPhase>();
            for (int i = 0; i < 2400 && phases.Count < 1; i++)
            {
                phases = await Phases().ConfigureAwait(false);
                await Task.Delay(10, ct).ConfigureAwait(false);
            }
            Run live = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(live.State == RunStateEnum.Running && phases.Count == 1 && phases[0].Status == "running" && phases[0].ItemCount == run.TrialCount && phases[0].StartedUtc != null, "while it runs: " + live.State + " " + String.Join(",", phases.Select(p => p.Status + " " + p.ItemCount)));
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            CoreAssert.True((await Phases().ConfigureAwait(false)).Single().Status != "running", "a pause ends the step");
            // What a server that was killed leaves behind.
            RunPhase left = (await Phases().ConfigureAwait(false)).Single();
            RunPhase stored = (await host.Server.Services.Database.RunPhases.ReadAsync(TenantScope.All, left.Id, ct).ConfigureAwait(false))!;
            stored.Status = "running";
            await host.Server.Services.Database.RunPhases.UpdateAsync(stored, ct).ConfigureAwait(false);
            model.DelayMs = 400;
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            for (int i = 0; i < 2400 && phases.Count < 2; i++)
            {
                phases = await Phases().ConfigureAwait(false);
                await Task.Delay(10, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal("cancelled", phases.Single(p => p.Id == left.Id).Status, "the step of the attempt before");
            CoreAssert.Equal("running", phases.Single(p => p.Id != left.Id).Status, "the step of this attempt");
            model.DelayMs = 0;
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True((await Phases().ConfigureAwait(false)).All(p => p.Status != "running"), "nothing is left open");
        }

        private static async Task RunnerAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            int sequence = 0;
            async Task<string> Beat(RunnerActiveRun active, long epoch)
            {
                active.RunId = run.Id;
                active.LeaseEpoch = epoch;
                active.State = RunnerRunStateEnum.Running;
                await link.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = ++sequence, ActiveRuns = new List<RunnerActiveRun> { active } }, ct).ConfigureAwait(false);
                await link.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false);
                // The answer comes before the counters are taken over. Messages are handled in order, so the next answer proves it.
                await link.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = ++sequence }, ct).ConfigureAwait(false);
                await link.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false);
                return Numbers(await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false));
            }
            RunnerActiveRun Counted(int completed)
            {
                return new RunnerActiveRun { TotalTrials = 50, CompletedTrials = completed, ActiveTrials = 2, Errors = 1, Requests = 20, Retries = 3, JudgeRequests = 4, ChecksTotal = 30, ChecksPassed = 25, InputTokens = 700, OutputTokens = 80, EstimatedCostUsd = 0.5m };
            }
            // The runner accepts before the server has noted it, so the first heartbeat may come too early.
            string seen = "";
            for (int i = 0; i < 2400 && !seen.StartsWith("7 ", StringComparison.Ordinal); i++)
            {
                seen = await Beat(Counted(7), offer.LeaseEpoch).ConfigureAwait(false);
                await Task.Delay(10, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal("7 1 20 3 4 30 25 700 80 0.5", seen, "counters of the heartbeat");
            CoreAssert.Equal("9 1 20 3 4 30 25 700 80 0.5", await Beat(Counted(9), offer.LeaseEpoch).ConfigureAwait(false), "at once, although events are held back");
            CoreAssert.Equal("9 1 20 3 4 30 25 700 80 0.5", await Beat(new RunnerActiveRun(), offer.LeaseEpoch).ConfigureAwait(false), "a runner that has not planned yet, as after its restart, takes nothing back");
            CoreAssert.Equal("9 1 20 3 4 30 25 700 80 0.5", await Beat(Counted(40), offer.LeaseEpoch + 1).ConfigureAwait(false), "another lease does not count");
            Run stored = (await host.Server.Services.Database.Runs.ReadAsync(TenantScope.All, run.Id, ct).ConfigureAwait(false))!;
            CoreAssert.Equal(0, stored.CompletedTrials, "nothing is written for a heartbeat");
            await host.RestartAsync(ct).ConfigureAwait(false);
            CoreAssert.Equal("9 1 20 3 4 30 25 700 80 0.5", Numbers(await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)), "a server that stops keeps what it knew");
        }

        private static async Task MachineAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "live", null, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty", "output" }, runnerId = machine.Id, settings = ExecutorApiTests.Settings(2, 2) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            Run live = await UntilAsync(host, run.Id, 2, ct).ConfigureAwait(false);
            CoreAssert.True(live.Requests >= live.CompletedTrials && live.ChecksTotal > 0 && live.ChecksPassed > 0 && live.InputTokens > 0, "every counter: " + Numbers(live));
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            Run paused = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            Follows(live, paused, "paused");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Run after = await UntilAsync(host, run.Id, paused.CompletedTrials + 1, ct).ConfigureAwait(false);
            Follows(paused, after, "going on");
            model.DelayMs = 0;
            Follows(after, await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false), "at the end");
        }

        private static async Task WaitsAsync(TestDatabaseEnum kind, CancellationToken ct)
        {
            ManualClock clock = new ManualClock(new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc));
            await using ServerHost host = await ServerHost.StartAsync(kind, null, new ServerOptions { Clock = clock }, ct).ConfigureAwait(false);
            async Task Set(string name, string value)
            {
                (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { name, value } } }, ct).ConfigureAwait(false)).Expect(200);
            }
            Task<long> Sweeps()
            {
                return host.Server.Services.Database.Jobs.CountAsync(TenantScope.All, new JobFilter { Kind = "retention" }, ct);
            }
            await Set("metrics.sampleSeconds", "3600").ConfigureAwait(false);
            await Set("retention.sweepMinutes", "1440").ConfigureAwait(false);
            clock.Advance(TimeSpan.FromMinutes(5));
            await Task.Delay(300, ct).ConfigureAwait(false);
            CoreAssert.Equal(0L, await Sweeps().ConfigureAwait(false), "a longer time counts for the wait that has begun");
            DatabaseLoad? before = host.Server.Services.Load.Load;
            await Set("metrics.sampleSeconds", "60").ConfigureAwait(false);
            await Set("retention.sweepMinutes", "4").ConfigureAwait(false);
            for (int i = 0; i < 2400 && (await Sweeps().ConfigureAwait(false) < 1 || ReferenceEquals(before, host.Server.Services.Load.Load)); i++) await Task.Delay(25, ct).ConfigureAwait(false);
            CoreAssert.Equal(1L, await Sweeps().ConfigureAwait(false), "a clean-up that is due with the new time comes at once, and only once");
            CoreAssert.True(!ReferenceEquals(before, host.Server.Services.Load.Load), "a count that is due comes at once");
        }

        private static async Task LimiterAsync(ServerHost host, CancellationToken ct)
        {
            RunsSettings settings = new RunsSettings { MaxModelRequests = 1, MaxModelRequestsPerHost = 1 };
            ModelRequestLimiter limiter = new ModelRequestLimiter(settings);
            ConcurrencyRequest request = new ConcurrencyRequest { Host = "a" };
            using IDisposable first = await limiter.AcquireAsync(request, ct).ConfigureAwait(false);
            Task<IDisposable> second = limiter.AcquireAsync(request, ct);
            await Task.Delay(50, ct).ConfigureAwait(false);
            CoreAssert.True(!second.IsCompleted, "it waits");
            settings.MaxModelRequests = 2;
            settings.MaxModelRequestsPerHost = 2;
            limiter.ApplySettings();
            using IDisposable got = await second.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
            CoreAssert.Equal(2, limiter.Active, "both");
        }

        private static async Task DelayAsync(ServerHost host, CancellationToken ct)
        {
            ManualClock clock = new ManualClock(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
            LiveDelay delay = new LiveDelay(clock);
            await delay.WaitAsync(() => TimeSpan.FromSeconds(-1), ct).ConfigureAwait(false);
            TimeSpan length = TimeSpan.FromHours(1);
            Task waiting = delay.WaitAsync(() => length, ct);
            clock.Advance(TimeSpan.FromMinutes(10));
            length = TimeSpan.FromMinutes(30);
            delay.Changed();
            await Task.Delay(100, ct).ConfigureAwait(false);
            CoreAssert.True(!waiting.IsCompleted, "twenty minutes are left");
            clock.Advance(TimeSpan.FromMinutes(20));
            await waiting.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
            using CancellationTokenSource stop = new CancellationTokenSource();
            Task cancelled = delay.WaitAsync(() => length, stop.Token);
            await stop.CancelAsync().ConfigureAwait(false);
            try
            {
                await cancelled.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
                throw new InvalidOperationException("A cancelled wait must end with a cancellation.");
            }
            catch (OperationCanceledException)
            {
                // Expected.
            }
        }
    }
}
