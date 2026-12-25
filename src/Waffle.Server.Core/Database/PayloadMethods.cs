namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    internal sealed class PayloadMethods : EntityMethods<Payload>, IPayloadMethods
    {
        private const string _NoReference = "NOT EXISTS (SELECT 1 FROM payload_references WHERE payload_references.payload_id = payloads.id)";

        internal PayloadMethods(DatabaseBase database) : base(database, PayloadTable.Map)
        {
        }

        public async Task<List<Payload>> ReadByHashesAsync(string tenantId, IReadOnlyCollection<string> hashes, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(hashes, nameof(hashes));
            List<Payload> ret = new List<Payload>();
            foreach (string[] chunk in hashes.Distinct().Chunk(1000))
            {
                SqlConditions conditions = new SqlConditions();
                conditions.Tenant(Table.Mode, TenantScope.For(tenantId));
                conditions.In("hash", chunk);
                ret.AddRange(await Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, "", true), token).ConfigureAwait(false));
            }
            return ret;
        }

        public Task<long> StoredBytesAsync(CancellationToken token = default)
        {
            return Database.ReadAsync(sql => sql.ScalarAsync("SELECT COALESCE(SUM(stored_bytes), 0) FROM payloads WHERE expired_utc IS NULL", Array.Empty<object?>()), token);
        }

        public async Task<long> ReleaseRunAsync(string runId, bool all, CancellationToken token = default)
        {
            Require.NotBlank(runId, nameof(runId));
            return await Database.WriteAsync(sql => sql.ExecuteAsync("DELETE FROM payload_references WHERE run_id = @p0" + (all ? "" : " AND field <> 'report'"), runId), token).ConfigureAwait(false);
        }

        public async Task<long> ReleaseOwnerAsync(string ownerType, string ownerId, CancellationToken token = default)
        {
            Require.NotBlank(ownerType, nameof(ownerType));
            Require.NotBlank(ownerId, nameof(ownerId));
            return await Database.WriteAsync(sql => sql.ExecuteAsync("DELETE FROM payload_references WHERE owner_type = @p0 AND owner_id = @p1", ownerType, ownerId), token).ConfigureAwait(false);
        }

        public Task<List<Payload>> ReadUnreferencedAsync(DateTime createdBeforeUtc, CancellationToken token = default)
        {
            createdBeforeUtc = Require.Utc(createdBeforeUtc);
            SqlConditions conditions = new SqlConditions();
            conditions.Raw("expired_utc IS NULL");
            conditions.Below("created_utc", createdBeforeUtc);
            conditions.Raw(_NoReference);
            return Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, " ORDER BY created_utc, id LIMIT 1000", true), token);
        }

        public async Task<bool> ExpireAsync(string id, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            return await Database.WriteAsync(sql => sql.ExecuteAsync("UPDATE payloads SET expired_utc = @p0 WHERE id = @p1 AND expired_utc IS NULL AND " + _NoReference, Require.Now(), id), token).ConfigureAwait(false) > 0;
        }

        public Task RestoreAsync(IReadOnlyCollection<string> ids, CancellationToken token = default)
        {
            Require.NotNull(ids, nameof(ids));
            return Database.WriteAsync(async sql =>
            {
                foreach (string[] chunk in ids.Chunk(1000))
                {
                    SqlConditions conditions = new SqlConditions();
                    // The creation time moves too, so that cleanup leaves it alone until its new reference is stored.
                    string now = conditions.Add(Require.Now());
                    conditions.In("id", chunk);
                    await sql.ExecuteAsync("UPDATE payloads SET expired_utc = NULL, created_utc = " + now + conditions.Where, conditions.Values.ToArray()).ConfigureAwait(false);
                }
                return true;
            }, token);
        }
    }
}
