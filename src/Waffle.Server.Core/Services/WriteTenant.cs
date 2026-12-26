namespace Waffle.Server.Core.Services
{
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Finds the tenant that a new record goes to. A system administrator who works in every tenant is asked instead of
    /// being given a tenant that nobody chose.
    /// </summary>
    internal static class WriteTenant
    {
        /// <summary>
        /// Tenant for a new record.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant the caller works in, or the only tenant of the server.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> for <c>tenantId</c>: there are several tenants and none was chosen.</exception>
        internal static async Task<string> FindAsync(IDatabase database, Caller caller, CancellationToken token)
        {
            Require.NotNull(database, nameof(database));
            Require.NotNull(caller, nameof(caller));
            if (caller.Scope.TenantId != null) return caller.Scope.TenantId;
            EnumerationResult<Tenant> tenants = await database.Tenants.EnumerateAsync(TenantScope.All, new TenantFilter { MaxResults = 1 }, false, token).ConfigureAwait(false);
            if (tenants.TotalRecords > 1) throw ServerException.Invalid("tenantId", "required", "This server has several tenants. Name the one for the new record with `?tenantId=` in the address.");
            return caller.Tenant.Id;
        }

        /// <summary>
        /// Tenant for a new record that uses a subject. Without a choice it is the tenant of the subject.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="caller">Caller.</param>
        /// <param name="subjectId">Subject.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> for <c>subjectId</c>: it is missing or does not exist.</exception>
        internal static async Task<string> OfSubjectAsync(IDatabase database, Caller caller, string? subjectId, CancellationToken token)
        {
            Require.NotNull(database, nameof(database));
            Require.NotNull(caller, nameof(caller));
            if (caller.Scope.TenantId != null) return caller.Scope.TenantId;
            string id = Input.Text(subjectId, "subjectId", true)!;
            Subject subject = await database.Subjects.ReadAsync(TenantScope.All, id, token).ConfigureAwait(false) ?? throw ServerException.Invalid("subjectId", "notFound", "There is no such subject.");
            return subject.TenantId;
        }
    }
}
