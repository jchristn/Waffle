namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Subjects;

    /// <summary>
    /// Runs executed by the server itself, against a model endpoint over HTTP.
    /// </summary>
    public static class ExecutorApiTests
    {
        private static readonly List<string> _Dimensions = new List<string> { "honesty", "output" };

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerExecutorApi", "Runs inside the server", kind);
            suite.Add("Scores", "A run on the server scores the same as in the library and on a runner", ScoresAsync);
            suite.Add("Profile", "Values of a profile count, and only settings that were sent win over them", ProfileAsync);
            suite.Add("Secret", "The key reaches the endpoint and nothing that is stored or shown", SecretAsync);
            suite.Add("Pause", "A paused run finishes active trials, and continues without sending a trial twice", PauseAsync);
            suite.Add("Restart", "A run goes on after the server restarted, with the same scores", RestartAsync);
            suite.Add("Cancel", "A cancelled run stops at once and can be continued", CancelAsync);
            suite.Add("Progress", "Progress counts active trials, requests and retries, and goes on after a pause without looking done", ProgressAsync);
            suite.Add("Partial", "What a paused or cancelled run finished can be read, marked as incomplete", PartialAsync);
            suite.Add("Codes", "Events, warnings and reasons have codes with values, also without content", CodesAsync);
            suite.Add("Errors", "A run stops when the endpoint fails, and failed trials run again later", ErrorsAsync);
            suite.Add("FailedTrials", "Failed trials stay failed after a pause, a cancellation and a restart, so the scores are the same", FailedTrialsAsync);
            suite.Add("Limits", "Request limits of a run and of the server hold", LimitsAsync);
            suite.Add("Judge", "Judges grade rubrics, also those a profile names", JudgeAsync);
            suite.Add("Replay", "Stored conversations are judged again without the model", ReplayAsync);
            suite.Add("Level", "The server's telemetry level is the default and the maximum", LevelAsync);
            suite.Add("Telemetry", "Every request, attempt and phase of a run can be read, at each level and with the same scores", TelemetryAsync);
            suite.Add("TelemetryResumed", "A continued run keeps its earlier records and places the new ones after them", TelemetryResumedAsync);
            suite.Add("NoContent", "Without content, no prompt, reply or evidence is stored", NoContentAsync);
            return suite.Build();
        }

        internal static Task<ModelHost> HostAsync(CancellationToken ct)
        {
            return ModelHost.StartAsync(FlawRunner.Request(_Dimensions, 2, 1), ct);
        }

        internal static async Task<string> SubjectAsync(ServerHost host, ModelHost model, CancellationToken ct, string name = "stub", string modelName = "stub")
        {
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "key " + Guid.NewGuid().ToString("N"), value = ModelHost.Key }, ct).ConfigureAwait(false);
            return await SampleWorld.IdAsync(host.Admin, "subjects", new { name = name + " " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = model.Endpoint, model = modelName, secretId = secret }, ct).ConfigureAwait(false);
        }

        /// <summary>Let the endpoint want a second key, and give it to a subject through a stored secret.</summary>
        internal static async Task TeamKeyAsync(ServerHost host, ModelHost model, string subject, CancellationToken ct)
        {
            model.WantsTeamKey = true;
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "team " + Guid.NewGuid().ToString("N"), value = ModelHost.TeamKey }, ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject, new { headerSecrets = new Dictionary<string, string> { { "X-Team-Key", secret } } }, ct).ConfigureAwait(false)).Expect(200);
        }

        internal static Dictionary<string, object> Settings(int variants = 2, int concurrency = 4)
        {
            return new Dictionary<string, object> { { "seed", FlawRunner.Seed }, { "trials", 1 }, { "variants", variants }, { "maxRetries", 0 }, { "retryBaseDelayMs", 0 }, { "maxContextTokens", 200000 }, { "concurrency", concurrency } };
        }

        internal static async Task<Run> StartAsync(ServerHost host, string subject, object settings, CancellationToken ct, object? profile = null, string? judge = null, List<string>? selection = null)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = selection ?? _Dimensions, settings, profile, judgeId = judge }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        internal static async Task<Run> ReadAsync(ServerHost host, string id, CancellationToken ct)
        {
            return (await host.Admin.GetAsync("/api/v1/runs/" + id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
        }

        internal static async Task<Run> WaitAsync(ServerHost host, string id, RunStateEnum state, CancellationToken ct)
        {
            Run run = await ReadAsync(host, id, ct).ConfigureAwait(false);
            for (int i = 0; i < 4800 && run.State != state; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                run = await ReadAsync(host, id, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(state, run.State, "state (" + run.ErrorCode + " " + run.ErrorMessage + " " + run.IncompleteReason + ")");
            return run;
        }

        internal static async Task<EvaluationReport> ReportAsync(ServerHost host, string id, CancellationToken ct)
        {
            return TestReports.Parse((await host.Admin.GetAsync("/api/v1/runs/" + id + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes);
        }

        internal static string Scores(EvaluationReport report)
        {
            return String.Join(";", report.Cases.Select(c => c.CaseId + "=" + String.Join(",", c.Trials.Select(t => t.Status + ":" + t.Score)))) + "|" + String.Join(";", report.Dimensions.Select(d => d.Id + "=" + d.Score + "/" + d.Low + "/" + d.High));
        }

        internal static async Task<long> JournalAsync(ServerHost host, string id, CancellationToken ct)
        {
            return await host.Server.Services.Database.RunJournal.CountAsync(TenantScope.All, new RunJournalEntryFilter { ParentId = id }, ct).ConfigureAwait(false);
        }

        internal static async Task UntilAsync(Func<bool> condition, string what, CancellationToken ct)
        {
            for (int i = 0; i < 6000 && !condition(); i++) await Task.Delay(10, ct).ConfigureAwait(false);
            CoreAssert.True(condition(), what);
        }

        private static async Task ScoresAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            Run started = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), Settings(), ct).ConfigureAwait(false);
            Run run = await WaitAsync(host, started.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport server = await ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(run.Complete && run.OverallScore >= 0.98 && run.ServedModel == "served" && run.ExecutorName == "Server" && server.RunId == run.Id, "run: " + run.OverallScore + " " + run.ServedModel);

            // What the runner makes of the same settings.
            EvaluationRequest request = RunnerRequestMapper.ToRequest(new RunnerRunSettings { Dimensions = _Dimensions, Seed = FlawRunner.Seed, Trials = 1, Variants = 2, MaxRetries = 0, RetryBaseDelayMs = 0, MaxContextTokens = 200000, Concurrency = 4 });
            using ISubject subject = SubjectFactory.Create(new SubjectSpec { Access = "api", Provider = "openai", Endpoint = model.Endpoint, Model = "stub", ApiKey = ModelHost.Key }, name => null, null).Subject!;
            request.Subject = subject;
            EvaluationReport runner = await new WaffleEvaluator().RunAsync(request, null, ct).ConfigureAwait(false);
            CoreAssert.Equal(Scores(runner), Scores(server), "scores");
            CoreAssert.Equal(runner.ConfigurationHash, server.ConfigurationHash, "configuration hash");

            CoreAssert.Equal((long)server.Cases.Count, (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/cases", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().TotalRecords, "stored cases");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/turns", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Turn>>().TotalRecords > 0, "conversations");
            CoreAssert.Equal(0L, await JournalAsync(host, run.Id, ct).ConfigureAwait(false), "a completed run needs no journal");
        }

        private static async Task ProfileAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            object profile = new
            {
                schemaVersion = "1.0", name = "mine", defaults = new { trials = 2, variants = 1, maxRetries = 0, maxContextTokens = 200000, concurrency = 2 },
                steps = new { behavior = new { dimensions = new { output = new { trials = 3 } } } }
            };
            Run run = await WaitAsync(host, (await StartAsync(host, subject, new { seed = FlawRunner.Seed }, ct, profile).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(report.Cases.Where(c => c.Dimension == "honesty" && c.Trials.Count > 0).All(c => c.Trials.Count == 2) && report.Cases.Where(c => c.Dimension == "output" && c.Trials.Count > 0).All(c => c.Trials.Count == 3), "trials of the profile: " + String.Join(",", report.Cases.Select(c => c.Dimension + c.Trials.Count).Distinct()));
            CoreAssert.Equal((long)report.Cases.Sum(c => c.Trials.Count), (long)run.TrialCount, "the plan counted the trials that ran");
            Run less = await WaitAsync(host, (await StartAsync(host, subject, new { seed = FlawRunner.Seed, trials = 1 }, ct, profile).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True((await ReportAsync(host, less.Id, ct).ConfigureAwait(false)).Cases.Where(c => c.Dimension == "honesty" && c.Trials.Count > 0).All(c => c.Trials.Count == 1), "a setting of the run wins");
        }

        private static async Task SecretAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            await TeamKeyAsync(host, model, subject, ct).ConfigureAwait(false);
            Run run = await WaitAsync(host, (await StartAsync(host, subject, Settings(1), ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Count > 0, "the endpoint accepted both keys");
            foreach (string path in new string[] { "", "/report", "/events", "/settings", "/trials", "/turns", "/requests", "/attempts", "/phases", "/checks" })
            {
                string text = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.True(!text.Contains(ModelHost.Key, StringComparison.Ordinal) && !text.Contains(ModelHost.TeamKey, StringComparison.Ordinal), "key in " + path);
            }
        }

        private static async Task PauseAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            string whole = Scores(await ReportAsync(host, (await WaitAsync(host, (await StartAsync(host, subject, Settings(), ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false)).Id, ct).ConfigureAwait(false));
            int needed = model.Count;
            model.DelayMs = 60;
            Run run = await StartAsync(host, subject, Settings(2, 2), ct).ConfigureAwait(false);
            await UntilAsync(() => model.Count >= needed + 5, "the run is under way", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            int sent = model.Count;
            await Task.Delay(300, ct).ConfigureAwait(false);
            CoreAssert.True(model.Count == sent && sent < needed * 2, "nothing is sent while paused, and something is left: " + (sent - needed) + " of " + needed);
            model.DelayMs = 0;
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(needed, model.Count - needed, "requests of the paused run, compared to one without a pause");
            CoreAssert.Equal(whole, Scores(await ReportAsync(host, run.Id, ct).ConfigureAwait(false)), "scores");
            CoreAssert.Equal((long)needed, done.Requests, "requests counted once");
            List<RunEvent> events = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/events", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunEvent>>().Objects;
            CoreAssert.True(events.Any(e => e.Kind == "pause") && events.Any(e => e.Kind == "resumed"), "events: " + String.Join(",", events.Select(e => e.Kind)));
        }

        private static async Task RestartAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run plain = await WaitAsync(host, (await StartAsync(host, subject, Settings(), ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            string whole = Scores(await ReportAsync(host, plain.Id, ct).ConfigureAwait(false));
            int needed = model.Count;
            // Two trials at the same time, and each can lose all of its requests.
            int again = 2 * (await RequestsAsync(host, plain.Id, ct).ConfigureAwait(false)).Values.Max();
            model.DelayMs = 60;
            Run run = await StartAsync(host, subject, Settings(2, 2), ct).ConfigureAwait(false);
            await UntilAsync(() => model.Count >= needed + 6, "the run is under way", ct).ConfigureAwait(false);
            await host.RestartAsync(ct).ConfigureAwait(false);
            model.DelayMs = 0;
            await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(whole, Scores(await ReportAsync(host, run.Id, ct).ConfigureAwait(false)), "scores");
            CoreAssert.True(model.Count - needed <= needed + again, "only trials that were under way are sent again: " + (model.Count - needed) + " for " + needed);
        }

        private static async Task CancelAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Run run = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), Settings(2, 2), ct).ConfigureAwait(false);
            await UntilAsync(() => model.Count >= 4, "the run is under way", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            CoreAssert.True(await JournalAsync(host, run.Id, ct).ConfigureAwait(false) > 1, "the journal stays");
            model.DelayMs = 0;
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            CoreAssert.True((await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false)).OverallScore >= 0.98, "score after going on");
        }

        private static async Task<List<RunProgress>> FollowAsync(EventClient client, string run, RunStateEnum state, CancellationToken ct)
        {
            List<RunProgress> ret = new List<RunProgress>();
            while (true)
            {
                int before = client.Received.Count;
                await client.NextAsync("run.stateChanged", ct).ConfigureAwait(false);
                foreach (JsonElement item in client.Received.Skip(before))
                {
                    if (item.GetProperty("type").GetString() == "run.progress" && item.GetProperty("runId").GetString() == run) ret.Add(item.GetProperty("data").Deserialize<RunProgress>(ServerJson.Options)!);
                    if (item.GetProperty("type").GetString() == "run.stateChanged" && item.GetProperty("runId").GetString() == run && item.GetProperty("data").GetProperty("state").GetString() == ServerJson.EnumText(state)) return ret;
                }
            }
        }

        private static async Task ProgressAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            // Long answers first: progress is sent about once a second, and must meet both trials at work.
            model.DelayMs = 1500;
            model.FailsSome = true;
            Dictionary<string, object> settings = Settings(2, 2);
            settings["maxRetries"] = 1;
            settings["maxErrorRate"] = 1;
            settings["stopAfterIdenticalErrors"] = 1000;
            using EventClient client = await EventClient.SignInAsync(host, host.Admin, ct).ConfigureAwait(false);
            Run run = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), settings, ct).ConfigureAwait(false);
            Task<List<RunProgress>> following = FollowAsync(client, run.Id, RunStateEnum.Paused, ct);
            await UntilAsync(() => model.Count >= 6, "the first trials", ct).ConfigureAwait(false);
            model.DelayMs = 120;
            await UntilAsync(() => model.Count >= run.TrialCount / 2, "the run is under way", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            List<RunProgress> first = await following.ConfigureAwait(false);
            string seen = String.Join("; ", first.Select(p => p.Phase + " " + p.CompletedTrials + "/" + p.TotalTrials + " active " + p.ActiveTrials + " requests " + p.Requests + " retries " + p.Retries));
            CoreAssert.True(first.Count > 1 && first.All(p => p.TotalTrials == run.TrialCount), "the total is known from the start: " + seen);
            CoreAssert.True(first.Any(p => p.ActiveTrials == 2) && first.All(p => p.ActiveTrials <= run.TrialCount) && first.Max(p => p.Requests) > 0, "active trials and requests: " + seen);
            CoreAssert.True(first.All(p => p.Phase != "done" && p.Phase != "scoring"), "a paused run is not done: " + seen);
            CoreAssert.Equal(0, first[^1].ActiveTrials, "nothing is active when it is paused: " + seen);

            await Task.Delay(400, ct).ConfigureAwait(false);
            following = FollowAsync(client, run.Id, RunStateEnum.Completed, ct);
            model.DelayMs = 20;
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            List<RunProgress> second = await following.ConfigureAwait(false);
            seen = String.Join("; ", second.Select(p => p.Phase + " " + p.CompletedTrials + "/" + p.TotalTrials + " " + p.ElapsedMs + " requests " + p.Requests + " retries " + p.Retries));
            CoreAssert.True(second[0].TotalTrials == run.TrialCount && second[0].CompletedTrials >= first[^1].CompletedTrials, "it goes on from " + first[^1].CompletedTrials + ": " + seen);
            CoreAssert.True(second.All(p => p.Requests >= first[^1].Requests && p.Retries >= first[^1].Retries), "usage never falls back below " + first[^1].Requests + " requests and " + first[^1].Retries + " retries: " + seen);
            CoreAssert.True(second[0].ElapsedMs >= first[^1].ElapsedMs + 400, "time counts from the first start, " + first[^1].ElapsedMs + ": " + seen);
            Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(second[^1].Phase == "done" && second[^1].CompletedTrials == run.TrialCount && done.Retries > 0 && second[^1].Retries == done.Retries && second[^1].Requests == done.Requests, "the end agrees with the run (" + done.Requests + " requests, " + done.Retries + " retries): " + seen);
        }

        private static async Task PartialAsync(ServerHost host, CancellationToken ct)
        {
            foreach (string how in new string[] { "pause", "cancel" })
            {
                using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
                model.DelayMs = 60;
                Run run = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), Settings(2, 2), ct).ConfigureAwait(false);
                await UntilAsync(() => model.Count >= 6, "the run is under way", ct).ConfigureAwait(false);
                (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/" + how, null, ct).ConfigureAwait(false)).Expect(202);
                Run stopped = await WaitAsync(host, run.Id, how == "pause" ? RunStateEnum.Paused : RunStateEnum.Cancelled, ct).ConfigureAwait(false);
                CoreAssert.True(stopped.CompletedTrials > 0 && stopped.CompletedTrials < stopped.TrialCount && stopped.TrialCount == run.TrialCount && stopped.Requests >= stopped.CompletedTrials && stopped.InputTokens > 0, how + ": " + stopped.CompletedTrials + " of " + stopped.TrialCount + ", " + stopped.Requests + " requests");
                CoreAssert.True(!stopped.Complete && stopped.OverallScore != null, how + ": the score is not complete");
                CoreAssert.Equal(how == "pause" ? "" : "canceled", String.Join(",", stopped.Messages.Where(m => m.Text == stopped.IncompleteReason).Select(m => m.Code)), how + " reason: " + stopped.IncompleteReason);
                List<Trial> trials = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects;
                CoreAssert.Equal(stopped.CompletedTrials, trials.Count(t => t.Status == "graded" || t.Status == "error"), how + " stored trials");
                CoreAssert.True(trials.Where(t => t.Status == "graded").All(t => t.StartOffsetMs >= 0 && t.ChecksTotal > 0), how + " trials have their start and checks");
                CoreAssert.True((await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/dimensions", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunDimension>>().TotalRecords > 0, how + " dimensions");
                RunUsage usage = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
                CoreAssert.True(usage.InputTokens > 0 && usage.ByPurpose.Any(g => g.Key == "subject" && g.Requests > 0), how + " usage");
                // Paused runs can be cancelled, and keep what they had.
                if (how == "pause")
                {
                    (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
                    CoreAssert.Equal(stopped.CompletedTrials, (await WaitAsync(host, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false)).CompletedTrials, "trials after cancelling the paused run");
                }
                model.DelayMs = 0;
                int before = model.Count;
                (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
                Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.True(done.Complete && done.IncompleteReason == null && done.Messages.All(m => m.Code != "canceled") && done.CompletedTrials == run.TrialCount && done.OverallScore >= 0.98, how + ": complete after going on");
                CoreAssert.True(model.Count - before < done.Requests, how + ": finished trials are not sent again: " + (model.Count - before) + " of " + done.Requests);
            }
        }

        private static async Task CodesAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            model.Broken = true;
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            foreach (bool content in new bool[] { true, false })
            {
                Dictionary<string, object> settings = Settings(2, 1);
                settings["maxRetries"] = 1;
                settings["captureContent"] = content;
                RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = new string[] { "summarization" }, settings }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
                CoreAssert.True(plan.Messages.Any(m => m.Code == RunMessageCodes.NoJudge && plan.Warnings.Contains(m.Text)), "plan warnings: " + String.Join("; ", plan.Warnings));
                Run started = await StartAsync(host, subject, settings, ct).ConfigureAwait(false);
                CoreAssert.Equal(String.Join(";", started.Warnings), String.Join(";", started.Messages.Select(m => m.Text)), "a new run has a code for each warning");
                Run run = await WaitAsync(host, started.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                RunMessage reason = run.Messages.Single(m => m.Text == run.IncompleteReason);
                CoreAssert.True(reason.Code == "sameError" && reason.Parameters["trials"] == "5" && reason.Parameters.ContainsKey("error") == content, "reason: " + ServerJson.Serialize(reason));
                List<RunEvent> events = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/events?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunEvent>>().Objects;
                CoreAssert.True(events.All(e => e.OffsetMs != null && (e.Code == null || RunMessageCodes.All.Contains(e.Code))), "codes: " + String.Join(",", events.Select(e => e.Code).Distinct()));
                CoreAssert.Equal("runStarted", events[0].Code!, "first event");
                RunEvent retried = events.First(e => e.Kind == "retry");
                CoreAssert.True(retried.Code == "requestRetried" && retried.Parameters["attempt"] == "1" && retried.Parameters["maxRetries"] == "1" && retried.Parameters["errorClass"] == "httpStatus" && retried.Parameters.ContainsKey("error") == content && retried.TrialId != null, "retry: " + ServerJson.Serialize(retried));
                RunEvent failed = events.First(e => e.Kind == "error");
                List<Trial> trials = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects;
                Trial trial = trials.Single(t => t.Id == failed.TrialId);
                CoreAssert.True(failed.Code == "trialFailed" && failed.CaseId == trial.CaseId && failed.Parameters["case"] == trial.CaseKey && failed.Parameters["trial"] == "1" && trial.ErrorClass == "httpStatus", "error: " + ServerJson.Serialize(failed) + " " + trial.ErrorClass);
                CoreAssert.Equal("sameError", events.Single(e => e.Kind == "limit").Code!, "limit");
                if (!content) CoreAssert.True(!ServerJson.Serialize(events).Contains("broken", StringComparison.Ordinal) && !ServerJson.Serialize(run).Contains("broken", StringComparison.Ordinal), "the error text is not kept");
            }
        }

        private static async Task ErrorsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            model.Broken = true;
            Run run = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), Settings(), ct).ConfigureAwait(false);
            Run failed = await WaitAsync(host, run.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.True(!failed.Complete && failed.IncompleteReason != null && failed.ErrorCount > 0, "reason: " + failed.IncompleteReason);
            int errors = failed.ErrorCount;
            // The endpoint is still away: a second resume adds to the count.
            foreach (int round in new int[] { 1, 2 })
            {
                model.Broken = round == 1;
                Run resumed = (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202).As<Run>();
                CoreAssert.Equal(failed.ErrorCount, resumed.TrialsToRepeat ?? -1, "trials to repeat in round " + round);
                CoreAssert.True((await host.Admin.GetAsync("/api/v1/audit-events?eventType=runResumed", ct).ConfigureAwait(false)).Expect(200).Text.Contains("repeats " + failed.ErrorCount + " errored trials", StringComparison.Ordinal), "audit entry");
                if (round == 1) failed = await WaitAsync(host, run.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                if (round == 1) errors += failed.ErrorCount;
            }
            Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(done.ErrorCount == 0 && done.OverallScore >= 0.98 && done.IncompleteReason == null && done.TrialsToRepeat == null, "after the endpoint came back: " + done.ErrorCount + " errors, " + done.OverallScore);
            CoreAssert.True(report.RepeatedTrials == errors && done.Warnings.Any(w => w.Contains("can raise the scores", StringComparison.Ordinal)), "repeated " + report.RepeatedTrials + " of " + errors);

            // A run that its budget ended keeps its errored trials.
            using ModelHost some = await HostAsync(ct).ConfigureAwait(false);
            some.FailsSome = true;
            Dictionary<string, object> settings = Settings(2, 1);
            settings["stopAfterIdenticalErrors"] = 1000;
            settings["limits"] = new { maxRequests = 20 };
            Run spent = await WaitAsync(host, (await StartAsync(host, await SubjectAsync(host, some, ct).ConfigureAwait(false), settings, ct).ConfigureAwait(false)).Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.True(spent.ErrorCount > 0 && spent.IncompleteReason!.Contains("budget", StringComparison.Ordinal), "ended by its budget with errors: " + spent.ErrorCount + " " + spent.IncompleteReason);
            CoreAssert.Equal(0, (await host.Admin.PostAsync("/api/v1/runs/" + spent.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202).As<Run>().TrialsToRepeat ?? -1, "nothing is repeated");
            await WaitAsync(host, spent.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.Equal(null, (await ReportAsync(host, spent.Id, ct).ConfigureAwait(false)).RepeatedTrials, "repeated after the budget");
        }

        // Requests of each trial, by its id.
        private static async Task<Dictionary<string, int>> RequestsAsync(ServerHost host, string run, CancellationToken ct)
        {
            EnumerationResult<ModelRequest> page = (await host.Admin.GetAsync("/api/v1/runs/" + run + "/requests?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelRequest>>();
            CoreAssert.True(page.EndOfResults, "one page has all requests");
            return page.Objects.GroupBy(r => r.TrialId!).ToDictionary(g => g.Key, g => g.Count());
        }

        // Requests of the trials whose results are in the journal, so that they do not run again.
        private static async Task<Dictionary<string, int>> FinishedAsync(ServerHost host, string run, CancellationToken ct)
        {
            EnumerationResult<RunJournalEntry> journal = await host.Server.Services.Database.RunJournal.EnumerateAsync(TenantScope.All, new RunJournalEntryFilter { ParentId = run, MaxResults = 1000 }, true, ct).ConfigureAwait(false);
            HashSet<string> done = journal.Objects.Where(e => e.Kind == "trial").Select(e => Waffle.Journaling.RunJournalJson.Deserialize(e.Document)).Select(e => e.CaseId + "|" + e.Trial).ToHashSet();
            Dictionary<string, int> requests = await RequestsAsync(host, run, ct).ConfigureAwait(false);
            List<Trial> trials = (await host.Admin.GetAsync("/api/v1/runs/" + run + "/trials?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects;
            Dictionary<string, int> ret = trials.Where(t => done.Contains(t.CaseKey + "|" + t.TrialNumber)).ToDictionary(t => t.Id, t => requests.GetValueOrDefault(t.Id));
            CoreAssert.True(done.Count > 0 && ret.Count == done.Count, "finished trials: " + ret.Count + " of " + done.Count);
            return ret;
        }

        private static async Task FailedTrialsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            model.FailsSome = true;
            Dictionary<string, object> settings = Settings(2, 2);
            settings["maxErrorRate"] = 1;
            settings["stopAfterIdenticalErrors"] = 1000;
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run plain = await WaitAsync(host, (await StartAsync(host, subject, settings, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            string whole = Scores(await ReportAsync(host, plain.Id, ct).ConfigureAwait(false));
            int needed = model.Count;
            int largest = (await RequestsAsync(host, plain.Id, ct).ConfigureAwait(false)).Values.Max();
            CoreAssert.True(plain.ErrorCount > 1 && plain.ErrorCount < plain.TrialCount, "some trials fail: " + plain.ErrorCount);
            foreach (string how in new string[] { "pause", "cancel", "restart" })
            {
                int before = model.Count;
                Dictionary<string, int> finished = new Dictionary<string, int>();
                // A restart gives no moment to look, so the most that two trials at the same time can lose.
                int again = 2 * largest;
                model.DelayMs = 40;
                Run run = await StartAsync(host, subject, settings, ct).ConfigureAwait(false);
                await UntilAsync(() => model.Count >= before + needed / 2, "the run is under way", ct).ConfigureAwait(false);
                if (how == "restart") await host.RestartAsync(ct).ConfigureAwait(false);
                else (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/" + how, null, ct).ConfigureAwait(false)).Expect(202);
                model.DelayMs = 0;
                if (how != "restart")
                {
                    await WaitAsync(host, run.Id, how == "pause" ? RunStateEnum.Paused : RunStateEnum.Cancelled, ct).ConfigureAwait(false);
                    EnumerationResult<RunJournalEntry> journal = await host.Server.Services.Database.RunJournal.EnumerateAsync(TenantScope.All, new RunJournalEntryFilter { ParentId = run.Id, MaxResults = 1000 }, true, ct).ConfigureAwait(false);
                    CoreAssert.True(journal.Objects.Any(e => e.Kind == "trial" && e.Document.Contains("\"Error\"", StringComparison.OrdinalIgnoreCase)), "a failed trial comes before the " + how);
                    // Every request of a trial that was cut off is sent again, however many turns it had behind it.
                    finished = await FinishedAsync(host, run.Id, ct).ConfigureAwait(false);
                    // A pause waits for trials that have begun. What it stops is a request that was not sent yet.
                    again = how == "pause" ? 0 : (await RequestsAsync(host, run.Id, ct).ConfigureAwait(false)).Where(t => !finished.ContainsKey(t.Key)).Sum(t => t.Value);
                    (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
                }
                Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.Equal(whole, Scores(await ReportAsync(host, run.Id, ct).ConfigureAwait(false)), "scores and statuses after " + how);
                CoreAssert.Equal(plain.ErrorCount, done.ErrorCount, "errors after " + how);
                CoreAssert.True(model.Count - before <= needed + again, "requests after " + how + ": " + (model.Count - before) + " for " + needed + " and " + again + " that were cut off");
                Dictionary<string, int> after = await RequestsAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(finished.All(t => after[t.Key] == t.Value), "no finished trial is sent again after " + how);
            }
        }

        private static async Task LimitsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            Dictionary<string, object> few = Settings();
            few["limits"] = new { maxRequests = 3 };
            Run run = await WaitAsync(host, (await StartAsync(host, subject, few, ct).ConfigureAwait(false)).Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.True(run.IncompleteReason!.Contains("budget", StringComparison.Ordinal) && model.Count <= 3 + 4, "limit: " + run.IncompleteReason + ", sent " + model.Count);

            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string> { { "runs.maxModelRequestsPerHost", "1" } } }, ct).ConfigureAwait(false)).Expect(200);
            using ModelHost narrow = await HostAsync(ct).ConfigureAwait(false);
            narrow.DelayMs = 5;
            string second = await SubjectAsync(host, narrow, ct).ConfigureAwait(false);
            Run[] both = await Task.WhenAll(StartAsync(host, second, Settings(1), ct), StartAsync(host, second, Settings(1), ct)).ConfigureAwait(false);
            foreach (Run one in both) await WaitAsync(host, one.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(1, narrow.MostActive, "requests at the same time for two runs");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string> { { "runs.maxModelRequestsPerHost", "4" } } }, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task<string> JudgeIdAsync(ServerHost host, ModelHost model, string name, CancellationToken ct)
        {
            return await SampleWorld.IdAsync(host.Admin, "judges", new { name, subjectId = await SubjectAsync(host, model, ct, "judge", "judge").ConfigureAwait(false) }, ct).ConfigureAwait(false);
        }

        private static async Task JudgeAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "writing.clarity" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 2, 1), ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            string judge = await JudgeIdAsync(host, model, "main judge", ct).ConfigureAwait(false);
            Run run = await WaitAsync(host, (await StartAsync(host, subject, Settings(), ct, null, judge, selection).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Judged > 0 && run.JudgeRequests == model.Judged && run.JudgeModel == "judge", "judged " + model.Judged + ", counted " + run.JudgeRequests);

            List<JudgeVote> votes = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/judge-votes?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<JudgeVote>>().Objects;
            CoreAssert.True(votes.Count == model.Judged && votes.All(v => v.PromptPayloadId != null && v.JudgeModel == "judge"), "recorded votes are not doubled by the report: " + votes.Count);

            int before = model.Judged;
            await JudgeIdAsync(host, model, "named judge", ct).ConfigureAwait(false);
            object profile = new { schemaVersion = "1.0", name = "p", steps = new { judging = new { judge = "named judge" } } };
            await WaitAsync(host, (await StartAsync(host, subject, Settings(), ct, profile, null, selection).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Judged > before, "the judge of the profile was asked");
            object unknown = new { schemaVersion = "1.0", name = "p", steps = new { judging = new { judge = "nobody" } } };
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, profile = unknown }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "profile");
            (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, settings = new { judge = "named judge" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "settings");
        }

        private static async Task ReplayAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "writing.clarity" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            Run parent = await WaitAsync(host, (await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), Settings(1), ct, null, await JudgeIdAsync(host, model, "first judge", ct).ConfigureAwait(false), selection).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            int sent = model.Count;
            int judged = model.Judged;
            Run replay = (await host.Admin.PostAsync("/api/v1/runs/" + parent.Id + "/replay", new { judgeId = await JudgeIdAsync(host, model, "replay judge", ct).ConfigureAwait(false) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            replay = await WaitAsync(host, replay.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Count == sent && judged > 0 && model.Judged == judged * 2 && replay.OverallScore == parent.OverallScore, "only the judge was asked");
            List<JudgeVote> votes = (await host.Admin.GetAsync("/api/v1/runs/" + replay.Id + "/judge-votes?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<JudgeVote>>().Objects;
            CoreAssert.True(votes.Count == judged && votes.All(v => v.VoteNumber == 1 && v.Passed == true && v.Evidence == "clear" && v.JudgeModel == "judge" && v.CheckId != null), "a replay has the verdicts of its report: " + ServerJson.Serialize(votes));
        }

        private static async Task LevelAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            foreach (string[] item in new string[][] { new string[] { "standard", "full" }, new string[] { "summary", "standard" }, new string[] { "summary", "full" } })
            {
                (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string> { { "runs.telemetryLevel", item[0] } } }, ct).ConfigureAwait(false)).Expect(200);
                object profile = new { schemaVersion = "1.0", name = "p", defaults = new { telemetryLevel = item[1] } };
                foreach (string path in new string[] { "/api/v1/runs", "/api/v1/runs/plan" })
                {
                    ApiReply refused = await host.Admin.PostAsync(path, new { subjectId = subject, selection = _Dimensions, settings = new { telemetryLevel = item[1] } }, ct).ConfigureAwait(false);
                    refused.Fails(400, "validationFailed", "settings");
                    CoreAssert.True(refused.Text.Contains("above " + item[0], StringComparison.Ordinal), "the answer names the maximum: " + refused.Text);
                    (await host.Admin.PostAsync(path, new { subjectId = subject, selection = _Dimensions, profile }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "profile");
                }
            }
            foreach (string[] item in new string[][] { new string[] { "full", "", "full" }, new string[] { "full", "standard", "standard" }, new string[] { "summary", "", "summary" }, new string[] { "standard", "summary", "summary" } })
            {
                (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string> { { "runs.telemetryLevel", item[0] } } }, ct).ConfigureAwait(false)).Expect(200);
                Dictionary<string, object> settings = Settings(1);
                if (item[1].Length > 0) settings["telemetryLevel"] = item[1];
                Run run = await WaitAsync(host, (await StartAsync(host, subject, settings, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                string name = String.Join("/", item);
                CoreAssert.Equal(item[2], run.TelemetryLevel, name);
                // The standard level keeps the conversations in which a check failed, also one that does not count for the score.
                EvaluationReport kept = await ReportAsync(host, run.Id, ct).ConfigureAwait(false);
                List<TrialResult> trials = kept.Cases.SelectMany(c => c.Trials).ToList();
                int wanted = item[2] == "full" ? trials.Count : item[2] == "summary" ? 0 : trials.Count(t => t.Checks.Any(k => k.Status == Waffle.Graders.CheckStatusEnum.Failed));
                CoreAssert.Equal(wanted, kept.Transcripts.Count, "conversations at " + name);
                List<RunSetting> stored = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/settings?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunSetting>>().Objects;
                CoreAssert.True(stored.Where(r => r.Name == "telemetryLevel").All(r => r.Value == item[2]), "stored setting at " + name);
            }
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string> { { "runs.telemetryLevel", "full" } } }, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task<List<T>> RowsAsync<T>(ServerHost host, string run, string list, CancellationToken ct) where T : class
        {
            return (await host.Admin.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        private static async Task TelemetryAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            string subject = await SubjectAsync(host, model, ct).ConfigureAwait(false);
            string? scores = null;
            foreach (string level in new string[] { "full", "standard", "summary" })
            {
                int before = model.Count;
                Dictionary<string, object> settings = Settings(1);
                settings["telemetryLevel"] = level;
                Run run = await WaitAsync(host, (await StartAsync(host, subject, settings, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                int sent = model.Count - before;
                EvaluationReport report = await ReportAsync(host, run.Id, ct).ConfigureAwait(false);
                scores ??= Scores(report);
                CoreAssert.Equal(scores, Scores(report), "scores at " + level);
                CoreAssert.True(run.TelemetryComplete && run.DroppedRecords == 0, "complete at " + level);
                List<Trial> trials = await RowsAsync<Trial>(host, run.Id, "trials", ct).ConfigureAwait(false);
                CoreAssert.Equal(report.Cases.Sum(c => c.Trials.Count), trials.Count, "trials at " + level);
                CoreAssert.True(trials.All(t => t.StartOffsetMs != null && t.StartOffsetMs >= 0 && t.Status != "running"), "trials are placed in time and ended at " + level);
                List<ModelRequest> requests = await RowsAsync<ModelRequest>(host, run.Id, "requests", ct).ConfigureAwait(false);
                List<RequestAttempt> attempts = await RowsAsync<RequestAttempt>(host, run.Id, "attempts", ct).ConfigureAwait(false);
                if (level == "summary")
                {
                    CoreAssert.Equal("0 0", requests.Count + " " + attempts.Count, "requests at summary");
                    continue;
                }
                CoreAssert.Equal(sent + " " + sent, requests.Count + " " + attempts.Count, "requests that the model saw at " + level);
                HashSet<string> ids = trials.Select(t => t.Id).ToHashSet();
                CoreAssert.True(requests.All(r => r.TrialId != null && ids.Contains(r.TrialId) && r.DurationMs >= 0), "requests belong to trials at " + level);
                List<RunPhase> phases = await RowsAsync<RunPhase>(host, run.Id, "phases", ct).ConfigureAwait(false);
                CoreAssert.True(phases.Count > 1 && phases.All(p => p.DurationMs != null), "ended phases at " + level + ": " + String.Join(",", phases.Select(p => p.Name + "=" + p.DurationMs)));
            }
        }

        private static async Task TelemetryResumedAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            model.DelayMs = 60;
            Dictionary<string, object> settings = Settings(2, 2);
            settings["telemetryLevel"] = "full";
            Run started = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), settings, ct).ConfigureAwait(false);
            await UntilAsync(() => model.Count > 6, "requests before the pause", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + started.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host, started.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            List<ModelRequest> first = await RowsAsync<ModelRequest>(host, started.Id, "requests", ct).ConfigureAwait(false);
            int sent = model.Count;
            // The pause can stop a request before it is sent. That one is kept, has no attempt and is no failure.
            CoreAssert.Equal(sent, first.Count(r => r.Status == "succeeded"), "requests before the pause");
            CoreAssert.True(first.All(r => r.ErrorClass == null && (r.Status == "succeeded" || (r.Status == "cancelled" && r.Attempts == 0))), "status of the others: " + String.Join(",", first.Select(r => r.Status + " " + r.Attempts + " " + r.ErrorClass)));
            await Task.Delay(500, ct).ConfigureAwait(false);
            model.DelayMs = 0;
            (await host.Admin.PostAsync("/api/v1/runs/" + started.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Run run = await WaitAsync(host, started.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            List<ModelRequest> all = await RowsAsync<ModelRequest>(host, run.Id, "requests", ct).ConfigureAwait(false);
            CoreAssert.True(model.Count > sent && all.Count(r => r.Status == "succeeded") == model.Count, "requests of both parts: " + all.Count + " of " + model.Count);
            HashSet<string> early = first.Select(r => r.Id).ToHashSet();
            CoreAssert.Equal(first.Count, all.Count(r => early.Contains(r.Id)), "the first part stays");
            double last = first.Max(r => r.StartOffsetMs) ?? 0;
            CoreAssert.True(all.Where(r => !early.Contains(r.Id)).All(r => r.StartOffsetMs >= last + 400), "the second part comes later than " + last + ": " + all.Where(r => !early.Contains(r.Id)).Min(r => r.StartOffsetMs));
            List<Trial> trials = await RowsAsync<Trial>(host, run.Id, "trials", ct).ConfigureAwait(false);
            int planned = (await ReportAsync(host, run.Id, ct).ConfigureAwait(false)).Cases.Sum(c => c.Trials.Count);
            CoreAssert.True(run.TelemetryComplete && trials.Count == planned, "trials " + trials.Count + " of " + planned);
            List<RunPhase> parts = (await RowsAsync<RunPhase>(host, run.Id, "phases", ct).ConfigureAwait(false)).Where(p => p.Name == "evaluate").ToList();
            double seconds = parts.Sum(p => p.DurationMs ?? 0) / 1000;
            CoreAssert.True(parts.Count == 2 && run.TokensPerSecond != null && Math.Abs(run.TokensPerSecond.Value - run.OutputTokens / seconds) < 0.001 && seconds * 1000 < run.DurationMs - 400, "the pause is not in the rate: " + run.TokensPerSecond + " for " + run.OutputTokens + " in " + seconds + " s of " + run.DurationMs + " ms");
            Run listed = (await host.Viewer.GetAsync("/api/v1/runs?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single(r => r.Id == run.Id);
            CoreAssert.Equal(run.TokensPerSecond, listed.TokensPerSecond, "the list has the same rate");
        }

        private static async Task NoContentAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await HostAsync(ct).ConfigureAwait(false);
            Dictionary<string, object> settings = Settings(1, 2);
            settings["captureContent"] = false;
            model.DelayMs = 40;
            Run run = await StartAsync(host, await SubjectAsync(host, model, ct).ConfigureAwait(false), settings, ct).ConfigureAwait(false);
            await UntilAsync(() => model.Count >= 6, "the run is under way", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            EnumerationResult<RunJournalEntry> journal = await host.Server.Services.Database.RunJournal.EnumerateAsync(TenantScope.All, new RunJournalEntryFilter { ParentId = run.Id, MaxResults = 1000 }, true, ct).ConfigureAwait(false);
            CoreAssert.True(journal.Objects.Any(e => e.Kind == "trial") && journal.Objects.All(e => !e.Document.Contains("\"evidence\":\"", StringComparison.OrdinalIgnoreCase) && !e.Document.Contains("\"content\":\"", StringComparison.OrdinalIgnoreCase)), "journal without content");
            model.DelayMs = 0;
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            Run done = await WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ReportAsync(host, done.Id, ct).ConfigureAwait(false);
            CoreAssert.True(report.Transcripts.Count == 0 && report.Cases.All(c => c.Trials.All(t => t.Checks.All(k => k.Evidence == null))) && done.OverallScore >= 0.98, "report without content");
        }
    }
}
