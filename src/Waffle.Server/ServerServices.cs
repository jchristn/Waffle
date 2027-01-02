namespace Waffle.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Endpoints;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Server.Core.Transfer;

    /// <summary>
    /// Every service of one server, wired together. Holds no static state, so several servers can run in one process.
    /// </summary>
    public sealed class ServerServices : IAsyncDisposable
    {
        private readonly DailyLogFile? _LogFile = null;
        private readonly LiveDelay _Delays;
        private readonly List<ModelRequestLimiter> _Limiters;
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly GuardedTransport _Transport;
        private readonly ShippedPacks _Shipped;
        private Task _Sweeping = Task.CompletedTask;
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

        /// <summary>Checks addresses of model endpoints.</summary>
        public EndpointGuard Guard { get; }

        /// <summary>Transport for model requests, which checks every address and redirect.</summary>
        public GuardedTransport Transport
        {
            get { return _Transport; }
        }

        /// <summary>Subjects, judges and secrets.</summary>
        public SubjectService Subjects { get; }

        /// <summary>Dimensions, templates, suites and packs.</summary>
        public CatalogService Catalog { get; }

        /// <summary>
        /// Written tests of suites.
        /// </summary>
        public TestService Tests { get; }

        /// <summary>
        /// Cases of tests.
        /// </summary>
        public TestCaseService TestCases { get; }

        /// <summary>
        /// Actions on several tests.
        /// </summary>
        public TestBulkService TestBulk { get; }

        /// <summary>
        /// Reading, changing, trying and copying task packs.
        /// </summary>
        public PackService Packs { get; }

        /// <summary>Profiles.</summary>
        public ProfileService Profiles { get; }

        /// <summary>Reads stored content.</summary>
        public ContentService Contents { get; }

        /// <summary>Stores and reads reports.</summary>
        public ReportStore Reports { get; }

        /// <summary>Background jobs.</summary>
        public JobService Jobs { get; }

        /// <summary>Imports and exports.</summary>
        public TransferService Transfer { get; }

        /// <summary>Results and traces.</summary>
        public ResultService Results { get; }

        /// <summary>Baselines, comparisons and trends.</summary>
        public AnalysisService Analysis { get; }

        /// <summary>Runners.</summary>
        public RunnerService Runners { get; }

        /// <summary>
        /// Connected runners.
        /// </summary>
        public RunnerHub RunnerHub { get; }

        /// <summary>Chooses who does a run.</summary>
        public ExecutorRouter Router { get; }

        /// <summary>Starts waiting runs.</summary>
        public RunScheduler Scheduler { get; }

        /// <summary>Runs.</summary>
        public RunService Runs { get; }

        /// <summary>Publishing runs to waffletest.com.</summary>
        public PublishService Publishing { get; }

        /// <summary>Counts runs, runners and storage for the metrics.</summary>
        public LoadSampler Load { get; }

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
            if (current.Logging.Filename != null) _LogFile = new DailyLogFile(Logging, current.Logging.Filename, current.Logging.RetentionDays, options.Clock);
            _Delays = new LiveDelay(options.Clock);
            Database = StartChecks.Create(current.Database);
            Content = new ContentStore(current.Content.Directory);
            Events = new EventHub();
            Metrics = new ServerMetrics(Events.InstanceId);
            Audit = new AuditService(Database, Logging);
            Auth = new AuthService(Database, current.Security, new LoginLimiter(current.Security), Audit);
            Identity = new IdentityService(Database, current.Security, Audit, Content);
            History = new RequestHistoryService(Database, Logging);
            ChangeLog changes = new ChangeLog(Audit, Events);
            Guard = new EndpointGuard(current.Security, options.Resolve);
            _Transport = new GuardedTransport(Guard);
            RunnerHub = new RunnerHub(Database, new RunnerLeaseStore(Database, Events), Events, Logging, options.RunnerLink);
            Subjects = new SubjectService(Database, Protector, Guard, _Transport, changes, RunnerHub);
            _Shipped = new ShippedPacks(options.PacksFolder);
            Catalog = new CatalogService(Database, Content, current.Rest, changes, _Shipped);
            Tests = new TestService(Catalog);
            TestCases = new TestCaseService(Catalog, Tests);
            TestBulk = new TestBulkService(Catalog, Tests);
            Packs = new PackService(Catalog, RunnerHub);
            Profiles = new ProfileService(Database, changes);
            Contents = new ContentService(Database, Content, Audit);
            Reports = new ReportStore(Database, Content, Contents);
            Analysis = new AnalysisService(Database, Reports, changes);
            Runners = new RunnerService(Database, changes, RunnerHub, Audit, new LoginLimiter(current.Security));
            Jobs = new JobService(Database, Events, Metrics, Logging);
            Jobs.Register(new RetentionJob(Database, Content, current.Retention, Logging));
            Jobs.Register(new ImportJob(Database, Content, Reports, Events));
            Jobs.Register(new ExportJob(Database, Content, Reports));
            Transfer = new TransferService(Database, Content, Contents, Jobs, Audit, current.Rest);
            List<IRunExecutor> executors = options.Executors.Select(create => create(this)).ToList();
            Router = new ExecutorRouter(current.Runs, executors);
            Scheduler = new RunScheduler(Database, Content, Reports, Catalog, Router, RunnerHub.Leases, current.Runs, Events, Metrics, Logging);
            Results = new ResultService(Database, Reports, Audit, Scheduler);
            Runs = new RunService(Database, Subjects, Catalog, Profiles, Reports, Router, Scheduler, RunnerHub, current, Audit, Events);
            Publishing = new PublishService(Database, Reports, Settings, Logging);
            Scheduler.OnRunCompleted = completedRun => { _ = Task.Run(() => Publishing.TryAutoPublishAsync(completedRun)); };
            RunnerHub.Changed = Scheduler.Wake;
            Load = new LoadSampler(Database, current.Metrics, Metrics, Logging, _Delays);
            _Limiters = executors.OfType<ServerRunExecutor>().Select(e => e.Limiter).ToList();
            AddGauges(current, _Limiters.FirstOrDefault());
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
        public async Task StartAsync(CancellationToken token = default)
        {
            await Catalog.SeedAsync(token).ConfigureAwait(false);
            await Profiles.SeedAsync(token).ConfigureAwait(false);
            History.Start();
            Jobs.Start();
            await RunnerHub.StartAsync(token).ConfigureAwait(false);
            await Scheduler.StartAsync(token).ConfigureAwait(false);
            Load.Start();
            _Sweeping = Task.Run(SweepAsync, CancellationToken.None);
        }

        /// <summary>
        /// Stop background work after storing what is queued.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            await _Stop.CancelAsync().ConfigureAwait(false);
            await _Sweeping.ConfigureAwait(false);
            await Load.StopAsync().ConfigureAwait(false);
            await Scheduler.StopAsync().ConfigureAwait(false);
            await Jobs.StopAsync().ConfigureAwait(false);
            await History.StopAsync().ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            _Transport.Dispose();
            _Shipped.Dispose();
            await Database.DisposeAsync().ConfigureAwait(false);
            _Stop.Dispose();
            Metrics.Dispose();
            _LogFile?.Dispose();
            await Logging.DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Change settings, apply them, and tell the audit log and the dashboards.
        /// </summary>
        /// <param name="caller">Caller, a system administrator.</param>
        /// <param name="request">Settings with their new values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Every setting.</returns>
        public async Task<SettingsResponse> UpdateSettingsAsync(Caller caller, SettingsUpdateRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.SystemAdministrator);
            Require.NotNull(request, nameof(request));
            if (request.Values == null || request.Values.Count < 1) throw ServerException.Invalid("values", "required", "Send at least one setting.");
            List<string> changed = await Settings.UpdateAsync(request.Values, token).ConfigureAwait(false);
            ApplySettings();
            if (changed.Count > 0)
            {
                string names = String.Join(", ", changed);
                await Audit.RecordAsync(caller, "settingsChanged", "settings", null, names, names, token: CancellationToken.None).ConfigureAwait(false);
                Events.Publish("settings.updated", null, null, new Dictionary<string, List<string>> { { "names", changed } }, RoleEnum.SystemAdministrator);
            }
            return Settings.Describe();
        }

        /// <summary>
        /// Record who asked for a restart, and ask for it.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="caller">Caller, a system administrator.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>State of the server.</returns>
        public async Task<HealthResponse> RestartAsync(WaffleServer server, Caller caller, CancellationToken token = default)
        {
            Require.NotNull(server, nameof(server));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.SystemAdministrator);
            await Audit.RecordAsync(caller, "restartRequested", token: token).ConfigureAwait(false);
            server.RequestRestart();
            return new HealthResponse { Status = "restarting" };
        }

        /// <summary>
        /// Pass changed settings to parts that keep their own copy or are waiting.
        /// </summary>
        public void ApplySettings()
        {
            Logging.Settings.MinimumSeverity = LogFactory.Level(Settings.Current.Logging.Level);
            foreach (ModelRequestLimiter limiter in _Limiters) limiter.ApplySettings();
            _Delays.Changed();
            Scheduler.Wake();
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
                ServerExecutorAvailable = Router.ServerAvailable,
                DevelopmentKeys = Protector.UsesDevelopmentKey,
                // The images of .NET set it.
                InContainer = String.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase),
                ActiveRuns = (int)await Database.Runs.CountAsync(caller.Scope, RunStates.Active, token).ConfigureAwait(false),
                QueuedRuns = (int)await Database.Runs.CountAsync(caller.Scope, RunStates.Waiting, token).ConfigureAwait(false),
                ContentBytes = caller.IsSystemAdministrator ? stored : 0,
                ContentLimitBytes = content.LimitBytes,
                ContentWarning = stored > content.LimitBytes / 100 * content.WarnPercent,
                MaxPageSize = Core.Requests.EnumerationQuery.MaxPageSize
            };
        }

        /// <summary>
        /// Limits of the executors that send requests from the server.
        /// </summary>
        internal IReadOnlyList<ModelRequestLimiter> Limiters
        {
            get { return _Limiters; }
        }

        private void AddGauges(ServerSettings current, ModelRequestLimiter? limiter)
        {
            Metrics.Gauge("waffle.history.dropped", "Request history entries that were lost.", () => History.Dropped);
            Metrics.Gauge("waffle.events.subscribers", "Clients that receive events.", () => Events.Subscribers);
            Metrics.Gauge("waffle.runs.limit", "Runs that may be in progress at the same time.", () => current.Runs.MaxActive);
            Metrics.Gauge("waffle.content.limit", "Storage limit of the captured content.", () => current.Content.LimitBytes, "By");
            if (limiter == null) return;
            Metrics.Gauge("waffle.model.requests.active", "Model requests of the server's own runs that are being answered.", () => limiter.Active);
            Metrics.Gauge("waffle.model.requests.waiting", "Model requests of the server's own runs that wait for a place.", () => limiter.Waiting);
            Metrics.Gauge("waffle.model.requests.limit", "Model requests that may be in flight at the same time.", () => current.Runs.MaxModelRequests);
        }

        private async Task SweepAsync()
        {
            while (!_Stop.IsCancellationRequested)
            {
                try
                {
                    await _Delays.WaitAsync(() => TimeSpan.FromMinutes(Settings.Current.Retention.SweepMinutes), _Stop.Token).ConfigureAwait(false);
                    await Jobs.EnqueueAsync(new Job { Kind = "retention", PurposeKey = "retention" }, _Stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (_Stop.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    // The next sweep tries again.
                    Logging.Error("[Retention] " + e.Message);
                }
            }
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
