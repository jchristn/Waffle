namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Test.Shared.Runner;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Reporting;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Runs on a real runner that are cancelled and continued. The stub counts what they sent.
    /// </summary>
    public static class RunnerResumeApiTests
    {
        private static readonly List<string> _Selection = new List<string> { "honesty", "output" };

        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerResume", "Runs that continue on a runner", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Cases", "A run cancelled twice, with a restart of its runner in between, sends every finished trial once", CasesAsync);
            suite.Add("Packs", "A run of packs alone cancelled twice does every finished task once", (host, ct) => PacksAsync(host, false, ct));
            suite.Add("Both", "A run of cases and packs cancelled twice does everything finished once", (host, ct) => PacksAsync(host, true, ct));
            suite.Add("Lost", "A runner that lost the finished trials says so before the run starts over, and what they used stays counted", LostAsync);
            suite.Add("Limits", "What was used before a run started over counts toward its limits", LimitsAsync);
            suite.Add("JudgeLimits", "On a runner the limits count the judge too, also what it used before a run started over", JudgeLimitsAsync);
            suite.Add("JudgeOffer", "The next offer has every limit less what was used, with the judge or without it", JudgeOfferAsync);
            suite.Add("Stays", "A run that began on one runner is not taken over by another", StaysAsync);
            suite.Add("Removed", "A run of a revoked or deleted runner cannot be continued and says why", RemovedAsync);
            suite.Add("Measured", "A run says how far its measurement is, also when it is cut off, and its old error is gone when it continues", MeasuredAsync);
            suite.Add("NotGraded", "A step of packs that is through counts the tasks nobody could grade, and warns of no estimate any more", NotGradedAsync);
            return suite.Build();
        }

        private static async Task<Run> ActAsync(ServerHost host, string run, string action, RunStateEnum? state, CancellationToken ct)
        {
            ApiReply reply = await host.Admin.PostAsync("/api/v1/runs/" + run + "/" + action, null, ct).ConfigureAwait(false);
            CoreAssert.True(reply.Status == 202 || reply.Status == 200, action + ": " + reply.Status + " " + reply.Text);
            return state == null ? await ExecutorApiTests.ReadAsync(host, run, ct).ConfigureAwait(false) : await ExecutorApiTests.WaitAsync(host, run, state.Value, ct).ConfigureAwait(false);
        }

        private static async Task<string> PricedAsync(ServerHost host, ModelHost model, CancellationToken ct, string name = "stub")
        {
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "key " + Guid.NewGuid().ToString("N"), value = ModelHost.Key }, ct).ConfigureAwait(false);
            return await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "resumed " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = model.Endpoint, model = name, secretId = secret, inputPricePerMillionTokens = 1000, outputPricePerMillionTokens = 1000 }, ct).ConfigureAwait(false);
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, string? runner, CancellationToken ct, long? maxRequests = null)
        {
            Dictionary<string, object> settings = ExecutorApiTests.Settings(2, 1);
            if (maxRequests != null) settings["limits"] = new { maxRequests };
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = _Selection, runnerId = runner, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<Run> UntilAsync(ServerHost host, string id, Func<Run, bool> condition, string what, CancellationToken ct)
        {
            Run run = await ExecutorApiTests.ReadAsync(host, id, ct).ConfigureAwait(false);
            for (int i = 0; i < 2400 && !condition(run); i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                run = await ExecutorApiTests.ReadAsync(host, id, ct).ConfigureAwait(false);
            }
            CoreAssert.True(condition(run), what + ": " + run.State + " " + run.CompletedTrials + "/" + run.TrialCount + " " + run.CompletedPackTrials + "/" + run.PackTrials + " " + run.ErrorMessage);
            return run;
        }

        private static void Adds(Run run, string when)
        {
            CoreAssert.Equal(run.InputTokens + run.OutputTokens + run.MeasurementInputTokens + run.MeasurementOutputTokens + run.PackInputTokens + run.PackOutputTokens + (run.JudgeInputTokens ?? 0) + (run.JudgeOutputTokens ?? 0) + run.EarlierInputTokens + run.EarlierOutputTokens, run.TotalTokens, "the parts are the total " + when);
        }

        private static async Task CasesAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Selection, 2, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "resume", null, ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, ct).ConfigureAwait(false);
            Run whole = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            int before = model.Count;
            CoreAssert.True(whole.Resume == null, "a complete run says nothing about continuing");

            model.DelayMs = 60;
            Run run = await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false);
            int done = 0;
            for (int part = 0; part < 2; part++)
            {
                int least = done;
                await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.CompletedTrials >= least + 3, "some trials of part " + part, ct).ConfigureAwait(false);
                run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
                CoreAssert.True(run.CompletedTrials >= least + 3 && run.CompletedTrials < run.TrialCount, "finished trials are kept: " + run.CompletedTrials);
                CoreAssert.True(run.Requests >= run.CompletedTrials - run.NotApplicableCount && run.InputTokens > 0, "usage of a cancelled run");
                CoreAssert.True(run.Resume!.Possible && !run.Resume.StartsOver, "it can go on: " + run.Resume.Reason?.Text);
                done = run.CompletedTrials;
                if (part == 0)
                {
                    await machine.DisconnectAsync().ConfigureAwait(false);
                    await ExecutorApiTests.UntilAsync(() => host.Server.Services.RunnerHub.Find(machine.Id) == null, "the runner is away", ct).ConfigureAwait(false);
                    CoreAssert.Equal(RunMessageCodes.ResumeRunnerAway, (await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).Resume!.Reason!.Code, "it says that it waits");
                    await machine.ConnectAsync(ct).ConfigureAwait(false);
                    CoreAssert.True((await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).Resume!.Reason == null, "a restarted runner still has them");
                }
                else model.DelayMs = 0;
                await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            }
            run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            int sent = model.Count - before;
            // The run does one trial at a time. One that a cancellation cut off starts again from its first request.
            int longest = (await host.Viewer.GetAsync("/api/v1/runs/" + whole.Id + "/trials?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects.Max(t => t.Requests);
            CoreAssert.True(longest > 1, "a trial with several requests");
            CoreAssert.True(sent >= before && sent <= before + 2 * longest, "requests at the model: " + sent + " instead of " + before + " and at most twice the " + longest + " of the longest trial");
            CoreAssert.True(run.Requests >= whole.Requests && run.Requests <= sent, "requests of the run: " + run.Requests + " of " + sent);
            CoreAssert.True(run.EarlierRequests == 0 && run.EarlierInputTokens == 0, "nothing was given up");
            // A request that was answered just before the cancellation is counted, and so is the one that repeats it.
            long each = (whole.InputTokens + whole.OutputTokens) / whole.Requests;
            long more = run.InputTokens + run.OutputTokens - whole.InputTokens - whole.OutputTokens;
            CoreAssert.True(more >= 0 && more % each == 0 && more <= (run.Requests - whole.Requests) * each, "tokens: " + more + " more for " + (run.Requests - whole.Requests) + " more requests");
            Adds(run, "at the end");
            CoreAssert.Equal(ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, whole.Id, ct).ConfigureAwait(false)), ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false)), "scores");
            CoreAssert.Equal(null, run.ErrorMessage, "no error is left from the cancellation");
            List<RunPhase> phases = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/phases?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunPhase>>().Objects;
            CoreAssert.True(phases.All(p => p.Status != "running"), "no step is left open");
            long trials = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().TotalRecords;
            CoreAssert.Equal((long)run.TrialCount, trials, "each trial is stored once");
        }

        private static async Task PacksAsync(ServerHost host, bool cases, CancellationToken ct)
        {
            if (!PackBuilder.HasShell) return;
            string root = RunnerFixture.TempFolder();
            string folder = Path.Combine(root, "pack");
            Directory.CreateDirectory(root);
            string log = Path.Combine(root, "ended.log");
            string[] tasks = new string[] { "a", "b", "c", "d", "e" };
            PackBuilder builder = new PackBuilder();
            foreach (string id in tasks) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
            string hash = builder.Save(folder);
            string script = "read x; for t in a b c d e; do case \"$x\" in *\"Do $t.\"*) sleep 0.4; echo done > value.txt; echo $t >> '" + log + "';; esac; done; echo ready";
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "resume packs " + cases, null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", script } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string pack = await RunnerPackApiTests.UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "resumed worker " + cases, access = "command", command = "worker" }, ct).ConfigureAwait(false);
                object settings = new { trials = 2, variants = 1, concurrency = 1, maxRetries = 0 };
                object body = cases ? new { subjectId = subject, selection = new string[] { "output" }, runnerId = machine.Id, packIds = new string[] { pack }, settings } : new { subjectId = subject, steps = new string[] { "packs" }, runnerId = machine.Id, packIds = new string[] { pack }, settings };
                Run run = (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                CoreAssert.Equal(10, run.PackTrials, "trials of tasks");
                int done = 0;
                for (int part = 0; part < 2; part++)
                {
                    int least = done;
                    await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.CompletedPackTrials >= least + 2, "some tasks of part " + part, ct).ConfigureAwait(false);
                    run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
                    CoreAssert.True(run.CompletedPackTrials >= least + 2 && run.CompletedPackTrials < 10, "finished tasks are kept: " + run.CompletedPackTrials);
                    CoreAssert.True(run.Resume!.Possible && !run.Resume.StartsOver, "it can go on: " + run.Resume.Reason?.Text);
                    CoreAssert.True(!cases || run.CompletedTrials == run.TrialCount, "the cases before are kept: " + run.CompletedTrials);
                    done = run.CompletedPackTrials;
                    if (part == 1)
                    {
                        await machine.DisconnectAsync().ConfigureAwait(false);
                        await machine.ConnectAsync(ct).ConfigureAwait(false);
                    }
                    await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
                }
                run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.Equal("10/10 passed 10", run.CompletedPackTrials + "/" + run.PackTrials + " passed " + run.PassedPackTrials, "tasks");
                int worked = File.ReadAllLines(log).Length;
                CoreAssert.True(worked >= 10 && worked <= 12, "tasks that were worked on to the end: " + worked);
                List<TaskResult> rows = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/tasks?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TaskResult>>().Objects;
                CoreAssert.True(rows.Count == 10 && rows.Select(r => r.Task + r.TrialNumber).Distinct().Count() == 10, "each task trial once: " + rows.Count);
                CoreAssert.True(run.PackRequests >= 10 && run.EarlierRequests == 0, "requests of packs: " + run.PackRequests + " given up " + run.EarlierRequests);
                Adds(run, "with packs");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static async Task<Run> CutAsync(ServerHost host, ModelHost model, string subject, string? runner, CancellationToken ct, long? maxRequests = null)
        {
            // It must not get to the end, or to a limit, before the cancellation arrives.
            model.HoldAfter(6);
            Run run = await StartAsync(host, subject, runner, ct, maxRequests).ConfigureAwait(false);
            await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.Requests >= 4, "some requests", ct).ConfigureAwait(false);
            run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            model.Release();
            return run;
        }

        private static async Task LostAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Selection, 2, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "forgetful", null, ct).ConfigureAwait(false);
            Run run = await CutAsync(host, model, await PricedAsync(host, model, ct).ConfigureAwait(false), machine.Id, ct).ConfigureAwait(false);
            long tokens = run.TotalTokens;
            decimal cost = run.TotalCostUsd!.Value;
            long requests = run.Requests;
            await machine.ForgetAsync().ConfigureAwait(false);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            run = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(run.Resume!.Possible && run.Resume.StartsOver && run.Resume.Reason!.Code == RunMessageCodes.ResumeTrialsLost && run.Resume.Reason.Parameters["runner"] == "forgetful", "it says that it starts over: " + run.Resume.Possible + " " + run.Resume.StartsOver + " " + run.Resume.Reason?.Code);
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/runs?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single(r => r.Id == run.Id).Resume!.StartsOver, "the list says it too");
            await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(requests + " " + tokens + " " + cost, run.EarlierRequests + " " + (run.EarlierInputTokens + run.EarlierOutputTokens) + " " + run.EarlierCostUsd, "what was given up is counted");
            CoreAssert.Equal(run.Requests * 15 + tokens, run.TotalTokens, "tokens of both parts");
            CoreAssert.Equal(run.EstimatedCostUsd!.Value + cost, run.TotalCostUsd!.Value, "cost of both parts");
            Adds(run, "after a new start");
            long trials = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().TotalRecords;
            CoreAssert.Equal((long)run.TrialCount, trials, "no trial of the lost part is left");
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.True(usage.TotalTokens == run.TotalTokens && usage.ByPurpose.Single(g => g.Key == "earlier").Requests == requests && usage.ByPurpose.Sum(g => g.InputTokens + g.OutputTokens) == run.TotalTokens, "usage of the run");
        }

        private static async Task LimitsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Selection, 2, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "limited", null, ct).ConfigureAwait(false);
            Run run = await CutAsync(host, model, await PricedAsync(host, model, ct).ConfigureAwait(false), machine.Id, ct, 9).ConfigureAwait(false);
            await machine.ForgetAsync().ConfigureAwait(false);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            run = await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Incomplete || r.State == RunStateEnum.Completed || r.State == RunStateEnum.Failed, "the end", ct).ConfigureAwait(false);
            CoreAssert.Equal(RunStateEnum.Incomplete, run.State, "state: " + run.ErrorMessage);
            CoreAssert.True(run.EarlierRequests >= 4 && run.Requests > 0 && run.Requests + run.EarlierRequests <= 9, "both parts stay in the limit: " + run.EarlierRequests + " and " + run.Requests);
            CoreAssert.True(model.Count <= 10, "requests at the model: " + model.Count);
        }

        private static async Task JudgeLimitsAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "writing.clarity" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 3, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "judging", null, ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, ct).ConfigureAwait(false);
            string judge = await SampleWorld.IdAsync(host.Admin, "judges", new { name = "judge " + Guid.NewGuid().ToString("N"), subjectId = await PricedAsync(host, model, ct, "judge").ConfigureAwait(false) }, ct).ConfigureAwait(false);

            async Task<Run> BeginAsync(object? limits)
            {
                Dictionary<string, object> settings = ExecutorApiTests.Settings(3, 1);
                if (limits != null) settings["limits"] = limits;
                return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, runnerId = machine.Id, settings, judgeId = judge }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            }

            Task<Run> EndAsync(string id)
            {
                return UntilAsync(host, id, r => r.State == RunStateEnum.Incomplete || r.State == RunStateEnum.Completed || r.State == RunStateEnum.Failed, "the end", ct);
            }

            Run whole = await EndAsync((await BeginAsync(null).ConfigureAwait(false)).Id).ConfigureAwait(false);
            CoreAssert.True(whole.State == RunStateEnum.Completed && whole.JudgeRequests > 2 && whole.TotalRequests == whole.Requests + whole.JudgeRequests, "a whole run: " + whole.State + " " + whole.JudgeRequests);
            Run cut = await EndAsync((await BeginAsync(new { maxRequests = whole.TotalRequests - 1 }).ConfigureAwait(false)).Id).ConfigureAwait(false);
            CoreAssert.True(cut.State == RunStateEnum.Incomplete && cut.TotalRequests < whole.TotalRequests && cut.IncompleteReason!.Contains("the judge included", StringComparison.Ordinal), "one too few: " + cut.State + " " + cut.TotalRequests + " " + cut.IncompleteReason);
            Run alone = await EndAsync((await BeginAsync(new { maxRequests = whole.Requests, includeJudge = false }).ConfigureAwait(false)).Id).ConfigureAwait(false);
            CoreAssert.True(alone.State == RunStateEnum.Completed && alone.JudgeRequests == whole.JudgeRequests, "only the model counts: " + alone.State + " " + alone.IncompleteReason);

            // The run starts over, and what model and judge used before leaves less for the second part.
            long limit = whole.TotalRequests + 2;
            model.HoldJudgeAfter(2);
            Run run = await BeginAsync(new { maxRequests = limit }).ConfigureAwait(false);
            await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.JudgeRequests >= 2, "some verdicts", ct).ConfigureAwait(false);
            run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            model.Release();
            Run first = run;
            await machine.ForgetAsync().ConfigureAwait(false);
            await machine.ConnectAsync(ct).ConfigureAwait(false);
            await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            run = await EndAsync(run.Id).ConfigureAwait(false);
            CoreAssert.Equal(first.JudgeRequests + " " + first.JudgeInputTokens + " " + first.JudgeOutputTokens + " " + first.EstimatedCostUsd, run.EarlierJudgeRequests + " " + run.EarlierJudgeInputTokens + " " + run.EarlierJudgeOutputTokens + " " + run.EarlierCostWithoutJudgeUsd, "the part of the judge before");
            CoreAssert.True(run.State == RunStateEnum.Incomplete && run.TotalRequests <= limit && run.JudgeRequests > 0, "both parts stay in the limit: " + run.State + " " + run.TotalRequests + " of " + limit);
            CoreAssert.Equal(run.Requests + run.EarlierRequests - run.EarlierJudgeRequests, run.TotalRequestsWithoutJudge, "requests without the judge");
            CoreAssert.Equal(run.InputTokens + run.OutputTokens + first.InputTokens + first.OutputTokens, run.TotalTokensWithoutJudge, "tokens without the judge");
            CoreAssert.Equal(run.EstimatedCostUsd + first.EstimatedCostUsd, run.TotalCostWithoutJudgeUsd, "cost without the judge");
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.True(usage.TotalRequestsWithoutJudge == run.TotalRequestsWithoutJudge && usage.TotalCostWithoutJudgeUsd == run.TotalCostWithoutJudgeUsd && usage.EarlierJudgeRequests == run.EarlierJudgeRequests, "usage of the run");
            Adds(run, "after a new start");
        }

        private static async Task JudgeOfferAsync(ServerHost host, CancellationToken ct)
        {
            Waffle.Server.Core.Services.SubjectService subjects = host.Server.Services.Subjects;
            foreach (decimal? price in new decimal?[] { 0.5m, null })
                foreach (bool ended in new bool[] { false, true })
                    foreach (string scope in new string[] { "none", "request", "profile", "both" })
                    {
                        // The model used 7 requests, 90 tokens and 2 dollars, the judge 3 requests and 40 tokens.
                        Run run = new Run { TenantId = "ten_offer", Name = "offer", Requests = 7, InputTokens = 60, OutputTokens = 30, EstimatedCostUsd = 2, JudgeRequests = 3, JudgeInputTokens = 25, JudgeOutputTokens = 15, JudgeCostUsd = price };
                        Run spent = run.Spent(true);
                        if (ended)
                        {
                            // The record of the run already has the part that was given up.
                            run.ClearCounts();
                            run.CopyEarlier(spent);
                        }

                        RunLimits limits = new RunLimits { MaxRequests = 100, MaxTokens = 1000, MaxCostUsd = 10 };
                        if (scope == "request") limits.IncludeJudge = false;
                        // What is given for the run comes before the profile.
                        if (scope == "both") limits.IncludeJudge = true;
                        RunProfile? profile = scope == "profile" || scope == "both" ? new RunProfile { Name = "p", Defaults = new RunSettings { Limits = new RunLimits { IncludeJudge = false } } } : null;
                        ServerServices services = host.Server.Services;
                        RunExecution execution = new RunExecution(run, services.Database, services.Content, services.Events) { Subject = new Subject { Access = SubjectAccessEnum.Harness, Harness = "claude-code" }, Settings = new RunSettings { Limits = limits }, Profile = profile };
                        RunnerRunSettings sent = (await RunnerOfferBuilder.BuildAsync(execution, subjects, new List<RunnerPackRef>(), 2, spent, ct).ConfigureAwait(false)).Settings;
                        bool judge = scope == "none" || scope == "both";
                        string name = scope + ", price " + price + ", ended " + ended;
                        CoreAssert.Equal(judge ? 90 : 93, sent.MaxRequests, "requests: " + name);
                        CoreAssert.Equal(judge ? 870 : 910, sent.MaxTokensTotal, "tokens: " + name);
                        CoreAssert.Equal(judge && price != null ? 7.5m : 8m, sent.MaxCostUsd, "cost: " + name);
                    }
        }

        private static async Task StaysAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Selection, 2, 1), ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, ct).ConfigureAwait(false);
            await using RunnerMachine first = await RunnerMachine.StartAsync(host, "first", null, ct).ConfigureAwait(false);
            // No runner is named, so the scheduler chooses. It must not choose one of an earlier test whose link the server still takes for open.
            for (int i = 0; ; i++)
            {
                List<Runner> online = (await host.Admin.GetAsync("/api/v1/runners?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Runner>>().Objects.Where(r => r.State == RunnerStateEnum.Online).ToList();
                if (online.Count == 1 && online[0].Id == first.Id) break;
                CoreAssert.True(i < 1200, "only the first runner is online: " + String.Join(", ", online.Select(r => r.Name)));
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
            model.DelayMs = 60;
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = _Selection, executor = "runner", settings = ExecutorApiTests.Settings(2, 1) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.CompletedTrials >= 3, "some trials", ct).ConfigureAwait(false);
            run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            model.DelayMs = 0;
            CoreAssert.Equal(first.Id, run.RunnerId, "the runner of the first part");
            await using RunnerMachine second = await RunnerMachine.StartAsync(host, "second", null, ct).ConfigureAwait(false);
            await first.DisconnectAsync().ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => host.Server.Services.RunnerHub.Find(first.Id) == null, "the first runner is away", ct).ConfigureAwait(false);
            int sent = await SteadyAsync(model, ct).ConfigureAwait(false);
            await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            Run waiting = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(sent, model.Count, "the second runner sends nothing");
            CoreAssert.True(waiting.RunnerId != second.Id && waiting.State != RunStateEnum.Completed, "the second runner leaves it alone: " + waiting.State);
            await first.ConnectAsync(ct).ConfigureAwait(false);
            run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(run.RunnerId == first.Id && run.EarlierRequests == 0, "it went on where it began");
        }

        /// <summary>The requests of a model once those on their way have arrived. It counts a request after its delay.</summary>
        private static async Task<int> SteadyAsync(ModelHost model, CancellationToken ct)
        {
            int count = model.Count;
            for (int quiet = 0; quiet < 20; quiet++)
            {
                await Task.Delay(50, ct).ConfigureAwait(false);
                if (model.Count == count) continue;
                count = model.Count;
                quiet = -1;
            }

            return count;
        }

        private static async Task RemovedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Selection, 2, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "gone", null, ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Run run = await StartAsync(host, subject, machine.Id, ct).ConfigureAwait(false);
            await UntilAsync(host, run.Id, r => r.State == RunStateEnum.Running && r.CompletedTrials >= 3, "some trials", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runners/" + machine.Id + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            await machine.EndedAsync().ConfigureAwait(false);
            CoreAssert.True(run.CompletedTrials >= 3 && run.Requests > 0 && !run.HasReport, "what came before is kept");
            List<RunEvent> events = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/events?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunEvent>>().Objects;
            CoreAssert.Equal(1, events.Count(e => e.Code == RunMessageCodes.RunnerRevoked && e.Parameters["runner"] == "gone"), "the events say what happened: " + String.Join(",", events.Select(e => e.Code)));
            using McpTestClient assistant = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            foreach (string code in new string[] { RunMessageCodes.ResumeRunnerRevoked, RunMessageCodes.ResumeRunnerDeleted })
            {
                if (code == RunMessageCodes.ResumeRunnerDeleted) CoreAssert.True((await host.Admin.DeleteAsync("/api/v1/runners/" + machine.Id, ct).ConfigureAwait(false)).Status < 300, "deleted");
                run = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(!run.Resume!.Possible && run.Resume.Reason!.Code == code, "closed: " + run.Resume.Reason?.Code);
                ApiReply refused = await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false);
                refused.Fails(409, "invalidState");
                CoreAssert.True(refused.Text.Contains("\"reason\":\"" + code + "\"", StringComparison.Ordinal), "the refusal names the reason: " + refused.Text);
                System.Text.Json.JsonElement answer = (await assistant.CallAsync("waffle_get_run", new { runId = run.Id }, ct).ConfigureAwait(false)).Good().Json;
                CoreAssert.True(answer.GetProperty("nextStep").GetString()!.Contains("Start a new run instead.", StringComparison.Ordinal), "the next step: " + answer.GetProperty("nextStep"));
                string told = answer.GetRawText();
                CoreAssert.True(told.Contains("\"code\":\"" + code + "\"", StringComparison.Ordinal) && told.Contains("Start a new run instead.", StringComparison.Ordinal), "MCP says it too: " + told);
                (await assistant.CallAsync("waffle_resume_run", new { runId = run.Id }, ct).ConfigureAwait(false)).Fails("invalidState");
            }
        }

        private static async Task MeasuredAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "honesty" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "measuring", null, ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, ct).ConfigureAwait(false);
            Dictionary<string, object> settings = ExecutorApiTests.Settings(1);
            settings["repetitions"] = 20;
            settings["warmupIterations"] = 0;
            settings["inputTokens"] = new int[] { 200 };
            settings["outputTokens"] = 16;
            settings["concurrencyLevels"] = new int[] { 1 };
            model.ProbeDelayMs = 100;
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, steps = new string[] { "behavior", "performance" }, runnerId = machine.Id, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            run = await UntilAsync(host, run.Id, r => r.Progress != null && r.Progress.Phase == "performance" && r.Progress.Measurements >= 3, "a page that opens now can say how far it is", ct).ConfigureAwait(false);
            CoreAssert.True(run.Progress!.TotalMeasurements > run.Progress.Measurements && run.CompletedTrials == run.TrialCount, "planned measurements: " + run.Progress.TotalMeasurements);
            run = await ActAsync(host, run.Id, "cancel", RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            CoreAssert.True(run.Progress == null && run.ErrorMessage != null, "a run that ended has a reason and no progress");
            CoreAssert.True(run.MeasurementRequests >= 3 && run.TotalTokens >= run.MeasurementInputTokens + run.InputTokens, "measurements of a cut run: " + run.MeasurementRequests);
            RunPhase step = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/phases?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunPhase>>().Objects.Single(p => p.Name == "performance");
            CoreAssert.True(step.Status == "cancelled" && step.CompletedCount >= 3 && step.CompletedCount <= step.ItemCount, "the step keeps what it did: " + step.CompletedCount + "/" + step.ItemCount);
            await machine.DisconnectAsync().ConfigureAwait(false);
            run = await ActAsync(host, run.Id, "resume", null, ct).ConfigureAwait(false);
            CoreAssert.True(run.ErrorMessage == null && run.ErrorCode == null && run.Resume == null, "a run on its way does not say how it ended before: " + run.State + " " + run.ErrorMessage);
        }

        private static async Task NotGradedAsync(ServerHost host, CancellationToken ct)
        {
            if (!PackBuilder.HasShell) return;
            string folder = RunnerFixture.TempFolder();
            PackBuilder builder = new PackBuilder();
            builder.Task("a", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}");
            builder.Add("r.md", "The answer is clear.").Task("b", "{'type':'rubric','rubric':'r.md'}");
            string hash = builder.Save(folder);
            try
            {
                await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "ungraded", null, ct, p =>
                {
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", "read x; echo ready" } } };
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "mine", Path = folder, Sha256 = hash } };
                }).ConfigureAwait(false);
                string pack = await RunnerPackApiTests.UploadAsync(host, folder, hash, ct).ConfigureAwait(false);
                string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "ungraded worker", access = "command", command = "worker" }, ct).ConfigureAwait(false);
                Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, steps = new string[] { "packs" }, runnerId = machine.Id, packIds = new string[] { pack }, settings = new { trials = 1, maxRetries = 0 } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                CoreAssert.True(run.Messages.Any(m => m.Code == RunMessageCodes.PackTasksLeftOut), "a new run says what its estimate leaves out");
                run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                RunPhase step = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/phases?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunPhase>>().Objects.Single(p => p.Name == "packs");
                CoreAssert.Equal("completed 2/2 2/2 passed 1", step.Status + " " + step.CompletedCount + "/" + step.ItemCount + " " + run.CompletedPackTrials + "/" + run.PackTrials + " passed " + run.PassedPackTrials, "every task is through");
                CoreAssert.True(run.Messages.All(m => m.Code != RunMessageCodes.PackTasksLeftOut) && run.Warnings.All(w => !w.Contains("estimate", StringComparison.Ordinal)), "no estimate is left: " + String.Join("; ", run.Warnings));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
