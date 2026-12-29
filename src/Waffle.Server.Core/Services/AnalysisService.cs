namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// Baselines, comparisons and trends over runs.
    /// </summary>
    public sealed class AnalysisService
    {
        private readonly IDatabase _Database;
        private readonly ReportStore _Reports;
        private readonly ChangeLog _Changes;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="changes">Change log.</param>
        public AnalysisService(IDatabase database, ReportStore reports, ChangeLog changes)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Changes = Require.NotNull(changes, nameof(changes));
        }

        /// <summary>List baselines.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Baseline>> ListBaselinesAsync(Caller caller, BaselineFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Baselines.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a baseline.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Baseline.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Baseline.</returns>
        public async Task<Baseline> ReadBaselineAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Baselines.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("baseline", id);
        }

        /// <summary>Create a baseline.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Baseline.</returns>
        public async Task<Baseline> CreateBaselineAsync(Caller caller, BaselineRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            string name = Input.Text(request.Name, "name", true)!;
            Run run = await RunAsync(caller.Scope, Input.Text(request.RunId, "runId", true)!, "runId", token).ConfigureAwait(false);
            Baseline ret = new Baseline { TenantId = run.TenantId, Name = name, Description = Input.KeepOptional(request.Description, null), RunId = run.Id, SubjectId = run.SubjectId };
            await _Database.Baselines.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "baseline", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a baseline.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Baseline.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Baseline.</returns>
        public async Task<Baseline> UpdateBaselineAsync(Caller caller, string id, BaselineRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Baseline ret = await ReadBaselineAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            if (request.RunId != null)
            {
                Run run = await RunAsync(TenantScope.For(ret.TenantId), Input.Text(request.RunId, "runId", true)!, "runId", token).ConfigureAwait(false);
                ret.RunId = run.Id;
                ret.SubjectId = run.SubjectId;
            }
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Baselines.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("baseline", id);
            await _Changes.RecordAsync(caller, "baseline", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a baseline. Its run stays.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Baseline.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteBaselineAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Baseline baseline = await ReadBaselineAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Baselines.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "baseline", "deleted", id, baseline.Name, baseline.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>List comparisons.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page without reports.</returns>
        public Task<EnumerationResult<Comparison>> ListComparisonsAsync(Caller caller, ComparisonFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Comparisons.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a comparison.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Comparison.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Comparison with its report.</returns>
        public async Task<Comparison> ReadComparisonAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Comparisons.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("comparison", id);
        }

        /// <summary>Compare two runs and store the result.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Runs and tolerance.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Comparison.</returns>
        public async Task<Comparison> CreateComparisonAsync(Caller caller, ComparisonRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            if (request.BaselineId != null && request.BaselineRunId != null) throw ServerException.Invalid("baselineId", "invalid", "Send either `baselineId` or `baselineRunId`.");
            double tolerance = request.Tolerance ?? ComparisonOptions.DefaultTolerance;
            Baseline? baseline = request.BaselineId == null ? null : await _Database.Baselines.ReadAsync(caller.Scope, request.BaselineId, token).ConfigureAwait(false) ?? throw ServerException.Invalid("baselineId", "notFound", "There is no such baseline.");
            Run left = await RunAsync(caller.Scope, baseline?.RunId ?? Input.Text(request.BaselineRunId, "baselineRunId", true)!, "baselineRunId", token).ConfigureAwait(false);
            Run right = await RunAsync(TenantScope.For(left.TenantId), Input.Text(request.CandidateRunId, "candidateRunId", true)!, "candidateRunId", token).ConfigureAwait(false);
            if (left.Id == right.Id) throw new ServerException(ErrorCodes.ComparisonInvalid, "Choose two different runs.");
            ComparisonReport report;
            try
            {
                EvaluationReport a = ReportStore.Parse(await _Reports.ReadAsync(left, false, true, token).ConfigureAwait(false));
                EvaluationReport b = ReportStore.Parse(await _Reports.ReadAsync(right, false, true, token).ConfigureAwait(false));
                report = ReportComparer.Compare(a, b, new ComparisonOptions { Tolerance = tolerance, AllowPartial = true });
            }
            catch (WaffleException e)
            {
                throw new ServerException(ErrorCodes.ComparisonInvalid, e.Message, null, null, e);
            }
            string standard = left.Name + " vs " + right.Name;
            Comparison ret = new Comparison
            {
                TenantId = left.TenantId,
                Name = Input.Text(request.Name, "name", false) ?? (standard.Length > 256 ? standard.Substring(0, 256) : standard),
                BaselineRunId = left.Id,
                CandidateRunId = right.Id,
                BaselineId = baseline?.Id,
                Tolerance = tolerance,
                Regression = report.Regression,
                Result = report.Result,
                Warnings = report.Warnings,
                Report = JsonDocument.Parse(ComparisonWriter.ToJson(report)).RootElement.Clone()
            };
            await _Database.Comparisons.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "comparison", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Rename a comparison.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Comparison.</param>
        /// <param name="request">New name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Comparison.</returns>
        public async Task<Comparison> UpdateComparisonAsync(Caller caller, string id, ComparisonRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Comparison ret = await ReadComparisonAsync(caller, id, token).ConfigureAwait(false);
            bool other = (request.BaselineRunId != null && request.BaselineRunId != ret.BaselineRunId) || (request.CandidateRunId != null && request.CandidateRunId != ret.CandidateRunId) || (request.BaselineId != null && request.BaselineId != ret.BaselineId) || (request.Tolerance != null && request.Tolerance != ret.Tolerance);
            if (other) throw ServerException.Invalid("name", "invalid", "Only the name of a comparison can change. Create a new one for other runs or another tolerance.");
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Comparisons.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("comparison", id);
            await _Changes.RecordAsync(caller, "comparison", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a comparison.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Comparison.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteComparisonAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Comparison comparison = await ReadComparisonAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Comparisons.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "comparison", "deleted", id, comparison.Name, comparison.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Scores over time.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<ScorePoint>> ScoresAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return _Database.Analytics.ScoresAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, token);
        }

        /// <summary>
        /// List the versions of the tests that ship with Waffle that ended runs used.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter and paging.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<TestSetInfo>> TestSetsAsync(Caller caller, EnumerationQuery filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return EnumerationResult<TestSetInfo>.FromList(await _Database.Analytics.TestSetsAsync(caller.Scope, new AnalyticsFilter { Search = filter.Search, CreatedAfterUtc = filter.CreatedAfterUtc, CreatedBeforeUtc = filter.CreatedBeforeUtc, Ordering = filter.Ordering }, token).ConfigureAwait(false), filter);
        }

        /// <summary>Models ranked by their scores.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<LeaderboardEntry>> LeaderboardAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return EnumerationResult<LeaderboardEntry>.FromList(await _Database.Analytics.LeaderboardAsync(caller.Scope, filter, token).ConfigureAwait(false), filter);
        }

        /// <summary>How the tests did over the models.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of templates, or of the cases of one template when the filter names it.</returns>
        public async Task<EnumerationResult<TestQualityEntry>> TestQualityAsync(Caller caller, TestQualityFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return EnumerationResult<TestQualityEntry>.FromList(await _Database.Analytics.TestQualityAsync(caller.Scope, filter, token).ConfigureAwait(false), filter);
        }

        /// <summary>Speed, use and behavior of the models on the leaderboard.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page, in the order of the leaderboard.</returns>
        public async Task<EnumerationResult<ModelProfile>> ModelProfilesAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            // Only the trials of the models on the page are read.
            EnumerationResult<LeaderboardEntry> page = await LeaderboardAsync(caller, filter, token).ConfigureAwait(false);
            return new EnumerationResult<ModelProfile>
            {
                MaxResults = page.MaxResults, Skip = page.Skip, ContinuationToken = page.ContinuationToken, EndOfResults = page.EndOfResults, TotalRecords = page.TotalRecords, RecordsRemaining = page.RecordsRemaining,
                Objects = await _Database.Analytics.ModelProfilesAsync(caller.Scope, page.Objects, token).ConfigureAwait(false)
            };
        }

        /// <summary>Latency by model.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<LatencyGroup>> LatencyAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return EnumerationResult<LatencyGroup>.FromList(await _Database.Analytics.LatencyAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, token).ConfigureAwait(false), filter);
        }

        /// <summary>Usage by day or model.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<UsageGroup>> UsageAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            return EnumerationResult<UsageGroup>.FromList(await _Database.Analytics.UsageAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, token).ConfigureAwait(false), filter);
        }

        /// <summary>Errors by kind and model.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page. Messages are left out for callers who may not read content.</returns>
        public async Task<EnumerationResult<ErrorGroup>> ErrorsAsync(Caller caller, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller));
            List<ErrorGroup> groups = await _Database.Analytics.ErrorsAsync(caller.Scope, filter, token).ConfigureAwait(false);
            if (!caller.CanReadContent) foreach (ErrorGroup group in groups) group.Example = null;
            return EnumerationResult<ErrorGroup>.FromList(groups, filter);
        }

        private async Task<Run> RunAsync(TenantScope scope, string id, string field, CancellationToken token)
        {
            Run run = await _Database.Runs.ReadAsync(scope, id, token).ConfigureAwait(false) ?? throw ServerException.Invalid(field, "notFound", "There is no such run.");
            return run.ReportPayloadId == null ? throw ServerException.Invalid(field, "invalid", "The run " + run.Name + " has no results yet.") : run;
        }
    }
}
