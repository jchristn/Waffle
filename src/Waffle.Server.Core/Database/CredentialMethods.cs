namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    internal sealed class CredentialMethods : EntityMethods<Credential>, ICredentialMethods
    {
        internal CredentialMethods(DatabaseBase database) : base(database, CredentialTable.Map)
        {
        }

        public Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default)
        {
            Require.NotBlank(accessKey, nameof(accessKey));
            return FirstAsync(TenantScope.All, "access_key", accessKey, token);
        }

        public Task TouchAsync(string id, DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            Require.NotBlank(id, nameof(id));
            return Database.WriteAsync(sql => sql.ExecuteAsync("UPDATE credentials SET last_used_utc = @p0 WHERE id = @p1", utc, id), token);
        }
    }
}
