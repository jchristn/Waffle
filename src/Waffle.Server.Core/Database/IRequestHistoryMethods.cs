namespace Waffle.Server.Core.Database
{
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Storage of request history.
    /// </summary>
    public interface IRequestHistoryMethods : IEntityMethods<RequestHistoryEntry>
    {
        /// <summary>
        /// Count requests in time buckets. Empty buckets are included.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="query">Range with both ends set, bucket length and filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Summary.</returns>
        Task<RequestHistorySummary> SummarizeAsync(TenantScope scope, RequestHistorySummaryQuery query, CancellationToken token = default);
    }
}
