namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;
    using PerformanceSample = Waffle.Server.Core.Models.PerformanceSample;

    /// <summary>
    /// Performance measurements of runs inside the server, against a model endpoint over HTTP.
    /// </summary>
    public static class PerformanceApiTests
    {
        private const int _Requests = 5;

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerPerformance", "Performance measurements inside the server", kind);
            suite.Add("Profile", "A profile that turns the step on is measured, and its scores are those of a run without it", ProfileAsync);
            suite.Add("Steps", "A request can turn the step on and off, also as the only one of a run", StepsAsync);
            suite.Add("Refused", "Unknown, empty and impossible steps are refused with the field", RefusedAsync);
            suite.Add("Plan", "A plan counts the measurements apart, with cost and what the server's limits skip", PlanAsync);
            suite.Add("Settings", "Settings of a run count for its measurements, and the seed does not", SettingsAsync);
            suite.Add("Pause", "A pause during the measurement stops it at once, and it starts over later without sending a case again", (h, ct) => InterruptAsync(h, "pause", ct));
            suite.Add("Cancel", "A cancelled measurement can be continued", (h, ct) => InterruptAsync(h, "cancel", ct));
            suite.Add("Restart", "A server that restarts during the measurement measures again and lists nothing twice", RestartAsync);
            suite.Add("Budget", "A limit of the run counts for cases and measurements together", BudgetAsync);
            suite.Add("Failing", "An endpoint that fails the measurement leaves the scores and a reason without its text, and can be continued", FailingAsync);
            suite.Add("Content", "Who may not read content sees no error text, and a run without content stores none", ContentAsync);
            suite.Add("Reasons", "Why timeouts and the context size are missing has a code, and its error is kept from who may not read content", ReasonsAsync);
            suite.Add("Harness", "The step of a harness is left out with a warning", HarnessAsync);
            suite.Add("RunnerProgress", "A runner reports the progress of its measurements", RunnerProgressAsync);
            suite.Add("Import", "Measurements of an imported report can be read, exported and deleted", ImportAsync);
            suite.Add("Progress", "The measurement has progress of its own, and its results are announced", ProgressAsync);
            suite.Add("Shared", "A measurement that waited for a run of the same tenant names it, also on a runner", SharedAsync);
            suite.Add("SharedTenant", "Nothing tells a tenant which run of another tenant used the host", SharedTenantAsync);
            suite.Add("SharedImport", "An id of a run in an imported report is not resolved outside the tenant", SharedImportAsync);
            suite.Add("Mcp", "An AI client reads statistics and overview with one tool, and starts a measurement within a limit", McpAsync);
            suite.Add("Retention", "After 365 days the telemetry is gone, and what was measured stays", RetentionAsync);
            return suite.Build();
        }

        private static object Profile(int repetitions = _Requests)
        {
            return new { schemaVersion = "1.0", name = "measured", defaults = new { }, steps = new { performance = new { warmupIterations = 0, repetitions, inputTokens = new int[] { 200 }, outputTokens = 16, probes = new Dictionary<string, object> { { "throughput", new { enabled = false } }, { "input-scaling", new { enabled = false } }, { "concurrency", new { enabled = false } }, { "context-window", new { enabled = false } } } } } };
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, object? profile, List<string>? steps, CancellationToken ct, Dictionary<string, object>? settings = null)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, settings = settings ?? ExecutorApiTests.Settings(), profile, steps }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<List<T>> ListAsync<T>(ApiClient client, string run, string kind, CancellationToken ct) where T : class
        {
            return (await client.GetAsync("/api/v1/runs/" + run + "/" + kind + (kind.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<T>>().Objects;
        }

        private static async Task<RunPerformance> OverviewAsync(ApiClient client, string run, CancellationToken ct)
        {
            return (await client.GetAsync("/api/v1/runs/" + run + "/performance/overview", ct).ConfigureAwait(false)).Expect(200).As<RunPerformance>();
        }

        private static async Task PostAsync(ServerHost host, Run run, string action, CancellationToken ct)
        {
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/" + action, null, ct).ConfigureAwait(false)).Expect(202);
        }

        private static async Task ProfileAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run plain = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, null, null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(!(await OverviewAsync(host.Viewer, plain.Id, ct).ConfigureAwait(false)).Measured && model.Measured == 0, "a run without the step measures nothing");
            Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, plain.Id, ct).ConfigureAwait(false)), ExecutorApiTests.Scores(report), "scores");
            CoreAssert.True(run.ConfigurationHash == plain.ConfigurationHash && run.OverallScore == plain.OverallScore && run.Requests == plain.Requests && run.Complete && run.IncompleteReason == null, "hash, score and usage of the cases");
            CoreAssert.Equal(_Requests, model.Measured, "requests the endpoint got");

            List<PerformanceSample> samples = await ListAsync<PerformanceSample>(host.Viewer, run.Id, "performance/samples", ct).ConfigureAwait(false);
            CoreAssert.True(samples.Count == _Requests && samples.All(s => s.Probe == "latency" && s.Status == "succeeded" && s.TotalMs > 0 && s.InputTokens == 200 && s.OutputTokens == 12 && s.TokensSource == "reported" && s.TenantId == run.TenantId), "samples: " + samples.Count);
            CoreAssert.True(samples.Select(s => s.Position).Distinct().Count() == samples.Count, "each sample once");
            CoreAssert.True(samples.All(s => s.FirstOutputMs != null || s.Missing["firstOutputMs"] == "endpointDidNotStream"), "a code says why a time is missing: " + String.Join(",", samples[0].Missing.Select(m => m.Key + "=" + m.Value)));
            List<PerformanceSummary> summaries = await ListAsync<PerformanceSummary>(host.Viewer, run.Id, "performance", ct).ConfigureAwait(false);
            PerformanceSummary total = summaries.Single(s => s.Metric == "totalMs");
            MetricStatistics expected = report.Performance!.Workloads.Single().Total;
            CoreAssert.True(total.SampleCount == _Requests && total.Unit == "ms" && total.Concurrency == 1 && Math.Abs(total.Median!.Value - expected.Median!.Value) < 0.001 && total.Maximum >= total.Minimum && total.P95 == null, "the statistics of the report");
            CoreAssert.Equal(1, (await ListAsync<PerformanceSummary>(host.Viewer, run.Id, "performance?metric=totalMs&probe=latency", ct).ConfigureAwait(false)).Count, "filters");

            RunPerformance overview = await OverviewAsync(host.Viewer, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(overview.Measured && overview.Complete && overview.IncompleteReasons.Count == 0 && overview.Requests == _Requests && overview.OutputTokens == 12 * _Requests && overview.Workloads.Single().Succeeded == _Requests, "overview: " + ServerJson.Serialize(overview));
            RunUsage usage = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
            CoreAssert.True(usage.ByPurpose.Any(g => g.Key == "performance" && g.Requests == _Requests), "usage by purpose: " + String.Join(",", usage.ByPurpose.Select(g => g.Key + g.Requests)));
            CoreAssert.True((await ListAsync<RunPhase>(host.Viewer, run.Id, "phases", ct).ConfigureAwait(false)).Any(p => p.Name == "performance" && p.CompletedCount == _Requests), "phase");
            (await host.OtherViewer.GetAsync("/api/v1/runs/" + run.Id + "/performance/overview", ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task StepsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run off = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), new List<string> { "behavior" }, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(off.OverallScore > 0 && model.Measured == 0, "turned off");
            int before = model.Count;
            Run only = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), new List<string> { "performance" }, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Measured == _Requests && model.Count - before == _Requests, "only the measurement: " + (model.Count - before));
            CoreAssert.True(only.OverallScore == null && only.CaseCount == 0 && only.TrialCount == 0 && only.Complete && only.Name.EndsWith(" performance", StringComparison.Ordinal), "no scores: " + only.OverallScore + " " + only.CaseCount + " " + only.Name);
            CoreAssert.Equal(_Requests, (await ListAsync<PerformanceSample>(host.Admin, only.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples");

            // The list says what ran, and finds it.
            CoreAssert.Equal("behavior performance", String.Join(",", off.Steps) + " " + String.Join(",", only.Steps), "steps");
            async Task<string> With(string step) { return String.Join(",", (await host.Viewer.GetAsync("/api/v1/runs?maxResults=1000&step=" + step, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Select(r => r.Id).Where(id => id == off.Id || id == only.Id)); }
            CoreAssert.Equal(only.Id + " " + off.Id + "  ", await With("performance").ConfigureAwait(false) + " " + await With("behavior").ConfigureAwait(false) + " " + await With("packs").ConfigureAwait(false) + " " + await With("%25").ConfigureAwait(false), "the filter");
            CoreAssert.Equal(ReplayProblems.NoCases, only.ReplayBlockedBy, "why it cannot be judged again");
            CoreAssert.Equal("behavior,packs", String.Join(",", new Run { Steps = new List<string> { "packs", "moon", "behavior", "packs" } }.Steps), "only known steps, in order");

            // A clone keeps the choice.
            Run clone = (await host.Admin.PostAsync("/api/v1/runs/" + only.Id + "/clone", new { name = "again" }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.WaitAsync(host, clone.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(model.Measured == _Requests * 2 && model.Count - before == _Requests * 2, "the clone measures only as well");

            // Without a profile, the step has its standard workloads. Few repetitions keep the test short.
            Dictionary<string, object> settings = ExecutorApiTests.Settings();
            settings["repetitions"] = 1;
            settings["warmupIterations"] = 0;
            settings["outputTokens"] = 16;
            Run standard = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, null, new List<string> { "performance" }, ct, settings).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            RunPerformance overview = await OverviewAsync(host.Admin, standard.Id, ct).ConfigureAwait(false);
            string probes = String.Join(",", overview.Workloads.Select(w => w.Probe).Distinct().OrderBy(p => p, StringComparer.Ordinal));
            CoreAssert.Equal("concurrency,inputScaling,latency,throughput", probes, "probes");
            CoreAssert.True(overview.ConfiguredContextTokens > 0 && overview.ContextComparison != null && model.MostMeasured <= 4, "context, and never more than 4 at once: " + model.MostMeasured);
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "refused", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            string harness = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "agent", access = "harness", harness = "claude" }, ct).ConfigureAwait(false);
            foreach (string path in new string[] { "/api/v1/runs", "/api/v1/runs/plan" })
            {
                foreach (string[] steps in new string[][] { Array.Empty<string>(), new string[] { "performance", "nonsense" }, new string[] { "Performance" } })
                    (await host.Admin.PostAsync(path, new { subjectId = subject, steps }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "steps");
                (await host.Admin.PostAsync(path, new { subjectId = harness, steps = new string[] { "performance" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "steps");
                (await host.Admin.PostAsync(path, new { subjectId = subject, steps = new string?[] { null } }, ct).ConfigureAwait(false)).Expect(400);
            }
            CoreAssert.Equal(0, (await host.Admin.GetAsync("/api/v1/runs?subjectId=" + subject, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Count, "nothing was started");
        }

        private static async Task PlanAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "planned", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", inputPricePerMillionTokens = 1, outputPricePerMillionTokens = 2 }, ct).ConfigureAwait(false);
            async Task<RunPlanResponse> Plan(object body)
            {
                return (await host.Admin.PostAsync("/api/v1/runs/plan", body, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            }
            string[] selection = new string[] { "honesty" };
            RunPlanResponse without = await Plan(new { subjectId = subject, selection }).ConfigureAwait(false);
            RunPlanResponse with = await Plan(new { subjectId = subject, selection, steps = new string[] { "behavior", "performance" }, settings = new { concurrencyLevels = new int[] { 1, 2, 8 } } }).ConfigureAwait(false);
            CoreAssert.True(without.Performance == null && with.Performance != null && with.EstimatedRequests == without.EstimatedRequests && with.Trials == without.Trials, "the estimates of the cases stay the same");
            RunPlanPerformance step = with.Performance!;
            CoreAssert.True(step.EstimatedRequests == step.Workloads.Sum(w => w.Requests) && step.EstimatedRequests > 0 && step.EstimatedInputTokens > 0 && step.EstimatedCostUsd > 0, "requests and cost: " + step.EstimatedRequests);
            RunPlanWorkload skipped = step.Workloads.Single(w => w.Concurrency == 8);
            CoreAssert.True(skipped.Requests == 0 && skipped.SkipReason!.Contains("4 are allowed", StringComparison.Ordinal), "above the server's limit for a host: " + skipped.SkipReason);
            RunPlanResponse only = await Plan(new { subjectId = subject, selection, steps = new string[] { "performance" } }).ConfigureAwait(false);
            CoreAssert.True(only.Trials == 0 && only.Cases == 0 && only.EstimatedRequests == 0 && only.Performance != null && !only.Messages.Any(m => m.Code == "noJudge"), "only the measurement: " + only.Cases + " " + String.Join(";", only.Warnings));
            CoreAssert.True(!only.Messages.Any(m => m.Code == ReportMessageCodes.NothingEnabled), "no cases are wanted: " + String.Join(";", only.Warnings));
            RunMessage reason = with.Messages.Single(m => m.Text == skipped.SkipReason);
            CoreAssert.True(reason.Code == ReportMessageCodes.WorkloadAboveConcurrency && reason.Parameters["needed"] == "8" && reason.Parameters["limit"] == "4", "code of the reason: " + reason.Code);
            foreach (long limit in new long[] { without.EstimatedRequests - 1, without.EstimatedRequests * 10 })
            {
                RunPlanResponse tight = await Plan(new { subjectId = subject, selection, settings = new { limits = new { maxRequests = limit } } }).ConfigureAwait(false);
                CoreAssert.True(tight.Messages.Any(m => m.Code == ReportMessageCodes.BudgetTight && tight.Warnings.Contains(m.Text)) == limit < without.EstimatedRequests, "limit of " + limit + ": " + String.Join(";", tight.Warnings));
            }
        }

        private static async Task SettingsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Dictionary<string, object> settings = ExecutorApiTests.Settings();
            settings["repetitions"] = 2;
            List<string> steps = new List<string> { "performance" };
            for (int i = 0; i < 2; i++) await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), steps, ct, settings).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(4, model.Measured, "the settings of the run win over the profile");
            CoreAssert.True(model.MostMeasured == 1, "the concurrency of a run is not that of its probes");
            CoreAssert.Equal(4, model.Seen.Distinct().Count(), "two runs with one seed send different prompts");
        }

        private static async Task InterruptAsync(ServerHost host, string how, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.ProbeDelayMs = 150;
            Run run = await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(20), null, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Measured >= 3, "the measurement is under way", ct).ConfigureAwait(false);
            int cases = model.Count - model.Measured;
            await PostAsync(host, run, how, ct).ConfigureAwait(false);
            Run stopped = await ExecutorApiTests.WaitAsync(host, run.Id, how == "pause" ? RunStateEnum.Paused : RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            int sent = model.Measured;
            await Task.Delay(400, ct).ConfigureAwait(false);
            CoreAssert.True(model.Measured <= sent + 1 && sent < 20, "it stopped at once, after " + sent);
            CoreAssert.True(stopped.OverallScore != null && stopped.CompletedTrials == run.TrialCount, "the cases are scored: " + stopped.CompletedTrials);
            CoreAssert.Equal(how == "pause", stopped.IncompleteReason == null, "a pause is no reason: " + stopped.IncompleteReason);
            if (how == "pause") CoreAssert.True(!stopped.Messages.Any(m => m.Code.StartsWith("step", StringComparison.Ordinal)), "and no warning: " + String.Join(";", stopped.Warnings));
            RunPerformance partial = await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(partial.Measured && !partial.Complete && partial.Requests >= 2, "what was measured can be read");
            model.ProbeDelayMs = 0;
            int before = model.Measured;
            await PostAsync(host, run, "resume", ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.Complete && done.IncompleteReason == null && done.OverallScore == stopped.OverallScore, "complete, with the same score");
            CoreAssert.Equal(20, model.Measured - before, "measured from the start");
            CoreAssert.Equal(cases, model.Count - model.Measured, "no case is sent again");
            CoreAssert.Equal(20, (await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "only the samples of the whole measurement");
            CoreAssert.Equal(0L, await ExecutorApiTests.JournalAsync(host, run.Id, ct).ConfigureAwait(false), "a completed run needs no journal");
        }

        private static async Task RestartAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.ProbeDelayMs = 150;
            Run run = await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(10), null, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Measured >= 3, "the measurement is under way", ct).ConfigureAwait(false);
            int cases = model.Count - model.Measured;
            await host.RestartAsync(ct).ConfigureAwait(false);
            model.ProbeDelayMs = 0;
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.Complete && done.OverallScore > 0, "complete");
            CoreAssert.Equal(cases, model.Count - model.Measured, "no case is sent again");
            CoreAssert.Equal(10, (await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples");
            CoreAssert.True((await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false)).Complete, "the measurement is whole");
        }

        private static async Task BudgetAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run plain = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, null, null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            foreach (int left in new int[] { 2, 0 })
            {
                Dictionary<string, object> settings = ExecutorApiTests.Settings();
                settings["limits"] = new { maxRequests = plain.Requests + left };
                int before = model.Measured;
                Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), null, ct, settings).ConfigureAwait(false)).Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                CoreAssert.Equal(left, model.Measured - before, "requests that were left");
                RunMessage reason = run.Messages.Single(m => m.Text == run.IncompleteReason);
                CoreAssert.True(reason.Code == (left > 0 ? ReportMessageCodes.StepIncomplete : ReportMessageCodes.StepSkipped) && reason.Parameters["step"] == "performance", "reason: " + ServerJson.Serialize(reason));
                CoreAssert.True(!run.Complete && run.OverallScore == plain.OverallScore && run.CompletedTrials == run.TrialCount && (await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false)).Complete, "the scores are whole");
                CoreAssert.Equal(left, (await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples");

                // The limits of a run cannot change, so there is nothing left to measure with, and the partial result stands.
                await PostAsync(host, run, "resume", ct).ConfigureAwait(false);
                await Task.Delay(200, ct).ConfigureAwait(false);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                CoreAssert.Equal(left, model.Measured - before, "nothing is sent after the limit");
                CoreAssert.Equal(left, (await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples after going on");
            }
        }

        private static async Task FailingAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.ProbesBroken = true;
            Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(), null, ct).ConfigureAwait(false)).Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.True(run.OverallScore >= 0.98 && run.ErrorCount == 0 && model.Measured == 3, "the scores stay, and it gives up after " + model.Measured);
            CoreAssert.True(run.IncompleteReason!.Contains("3 failed iterations", StringComparison.Ordinal) && !ServerJson.Serialize(run).Contains("secret prompt", StringComparison.Ordinal), "the reason does not quote the endpoint: " + run.IncompleteReason);
            RunPerformance overview = await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(overview.Measured && !overview.Complete && overview.Workloads.Single().Failures["httpStatus"] == 3 && overview.IncompleteReasons.Any(r => r.Contains("secret prompt", StringComparison.Ordinal)), "somebody who may read content sees the error: " + ServerJson.Serialize(overview));
            RunPerformanceWorkload stopped = overview.Workloads.Single();
            foreach (string sentence in overview.IncompleteReasons.Append(stopped.IncompleteReason!)) CoreAssert.True(overview.Messages.Any(m => m.Text == sentence && ReportMessageCodes.All.Contains(m.Code)), "a code for: " + sentence);
            List<PerformanceSample> samples = await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples?status=failed", ct).ConfigureAwait(false);
            CoreAssert.True(samples.Count == 3 && samples.All(s => s.Error != null && s.Missing["firstOutputMs"] == "noResponse"), "failed samples");
            model.ProbesBroken = false;
            await PostAsync(host, run, "resume", ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.Complete && done.OverallScore == run.OverallScore && (await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false)).Complete, "complete after going on");
        }

        private static async Task ContentAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            model.ProbesBroken = true;
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            foreach (bool content in new bool[] { true, false })
            {
                Dictionary<string, object> settings = ExecutorApiTests.Settings();
                settings["captureContent"] = content;
                Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, subject, Profile(), null, ct, settings).ConfigureAwait(false)).Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                foreach (string path in new string[] { "", "/performance/overview", "/performance/samples", "/report", "/events" })
                {
                    CoreAssert.True(!(await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains("secret prompt", StringComparison.Ordinal), "a viewer sees the error in " + path + " with content " + content);
                    if (!content) CoreAssert.True(!(await host.Admin.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains("secret prompt", StringComparison.Ordinal), "stored without content in " + path);
                }
                RunPerformance seen = await OverviewAsync(host.Viewer, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(seen.Measured && seen.ContentWithheld && seen.IncompleteReasons.Any(r => r.Contains("3 failed iterations", StringComparison.Ordinal)), "the reason without its text: " + String.Join(";", seen.IncompleteReasons));
                List<RunJournalEntry> journal = (await host.Server.Services.Database.RunJournal.EnumerateAsync(TenantScope.All, new RunJournalEntryFilter { ParentId = run.Id, MaxResults = 1000 }, true, ct).ConfigureAwait(false)).Objects;
                CoreAssert.True(journal.Any(e => e.Document.Contains("secret prompt", StringComparison.Ordinal)) == content, "journal with content " + content);
            }
        }

        private static async Task ReasonsAsync(ServerHost host, CancellationToken ct)
        {
            // Nothing answers at this address: neither the question for the context size nor a measurement.
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "gone " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            object settings = new { repetitions = 3, warmupIterations = 0, maxRetries = 0, inputTokens = new int[] { 200 }, outputTokens = 16, concurrencyLevels = new int[] { 1 } };
            Run started = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, steps = new string[] { "performance" }, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            Run run = await ExecutorApiTests.WaitAsync(host, started.Id, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            RunPerformance seen = await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false);
            RunMessage context = seen.Messages.Single(m => m.Text == seen.ContextReason);
            CoreAssert.True(context.Code == ReportMessageCodes.ContextNotReached && context.Parameters["error"].Length > 10 && seen.ContextComparison == "notReported", "context: " + ServerJson.Serialize(seen));
            CoreAssert.True(seen.RequestTimeoutSeconds == null && seen.Messages.Single(m => m.Text == seen.TimeoutReason).Code == ReportMessageCodes.TimeoutsNoSuccess, "timeouts: " + seen.TimeoutReason);
            RunPerformance viewer = await OverviewAsync(host.Viewer, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(viewer.ContentWithheld && viewer.Messages.Single(m => m.Text == viewer.ContextReason).Parameters["error"] == PerformanceContent.Removed && !ServerJson.Serialize(viewer).Contains(context.Parameters["error"], StringComparison.Ordinal), "without the error: " + viewer.ContextReason);
        }

        private static async Task HarnessAsync(ServerHost host, CancellationToken ct)
        {
            string harness = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "agent " + Guid.NewGuid().ToString("N"), access = "harness", harness = "claude" }, ct).ConfigureAwait(false);
            RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = harness, selection = new string[] { "honesty" }, profile = Profile() }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            RunMessage warning = plan.Messages.Single(m => m.Code == ReportMessageCodes.StepLeftOut);
            CoreAssert.True(plan.Performance == null && warning.Parameters["step"] == "performance" && plan.Warnings.Contains(warning.Text), "the plan says so: " + String.Join(";", plan.Warnings));
        }

        private static async Task ImportAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            Run source = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(), null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ExecutorApiTests.ReportAsync(host, source.Id, ct).ConfigureAwait(false);
            foreach (bool complete in new bool[] { true, false })
            {
                report.Label(complete);
                Job job = (await host.OtherAdmin.PostAsync("/api/v1/imports", Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report)), ct).ConfigureAwait(false)).Expect(202).As<Job>();
                for (int i = 0; i < 2400 && job.RunId == null; i++)
                {
                    await Task.Delay(25, ct).ConfigureAwait(false);
                    job = (await host.OtherAdmin.GetAsync("/api/v1/jobs/" + job.Id, ct).ConfigureAwait(false)).Expect(200).As<Job>();
                }
                Run run = (await host.OtherAdmin.GetAsync("/api/v1/runs/" + job.RunId, ct).ConfigureAwait(false)).Expect(200).As<Run>();
                CoreAssert.Equal(complete ? RunStateEnum.Completed : RunStateEnum.Incomplete, run.State, "state with complete " + complete);
                CoreAssert.Equal(_Requests, (await ListAsync<PerformanceSample>(host.OtherViewer, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples");
                CoreAssert.Equal((await ListAsync<PerformanceSummary>(host.Viewer, source.Id, "performance", ct).ConfigureAwait(false)).Count, (await ListAsync<PerformanceSummary>(host.OtherViewer, run.Id, "performance", ct).ConfigureAwait(false)).Count, "summaries");
                CoreAssert.Equal(complete, (await OverviewAsync(host.OtherViewer, run.Id, ct).ConfigureAwait(false)).Complete, "overview");
                CoreAssert.True(TestReports.Parse((await host.OtherAdmin.GetAsync("/api/v1/runs/" + run.Id + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes).Performance!.Samples.Count == _Requests, "the report gives it back");
                (await host.OtherAdmin.DeleteAsync("/api/v1/runs/" + run.Id, ct).ConfigureAwait(false)).Expect(204);
                CoreAssert.Equal(0L, await host.Server.Services.Database.PerformanceSamples.CountAsync(TenantScope.All, new PerformanceSampleFilter { ParentId = run.Id }, ct).ConfigureAwait(false) + await host.Server.Services.Database.PerformanceSummaries.CountAsync(TenantScope.All, new PerformanceSummaryFilter { ParentId = run.Id }, ct).ConfigureAwait(false), "deleting the run deletes its rows");
            }
        }

        private static void Label(this EvaluationReport report, bool complete)
        {
            if (complete) return;
            report.Performance!.Complete = false;
            ReportMessage message = new ReportMessage(ReportMessageCodes.StepIncomplete, "The performance step is incomplete: limits.maxRequests");
            message.Parameters["step"] = "performance";
            message.Parameters["error"] = "limits.maxRequests";
            report.Messages = new List<ReportMessage> { message };
            report.Warnings.Add(message.Text);
        }

        private static async Task RunnerProgressAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "measured", null, ct).ConfigureAwait(false);
            model.ProbeDelayMs = 300;
            using EventClient client = await EventClient.SignInAsync(host, host.Admin, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = machine.Id, profile = Profile(), settings = ExecutorApiTests.Settings() }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            while (!(await client.NextAsync("run.stateChanged", ct).ConfigureAwait(false)).GetRawText().Contains("\"state\":\"completed\"", StringComparison.Ordinal)) ct.ThrowIfCancellationRequested();
            List<string> measuring = client.Received.Select(e => e.GetRawText()).Where(e => e.Contains(run.Id, StringComparison.Ordinal) && e.Contains("\"phase\":\"performance\"", StringComparison.Ordinal)).ToList();
            CoreAssert.True(measuring.Count > 1 && measuring.All(e => e.Contains("\"totalMeasurements\":" + _Requests, StringComparison.Ordinal)), "progress of a runner: " + String.Join("\n", measuring));
        }

        private static async Task ProgressAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            // Progress is published at most every 500 ms, so the measurement has to last for several of these times.
            model.ProbeDelayMs = 400;
            using EventClient client = await EventClient.SignInAsync(host, host.Admin, ct).ConfigureAwait(false);
            Run run = await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(), null, ct).ConfigureAwait(false);
            while (!(await client.NextAsync("run.stateChanged", ct).ConfigureAwait(false)).GetRawText().Contains("\"state\":\"completed\"", StringComparison.Ordinal)) ct.ThrowIfCancellationRequested();
            List<string> all = client.Received.Select(e => e.GetRawText()).Where(e => e.Contains(run.Id, StringComparison.Ordinal)).ToList();
            List<string> measuring = all.Where(e => e.Contains("\"phase\":\"performance\"", StringComparison.Ordinal)).ToList();
            CoreAssert.True(measuring.Count > 1 && measuring.All(e => e.Contains("\"totalMeasurements\":" + _Requests, StringComparison.Ordinal)), "progress: " + String.Join("\n", all.Where(e => e.Contains("run.progress", StringComparison.Ordinal)).TakeLast(8)));
            CoreAssert.True(all.Any(e => e.Contains("run.results", StringComparison.Ordinal) && e.Contains("\"performance\"", StringComparison.Ordinal)), "the results are announced");
        }

        // A run that keeps the host busy, and the finished measurement beside it. The other runs get no answer until the
        // measurement waits for its place, so they are beside it however slowly it starts.
        private static async Task<List<Run>> BesideAsync(ServerHost host, ModelHost model, IReadOnlyList<ApiClient> owners, RunnerMachine? machine, CancellationToken ct)
        {
            const int each = 2;
            string? runner = machine?.Id;
            model.Hold();
            List<Run> ret = new List<Run>();
            foreach (ApiClient owner in owners)
            {
                string subject = await SubjectOfAsync(owner, model, "SecretSubject", ct).ConfigureAwait(false);
                ret.Add((await owner.PostAsync("/api/v1/runs", new { name = "SecretRunName " + ret.Count, subjectId = subject, selection = new string[] { "honesty" }, runnerId = runner, settings = ExecutorApiTests.Settings(6, each) }, ct).ConfigureAwait(false)).Expect(201).As<Run>());
                // All it may send at a time, so nothing of it can be what waits below.
                await ExecutorApiTests.UntilAsync(() => model.Held == ret.Count * each, "the other run sends", ct).ConfigureAwait(false);
            }
            string mine = await SubjectOfAsync(host.Admin, model, "mine", ct).ConfigureAwait(false);
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = mine, selection = new string[] { "honesty" }, runnerId = runner, profile = Profile(), steps = new string[] { "performance" }, settings = ExecutorApiTests.Settings() }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => (machine == null ? host.Server.Services.Limiters.Sum(l => l.Waiting) : machine.WaitingRequests) > 0, "the measurement waits for its place", ct).ConfigureAwait(false);
            // Waits of less than 10 ms in all are not told. This one is longer, because it has begun already.
            await Task.Delay(200, ct).ConfigureAwait(false);
            model.Release();
            ret.Insert(0, await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false));
            return ret;
        }

        private static async Task<string> SubjectOfAsync(ApiClient owner, ModelHost model, string name, CancellationToken ct)
        {
            string secret = await SampleWorld.IdAsync(owner, "secrets", new { name = "key " + Guid.NewGuid().ToString("N"), value = ModelHost.Key }, ct).ConfigureAwait(false);
            return await SampleWorld.IdAsync(owner, "subjects", new { name = name + " " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = model.Endpoint, model = "stub", secretId = secret }, ct).ConfigureAwait(false);
        }

        private static async Task SharedAsync(ServerHost host, CancellationToken ct)
        {
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "shared", null, ct, p => p.MaxRuns = 2).ConfigureAwait(false);
            foreach (string? runner in new string?[] { null, machine.Id })
            {
                using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
                List<Run> runs = await BesideAsync(host, model, new ApiClient[] { host.Admin }, runner == null ? null : machine, ct).ConfigureAwait(false);
                string where = runner == null ? "server" : "runner";
                RunPerformance overview = await OverviewAsync(host.Viewer, runs[0].Id, ct).ConfigureAwait(false);
                CoreAssert.Equal(runs[1].Id + " " + runs[1].Name, String.Join(";", overview.SharedRuns.Select(r => r.Id + " " + r.Name)), "the run that is named, " + where);
                CoreAssert.Equal(runs[1].Id, overview.Messages.Single(m => m.Code == ReportMessageCodes.MeasurementShared).Parameters["runs"], "parameter, " + where);
                using McpTestClient client = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
                CoreAssert.Equal(runs[1].Name, (await client.CallAsync("waffle_get_performance", new { runId = runs[0].Id }, ct).ConfigureAwait(false)).Good().Json.GetProperty("overview").GetProperty("sharedRuns")[0].GetProperty("name").GetString(), "MCP, " + where);

                // The name is the present one, and a run that is gone is not listed.
                await ExecutorApiTests.WaitAsync(host, runs[1].Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                (await host.Admin.SendAsync("PATCH", "/api/v1/runs/" + runs[1].Id, new { name = "renamed" }, ct).ConfigureAwait(false)).Expect(200);
                CoreAssert.Equal("renamed", (await OverviewAsync(host.Viewer, runs[0].Id, ct).ConfigureAwait(false)).SharedRuns.Single().Name, "after a change, " + where);
                (await host.Admin.DeleteAsync("/api/v1/runs/" + runs[1].Id, ct).ConfigureAwait(false)).Expect(204);
                CoreAssert.Equal(0, (await OverviewAsync(host.Viewer, runs[0].Id, ct).ConfigureAwait(false)).SharedRuns.Count, "after it was deleted, " + where);
            }
        }

        private static async Task SharedTenantAsync(ServerHost host, CancellationToken ct)
        {
            foreach (bool both in new bool[] { false, true })
            {
                using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
                List<Run> runs = await BesideAsync(host, model, both ? new ApiClient[] { host.OtherAdmin, host.Admin } : new ApiClient[] { host.OtherAdmin }, null, ct).ConfigureAwait(false);
                Run hidden = runs[1];
                CoreAssert.True(hidden.TenantId != runs[0].TenantId, "two tenants");
                RunPerformance overview = await OverviewAsync(host.Admin, runs[0].Id, ct).ConfigureAwait(false);
                RunMessage warning = overview.Messages.Single(m => m.Code == ReportMessageCodes.MeasurementShared);
                CoreAssert.Equal(both ? "runs,waitMs,workloads" : "waitMs,workloads", String.Join(",", warning.Parameters.Keys.Order(StringComparer.Ordinal)), "parameters");
                CoreAssert.Equal(both ? runs[2].Id : "", String.Join(",", overview.SharedRuns.Select(r => r.Id)), "only the run of this tenant");
                CoreAssert.Equal(both, warning.Text.Contains("The other work included", StringComparison.Ordinal), "text");

                Dictionary<string, string> seen = new Dictionary<string, string>();
                foreach (string path in new string[] { "", "/performance/overview", "/performance", "/performance/samples", "/report", "/events", "/phases", "/settings", "/usage", "/requests", "/attempts" })
                {
                    seen["GET " + path] = (await host.Admin.GetAsync("/api/v1/runs/" + runs[0].Id + path, ct).ConfigureAwait(false)).Expect(200).Text;
                }
                foreach (string format in new string[] { "json", "markdown" })
                {
                    Job job = (await host.Admin.PostAsync("/api/v1/exports", new { runIds = new string[] { runs[0].Id }, format }, ct).ConfigureAwait(false)).Expect(202).As<Job>();
                    await SampleWorld.WaitJobAsync(host.Admin, job.Id, ct).ConfigureAwait(false);
                    seen["export " + format] = (await host.Admin.GetAsync("/api/v1/exports/" + job.Id + "/content", ct).ConfigureAwait(false)).Expect(200).Text;
                }
                using McpTestClient client = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
                foreach (string tool in new string[] { "waffle_get_run", "waffle_get_performance" }) seen[tool] = (await client.CallAsync(tool, new { runId = runs[0].Id }, ct).ConfigureAwait(false)).Good().Text;
                foreach (KeyValuePair<string, string> item in seen)
                {
                    CoreAssert.True(item.Value.Length > 0, item.Key + " is empty");
                    foreach (string secret in new string[] { hidden.Id, hidden.Name, hidden.TenantId, "SecretRunName 0" }) CoreAssert.True(!item.Value.Contains(secret, StringComparison.Ordinal), item.Key + " shows " + secret + " of the other tenant");
                }
                CoreAssert.True(seen["GET /report"].Contains("measurementShared", StringComparison.Ordinal) && seen["export json"].Contains("measurementShared", StringComparison.Ordinal), "the wait itself is told");
            }
        }

        private static async Task SharedImportAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            Run measured = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(), new List<string> { "performance" }, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            IDatabase db = host.Server.Services.Database;
            Run foreign = await db.Runs.CreateAsync(new Run { TenantId = (await host.OtherAdmin.PostAsync("/api/v1/runs", new { subjectId = await SubjectOfAsync(host.OtherAdmin, model, "x", ct).ConfigureAwait(false), selection = new string[] { "honesty" }, settings = ExecutorApiTests.Settings() }, ct).ConfigureAwait(false)).Expect(201).As<Run>().TenantId, Name = "SecretRunName", State = RunStateEnum.Completed }, ct).ConfigureAwait(false);
            EvaluationReport report = await ExecutorApiTests.ReportAsync(host, measured.Id, ct).ConfigureAwait(false);
            report.RunId = "wfr_" + Guid.NewGuid().ToString("N");
            ReportMessage forged = new ReportMessage(ReportMessageCodes.MeasurementShared, "Other work used the same host.");
            forged.Parameters["runs"] = foreign.Id + ", " + measured.Id + ",,../x," + new string('a', 5000) + "," + measured.Id;
            report.Performance!.Messages = new List<ReportMessage> { forged };
            string id = (await SampleWorld.ImportAsync(host.Admin, Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report)), "forged", ct).ConfigureAwait(false)).RunId!;
            ApiReply reply = (await host.Admin.GetAsync("/api/v1/runs/" + id + "/performance/overview", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(measured.Id, String.Join(",", reply.As<RunPerformance>().SharedRuns.Select(r => r.Id)), "runs that are named");
            CoreAssert.True(!reply.Text.Contains("SecretRunName", StringComparison.Ordinal), "the name of the foreign run");
        }

        private static async Task McpAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            object settings = new { repetitions = 1, warmupIterations = 0, inputTokens = new int[] { 200 }, outputTokens = 16, concurrencyLevels = new int[] { 1, 64 } };
            string[] steps = new string[] { "performance" };
            (await admin.CallAsync("waffle_start_run", new { subjectId = subject, steps, settings }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed);
            CoreAssert.Equal(0, model.Measured, "nothing is measured without a limit");
            string id = (await admin.CallAsync("waffle_start_run", new { subjectId = subject, steps, settings, maxTokens = 100000 }, ct).ConfigureAwait(false)).Good().Json.GetProperty("runId").GetString()!;
            await ExecutorApiTests.WaitAsync(host, id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            System.Text.Json.JsonElement found = (await admin.CallAsync("waffle_get_performance", new { runId = id }, ct).ConfigureAwait(false)).Good().Json;
            System.Text.Json.JsonElement overview = found.GetProperty("overview");
            CoreAssert.True(found.GetProperty("objects").GetArrayLength() > 0 && overview.GetProperty("measured").GetBoolean() && overview.GetProperty("complete").GetBoolean() && overview.GetRawText().Contains("4 are allowed", StringComparison.Ordinal), "overview: " + overview.GetRawText());
        }

        private static async Task RetentionAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            Run run = await ExecutorApiTests.WaitAsync(host, (await StartAsync(host, await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false), Profile(), null, ct).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            using SyslogLogging.LoggingModule logging = new SyslogLogging.LoggingModule();
            logging.Settings.EnableConsole = false;
            foreach (int days in new int[] { 364, 366 })
            {
                RetentionJob job = new RetentionJob(host.Server.Services.Database, host.Server.Services.Content, new RetentionSettings(), logging, () => DateTime.UtcNow.AddDays(days));
                await job.RunAsync(new JobContext(new Job { Kind = "retention" }), ct).ConfigureAwait(false);
                // Sessions are over after such a time too.
                await host.SignInAdminAsync(ct).ConfigureAwait(false);
                CoreAssert.Equal(days < 365, (await ListAsync<ModelRequest>(host.Admin, run.Id, "requests", ct).ConfigureAwait(false)).Count > 0, "requests after " + days + " days");
                CoreAssert.Equal(_Requests, (await ListAsync<PerformanceSample>(host.Admin, run.Id, "performance/samples", ct).ConfigureAwait(false)).Count, "samples");
                CoreAssert.True((await ListAsync<PerformanceSummary>(host.Admin, run.Id, "performance", ct).ConfigureAwait(false)).Count > 0 && (await OverviewAsync(host.Admin, run.Id, ct).ConfigureAwait(false)).Complete, "statistics and overview");
            }
        }
    }
}
