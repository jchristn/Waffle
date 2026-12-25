namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of payload records. The content itself is in the content store.
    /// </summary>
    public interface IPayloadMethods : IEntityMethods<Payload>
    {
        /// <summary>
        /// Read the payloads of a tenant that have one of the given hashes.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="hashes">SHA-256 hashes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Payloads.</returns>
        Task<List<Payload>> ReadByHashesAsync(string tenantId, IReadOnlyCollection<string> hashes, CancellationToken token = default);

        /// <summary>
        /// Bytes on disk of every payload that has not expired.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes.</returns>
        Task<long> StoredBytesAsync(CancellationToken token = default);

        /// <summary>
        /// Drop the references of a run to captured content. The report keeps its reference unless <paramref name="all"/>.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="all">Whether to drop every reference, because the run is deleted.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>References dropped.</returns>
        Task<long> ReleaseRunAsync(string runId, bool all, CancellationToken token = default);

        /// <summary>
        /// Drop the references of one record.
        /// </summary>
        /// <param name="ownerType">Kind of record.</param>
        /// <param name="ownerId">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>References dropped.</returns>
        Task<long> ReleaseOwnerAsync(string ownerType, string ownerId, CancellationToken token = default);

        /// <summary>
        /// Payloads nothing refers to that were created before a time and still have content, at most 1,000.
        /// </summary>
        /// <param name="createdBeforeUtc">Time. It protects content whose record is still being written.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Payloads.</returns>
        Task<List<Payload>> ReadUnreferencedAsync(DateTime createdBeforeUtc, CancellationToken token = default);

        /// <summary>
        /// Mark a payload as expired when nothing refers to it.
        /// </summary>
        /// <param name="id">Payload.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it gained a reference in the meantime.</returns>
        Task<bool> ExpireAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Mark expired payloads as present again, after their content was stored again.
        /// </summary>
        /// <param name="ids">Payloads.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task RestoreAsync(IReadOnlyCollection<string> ids, CancellationToken token = default);
    }
}
