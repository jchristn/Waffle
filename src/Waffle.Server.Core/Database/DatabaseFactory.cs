namespace Waffle.Server.Core.Database
{
    using Waffle.Server.Core.Database.Postgresql;
    using Waffle.Server.Core.Database.Sqlite;

    /// <summary>
    /// Creates database drivers.
    /// </summary>
    public static class DatabaseFactory
    {
        /// <summary>
        /// A SQLite file. Its folder is created when it does not exist.
        /// </summary>
        /// <param name="path">File.</param>
        /// <returns>Database. Call <see cref="IDatabase.InitializeAsync"/> before the first use.</returns>
        public static IDatabase Sqlite(string path)
        {
            Require.NotNull(path, nameof(path));
            return new SqliteDatabase(path);
        }

        /// <summary>
        /// A PostgreSQL database.
        /// </summary>
        /// <param name="connectionString">Npgsql connection string.</param>
        /// <returns>Database. Call <see cref="IDatabase.InitializeAsync"/> before the first use.</returns>
        public static IDatabase Postgresql(string connectionString)
        {
            Require.NotNull(connectionString, nameof(connectionString));
            return new PostgresqlDatabase(connectionString);
        }
    }
}
