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
        /// Models ranked by their scores. Looks at the 50 newest finished runs of each model.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="filter">Filter. The dimension is the one that counts, and the model leaves out other entries without changing a rank.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries, the best first and those without a rank last.</returns>
        Task<List<LeaderboardEntry>> LeaderboardAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// Versions of the tests that ship with Waffle that ended runs with a score used, the originals first and then the newest.
        /// </summary>
        /// <param name="scope">Tenant.</param>
        /// <param name="filter">Filter. Its <c>tests</c> is not used.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Versions.</returns>
        Task<List<TestSetInfo>> TestSetsAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default);

        /// <summary>
        /// How the tests did over the models. Only tests that at least five models had with the same content are listed.
        /// </summary>
        /// <param name="scope">Tenant scope.</param>
        /// <param name="filter">Filter. Its paging is not used.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Templates, or the cases of one template when the filter names it.</returns>
        Task<List<TestQualityEntry>> TestQualityAsync(TenantScope scope, TestQualityFilter filter, CancellationToken token = default);

        /// <summary>
        /// Speed, use and behavior of models in the tests that their places on the leaderboard come from.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="entries">Entries of the leaderboard.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>A profile for each entry, in the same order.</returns>
        Task<List<ModelProfile>> ModelProfilesAsync(TenantScope scope, IReadOnlyCollection<LeaderboardEntry> entries, CancellationToken token = default);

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
