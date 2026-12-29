namespace Waffle.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Transfer;
    using Waffle.Server.Http;

    /// <summary>
    /// Results, traces, analysis, imports, exports and jobs.
    /// </summary>
    public static class ResultRoutes
    {
        /// <summary>
        /// Bind the handlers.
        /// </summary>
        /// <param name="map">Handlers.</param>
        /// <param name="services">Services.</param>
        public static void Bind(HandlerMap map, ServerServices services)
        {
            Require.NotNull(map, nameof(map));
            Require.NotNull(services, nameof(services));
            IDatabase db = services.Database;
            ResultService results = services.Results;
            map.Bind("GET /api/v1/runs/{id}/report", async c => ApiContent.From(await results.ReportAsync(c.Caller, c.Id, c.Token).ConfigureAwait(false), "application/json; charset=utf-8"));
            Child<RunSettingFilter, RunSetting>(map, results, "settings", db.RunSettings);
            Child<RunPhaseFilter, RunPhase>(map, results, "phases", db.RunPhases);
            Child<RunEventFilter, RunEvent>(map, results, "events", db.RunEvents);
            Child<RunDimensionFilter, RunDimension>(map, results, "dimensions", db.RunDimensions);
            Child<RunSubDimensionFilter, RunSubDimension>(map, results, "subdimensions", db.RunSubDimensions);
            Child<RunCaseFilter, RunCase>(map, results, "cases", db.RunCases);
            Child<TrialFilter, Trial>(map, results, "trials", db.Trials);
            Child<CheckFilter, Check>(map, results, "checks", db.Checks);
            Child<PerformanceSummaryFilter, PerformanceSummary>(map, results, "performance", db.PerformanceSummaries);
            Child<PerformanceSampleFilter, PerformanceSample>(map, results, "performance/samples", db.PerformanceSamples);
            Child<TaskResultFilter, TaskResult>(map, results, "tasks", db.TaskResults);
            Child<ModelRequestFilter, ModelRequest>(map, results, "requests", db.ModelRequests);
            Child<RequestAttemptFilter, RequestAttempt>(map, results, "attempts", db.RequestAttempts);
            Child<ToolCallRecordFilter, ToolCallRecord>(map, results, "tool-calls", db.ToolCalls);
            Child<WorkspaceCommandFilter, WorkspaceCommand>(map, results, "commands", db.WorkspaceCommands);
            Child<FileChangeFilter, FileChange>(map, results, "file-changes", db.FileChanges);
            Child<JudgeVoteFilter, JudgeVote>(map, results, "judge-votes", db.JudgeVotes);
            Child<TrialSessionFilter, TrialSession>(map, results, "sessions", db.TrialSessions);
            Child<TurnFilter, Turn>(map, results, "turns", db.Turns);
            Child<HarnessEventFilter, HarnessEvent>(map, results, "harness-events", db.HarnessEvents);
            map.Bind("GET /api/v1/runs/{id}/performance/overview", c => results.PerformanceAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/runs/{id}/usage", c => results.UsageAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/cases/{id}", c => results.ReadAsync(c.Caller, db.RunCases, "case", c.Id, c.Token));
            map.Bind("GET /api/v1/trials/{id}", c => results.ReadAsync(c.Caller, db.Trials, "trial", c.Id, c.Token));
            map.Bind("GET /api/v1/trials/{id}/timeline", c => results.TimelineAsync(c.Caller, c.Id, c.Filter<EnumerationQuery>(), c.Token));
            map.Bind("GET /api/v1/requests/{id}", c => results.ReadAsync(c.Caller, db.ModelRequests, "request", c.Id, c.Token));
            map.BindList<ModelRequestFilter, ModelRequest>("/api/v1/telemetry/requests", (c, f) => results.SearchAsync(c.Caller, db.ModelRequests, f, c.Token));
            map.BindList<ToolCallRecordFilter, ToolCallRecord>("/api/v1/telemetry/tool-calls", (c, f) => results.SearchAsync(c.Caller, db.ToolCalls, f, c.Token));
            map.BindList<WorkspaceCommandFilter, WorkspaceCommand>("/api/v1/telemetry/commands", (c, f) => results.SearchAsync(c.Caller, db.WorkspaceCommands, f, c.Token));
            map.BindList<CheckFilter, Check>("/api/v1/telemetry/checks", (c, f) => results.SearchAsync(c.Caller, db.Checks, f, c.Token));

            map.Bind("GET /api/v1/payloads/{id}", c => services.Contents.ReadAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/payloads/{id}/content", async c =>
            {
                long offset = Number(c, "offset", 0, 0, Int64.MaxValue);
                int length = (int)Number(c, "length", ContentService.MaxLength, 1, ContentService.MaxLength);
                Payload payload = await services.Contents.ReadAsync(c.Caller, c.Id, c.Token).ConfigureAwait(false);
                ApiContent ret = ApiContent.From(await services.Contents.ReadContentAsync(c.Caller, payload, offset, length, c.Token).ConfigureAwait(false), "application/octet-stream").AsAttachment(payload.Id);
                ret.Headers["x-total-bytes"] = payload.SizeBytes.ToString(CultureInfo.InvariantCulture);
                return ret;
            });

            AnalysisService analysis = services.Analysis;
            map.BindList<BaselineFilter, Baseline>("/api/v1/baselines", (c, f) => analysis.ListBaselinesAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/baselines", c => analysis.CreateBaselineAsync(c.Caller, c.Read<BaselineRequest>(), c.Token));
            map.Bind("GET /api/v1/baselines/{id}", c => analysis.ReadBaselineAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/baselines/{id}", c => analysis.UpdateBaselineAsync(c.Caller, c.Id, c.Read<BaselineRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/baselines/{id}", c => analysis.DeleteBaselineAsync(c.Caller, c.Id, c.Token));
            map.BindList<ComparisonFilter, Comparison>("/api/v1/comparisons", (c, f) => analysis.ListComparisonsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/comparisons", c => analysis.CreateComparisonAsync(c.Caller, c.Read<ComparisonRequest>(), c.Token));
            map.Bind("GET /api/v1/comparisons/{id}", c => analysis.ReadComparisonAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/comparisons/{id}/content", async c =>
            {
                ExportFormatEnum format = Format(c);
                ComparisonFile file = new ComparisonFile(await analysis.ReadComparisonAsync(c.Caller, c.Id, c.Token).ConfigureAwait(false), format);
                return ApiContent.From(file.Content, file.ContentType).AsAttachment(file.FileName);
            });
            map.Bind("PUT /api/v1/comparisons/{id}", c => analysis.UpdateComparisonAsync(c.Caller, c.Id, c.Read<ComparisonRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/comparisons/{id}", c => analysis.DeleteComparisonAsync(c.Caller, c.Id, c.Token));
            map.BindList<AnalyticsFilter, LeaderboardEntry>("/api/v1/analytics/leaderboard", (c, f) => analysis.LeaderboardAsync(c.Caller, f, c.Token));
            map.BindList<AnalyticsFilter, ModelProfile>("/api/v1/analytics/models", (c, f) => analysis.ModelProfilesAsync(c.Caller, f, c.Token));
            map.BindList<TestQualityFilter, TestQualityEntry>("/api/v1/analytics/test-quality", (c, f) => analysis.TestQualityAsync(c.Caller, f, c.Token));
            map.BindList<EnumerationQuery, TestSetInfo>("/api/v1/analytics/test-sets", (c, f) => CatalogRoutes.LaterAsync<EnumerationResult<TestSetInfo>>());
            map.BindList<AnalyticsFilter, ScorePoint>("/api/v1/analytics/scores", (c, f) => analysis.ScoresAsync(c.Caller, f, c.Token));
            map.BindList<AnalyticsFilter, LatencyGroup>("/api/v1/analytics/latency", (c, f) => analysis.LatencyAsync(c.Caller, f, c.Token));
            map.BindList<AnalyticsFilter, UsageGroup>("/api/v1/analytics/usage", (c, f) => analysis.UsageAsync(c.Caller, f, c.Token));
            map.BindList<AnalyticsFilter, ErrorGroup>("/api/v1/analytics/errors", (c, f) => analysis.ErrorsAsync(c.Caller, f, c.Token));

            map.Bind("POST /api/v1/imports", c => services.Transfer.ImportAsync(c.Caller, c.Body, c.Query.TryGetValue("name", out string? name) ? name : null, c.Token));
            map.Bind("POST /api/v1/exports", c => services.Transfer.ExportAsync(c.Caller, c.Read<ExportRequest>(), c.Token));
            map.Bind("GET /api/v1/exports/{id}/content", async c =>
            {
                ExportFile file = await services.Transfer.OpenAsync(c.Caller, c.Id, c.Token).ConfigureAwait(false);
                return new ApiContent(file.Content, file.Payload.SizeBytes, "application/octet-stream").AsAttachment(file.FileName);
            });
            map.BindList<JobFilter, Job>("/api/v1/jobs", (c, f) => services.Jobs.ListAsync(c.Caller, f, c.Token));
            map.Bind("GET /api/v1/jobs/{id}", c => services.Jobs.ReadAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/jobs/{id}/cancel", c => services.Jobs.CancelAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/jobs/{id}/retry", c => services.Jobs.RetryAsync(c.Caller, c.Id, c.Token));
        }

        private static void Child<TFilter, TItem>(HandlerMap map, ResultService results, string name, IEntityMethods<TItem> table) where TFilter : EnumerationQuery, new() where TItem : class, IEntity, new()
        {
            map.BindList<TFilter, TItem>("/api/v1/runs/{id}/" + name, (c, f) => results.ListAsync(c.Caller, table, c.Id, f, c.Token));
        }

        private static ExportFormatEnum Format(ApiCall call)
        {
            if (!call.Query.TryGetValue("format", out string? text) || text.Length < 1) return ExportFormatEnum.Json;
            foreach (ExportFormatEnum format in Enum.GetValues<ExportFormatEnum>()) if (ServerJson.EnumText(format) == text) return format;
            throw ServerException.Invalid("format", "invalid", "`format` must be json or markdown.");
        }

        private static long Number(ApiCall call, string name, long standard, long min, long max)
        {
            if (!call.Query.TryGetValue(name, out string? text) || text.Length < 1) return standard;
            if (!Int64.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long ret) || ret < min || ret > max) throw ServerException.Invalid(name, "outOfRange", "`" + name + "` must be a whole number from " + min + " to " + max + ".");
            return ret;
        }
    }
}
