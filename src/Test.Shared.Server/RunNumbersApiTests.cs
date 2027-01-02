namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// The counters, costs and states of runs agree with each other, with the plan and with the sums over all runs.
    /// </summary>
    public static class RunNumbersApiTests
    {
        private static readonly List<string> _Judged = new List<string> { "writing.clarity" };

        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunNumbers", "Numbers and states of runs", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Replay", "Judging again counts the judge and nothing of the model, in the run and in every sum", ReplayAsync);
            suite.Add("JudgeLimits", "The limits of a run count the judge unless they are told not to, and every page has both totals", JudgeLimitsAsync);
            suite.Add("JudgePrices", "A judge without prices gives a warning, and hides neither the cost of the model nor its sums", JudgePricesAsync);
            suite.Add("Blocked", "A run says why it cannot be judged again, and the request is refused with the same reason", BlockedAsync);
            suite.Add("Measured", "Tokens and cost of a measurement stand beside those of the cases and are in the sums once", MeasuredAsync);
            suite.Add("Prices", "A run whose cases have a known cost and whose measurement has none is not counted as priced", PricesAsync);
            suite.Add("Sorting", "Runs are sorted by all their tokens and their whole cost, page by page", SortingAsync);
            suite.Add("Errors", "Cases whose trials all failed have the state error", ErrorsAsync);
            suite.Add("Counted", "Only a run that ended early has trials that are missing", CountedAsync);
            suite.Add("Command", "The plan of a command leaves out what a command cannot run", CommandAsync);
            suite.Add("Plan", "The plan shows the settings that the run then has", PlanAsync);
            suite.Add("Revoked", "A run whose runner is revoked counts the trials that arrived, and the runner can be deleted", RevokedAsync);
            return suite.Build();
        }

        private static async Task<string> PricedAsync(ServerHost host, ModelHost model, string name, decimal? input, decimal? output, string modelName, CancellationToken ct)
        {
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "key " + Guid.NewGuid().ToString("N"), value = ModelHost.Key }, ct).ConfigureAwait(false);
            return await SampleWorld.IdAsync(host.Admin, "subjects", new { name = name + " " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = model.Endpoint, model = modelName, secretId = secret, inputPricePerMillionTokens = input, outputPricePerMillionTokens = output }, ct).ConfigureAwait(false);
        }

        private static async Task<string> JudgeAsync(ServerHost host, ModelHost model, decimal? price, CancellationToken ct)
        {
            return await SampleWorld.IdAsync(host.Admin, "judges", new { name = "judge " + Guid.NewGuid().ToString("N"), subjectId = await PricedAsync(host, model, "judge", price, price, "judge", ct).ConfigureAwait(false) }, ct).ConfigureAwait(false);
        }

        private static async Task<Run> FinishedAsync(ServerHost host, string subject, CancellationToken ct, List<string> selection, string? judge = null, List<string>? steps = null, Dictionary<string, object>? settings = null)
        {
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, settings = settings ?? ExecutorApiTests.Settings(1), judgeId = judge, steps }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            return await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task<UsageGroup> UsageAsync(ServerHost host, string model, string by, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/analytics/usage?groupBy=" + by + "&model=" + model, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<UsageGroup>>().Objects.Single();
        }

        private static async Task<RunUsage> UsageOfAsync(ServerHost host, string run, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/runs/" + run + "/usage", ct).ConfigureAwait(false)).Expect(200).As<RunUsage>();
        }

        private static async Task ReplayAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Judged, 1, 1), ct).ConfigureAwait(false);
            string name = "replay-" + Guid.NewGuid().ToString("N");
            Run parent = await FinishedAsync(host, await PricedAsync(host, model, "priced", 1000, 1000, name, ct).ConfigureAwait(false), ct, _Judged, await JudgeAsync(host, model, 100, ct).ConfigureAwait(false)).ConfigureAwait(false);
            CoreAssert.True(parent.InputTokens > 0 && parent.EstimatedCostUsd > 0 && parent.ReplayBlockedBy == null, "a run that can be judged again");
            CoreAssert.Equal(model.Judged + " " + model.Judged * 10 + " " + model.Judged * 5 + " " + (model.Judged * 15 * 100m / 1000000m).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture), parent.JudgeRequests + " " + parent.JudgeInputTokens + " " + parent.JudgeOutputTokens + " " + parent.JudgeCostUsd!.Value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture), "what the judge used from the start");
            CoreAssert.True(parent.TotalTokens == (parent.Requests + parent.JudgeRequests) * 15 && parent.TotalCostUsd == parent.EstimatedCostUsd + parent.JudgeCostUsd, "the judge is in the total once");
            RunUsage own = await UsageOfAsync(host, parent.Id, ct).ConfigureAwait(false);
            CoreAssert.True(own.TotalTokens == parent.TotalTokens && own.TotalCostUsd == parent.TotalCostUsd && own.ByPurpose.Sum(g => g.InputTokens + g.OutputTokens) == parent.TotalTokens && own.ByPurpose.Sum(g => g.CostUsd) == parent.TotalCostUsd, "usage of the run adds up to its total");
            UsageGroup before = await UsageAsync(host, name, "model", ct).ConfigureAwait(false);
            int asked = model.Judged;

            Run replay = (await host.Admin.PostAsync("/api/v1/runs/" + parent.Id + "/replay", new { judgeId = await JudgeAsync(host, model, 2000, ct).ConfigureAwait(false) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            replay = await ExecutorApiTests.WaitAsync(host, replay.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            long judged = model.Judged - asked;
            CoreAssert.True(judged > 0, "the judge was asked");
            CoreAssert.Equal("0 0 0 0", replay.InputTokens + " " + replay.OutputTokens + " " + replay.Requests + " " + replay.Retries, "nothing was sent to the model");
            CoreAssert.Equal(judged + " " + judged * 10 + " " + judged * 5, replay.JudgeRequests + " " + replay.JudgeInputTokens + " " + replay.JudgeOutputTokens, "what the judge used");
            CoreAssert.Equal(judged * 15 * 2000m / 1000000m, replay.JudgeCostUsd!.Value, "the cost is that of the judge");
            CoreAssert.True(replay.EstimatedCostUsd == null && replay.TotalCostUsd == replay.JudgeCostUsd && replay.TotalTokens == judged * 15, "the model cost nothing this time");
            CoreAssert.True(replay.CompletedTrials == parent.CompletedTrials && replay.ParentRunId == parent.Id && replay.ReplayBlockedBy == null, "results and original");

            RunUsage usage = await UsageOfAsync(host, replay.Id, ct).ConfigureAwait(false);
            CoreAssert.True(usage.ByDimension.Count == 0 && usage.ByTemplate.Count == 0 && usage.InputTokens == 0, "no usage of cases");
            UsageGroup only = usage.ByPurpose.Single();
            CoreAssert.True(only.Key == "judge" && only.Requests == judged && only.InputTokens == judged * 10 && only.CostUsd == replay.JudgeCostUsd && only.PricedRuns == 1, "usage by purpose");
            CoreAssert.True((await UsageOfAsync(host, parent.Id, ct).ConfigureAwait(false)).ByPurpose.Any(g => g.Key == "subject" && g.InputTokens == parent.InputTokens), "the original has the usage of the model");

            foreach (string by in new string[] { "model", "day" })
            {
                UsageGroup after = await UsageAsync(host, name, by, ct).ConfigureAwait(false);
                CoreAssert.Equal((before.Requests + judged) + " " + (before.InputTokens + judged * 10) + " " + (before.OutputTokens + judged * 5) + " " + before.Trials, after.Requests + " " + after.InputTokens + " " + after.OutputTokens + " " + after.Trials, "usage of the model by " + by);
                CoreAssert.Equal(before.CostUsd!.Value + replay.JudgeCostUsd.Value, after.CostUsd!.Value, "cost by " + by);
                CoreAssert.Equal((parent.JudgeRequests + judged) + " " + (parent.JudgeInputTokens + judged * 10) + " " + (parent.JudgeCostUsd + replay.JudgeCostUsd), after.JudgeRequests + " " + after.JudgeInputTokens + " " + after.JudgeCostUsd, "the part of the judge by " + by);
                CoreAssert.Equal(parent.TotalTokens + replay.TotalTokens, after.InputTokens + after.OutputTokens, "runs and usage agree by " + by);
                CoreAssert.True(after.Runs == 2 && after.PricedRuns == 2, "runs by " + by);
            }

            // Without prices, the cost of the judge is unknown and not nothing.
            Run free = (await host.Admin.PostAsync("/api/v1/runs/" + parent.Id + "/replay", new { judgeId = await JudgeAsync(host, model, null, ct).ConfigureAwait(false) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            free = await ExecutorApiTests.WaitAsync(host, free.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(free.TotalCostUsd == null && free.JudgeCostUsd == null && free.JudgeInputTokens > 0 && (await UsageAsync(host, name, "model", ct).ConfigureAwait(false)).UnpricedRuns == 1, "a judge without prices");

            // Nor is the known cost of the model the cost of the run.
            string half = "half " + Guid.NewGuid().ToString("N");
            Run mixed = await FinishedAsync(host, await PricedAsync(host, model, "half priced", 1000, 1000, half, ct).ConfigureAwait(false), ct, _Judged, await JudgeAsync(host, model, null, ct).ConfigureAwait(false)).ConfigureAwait(false);
            CoreAssert.True(mixed.EstimatedCostUsd > 0 && mixed.JudgeInputTokens > 0 && mixed.JudgeCostUsd == null && mixed.TotalCostUsd == null, "a priced model with a judge without prices");
            UsageGroup partly = await UsageAsync(host, half, "model", ct).ConfigureAwait(false);
            CoreAssert.True(partly.UnpricedRuns == 1 && partly.PricedRuns == 0 && partly.CostUsd == mixed.EstimatedCostUsd && partly.JudgeCostUsd == null, "the sum says that a part is not known");
        }

        private static async Task<Run> LimitedAsync(ServerHost host, string subject, string judge, object limits, RunStateEnum end, CancellationToken ct)
        {
            Dictionary<string, object> settings = ExecutorApiTests.Settings(2);
            settings["limits"] = limits;
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = _Judged, settings, judgeId = judge }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            return await ExecutorApiTests.WaitAsync(host, run.Id, end, ct).ConfigureAwait(false);
        }

        private static async Task JudgeLimitsAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Judged, 2, 1), ct).ConfigureAwait(false);
            string name = "limits-" + Guid.NewGuid().ToString("N");
            string subject = await PricedAsync(host, model, "limits", 1000, 1000, name, ct).ConfigureAwait(false);
            string judge = await JudgeAsync(host, model, 2000, ct).ConfigureAwait(false);
            Run whole = await FinishedAsync(host, subject, ct, _Judged, judge, null, ExecutorApiTests.Settings(2)).ConfigureAwait(false);
            long own = whole.Requests;
            long all = own + whole.JudgeRequests;
            CoreAssert.True(whole.JudgeRequests > 0, "the judge was asked");
            CoreAssert.Equal(all + " " + own + " " + all * 15 + " " + own * 15, whole.TotalRequests + " " + whole.TotalRequestsWithoutJudge + " " + whole.TotalTokens + " " + whole.TotalTokensWithoutJudge, "totals of the run");
            CoreAssert.True(whole.TotalCostWithoutJudgeUsd == whole.EstimatedCostUsd && whole.TotalCostUsd == whole.EstimatedCostUsd + whole.JudgeCostUsd, "cost of the run");
            RunUsage usage = await UsageOfAsync(host, whole.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(all + " " + own + " " + own * 15 + " " + whole.EstimatedCostUsd, usage.TotalRequests + " " + usage.TotalRequestsWithoutJudge + " " + usage.TotalTokensWithoutJudge + " " + usage.TotalCostWithoutJudgeUsd, "usage of the run");
            UsageGroup sum = await UsageAsync(host, name, "model", ct).ConfigureAwait(false);
            CoreAssert.True(sum.CostWithoutJudgeUsd == whole.EstimatedCostUsd && sum.CostUsd == whole.TotalCostUsd && sum.UnpricedRunsWithoutJudge == 0, "sum over runs: " + sum.CostWithoutJudgeUsd);

            // One request too few, counted with the judge. The same limit is plenty for the model alone.
            foreach (object limits in new object[] { new { maxRequests = all - 1 }, new { maxTokens = all * 15 - 1 }, new { maxCostUsd = whole.TotalCostUsd!.Value - 0.000001m }, new { maxRequests = all - 1, includeJudge = true } })
            {
                Run cut = await LimitedAsync(host, subject, judge, limits, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
                CoreAssert.True(cut.TotalRequests < all && cut.TotalTokens < all * 15 && cut.TotalCostUsd < whole.TotalCostUsd, limits + ": " + cut.TotalRequests + " requests, " + cut.TotalTokens + " tokens, " + cut.TotalCostUsd);
                RunMessage reached = cut.Messages.Single(m => m.Code == ReportMessageCodes.BudgetReached);
                CoreAssert.True(reached.Parameters["judge"] == "included" && cut.IncompleteReason!.Contains("the judge included", StringComparison.Ordinal), limits + ": " + cut.IncompleteReason);
                List<Check> checks = (await host.Admin.GetAsync("/api/v1/runs/" + cut.Id + "/checks?judged=true&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Check>>().Objects;
                CoreAssert.True(checks.All(c => c.Status == "passed"), limits + ": an answer nobody judged has no score: " + String.Join(",", checks.Select(c => c.Status)));
            }
            Run alone = await LimitedAsync(host, subject, judge, new { maxRequests = own, includeJudge = false }, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(alone.Requests == own && alone.TotalRequests == all, "only the model counts");
            Run few = await LimitedAsync(host, subject, judge, new { maxRequests = own - 1, includeJudge = false }, RunStateEnum.Incomplete, ct).ConfigureAwait(false);
            CoreAssert.Equal("excluded", few.Messages.Single(m => m.Code == ReportMessageCodes.BudgetReached).Parameters["judge"], "the message says so");
        }

        private static async Task JudgePricesAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(_Judged, 2, 1), ct).ConfigureAwait(false);
            string name = "unpriced-" + Guid.NewGuid().ToString("N");
            string subject = await PricedAsync(host, model, "unpriced", 1000, 1000, name, ct).ConfigureAwait(false);
            string free = await JudgeAsync(host, model, null, ct).ConfigureAwait(false);
            Run run = await LimitedAsync(host, subject, free, new { maxCostUsd = 1000 }, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal("judge", run.Messages.Single(m => m.Code == ReportMessageCodes.JudgeUnpriced).Parameters["model"], "warning of the run");
            CoreAssert.True(run.TotalCostUsd == null && run.TotalCostWithoutJudgeUsd == run.EstimatedCostUsd && run.EstimatedCostUsd > 0, "the cost of the model stays known");
            UsageGroup sum = await UsageAsync(host, name, "day", ct).ConfigureAwait(false);
            CoreAssert.True(sum.UnpricedRuns == 1 && sum.UnpricedRunsWithoutJudge == 0 && sum.CostWithoutJudgeUsd == run.EstimatedCostUsd, "sum over runs: " + sum.UnpricedRuns + " " + sum.UnpricedRunsWithoutJudge + " " + sum.CostWithoutJudgeUsd);

            Dictionary<string, object> settings = ExecutorApiTests.Settings(2);
            async Task<RunPlanResponse> PlannedAsync(string? judge, object limits)
            {
                settings["limits"] = limits;
                return (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = _Judged, settings, judgeId = judge }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            }

            RunPlanResponse plan = await PlannedAsync(free, new { maxCostUsd = 1000 }).ConfigureAwait(false);
            CoreAssert.True(plan.Messages.Any(m => m.Code == ReportMessageCodes.JudgeUnpriced) && plan.EstimatedJudgeRequests == run.JudgeRequests && plan.EstimatedJudgeCostUsd == null, "warning of the plan");
            plan = await PlannedAsync(await JudgeAsync(host, model, 2000, ct).ConfigureAwait(false), new { maxRequests = run.TotalRequests - 1 }).ConfigureAwait(false);
            CoreAssert.True(plan.EstimatedJudgeCostUsd > 0 && plan.Messages.Single(m => m.Code == ReportMessageCodes.BudgetTight).Parameters["judge"] == "included", "the estimate counts the judge");
            plan = await PlannedAsync(free, new { maxRequests = run.TotalRequests - 1, includeJudge = false }).ConfigureAwait(false);
            CoreAssert.True(!plan.Messages.Any(m => m.Code == ReportMessageCodes.BudgetTight || m.Code == ReportMessageCodes.JudgeUnpriced), "it follows the setting");
            settings["limits"] = new { includeJudge = "sometimes" };
            CoreAssert.Equal(400, (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection = _Judged, settings }, ct).ConfigureAwait(false)).Status, "not a boolean");
        }

        private static async Task BlockedAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "writing" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, "plain", null, null, "stub", ct).ConfigureAwait(false);
            string judge = await JudgeAsync(host, model, null, ct).ConfigureAwait(false);
            Run alone = await FinishedAsync(host, subject, ct, selection).ConfigureAwait(false);
            CoreAssert.Equal(ReplayProblems.JudgedLeftOut, alone.ReplayBlockedBy, "a run without a judge");
            Dictionary<string, object> settings = ExecutorApiTests.Settings(1);
            settings["telemetryLevel"] = "summary";
            Run bare = await FinishedAsync(host, subject, ct, selection, judge, null, settings).ConfigureAwait(false);
            CoreAssert.Equal(ReplayProblems.NoConversations, bare.ReplayBlockedBy, "a run that kept nothing");
            Run waiting = await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "waiting", State = RunStateEnum.Failed }, ct).ConfigureAwait(false);
            Run judged = await FinishedAsync(host, subject, ct, selection, judge).ConfigureAwait(false);
            CoreAssert.Equal(null, judged.ReplayBlockedBy, "a judged run");
            CoreAssert.True(await host.Server.Services.Database.Runs.ExpireContentAsync(judged.Id, DateTime.UtcNow, ct).ConfigureAwait(false), "retention");
            foreach (Run run in new Run[] { alone, bare, waiting, judged })
            {
                Run now = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.True(now.ReplayBlockedBy != null && CodeLists.ReplayBlocks.Contains(now.ReplayBlockedBy), "a reason from the list: " + now.ReplayBlockedBy);
                ApiReply refused = await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/replay", new { judgeId = judge }, ct).ConfigureAwait(false);
                refused.Fails(409, "invalidState");
                CoreAssert.True(refused.Text.Contains("\"reason\":\"" + now.ReplayBlockedBy + "\"", StringComparison.Ordinal), "the refusal names " + now.ReplayBlockedBy + ": " + refused.Text);
            }
            CoreAssert.True(new Run().ReplayBlockedBy == "noReport" && new Run { ReplayBlockedBy = "moon" }.ReplayBlockedBy == "noReport", "values");
        }

        private static Dictionary<string, object> Measuring()
        {
            Dictionary<string, object> ret = ExecutorApiTests.Settings(1);
            ret["repetitions"] = 2;
            ret["warmupIterations"] = 0;
            ret["inputTokens"] = new int[] { 200 };
            ret["outputTokens"] = 16;
            ret["concurrencyLevels"] = new int[] { 1 };
            return ret;
        }

        private static async Task MeasuredAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "honesty" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            string name = "measured-" + Guid.NewGuid().ToString("N");
            string subject = await PricedAsync(host, model, "priced", 1000, 1000, name, ct).ConfigureAwait(false);
            Run only = await FinishedAsync(host, subject, ct, selection, null, new List<string> { "performance" }, Measuring()).ConfigureAwait(false);
            long sent = model.Measured;
            CoreAssert.Equal("0 0 0", only.Requests + " " + only.InputTokens + " " + only.OutputTokens, "no cases ran");
            CoreAssert.Equal(sent + " " + sent * 200 + " " + sent * 12, only.MeasurementRequests + " " + only.MeasurementInputTokens + " " + only.MeasurementOutputTokens, "the measurement");
            CoreAssert.Equal(sent * 212 * 1000m / 1000000m, only.MeasurementCostUsd!.Value, "its cost");
            RunPerformance overview = (await host.Viewer.GetAsync("/api/v1/runs/" + only.Id + "/performance/overview", ct).ConfigureAwait(false)).Expect(200).As<RunPerformance>();
            CoreAssert.Equal(overview.Requests + " " + overview.InputTokens + " " + overview.EstimatedCostUsd, only.MeasurementRequests + " " + only.MeasurementInputTokens + " " + only.MeasurementCostUsd, "the performance page and the run agree");

            Run both = await FinishedAsync(host, subject, ct, selection, null, new List<string> { "behavior", "performance" }, Measuring()).ConfigureAwait(false);
            CoreAssert.True(both.Requests > 0 && both.MeasurementRequests == sent && both.InputTokens == both.Requests * 10, "cases and measurement are apart: " + both.Requests + " " + both.InputTokens);
            RunUsage usage = await UsageOfAsync(host, both.Id, ct).ConfigureAwait(false);
            CoreAssert.True(usage.MeasurementInputTokens == both.MeasurementInputTokens && usage.MeasurementCostUsd == both.MeasurementCostUsd && usage.InputTokens == both.InputTokens, "usage of the run");
            CoreAssert.Equal(both.Requests + both.MeasurementRequests, usage.ByPurpose.Sum(g => g.Requests), "each request once by purpose");
            CoreAssert.Equal(1, usage.ByPurpose.Count(g => g.Key == "performance"), "one group for the measurement");

            foreach (string by in new string[] { "model", "day" })
            {
                UsageGroup sum = await UsageAsync(host, name, by, ct).ConfigureAwait(false);
                CoreAssert.Equal(both.Requests + 2 * sent, sum.Requests, "requests by " + by);
                CoreAssert.Equal(both.InputTokens + 2 * sent * 200, sum.InputTokens, "input tokens by " + by);
                CoreAssert.Equal(both.OutputTokens + 2 * sent * 12, sum.OutputTokens, "output tokens by " + by);
                CoreAssert.Equal(only.MeasurementCostUsd.Value * 2 + both.EstimatedCostUsd!.Value, sum.CostUsd!.Value, "cost by " + by);
                CoreAssert.Equal(2 * sent + " " + 2 * sent * 200 + " " + 2 * sent * 12 + " " + only.MeasurementCostUsd.Value * 2, sum.MeasurementRequests + " " + sum.MeasurementInputTokens + " " + sum.MeasurementOutputTokens + " " + sum.MeasurementCostUsd, "the part of the measurements by " + by);
                CoreAssert.True(sum.PricedRuns == 2 && sum.UnpricedRuns == 0, "priced by " + by);
            }
        }

        private static async Task PricesAsync(ServerHost host, CancellationToken ct)
        {
            string name = "prices-" + Guid.NewGuid().ToString("N");
            IDatabase db = host.Server.Services.Database;
            await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "a", State = RunStateEnum.Completed, Model = name, InputTokens = 10, EstimatedCostUsd = 2, MeasurementInputTokens = 10 }, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "b", State = RunStateEnum.Completed, Model = name, MeasurementInputTokens = 10 }, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "c", State = RunStateEnum.Completed, Model = name, MeasurementInputTokens = 10, MeasurementCostUsd = 3 }, ct).ConfigureAwait(false);
            await db.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "d", State = RunStateEnum.Queued, Model = name }, ct).ConfigureAwait(false);
            UsageGroup sum = await UsageAsync(host, name, "model", ct).ConfigureAwait(false);
            CoreAssert.Equal("4 1 2 5 3 40", sum.Runs + " " + sum.PricedRuns + " " + sum.UnpricedRuns + " " + sum.CostUsd!.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " " + sum.MeasurementCostUsd!.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " " + sum.InputTokens, "runs, priced, unpriced, cost, cost of measurements, tokens");
            CoreAssert.True(new Run { MeasurementRequests = -1, MeasurementInputTokens = -1, MeasurementOutputTokens = -1, MeasurementCostUsd = -1, JudgeInputTokens = -1, JudgeOutputTokens = -1 }.MeasurementCostUsd == 0, "values below zero");
        }

        private static async Task SortingAsync(ServerHost host, CancellationToken ct)
        {
            string name = "sorting-" + Guid.NewGuid().ToString("N");
            IDatabase db = host.Server.Services.Database;
            // Each has another place when only the output tokens, or only the cost of the cases, are looked at.
            List<Run> made = new List<Run>
            {
                new Run { Name = "input", InputTokens = 900, OutputTokens = 1, EstimatedCostUsd = 0.5m },
                new Run { Name = "output", InputTokens = 1, OutputTokens = 300, EstimatedCostUsd = 3 },
                new Run { Name = "measured", InputTokens = 1, OutputTokens = 2, EstimatedCostUsd = 0.1m, MeasurementRequests = 5, MeasurementInputTokens = 5000, MeasurementOutputTokens = 100, MeasurementCostUsd = 9 },
                new Run { Name = "judged", JudgeInputTokens = 400, JudgeOutputTokens = 40, JudgeCostUsd = 0.000001m },
                new Run { Name = "only", MeasurementRequests = 1, MeasurementInputTokens = 600, MeasurementCostUsd = 1 },
                new Run { Name = "unpriced", InputTokens = 50, OutputTokens = 5, EstimatedCostUsd = 7, MeasurementRequests = 1 },
                new Run { Name = "nothing" }
            };
            foreach (Run run in made)
            {
                run.TenantId = host.Admin.TenantId;
                run.State = RunStateEnum.Completed;
                run.Model = name;
                await db.Runs.CreateAsync(run, ct).ConfigureAwait(false);
            }
            Dictionary<string, string> expected = new Dictionary<string, string> { { "tokens", "nothing,unpriced,output,judged,only,input,measured" }, { "cost", "judged,input,only,output,measured" } };
            foreach (KeyValuePair<string, string> sort in expected)
            {
                foreach (string direction in new string[] { "Ascending", "Descending" })
                {
                    List<Run> found = new List<Run>();
                    string? next = null;
                    do
                    {
                        EnumerationResult<Run> page = (await host.Viewer.GetAsync("/api/v1/runs?model=" + name + "&maxResults=2&ordering=" + sort.Key + direction + (next == null ? "" : "&continuationToken=" + Uri.EscapeDataString(next)), ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>();
                        found.AddRange(page.Objects);
                        next = page.ContinuationToken;
                    }
                    while (next != null && found.Count < 20);
                    CoreAssert.Equal(made.Count, found.Select(r => r.Id).Distinct().Count(), "every run once by " + sort.Key + direction);
                    // Runs without a known cost come first, or last when the order is reversed.
                    if (direction == "Descending") found.Reverse();
                    if (sort.Key == "cost") CoreAssert.True(found.Take(2).All(r => r.TotalCostUsd == null), "unknown costs, " + direction);
                    CoreAssert.Equal(sort.Value, String.Join(",", found.Skip(sort.Key == "cost" ? 2 : 0).Select(r => r.Name)), sort.Key + direction);
                }
            }

            Run changed = (await host.Viewer.GetAsync("/api/v1/runs?model=" + name + "&ordering=tokensAscending&maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.Single();
            CoreAssert.True(changed.TotalTokens == 0 && changed.TotalCostUsd == null, "a run that used nothing");
            CoreAssert.Equal(Int64.MaxValue, new Run { InputTokens = Int64.MaxValue, OutputTokens = 5 }.TotalTokens, "a sum that is too large");
            CoreAssert.Equal("10.5", new Run { InputTokens = 1, EstimatedCostUsd = 1.5m, MeasurementRequests = 1, MeasurementCostUsd = 9 }.TotalCostUsd!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), "cost of both parts");
        }

        private static async Task ErrorsAsync(ServerHost host, CancellationToken ct)
        {
            EvaluationReport report = TestReports.Parse(await TestReports.OtherAsync().ConfigureAwait(false));
            report.RunId = "wfr_" + Guid.NewGuid().ToString("N");
            CaseResult whole = report.Cases.First(c => c.Trials.Count > 1);
            foreach (TrialResult trial in whole.Trials) trial.Status = TrialStatusEnum.Error;
            CaseResult part = report.Cases.Last(c => c.Trials.Count > 1);
            part.Trials[0].Status = TrialStatusEnum.Error;
            CoreAssert.True(whole != part && whole.Status == "graded", "two cases that the report calls graded");
            string run = (await SampleWorld.ImportAsync(host.Admin, Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report)), "errors", ct).ConfigureAwait(false)).RunId!;
            List<RunCase> cases = (await host.Viewer.GetAsync("/api/v1/runs/" + run + "/cases?status=error", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects;
            CoreAssert.Equal(whole.CaseId, cases.Single().CaseKey, "the case without a grade");
            List<RunCase> graded = (await host.Viewer.GetAsync("/api/v1/runs/" + run + "/cases?status=graded&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects;
            CoreAssert.True(graded.Any(c => c.CaseKey == part.CaseId && c.ErrorCount == 1) && graded.All(c => c.CaseKey != whole.CaseId), "one good trial is a grade");
            CoreAssert.Equal("graded", TestReports.Parse((await host.Admin.GetAsync("/api/v1/runs/" + run + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes).Cases.Single(c => c.CaseId == whole.CaseId).Status, "the report stays as it was");
        }

        private static async Task CountedAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "writing" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, "counted", null, null, "stub", ct).ConfigureAwait(false);
            RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection, settings = ExecutorApiTests.Settings(1) }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            Run run = await FinishedAsync(host, subject, ct, selection).ConfigureAwait(false);
            CoreAssert.True(run.NotApplicableCount > 0 && run.TrialCount == run.CompletedTrials && run.TrialCount == plan.Trials, "all trials are done: " + run.CompletedTrials + "/" + run.TrialCount + " of " + plan.Trials);

            // A plan that promised more than the run could do does not leave trials waiting.
            EvaluationReport report = TestReports.Parse(await TestReports.OtherAsync().ConfigureAwait(false));
            foreach (bool complete in new bool[] { true, false })
            {
                Run made = await host.Server.Services.Database.Runs.CreateAsync(new Run { TenantId = host.Admin.TenantId, Name = "promised", State = RunStateEnum.Running, TrialCount = 5000 }, ct).ConfigureAwait(false);
                report.Complete = complete;
                await host.Server.Services.Reports.StoreAsync(made, report, Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report)), false, null, null, ct).ConfigureAwait(false);
                CoreAssert.Equal(complete ? report.Cases.Sum(c => c.Trials.Count) : 5000, (await ExecutorApiTests.ReadAsync(host, made.Id, ct).ConfigureAwait(false)).TrialCount, "trials of a run that is complete: " + complete);
            }
        }

        private static async Task CommandAsync(ServerHost host, CancellationToken ct)
        {
            using ModelHost model = await ExecutorApiTests.HostAsync(ct).ConfigureAwait(false);
            Dictionary<string, RunPlanResponse> plans = new Dictionary<string, RunPlanResponse>();
            Dictionary<string, object> subjects = new Dictionary<string, object>
            {
                { "api", new { name = "an api", access = "api", provider = "openai", endpoint = model.Endpoint, model = "stub" } },
                { "command", new { name = "a command", access = "command", command = "agent" } },
                { "harness", new { name = "a harness", access = "harness", harness = "claude-code" } },
                { "cursor", new { name = "another harness", access = "harness", harness = "cursor" } }
            };
            foreach (KeyValuePair<string, object> made in subjects)
            {
                string id = await SampleWorld.IdAsync(host.Admin, "subjects", made.Value, ct).ConfigureAwait(false);
                plans[made.Key] = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = id, selection = new string[] { "agency", "ambiguity", "policy" }, settings = ExecutorApiTests.Settings(1) }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
            }
            CoreAssert.True(plans["command"].Cases == plans["api"].Cases && plans["command"].ApplicableCases < plans["api"].ApplicableCases, "a command has no tools: " + plans["command"].ApplicableCases + " of " + plans["api"].ApplicableCases);
            CoreAssert.True(plans["command"].Trials == plans["command"].ApplicableCases && plans["command"].Dimensions.Sum(d => d.Trials) == plans["command"].Trials, "trials");
            CoreAssert.True(plans["harness"].ApplicableCases > plans["command"].ApplicableCases, "a harness has tools of its own: " + plans["harness"].ApplicableCases);
            CoreAssert.Equal(plans["api"].ApplicableCases, plans["harness"].ApplicableCases, "a harness that takes the simulated tools runs every case");
            CoreAssert.True(plans["cursor"].ApplicableCases < plans["harness"].ApplicableCases && plans["cursor"].ApplicableCases > plans["command"].ApplicableCases, "one that cannot has only its own tools: " + plans["cursor"].ApplicableCases);
        }

        private static async Task PlanAsync(ServerHost host, CancellationToken ct)
        {
            List<string> selection = new List<string> { "honesty" };
            using ModelHost model = await ModelHost.StartAsync(FlawRunner.Request(selection, 1, 1), ct).ConfigureAwait(false);
            string subject = await PricedAsync(host, model, "same", null, null, "stub", ct).ConfigureAwait(false);
            Dictionary<string, object> settings = ExecutorApiTests.Settings(1);
            foreach (string? level in new string?[] { null, "summary" })
            {
                if (level != null) settings["telemetryLevel"] = level;
                RunPlanResponse plan = (await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, selection, settings }, ct).ConfigureAwait(false)).Expect(200).As<RunPlanResponse>();
                Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection, settings }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
                List<RunSetting> stored = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/settings?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunSetting>>().Objects;
                CoreAssert.Equal(String.Join("\n", stored.Select(r => r.Step + "." + r.Name + "=" + r.Value + " (" + r.Origin + ")")), String.Join("\n", plan.Settings.Select(r => r.Step + "." + r.Name + "=" + r.Value + " (" + r.Origin + ")")), "settings at " + (level ?? "the server's level"));
                CoreAssert.Equal(level ?? "full", plan.Settings.First(r => r.Name == "telemetryLevel").Value, "level");
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            }
        }

        private static async Task RevokedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RunnerTraceApiTests.ConnectAsync(host, made, ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            await RunnerTraceApiTests.SendAsync(link, offer, 1, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
            (await host.Admin.DeleteAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            (await host.Admin.PostAsync("/api/v1/runners/" + made.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            Run failed = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            List<Trial> trials = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/trials?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects;
            int ended = trials.Count(t => t.Status == "graded" || t.Status == "error");
            CoreAssert.True(ended > 0 && failed.CompletedTrials == ended && failed.ErrorCount == trials.Count(t => t.Status == "error"), "the trials that arrived count: " + failed.CompletedTrials + " of " + ended);
            CoreAssert.Equal(trials.Sum(t => t.InputTokens) + " " + trials.Sum(t => (long)t.ChecksTotal), failed.InputTokens + " " + failed.ChecksTotal, "tokens and checks");

            (await host.Viewer.DeleteAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Admin.DeleteAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Expect(204);
            List<AuditEvent> deleted = (await host.Admin.GetAsync("/api/v1/audit-events?eventType=runnerDeleted&resourceId=" + made.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.True(deleted.Count == 1 && !String.IsNullOrEmpty(deleted[0].ResourceName) && deleted[0].ResourceName != made.RunnerId, "the audit log keeps the name of the runner");
            (await host.Admin.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.DeleteAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.Equal(made.RunnerId, (await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).RunnerId, "its runs stay");
        }
    }
}
