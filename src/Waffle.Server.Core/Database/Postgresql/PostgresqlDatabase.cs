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
        private static readonly List<Migration> _Migrations = new List<Migration> { new Migration(1, "Initial schema", SchemaV1.Statements), new Migration(2, "Use of the judge in earlier parts", SchemaV2.Statements), new Migration(3, "Checks that are scored", SchemaV3.Statements), new Migration(4, "Progress of cases", SchemaV4.Statements), new Migration(5, "What a leaderboard compares", SchemaV5.Statements), new Migration(6, "Changes of tests and the tests of each run", SchemaV6.Statements), new Migration(7, "What models run on", SchemaV7.Statements) };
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

        protected override async Task<bool> HasMigrationsAsync(SqlSession sql)
        {
            return await sql.ScalarAsync("SELECT COUNT(*) FROM pg_catalog.pg_class WHERE oid = to_regclass('schema_migrations')", Array.Empty<object?>()).ConfigureAwait(false) > 0;
        }

        protected override async Task<bool> CanCreateAsync(SqlSession sql)
        {
            return await sql.ScalarAsync("SELECT CASE WHEN has_schema_privilege(current_schema(), 'CREATE') THEN 1 ELSE 0 END", Array.Empty<object?>()).ConfigureAwait(false) > 0;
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
