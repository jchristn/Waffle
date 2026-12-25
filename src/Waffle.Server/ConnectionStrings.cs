namespace Waffle.Server
{
    using Npgsql;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Builds database connection strings from the settings.
    /// </summary>
    public static class ConnectionStrings
    {
        /// <summary>
        /// PostgreSQL connection string.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Connection string.</returns>
        public static string Postgresql(DatabaseSettings settings)
        {
            Require.NotNull(settings, nameof(settings));
            return new NpgsqlConnectionStringBuilder
            {
                Host = settings.Hostname,
                Port = settings.Port,
                Database = settings.Name,
                Username = settings.Username,
                Password = settings.Password,
                SslMode = settings.RequireEncryption ? SslMode.Require : SslMode.Prefer,
                MaxPoolSize = settings.MaxConnections,
                ApplicationName = "waffle-server",
                IncludeErrorDetail = false
            }.ToString();
        }
    }
}
