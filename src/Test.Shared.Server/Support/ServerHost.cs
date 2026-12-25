namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;
    using Waffle.Server;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// A server on a random loopback port with two tenants and a user of every role in each.
    /// </summary>
    public sealed class ServerHost : IAsyncDisposable
    {
        /// <summary>
        /// Password of the users the host creates.
        /// </summary>
        public const string Password = "correct horse battery";

        private readonly DatabaseHost _Database;
        private readonly Dictionary<string, string> _Environment;
        private readonly ServerOptions _Options;

        /// <summary>
        /// Server.
        /// </summary>
        public WaffleServer Server { get; private set; }

        /// <summary>
        /// Folder of the suite.
        /// </summary>
        public string Folder
        {
            get { return _Database.Folder; }
        }

        /// <summary>
        /// Settings file.
        /// </summary>
        public string SettingsPath
        {
            get { return Path.Combine(Folder, "waffle.json"); }
        }

        /// <summary>No credentials.</summary>
        public ApiClient Anonymous { get; private set; } = new ApiClient("http://127.0.0.1");

        /// <summary>System administrator.</summary>
        public ApiClient System { get; private set; } = new ApiClient("http://127.0.0.1");

        /// <summary>Administrator of tenant A.</summary>
        public ApiClient Admin { get; private set; } = new ApiClient("http://127.0.0.1");

        /// <summary>Viewer of tenant A.</summary>
        public ApiClient Viewer { get; private set; } = new ApiClient("http://127.0.0.1");

        /// <summary>Administrator of tenant B.</summary>
        public ApiClient OtherAdmin { get; private set; } = new ApiClient("http://127.0.0.1");

        /// <summary>Viewer of tenant B.</summary>
        public ApiClient OtherViewer { get; private set; } = new ApiClient("http://127.0.0.1");

        private ServerHost(DatabaseHost database, Dictionary<string, string> environment, ServerOptions options)
        {
            _Database = database;
            _Environment = environment;
            _Options = options;
            Server = Create();
        }

        /// <summary>
        /// Start a server.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <param name="settings">More settings by environment variable, or null.</param>
        /// <param name="options">Server options, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Host.</returns>
        public static async Task<ServerHost> StartAsync(TestDatabaseEnum kind, Dictionary<string, string>? settings, ServerOptions? options, CancellationToken token)
        {
            DatabaseHost database = await DatabaseHost.CreateAsync(kind, token).ConfigureAwait(false);
            Dictionary<string, string> environment = new Dictionary<string, string>
            {
                { "WAFFLE_REST_PORT", "0" },
                { "WAFFLE_LOGGING_CONSOLE", "false" },
                { "WAFFLE_SECURITY_PASSWORD_ITERATIONS", "100000" },
                { "WAFFLE_SECURITY_LOGIN_MAX_PER_MINUTE", "100000" },
                { "WAFFLE_CONTENT_DIRECTORY", Path.Combine(database.Folder, "content") },
                { "WAFFLE_DATABASE_FILENAME", database.SqlitePath }
            };
            if (kind == TestDatabaseEnum.Postgresql)
            {
                NpgsqlConnectionStringBuilder parts = new NpgsqlConnectionStringBuilder(database.ConnectionString);
                environment["WAFFLE_DATABASE_TYPE"] = "postgresql";
                environment["WAFFLE_DATABASE_HOSTNAME"] = parts.Host!;
                environment["WAFFLE_DATABASE_PORT"] = parts.Port.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
                environment["WAFFLE_DATABASE_NAME"] = parts.Database!;
                environment["WAFFLE_DATABASE_USERNAME"] = parts.Username!;
                environment["WAFFLE_DATABASE_PASSWORD"] = parts.Password!;
                environment["WAFFLE_DATABASE_MAX_CONNECTIONS"] = "20";
            }
            if (settings != null) foreach (KeyValuePair<string, string> item in settings) environment[item.Key] = item.Value;
            ServerHost ret = new ServerHost(database, environment, options ?? new ServerOptions());
            try
            {
                await ret.Server.StartAsync(token).ConfigureAwait(false);
                await ret.PeopleAsync(token).ConfigureAwait(false);
                return ret;
            }
            catch
            {
                await ret.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        /// <summary>
        /// Stop the server and start a new one on the same data. Sessions stay valid.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RestartAsync(CancellationToken token)
        {
            await Server.DisposeAsync().ConfigureAwait(false);
            Server = Create();
            await Server.StartAsync(token).ConfigureAwait(false);
            Anonymous = new ApiClient(Server.BaseUrl);
            System = Move(System);
            Admin = Move(Admin);
            Viewer = Move(Viewer);
            OtherAdmin = Move(OtherAdmin);
            OtherViewer = Move(OtherViewer);
        }

        /// <summary>
        /// Sign the system administrator in again after their password changed.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SignInSystemAsync(CancellationToken token)
        {
            System = await ApiClient.LoginAsync(Server.BaseUrl, "admin@waffle", "password", token).ConfigureAwait(false);
        }

        /// <summary>
        /// Sign the administrator of the first tenant in again.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SignInAdminAsync(CancellationToken token)
        {
            Admin = await ApiClient.LoginAsync(Server.BaseUrl, "tenantadministrator@a", Password, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await Server.DisposeAsync().ConfigureAwait(false);
            await _Database.DisposeAsync().ConfigureAwait(false);
        }

        private WaffleServer Create()
        {
            return new WaffleServer(SettingsManager.Load(SettingsPath, n => _Environment.GetValueOrDefault(n)), _Options);
        }

        private ApiClient Move(ApiClient client)
        {
            return new ApiClient(Server.BaseUrl, client.Token) { UserId = client.UserId, TenantId = client.TenantId };
        }

        private async Task PeopleAsync(CancellationToken token)
        {
            Anonymous = new ApiClient(Server.BaseUrl);
            System = await ApiClient.LoginAsync(Server.BaseUrl, "admin@waffle", "password", token).ConfigureAwait(false);
            foreach (string name in new string[] { "a", "b" })
            {
                Tenant tenant = (await System.PostAsync("/api/v1/tenants", new { name = "tenant " + name }, token).ConfigureAwait(false)).Expect(201).As<Tenant>();
                foreach (string role in new string[] { "tenantAdministrator", "viewer" })
                {
                    string email = role.ToLowerInvariant() + "@" + name;
                    (await System.PostAsync("/api/v1/users?tenantId=" + tenant.Id, new { email, password = Password, role }, token).ConfigureAwait(false)).Expect(201);
                    ApiClient client = await ApiClient.LoginAsync(Server.BaseUrl, email, Password, token).ConfigureAwait(false);
                    if (name == "a" && role == "viewer") Viewer = client;
                    else if (name == "a") Admin = client;
                    else if (role == "viewer") OtherViewer = client;
                    else OtherAdmin = client;
                }
            }
        }
    }
}
