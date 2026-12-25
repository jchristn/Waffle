namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Storage of one kind of record. Implementations are thread safe.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    public interface IEntityMethods<T> where T : class, IEntity, new()
    {
        /// <summary>
        /// Whether a search looks into fields that some callers may not read.
        /// </summary>
        bool SearchesContent { get; }

        /// <summary>
        /// Store a record.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The record.</returns>
        /// <exception cref="Waffle.Server.Core.Errors.ServerException"><c>conflict</c>: a unique value is taken.</exception>
        Task<T> CreateAsync(T record, CancellationToken token = default);

        /// <summary>
        /// Store records together: all or none.
        /// </summary>
        /// <param name="records">Records.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task CreateManyAsync(IReadOnlyList<T> records, CancellationToken token = default);

        /// <summary>
        /// Read a record with all its fields.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="id">Id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record, or null when it does not exist in the scope.</returns>
        Task<T?> ReadAsync(TenantScope scope, string id, CancellationToken token = default);

        /// <summary>
        /// Replace every field except the id, tenant and creation time.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it no longer exists.</returns>
        Task<bool> UpdateAsync(T record, CancellationToken token = default);

        /// <summary>
        /// Delete a record and everything that belongs to it.
        /// </summary>
        /// <param name="scope">Tenants to look in. Built-in records need <see cref="TenantScope.All"/>.</param>
        /// <param name="id">Id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it does not exist in the scope.</returns>
        Task<bool> DeleteAsync(TenantScope scope, string id, CancellationToken token = default);

        /// <summary>
        /// Read a page.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="query">Paging and filter.</param>
        /// <param name="details">Whether to read large fields too.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        Task<EnumerationResult<T>> EnumerateAsync(TenantScope scope, EnumerationQuery query, bool details = false, CancellationToken token = default);

        /// <summary>
        /// Count the records that match a filter.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="query">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountAsync(TenantScope scope, EnumerationQuery query, CancellationToken token = default);

        /// <summary>
        /// Delete every record that matches a filter.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="query">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<long> DeleteManyAsync(TenantScope scope, EnumerationQuery query, CancellationToken token = default);
    }
}
