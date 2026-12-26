namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Performance;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Reads results and traces of runs. Text that may be private is left out for callers who may not read content.
    /// </summary>
    public sealed class ResultService
    {
        private readonly IDatabase _Database;
        private readonly ReportStore _Reports;
        private readonly AuditService _Audit;
        private readonly RunScheduler _Scheduler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="audit">Audit log.</param>
        /// <param name="scheduler">Knows the counters of runs in progress.</param>
        public ResultService(IDatabase database, ReportStore reports, AuditService audit, RunScheduler scheduler)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Audit = Require.NotNull(audit, nameof(audit));
            _Scheduler = Require.NotNull(scheduler, nameof(scheduler));
        }

        /// <summary>List records of a run.</summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="caller">Caller.</param>
        /// <param name="table">Table.</param>
        /// <param name="runId">Run.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<T>> ListAsync<T>(Caller caller, IEntityMethods<T> table, string runId, EnumerationQuery filter, CancellationToken token = default) where T : class, IEntity, new()
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(table, nameof(table));
            Require.NotNull(runId, nameof(runId));
            Require.NotNull(filter, nameof(filter));
            Run run = await RunAsync(caller, runId, token).ConfigureAwait(false);
            filter.ParentId = runId;
            return await PageAsync(caller, TenantScope.For(run.TenantId), table, filter, token).ConfigureAwait(false);
        }

        /// <summary>Search records of every run the caller may see.</summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="caller">Caller.</param>
        /// <param name="table">Table.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<T>> SearchAsync<T>(Caller caller, IEntityMethods<T> table, EnumerationQuery filter, CancellationToken token = default) where T : class, IEntity, new()
        {
            Require.NotNull(table, nameof(table));
            Require.NotNull(filter, nameof(filter));
            return PageAsync(caller, Require.NotNull(caller, nameof(caller)).Scope, table, filter, token);
        }

        /// <summary>Read one record.</summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="caller">Caller.</param>
        /// <param name="table">Table.</param>
        /// <param name="kind">Kind of record, for the error.</param>
        /// <param name="id">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record.</returns>
        public async Task<T> ReadAsync<T>(Caller caller, IEntityMethods<T> table, string kind, string id, CancellationToken token = default) where T : class, IEntity, new()
        {
            Require.NotNull(kind, nameof(kind));
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(table, nameof(table));
            T ret = await table.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound(kind, id);
            if (!caller.CanReadContent && ret is IContentRecord content) content.WithholdContent();
            return ret;
        }

        /// <summary>Read the report of a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>JSON in UTF-8.</returns>
        public async Task<byte[]> ReportAsync(Caller caller, string runId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(runId, nameof(runId));
            Run run = await RunAsync(caller, runId, token).ConfigureAwait(false);
            byte[] ret = await _Reports.ReadAsync(run, caller.CanReadContent, caller.CanReadContent, token).ConfigureAwait(false);
            if (caller.CanReadContent) await _Audit.RecordAsync(caller, "contentRead", "report", runId, run.Name, tenantId: run.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Read what the performance step of a run found out.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Overview. <c>Measured</c> is false when the run has no result of the step.</returns>
        public async Task<RunPerformance> PerformanceAsync(Caller caller, string runId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(runId, nameof(runId));
            Run run = await RunAsync(caller, runId, token).ConfigureAwait(false);
            if (run.ReportPayloadId == null) return new RunPerformance();
            PerformanceResult? result = ReportStore.Parse(await _Reports.ReadAsync(run, false, caller.CanReadContent, token).ConfigureAwait(false)).Performance;
            if (result == null) return new RunPerformance();
            RunPerformance ret = PerformanceRows.Overview(result, caller.CanReadContent);
            // The report can come from anywhere, so an id in it only becomes a name when the run is one of this tenant.
            foreach (string id in PerformanceRows.SharedRuns(result))
            {
                Run? other = await _Database.Runs.ReadAsync(TenantScope.For(run.TenantId), id, token).ConfigureAwait(false);
                if (other != null && other.Id != run.Id) ret.SharedRuns.Add(new RunReference { Id = other.Id, Name = other.Name });
            }
            return ret;
        }

        /// <summary>Read the usage of a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Usage.</returns>
        public async Task<RunUsage> UsageAsync(Caller caller, string runId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(runId, nameof(runId));
            Run run = _Scheduler.CountLive(await RunAsync(caller, runId, token).ConfigureAwait(false));
            RunUsage ret = await _Database.Analytics.RunUsageAsync(runId, token).ConfigureAwait(false);
            ret.InputTokens = run.InputTokens;
            ret.OutputTokens = run.OutputTokens;
            ret.Requests = run.Requests;
            ret.Retries = run.Retries;
            ret.JudgeRequests = run.JudgeRequests;
            ret.TokensEstimated = run.TokensEstimated;
            ret.EstimatedCostUsd = run.EstimatedCostUsd;
            ret.MeasurementRequests = run.MeasurementRequests;
            ret.MeasurementInputTokens = run.MeasurementInputTokens;
            ret.MeasurementOutputTokens = run.MeasurementOutputTokens;
            ret.MeasurementCostUsd = run.MeasurementCostUsd;
            ret.JudgeInputTokens = run.JudgeInputTokens;
            ret.JudgeOutputTokens = run.JudgeOutputTokens;
            ret.JudgeCostUsd = run.JudgeCostUsd;
            ret.PackRequests = run.PackRequests;
            ret.PackInputTokens = run.PackInputTokens;
            ret.PackOutputTokens = run.PackOutputTokens;
            ret.PackCostUsd = run.PackCostUsd;
            ret.EarlierRequests = run.EarlierRequests;
            ret.EarlierInputTokens = run.EarlierInputTokens;
            ret.EarlierOutputTokens = run.EarlierOutputTokens;
            ret.EarlierCostUsd = run.EarlierCostUsd;
            ret.EarlierJudgeRequests = run.EarlierJudgeRequests;
            ret.EarlierJudgeInputTokens = run.EarlierJudgeInputTokens;
            ret.EarlierJudgeOutputTokens = run.EarlierJudgeOutputTokens;
            ret.EarlierCostWithoutJudgeUsd = run.EarlierCostWithoutJudgeUsd;
            ret.TotalRequests = run.TotalRequests;
            ret.TotalRequestsWithoutJudge = run.TotalRequestsWithoutJudge;
            ret.TotalTokensWithoutJudge = run.TotalTokensWithoutJudge;
            ret.TotalCostWithoutJudgeUsd = run.TotalCostWithoutJudgeUsd;
            ret.TotalTokens = run.TotalTokens;
            ret.TotalCostUsd = run.TotalCostUsd;
            if (run.Source == RunSourceEnum.Replay)
            {
                // Its trials repeat what the original run used. Here only the judge was asked.
                ret.ByDimension.Clear();
                ret.ByTemplate.Clear();
            }
            // The parts of the record add up to its total. The recorded requests can be fewer, for example at a low telemetry level.
            ret.ByPurpose.Clear();
            if (run.EarlierRequests > 0 || run.EarlierInputTokens + run.EarlierOutputTokens > 0) ret.ByPurpose.Add(Earlier(run));
            if (run.JudgeRequests > 0 || run.JudgeInputTokens > 0) ret.ByPurpose.Add(Judge(run));
            if (run.PackRequests > 0 || run.PackInputTokens + run.PackOutputTokens > 0) ret.ByPurpose.Add(Group("packs", run.PackRequests, run.PackInputTokens, run.PackOutputTokens, run.PackCostUsd));
            if (run.MeasurementRequests > 0) ret.ByPurpose.Add(Group("performance", run.MeasurementRequests, run.MeasurementInputTokens, run.MeasurementOutputTokens, run.MeasurementCostUsd));
            if (run.Requests > 0 || run.InputTokens + run.OutputTokens > 0)
            {
                UsageGroup subject = Group("subject", run.Requests, run.InputTokens, run.OutputTokens, run.EstimatedCostUsd);
                subject.Trials = run.CompletedTrials;
                ret.ByPurpose.Add(subject);
            }
            return ret;
        }

        private static UsageGroup Judge(Run run)
        {
            UsageGroup ret = Group("judge", run.JudgeRequests, run.JudgeInputTokens ?? 0, run.JudgeOutputTokens ?? 0, run.JudgeCostUsd);
            ret.JudgeRequests = ret.Requests;
            ret.JudgeInputTokens = ret.InputTokens;
            ret.JudgeOutputTokens = ret.OutputTokens;
            ret.JudgeCostUsd = ret.CostUsd;
            ret.CostWithoutJudgeUsd = null;
            ret.UnpricedRunsWithoutJudge = 0;
            return ret;
        }

        private static UsageGroup Earlier(Run run)
        {
            UsageGroup ret = Group("earlier", run.EarlierRequests, run.EarlierInputTokens, run.EarlierOutputTokens, run.EarlierCostUsd);
            ret.JudgeRequests = run.EarlierJudgeRequests;
            ret.JudgeInputTokens = run.EarlierJudgeInputTokens;
            ret.JudgeOutputTokens = run.EarlierJudgeOutputTokens;
            if (run.EarlierJudgeRequests > 0 && run.EarlierCostUsd != null) ret.JudgeCostUsd = Math.Max(0, run.EarlierCostUsd.Value - (run.EarlierCostWithoutJudgeUsd ?? 0));
            ret.CostWithoutJudgeUsd = run.EarlierCostWithoutJudgeUsd;
            ret.UnpricedRunsWithoutJudge = run.EarlierCostWithoutJudgeUsd == null && run.EarlierInputTokens + run.EarlierOutputTokens > run.EarlierJudgeInputTokens + run.EarlierJudgeOutputTokens ? 1 : 0;
            return ret;
        }

        private static UsageGroup Group(string purpose, long requests, long input, long output, decimal? cost)
        {
            return new UsageGroup { Key = purpose, Runs = 1, Requests = requests, InputTokens = input, OutputTokens = output, CostUsd = cost, PricedRuns = cost != null ? 1 : 0, UnpricedRuns = cost == null && input + output > 0 ? 1 : 0, CostWithoutJudgeUsd = cost, UnpricedRunsWithoutJudge = cost == null && input + output > 0 ? 1 : 0 };
        }

        /// <summary>List everything recorded in a trial.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="trialId">Trial.</param>
        /// <param name="query">Page.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<TimelineItem>> TimelineAsync(Caller caller, string trialId, EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(trialId, nameof(trialId));
            Require.NotNull(query, nameof(query));
            await ReadAsync(caller, _Database.Trials, "trial", trialId, token).ConfigureAwait(false);
            List<TimelineItem> items = await _Database.Analytics.TimelineAsync(trialId, token).ConfigureAwait(false);
            return EnumerationResult<TimelineItem>.FromList(items, query);
        }

        private static async Task<EnumerationResult<T>> PageAsync<T>(Caller caller, TenantScope scope, IEntityMethods<T> table, EnumerationQuery filter, CancellationToken token) where T : class, IEntity, new()
        {
            Require.NotNull(table, nameof(table));
            Require.NotNull(filter, nameof(filter));
            bool hidden = !caller.CanReadContent && typeof(IContentRecord).IsAssignableFrom(typeof(T));
            // A search that matches hidden text would reveal it one guess at a time.
            if (hidden && filter.Search != null && table.SearchesContent) throw new ServerException(ErrorCodes.ContentForbidden, "Your tenant does not let viewers search captured content.");
            EnumerationResult<T> ret = await table.EnumerateAsync(scope, filter, false, token).ConfigureAwait(false);
            if (hidden) foreach (T record in ret.Objects) ((IContentRecord)record).WithholdContent();
            return ret;
        }

        private async Task<Run> RunAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller));
            return await _Database.Runs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("run", id);
        }
    }
}
