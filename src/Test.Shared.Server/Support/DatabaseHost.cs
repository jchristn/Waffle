namespace Test.Shared.Server.Support
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;

    /// <summary>
    /// An empty database for one suite.
    /// </summary>
    public sealed class DatabaseHost : IAsyncDisposable
    {
        private string? _ConnectionString = null;

        /// <summary>
        /// Database product.
        /// </summary>
        public TestDatabaseEnum Kind { get; }

        /// <summary>
        /// Temporary folder of the suite.
        /// </summary>
        public string Folder { get; }

        /// <summary>
        /// SQLite file.
        /// </summary>
        public string SqlitePath
        {
            get { return Path.Combine(Folder, "waffle.db"); }
        }

        /// <summary>
        /// PostgreSQL connection string. Empty for SQLite.
        /// </summary>
        public string ConnectionString
        {
            get { return _ConnectionString ?? ""; }
        }

        private DatabaseHost(TestDatabaseEnum kind)
        {
            Kind = kind;
            Folder = Path.Combine(Path.GetTempPath(), "waffle-server-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
        }

        /// <summary>
        /// Create an empty database.
        /// </summary>
        /// <param name="kind">Database product.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Host.</returns>
        public static async Task<DatabaseHost> CreateAsync(TestDatabaseEnum kind, CancellationToken token)
        {
            DatabaseHost ret = new DatabaseHost(kind);
            if (kind == TestDatabaseEnum.Postgresql) ret._ConnectionString = await PostgresContainer.AcquireAsync(token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// A new driver for the database.
        /// </summary>
        /// <returns>Driver. The caller disposes it.</returns>
        public IDatabase Open()
        {
            return Kind == TestDatabaseEnum.Sqlite ? DatabaseFactory.Sqlite(SqlitePath) : DatabaseFactory.Postgresql(ConnectionString);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            if (_ConnectionString != null) await PostgresContainer.ReleaseAsync(_ConnectionString).ConfigureAwait(false);
            try
            {
                Directory.Delete(Folder, true);
            }
            catch (IOException)
            {
                // A log or database file may still be closing on Windows. The folder is in the temporary directory.
            }
        }
    }
}
