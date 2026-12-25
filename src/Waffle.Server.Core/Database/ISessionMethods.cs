namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of sessions.
    /// </summary>
    public interface ISessionMethods : IEntityMethods<Session>
    {
        /// <summary>
        /// Read a session by the hash of its token.
        /// </summary>
        /// <param name="tokenHash">SHA-256 of the token.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Session or null.</returns>
        Task<Session?> ReadByTokenHashAsync(string tokenHash, CancellationToken token = default);

        /// <summary>
        /// Record a use.
        /// </summary>
        /// <param name="id">Session.</param>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task TouchAsync(string id, DateTime utc, CancellationToken token = default);

        /// <summary>
        /// Revoke the open sessions of a user.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="exceptSessionId">Session to keep, or null.</param>
        /// <param name="reason">Reason to record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sessions revoked.</returns>
        Task<long> RevokeForUserAsync(string userId, string? exceptSessionId, string reason, CancellationToken token = default);

        /// <summary>
        /// Delete sessions that expired before a time.
        /// </summary>
        /// <param name="utc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sessions deleted.</returns>
        Task<long> DeleteExpiredAsync(DateTime utc, CancellationToken token = default);
    }
}
