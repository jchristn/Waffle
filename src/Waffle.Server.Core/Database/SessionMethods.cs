namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    internal sealed class SessionMethods : EntityMethods<Session>, ISessionMethods
    {
        internal SessionMethods(DatabaseBase database) : base(database, SessionTable.Map)
        {
        }

        public Task<Session?> ReadByTokenHashAsync(string tokenHash, CancellationToken token = default)
        {
            Require.NotBlank(tokenHash, nameof(tokenHash));
            return FirstAsync(TenantScope.All, "token_hash", tokenHash, token);
        }

        public Task TouchAsync(string id, DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            Require.NotBlank(id, nameof(id));
            return Database.WriteAsync(sql => sql.ExecuteAsync("UPDATE sessions SET last_used_utc = @p0 WHERE id = @p1", utc, id), token);
        }

        public async Task<long> RevokeForUserAsync(string userId, string? exceptSessionId, string reason, CancellationToken token = default)
        {
            Require.NotBlank(userId, nameof(userId));
            Require.NotBlank(reason, nameof(reason));
            return await Database.WriteAsync(sql => sql.ExecuteAsync("UPDATE sessions SET revoked_utc = @p0, revocation_reason = @p1 WHERE user_id = @p2 AND id <> @p3 AND revoked_utc IS NULL", Require.Now(), reason, userId, exceptSessionId ?? ""), token).ConfigureAwait(false);
        }

        public async Task<long> DeleteExpiredAsync(DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            return await Database.WriteAsync(sql => sql.ExecuteAsync("DELETE FROM sessions WHERE expires_utc < @p0", utc), token).ConfigureAwait(false);
        }
    }
}
