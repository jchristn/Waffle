namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Queries that summarize results.
    /// </summary>
    public interface IAnalyticsMethods
    {
        /// <summary>
        /// Scores of runs, newest first.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="filter">Filter and paging. The continuation token is not used here.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        Task<EnumerationResult<ScorePoint>> ScoresAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// Latency by model.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Groups.</returns>
        Task<List<LatencyGroup>> LatencyAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// Usage by model or day.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Groups.</returns>
        Task<List<UsageGroup>> UsageAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// Errors of trials by kind and model.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Groups.</returns>
        Task<List<ErrorGroup>> ErrorsAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// Count what is stored of a run: its trials without those of task packs, and the requests of its performance step. Raises
        /// the counters of the run that are lower and leaves the others.
        /// </summary>
        /// <param name="run">Run. Its counters change, the stored record does not.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task CountStoredAsync(Run run, CancellationToken token = default);

        /// <summary>
        /// Usage of a run by dimension, template and purpose. The totals are not filled in.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Usage.</returns>
        Task<RunUsage> RunUsageAsync(string runId, CancellationToken token = default);

        /// <summary>
        /// Everything recorded in a trial, in order of start. Records without a start come last.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Items.</returns>
        Task<List<TimelineItem>> TimelineAsync(string trialId, CancellationToken token = default);
    }
}
