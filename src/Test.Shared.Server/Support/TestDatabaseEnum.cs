namespace Test.Shared.Server.Support
{
    /// <summary>
    /// Database a suite runs on.
    /// </summary>
    public enum TestDatabaseEnum
    {
        /// <summary>
        /// SQLite file in a temporary folder.
        /// </summary>
        Sqlite,

        /// <summary>
        /// PostgreSQL in a container of this test run, or the server in WAFFLE_TEST_POSTGRES.
        /// </summary>
        Postgresql
    }
}
