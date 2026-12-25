namespace Waffle.Server
{
    using System;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Every service of one server, wired together. Holds no static state, so several servers can run in one process.
    /// </summary>
    public sealed class ServerServices : IAsyncDisposable
    {
        private volatile bool _Stopping = false;

        /// <summary>Settings.</summary>
        public SettingsManager Settings { get; }

        /// <summary>Log.</summary>
        public LoggingModule Logging { get; }

        /// <summary>Database.</summary>
        public IDatabase Database { get; }

        /// <summary>Content store.</summary>
        public ContentStore Content { get; }

        /// <summary>Events.</summary>
        public EventHub Events { get; }

        /// <summary>Metrics.</summary>
        public ServerMetrics Metrics { get; }

        /// <summary>Encryption of stored secrets.</summary>
        public SecretProtector Protector { get; }

        /// <summary>Audit log.</summary>
        public AuditService Audit { get; }

        /// <summary>Sign-in.</summary>
        public AuthService Auth { get; }

        /// <summary>Tenants, users and credentials.</summary>
        public IdentityService Identity { get; }

        /// <summary>Request history.</summary>
        public RequestHistoryService History { get; }

        /// <summary>
        /// Whether the server is stopping and takes no more work.
        /// </summary>
        public bool IsStopping
        {
            get { return _Stopping; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="options">Parts a host may replace.</param>
        public ServerServices(SettingsManager settings, ServerOptions options)
        {
            Settings = Require.NotNull(settings, nameof(settings));
            Require.NotNull(options, nameof(options));
            ServerSettings current = settings.Current;
            Protector = new SecretProtector(current.Security.MasterKey, current.Security.PreviousMasterKey);
            Logging = LogFactory.Create(current.Logging);
            Database = current.Database.Type == "postgresql" ? DatabaseFactory.Postgresql(ConnectionStrings.Postgresql(current.Database)) : DatabaseFactory.Sqlite(current.Database.Filename);
            Content = new ContentStore(current.Content.Directory);
            Events = new EventHub();
            Metrics = new ServerMetrics(Events.InstanceId);
            Audit = new AuditService(Database, Logging);
            Auth = new AuthService(Database, current.Security, new LoginLimiter(current.Security), Audit);
            Identity = new IdentityService(Database, current.Security, Audit, Content);
            History = new RequestHistoryService(Database, Logging);
        }

        /// <summary>
        /// Whether pages from an origin may call the server.
        /// </summary>
        /// <param name="origin">Origin header.</param>
        /// <returns>True when allowed.</returns>
        public bool IsOriginAllowed(string origin)
        {
            Require.NotNull(origin, nameof(origin));
            return Settings.Current.Rest.CorsOrigins.Any(o => o == "*" || String.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Start background work.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task StartAsync(CancellationToken token = default)
        {
            History.Start();
            return Task.CompletedTask;
        }

        /// <summary>
        /// Stop background work after storing what is queued.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            await History.StopAsync().ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await Database.DisposeAsync().ConfigureAwait(false);
            Metrics.Dispose();
            await Logging.DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Pass changed settings to parts that keep their own copy.
        /// </summary>
        public void ApplySettings()
        {
            Logging.Settings.MinimumSeverity = LogFactory.Level(Settings.Current.Logging.Level);
        }

        /// <summary>
        /// Check whether the server can take work.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Status <c>ready</c> or <c>notReady</c> with each check.</returns>
        public async Task<HealthResponse> CheckAsync(CancellationToken token = default)
        {
            HealthResponse ret = new HealthResponse();
            ret.Checks["database"] = await Database.PingAsync(token).ConfigureAwait(false) ? "ok" : ErrorCodes.DatabaseUnavailable;
            ret.Checks["server"] = IsStopping ? ErrorCodes.ShuttingDown : "ok";
            ret.Status = ret.Checks.Values.All(v => v == "ok") ? "ready" : "notReady";
            return ret;
        }

        /// <summary>
        /// Describe the server.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Server info.</returns>
        public async Task<ServerInfo> InfoAsync(WaffleServer server, Caller caller, CancellationToken token = default)
        {
            Require.NotNull(server, nameof(server));
            Require.NotNull(caller, nameof(caller));
            ContentSettings content = Settings.Current.Content;
            long stored = await Database.Payloads.StoredBytesAsync(token).ConfigureAwait(false);
            return new ServerInfo
            {
                Product = "Waffle",
                Version = server.Version,
                Commit = server.Commit,
                Runtime = RuntimeInformation.FrameworkDescription,
                OperatingSystem = RuntimeInformation.OSDescription,
                InstanceId = Events.InstanceId,
                StartedUtc = server.StartedUtc,
                DatabaseType = ServerJson.EnumText(Database.Type),
                SchemaVersion = Database.SchemaVersion,
                DevelopmentKeys = Protector.UsesDevelopmentKey,
                ActiveRuns = (int)await Database.Runs.CountAsync(caller.Scope, RunStates.Active, token).ConfigureAwait(false),
                QueuedRuns = (int)await Database.Runs.CountAsync(caller.Scope, RunStates.Waiting, token).ConfigureAwait(false),
                ContentBytes = caller.IsSystemAdministrator ? stored : 0,
                ContentLimitBytes = content.LimitBytes,
                ContentWarning = stored > content.LimitBytes / 100 * content.WarnPercent,
                MaxPageSize = Core.Requests.EnumerationQuery.MaxPageSize
            };
        }

        /// <summary>
        /// Take no more work.
        /// </summary>
        public void BeginStop()
        {
            _Stopping = true;
        }
    }
}
