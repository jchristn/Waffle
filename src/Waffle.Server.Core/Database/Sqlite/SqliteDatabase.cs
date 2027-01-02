namespace Waffle.Server.Core.Database.Sqlite
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Data.Sqlite;
    using Waffle.Server.Core.Database.Sqlite.Queries;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// SQLite driver. Reads run at the same time; writes wait for each other inside the process instead of failing as busy.
    /// </summary>
    internal sealed class SqliteDatabase : DatabaseBase
    {
        private static readonly List<Migration> _Migrations = new List<Migration> { new Migration(1, "Initial schema", SchemaV1.Statements), new Migration(2, "Use of the judge in earlier parts", SchemaV2.Statements), new Migration(3, "Checks that are scored", SchemaV3.Statements), new Migration(4, "Progress of cases", SchemaV4.Statements), new Migration(5, "What a leaderboard compares", SchemaV5.Statements), new Migration(6, "Changes of tests and the tests of each run", SchemaV6.Statements), new Migration(7, "What models run on", SchemaV7.Statements) };
        private readonly string _ConnectionString;
        private readonly string _Path;
        private readonly SemaphoreSlim _Writes = new SemaphoreSlim(1, 1);
        private readonly SqliteDialect _Dialect = new SqliteDialect();

        public override DatabaseTypeEnum Type
        {
            get { return DatabaseTypeEnum.Sqlite; }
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
            get { return "CREATE TABLE IF NOT EXISTS schema_migrations (version INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, applied_utc TEXT NOT NULL)"; }
        }

        internal SqliteDatabase(string path)
        {
            _Path = Path.GetFullPath(Require.NotBlank(path, nameof(path)));
            _ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _Path,
                // The start creates the file. Later, a file that is gone must not be replaced by an empty database.
                Mode = SqliteOpenMode.ReadWrite,
                ForeignKeys = true,
                Pooling = true,
                DefaultTimeout = 30
            }.ToString();
        }

        public override async ValueTask DisposeAsync()
        {
            // Wait for a write in progress before the pool closes.
            await _Writes.WaitAsync().ConfigureAwait(false);
            using SqliteConnection connection = new SqliteConnection(_ConnectionString);
            SqliteConnection.ClearPool(connection);
        }

        protected override async Task<DbConnection> OpenAsync(CancellationToken token)
        {
            SqliteConnection connection = new SqliteConnection(_ConnectionString);
            try
            {
                await connection.OpenAsync(token).ConfigureAwait(false);
                return connection;
            }
            catch
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        protected override async Task PrepareAsync(CancellationToken token)
        {
            string? directory = Path.GetDirectoryName(_Path);
            if (!String.IsNullOrEmpty(directory)) PrivateFiles.CreateFolder(directory);
            try
            {
                // SQLite gives its other files the rights of this one.
                if (!File.Exists(_Path)) using (PrivateFiles.CreateFile(_Path)) { }
            }
            catch (IOException) when (File.Exists(_Path))
            {
                // Another server was faster.
            }
            await ReadAsync(async sql =>
            {
                await sql.ExecuteAsync("PRAGMA journal_mode = WAL").ConfigureAwait(false);
                return true;
            }, token).ConfigureAwait(false);
        }

        protected override bool IsPresent()
        {
            // An open connection keeps working on a file that was deleted, and everything it writes is lost.
            return File.Exists(_Path);
        }

        protected override async Task<long> SizeAsync(SqlSession sql)
        {
            long pages = await sql.ScalarAsync("PRAGMA page_count", Array.Empty<object?>()).ConfigureAwait(false);
            long size = pages * await sql.ScalarAsync("PRAGMA page_size", Array.Empty<object?>()).ConfigureAwait(false);
            // Changes wait in this file until SQLite copies them into the database.
            FileInfo log = new FileInfo(_Path + "-wal");
            return log.Exists ? size + log.Length : size;
        }

        protected override Task LockSchemaAsync(SqlSession sql)
        {
            // Transactions begin immediate, so this one already holds the write lock.
            return Task.CompletedTask;
        }

        protected override async Task<bool> HasMigrationsAsync(SqlSession sql)
        {
            return await sql.ScalarAsync("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'schema_migrations'", Array.Empty<object?>()).ConfigureAwait(false) > 0;
        }

        protected override Task<bool> CanCreateAsync(SqlSession sql)
        {
            // Whoever can write the file can create tables.
            return Task.FromResult(true);
        }

        protected override Task EnterWriteAsync(CancellationToken token)
        {
            return _Writes.WaitAsync(token);
        }

        protected override void ExitWrite()
        {
            _Writes.Release();
        }
    }
}
