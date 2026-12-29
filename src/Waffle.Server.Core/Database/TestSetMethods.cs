namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    internal sealed class TestSetMethods : EntityMethods<TestSet>, ITestSetMethods
    {
        internal TestSetMethods(DatabaseBase database) : base(database, TestSetTable.Map)
        {
        }

        public Task<List<TestSet>> ReadOfRunAsync(string runId, CancellationToken token = default)
        {
            Require.NotBlank(runId, nameof(runId));
            return Database.ReadAsync(async sql =>
            {
                List<string> ids = await IdsAsync(sql, runId).ConfigureAwait(false);
                if (ids.Count < 1) return new List<TestSet>();
                SqlConditions conditions = new SqlConditions();
                conditions.In("id", ids.Distinct(StringComparer.Ordinal).ToList());
                Dictionary<string, TestSet> sets = (await TableSql.SelectAsync(sql, Table, conditions, "", true).ConfigureAwait(false)).ToDictionary(s => s.Id, StringComparer.Ordinal);
                return ids.Select(i => sets[i]).ToList();
            }, token);
        }

        // Store the sets that are new and let the run refer to all of them. The run must be there.
        internal static async Task UseAsync(SqlSession sql, Run run, IReadOnlyList<TestSet> sets)
        {
            Require.NotNull(sql, nameof(sql));
            Require.NotNull(run, nameof(run));
            Require.NotNull(sets, nameof(sets));
            if (sets.Any(s => s.TenantId != run.TenantId)) throw new InvalidOperationException("A run can only use sets of its own tenant.");
            // The update changes nothing, but it keeps others from deleting a set until the reference is there. The order is always the same, so that two runs cannot wait for each other.
            foreach (TestSet set in sets.DistinctBy(s => s.Hash, StringComparer.Ordinal).OrderBy(s => s.Hash, StringComparer.Ordinal))
                await TableSql.InsertAsync(sql, TestSetTable.Map, new List<TestSet> { set }, " ON CONFLICT (tenant_id, hash) DO UPDATE SET hash = excluded.hash").ConfigureAwait(false);
            for (int i = 0; i < sets.Count; i++)
                await sql.ExecuteAsync("INSERT INTO run_test_sets (run_id, set_id, position) SELECT @p0, id, @p1 FROM test_change_sets WHERE tenant_id = @p2 AND hash = @p3", run.Id, i, run.TenantId, sets[i].Hash).ConfigureAwait(false);
        }

        // Call it before the run is deleted, because its references go with it.
        internal static Task<List<string>> IdsAsync(SqlSession sql, string runId)
        {
            Require.NotNull(sql, nameof(sql));
            Require.NotBlank(runId, nameof(runId));
            return sql.QueryAsync("SELECT set_id FROM run_test_sets WHERE run_id = @p0 ORDER BY position", new object?[] { runId }, r => r.Text(0));
        }

        // Delete those that no run uses any more.
        internal static async Task ReleaseAsync(SqlSession sql, IReadOnlyList<string> ids)
        {
            Require.NotNull(sql, nameof(sql));
            Require.NotNull(ids, nameof(ids));
            if (ids.Count < 1) return;
            SqlConditions conditions = new SqlConditions();
            conditions.In("id", ids.Distinct(StringComparer.Ordinal).ToList());
            // In the order in which runs are created, so that nobody waits for somebody who waits for them.
            foreach (string id in await sql.QueryAsync("SELECT id FROM test_change_sets" + conditions.Where + " ORDER BY hash", conditions.Values, r => r.Text(0)).ConfigureAwait(false))
            {
                // Waits for a run that is being created with this set. The next statement then sees its reference.
                await sql.ExecuteAsync("UPDATE test_change_sets SET hash = hash WHERE id = @p0", id).ConfigureAwait(false);
                await sql.ExecuteAsync("DELETE FROM test_change_sets WHERE id = @p0 AND NOT EXISTS (SELECT 1 FROM run_test_sets WHERE set_id = @p0)", id).ConfigureAwait(false);
            }
        }
    }
}
