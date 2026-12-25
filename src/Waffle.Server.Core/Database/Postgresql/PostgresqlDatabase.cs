namespace Waffle.Server.Core.Database.Postgresql
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;
    using Waffle.Server.Core.Database.Postgresql.Queries;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// PostgreSQL driver.
    /// </summary>
    internal sealed class PostgresqlDatabase : DatabaseBase
    {
        private const long _SchemaLock = 8408841842;
        private static readonly List<Migration> _Migrations = new List<Migration> { new Migration(1, "Initial schema", SchemaV1.Statements) };
        private readonly NpgsqlDataSource _Source;
        private readonly PostgresqlDialect _Dialect = new PostgresqlDialect();

        public override DatabaseTypeEnum Type
        {
            get { return DatabaseTypeEnum.Postgresql; }
        }

        internal override SqlDialect Dialect
        {
            get { return _Dialect; }
        }

        protected override IReadOnlyList<Migration> Migrations
        {
            get { return _Migrations; }
        }

        protected override string MigrationTable
        {
            get { return "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, applied_utc TIMESTAMPTZ NOT NULL)"; }
        }

        internal PostgresqlDatabase(string connectionString)
        {
            _Source = NpgsqlDataSource.Create(Require.NotBlank(connectionString, nameof(connectionString)));
        }

        public override ValueTask DisposeAsync()
        {
            return _Source.DisposeAsync();
        }

        protected override async Task<DbConnection> OpenAsync(CancellationToken token)
        {
            return await _Source.OpenConnectionAsync(token).ConfigureAwait(false);
        }

        protected override Task PrepareAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }

        protected override Task<long> SizeAsync(SqlSession sql)
        {
            return sql.ScalarAsync("SELECT pg_database_size(current_database())", Array.Empty<object?>());
        }

        protected override Task LockSchemaAsync(SqlSession sql)
        {
            return sql.ExecuteAsync("SELECT pg_advisory_xact_lock(" + _SchemaLock + ")");
        }

        protected override Task EnterWriteAsync(CancellationToken token)
        {
            return Task.CompletedTask;
        }

        protected override void ExitWrite()
        {
        }
    }
}
