namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    internal class EntityMethods<T> : IEntityMethods<T> where T : class, IEntity, new()
    {
        protected DatabaseBase Database { get; }

        protected Table<T> Table { get; }

        /// <inheritdoc />
        public bool SearchesContent
        {
            get { return Table.SearchesContent; }
        }

        internal EntityMethods(DatabaseBase database, Table<T> table)
        {
            Database = Require.NotNull(database, nameof(database));
            Table = Require.NotNull(table, nameof(table));
        }

        public async Task<T> CreateAsync(T record, CancellationToken token = default)
        {
            Require.NotNull(record, nameof(record));
            await CreateManyAsync(new List<T> { record }, token).ConfigureAwait(false);
            return record;
        }

        public async Task CreateManyAsync(IReadOnlyList<T> records, CancellationToken token = default)
        {
            Require.NotNull(records, nameof(records));
            if (records.Count < 1) return;
            await Database.WriteAsync(async sql =>
            {
                await TableSql.InsertAsync(sql, Table, records).ConfigureAwait(false);
                return true;
            }, token).ConfigureAwait(false);
        }

        public async Task<T?> ReadAsync(TenantScope scope, string id, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            if (String.IsNullOrEmpty(id)) return null;
            return await FirstAsync(scope, "id", id, token).ConfigureAwait(false);
        }

        public async Task<bool> UpdateAsync(T record, CancellationToken token = default)
        {
            Require.NotNull(record, nameof(record));
            return await Database.WriteAsync(sql => TableSql.UpdateAsync(sql, Table, record), token).ConfigureAwait(false);
        }

        public async Task<bool> DeleteAsync(TenantScope scope, string id, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            if (String.IsNullOrEmpty(id)) return false;
            SqlConditions conditions = new SqlConditions();
            conditions.Tenant(Table.Mode == TenantModeEnum.BuiltIn ? TenantModeEnum.Required : Table.Mode, scope);
            conditions.Equal("id", id);
            return await Database.WriteAsync(sql => sql.ExecuteAsync("DELETE FROM " + Table.Name + conditions.Where, conditions.Values.ToArray()), token).ConfigureAwait(false) > 0;
        }

        public Task<EnumerationResult<T>> EnumerateAsync(TenantScope scope, EnumerationQuery query, bool details = false, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(query, nameof(query));
            return Database.ReadAsync(sql => TableSql.EnumerateAsync(sql, Table, scope, query, details), token);
        }

        public Task<long> CountAsync(TenantScope scope, EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(query, nameof(query));
            SqlConditions conditions = TableSql.Conditions(Table, scope, query);
            return Database.ReadAsync(sql => sql.ScalarAsync("SELECT COUNT(*) FROM " + Table.Name + conditions.Where, conditions.Values), token);
        }

        public async Task<long> DeleteManyAsync(TenantScope scope, EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(query, nameof(query));
            SqlConditions conditions = TableSql.Conditions(Table, scope, query);
            return await Database.WriteAsync(sql => sql.ExecuteAsync("DELETE FROM " + Table.Name + conditions.Where, conditions.Values.ToArray()), token).ConfigureAwait(false);
        }

        protected async Task<T?> FirstAsync(TenantScope scope, string column, object value, CancellationToken token)
        {
            List<T> found = await WhereAsync(scope, column, value, " LIMIT 1", token).ConfigureAwait(false);
            return found.FirstOrDefault();
        }

        protected Task<List<T>> WhereAsync(TenantScope scope, string column, object value, string tail, CancellationToken token)
        {
            SqlConditions conditions = new SqlConditions();
            conditions.Tenant(Table.Mode, scope);
            conditions.Equal(column, value);
            return Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, tail, true), token);
        }
    }
}
