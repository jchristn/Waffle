namespace Waffle.Server
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Radiant;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;
    using Waffle.Server.Events;
    using Waffle.Server.Http;
    using Waffle.Server.Mcp;
    using Waffle.Server.Routes;
    using Waffle.Server.Runners;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;
    using WatsonWebserver.Core.Telemetry;

    /// <summary>
    /// One Waffle server: listener, routes, services and background work. Several can run in one process.
    /// </summary>
    public sealed class WaffleServer : IAsyncDisposable
    {
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private readonly TaskCompletionSource<bool> _StopAsked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ApiDispatcher _Dispatcher;
        private readonly EventSocket _EventSocket;
        private readonly RunnerSocket _RunnerSocket;
        private readonly McpEndpoint _Mcp;
        private readonly HandlerMap _Handlers = new HandlerMap();
        private Webserver? _Listener = null;
        private PrometheusScrapeCollector? _HttpMetrics = null;
        private PrometheusScrapeCollector? _ServerMetrics = null;
        private RadiantHost? _Telemetry = null;
        private int _Port = 0;
        private int _State = 0;

        /// <summary>
        /// Services.
        /// </summary>
        public ServerServices Services { get; }

        /// <summary>
        /// Version.
        /// </summary>
        public string Version { get; }

        /// <summary>
        /// Commit, when the build recorded it.
        /// </summary>
        public string? Commit { get; }

        /// <summary>
        /// When the server started, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; } = Require.Now();

        /// <summary>
        /// Address of the inner MCP listener, which only answers this server. Empty before the start.
        /// </summary>
        internal string McpAddress
        {
            get { return _Mcp.InnerAddress; }
        }

        /// <summary>
        /// Address to reach the server from this computer.
        /// </summary>
        public string BaseUrl
        {
            get
            {
                string host = Services.Settings.Current.Rest.Hostname;
                if (host == "0.0.0.0" || host == "*" || host == "+" || host == "::") host = "127.0.0.1";
                return "http://" + host + ":" + _Port.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Instantiate. Nothing starts yet.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="options">Parts to add or replace, or null.</param>
        public WaffleServer(SettingsManager settings, ServerOptions? options = null)
        {
            Require.NotNull(settings, nameof(settings));
            ServerOptions parts = options ?? new ServerOptions();
            Services = new ServerServices(settings, parts);
            _Dispatcher = new ApiDispatcher(Services, _Stopping.Token);
            _EventSocket = new EventSocket(Services, parts, ApiDispatcher.Info, _Stopping.Token);
            _Mcp = new McpEndpoint(this, _Dispatcher.Translate);
            string version = typeof(WaffleServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int plus = version.IndexOf('+', StringComparison.Ordinal);
            Version = plus < 0 ? version : version.Substring(0, plus);
            _RunnerSocket = new RunnerSocket(Services, Version, _Stopping.Token);
            Commit = plus < 0 ? null : version.Substring(plus + 1);
        }

        /// <summary>
        /// Prepare the database, start background work and listen.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="InvalidOperationException">The settings are not safe, or the server was started before.</exception>
        public async Task StartAsync(CancellationToken token = default)
        {
            if (Interlocked.CompareExchange(ref _State, 1, 0) != 0) throw new InvalidOperationException("The server was started before.");
            RestSettings rest = Services.Settings.Current.Rest;
            CheckKeys(rest.Hostname, Services.Protector.UsesDevelopmentKey);
            await Services.Database.InitializeAsync(token).ConfigureAwait(false);
            if (await Services.Auth.SeedAsync(token).ConfigureAwait(false)) Services.Logging.Warn("[Server] created the administrator admin@waffle with its default password. Change it before others can reach this server.");
            await Services.StartAsync(token).ConfigureAwait(false);
            StartTelemetry();
            Register();
            _Mcp.Start(FreePort);
            Listen(rest);
            Services.Logging.Info("[Server] listening on " + BaseUrl);
        }

        /// <summary>
        /// Wait until the server should stop.
        /// </summary>
        /// <param name="token">Ends the wait.</param>
        /// <returns>True when a restart was asked for.</returns>
        public async Task<bool> WaitForStopAsync(CancellationToken token = default)
        {
            using CancellationTokenRegistration registration = token.Register(() => _StopAsked.TrySetResult(false));
            return await _StopAsked.Task.ConfigureAwait(false);
        }

        /// <summary>
        /// Ask the process to restart.
        /// </summary>
        public void RequestRestart()
        {
            _StopAsked.TrySetResult(true);
        }

        /// <summary>
        /// Finish requests in progress, stop background work and close the listener. More calls do nothing.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            if (Interlocked.Exchange(ref _State, 2) != 1) return;
            Services.BeginStop();
            Services.Events.Publish("server.stopping", null, null, new Dictionary<string, string>());
            Stopwatch watch = Stopwatch.StartNew();
            while (_Dispatcher.Active > 0 && watch.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(20).ConfigureAwait(false);
            // Event clients hear that the server stops before their sockets close.
            watch.Restart();
            while (_EventSocket.Active > 0 && watch.Elapsed < TimeSpan.FromSeconds(1)) await Task.Delay(20).ConfigureAwait(false);
            await _Stopping.CancelAsync().ConfigureAwait(false);
            await Services.StopAsync().ConfigureAwait(false);
            // A link writes its end to the database, which closes next.
            watch.Restart();
            while (_RunnerSocket.Active > 0 && watch.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(20).ConfigureAwait(false);
            _Listener?.Stop();
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await StopAsync().ConfigureAwait(false);
            _Listener?.Dispose();
            _Mcp.Dispose();
            _HttpMetrics?.Dispose();
            _ServerMetrics?.Dispose();
            _Telemetry?.Dispose();
            await Services.DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Metrics in Prometheus format.
        /// </summary>
        /// <returns>Text.</returns>
        public string RenderMetrics()
        {
            return (_ServerMetrics?.Render() ?? "") + (_HttpMetrics?.Render() ?? "");
        }

        internal static void CheckKeys(string hostname, bool developmentKey)
        {
            bool loopback = hostname == "localhost" || (IPAddress.TryParse(hostname, out IPAddress? address) && IPAddress.IsLoopback(address));
            if (developmentKey && !loopback)
            {
                throw new InvalidOperationException("The server uses the built-in development key, which anyone can read, so it does not listen on " + hostname + ". Set `security.masterKey` or WAFFLE_SECURITY_MASTER_KEY to your own random text of at least 32 characters, or listen on 127.0.0.1.");
            }
        }

        private static int FreePort()
        {
            using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        private void Register()
        {
            SystemRoutes.Bind(_Handlers, this);
            IdentityRoutes.Bind(_Handlers, Services);
            HistoryRoutes.Bind(_Handlers, Services);
            CatalogRoutes.Bind(_Handlers, Services);
            RunRoutes.Bind(_Handlers, Services);
            ResultRoutes.Bind(_Handlers, Services);
        }

        private void Listen(RestSettings rest)
        {
            // Another process may take a free port before it is used, so a few are tried.
            for (int attempt = 1; ; attempt++)
            {
                _Port = rest.Port == 0 ? FreePort() : rest.Port;
                Webserver listener = Create(rest);
                try
                {
                    listener.Start();
                    _Listener = listener;
                    return;
                }
                catch (Exception e) when (rest.Port == 0 && attempt < 5 && (e is SocketException || e is HttpListenerException))
                {
                    listener.Dispose();
                }
            }
        }

        private Webserver Create(RestSettings rest)
        {
            WebserverSettings settings = new WebserverSettings();
            settings.Hostname = rest.Hostname;
            settings.Port = _Port;
            // The dispatcher refuses large bodies with an answer. The listener would only close the connection.
            settings.IO.MaxRequestBodySize = Math.Max(rest.MaxUploadBytes, rest.MaxBodyBytes) + ApiDispatcher.MaxDiscard;
            settings.IO.EnableKeepAlive = true;
            settings.WebSockets.Enable = true;
            // Runners send the largest messages.
            settings.WebSockets.MaxMessageSize = RunnerProtocol.MaxMessageBytes;
            settings.Headers.DefaultHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Webserver ret = new Webserver(settings, _Dispatcher.UnknownAsync);
            ret.Settings.Headers.DefaultHeaders.Remove("Host");
            ret.Routes.PreRouting = http =>
            {
                _Dispatcher.Prepare(http);
                return Task.CompletedTask;
            };
            ret.Routes.Preflight = _Dispatcher.PreflightAsync;
            ret.Routes.Exception = _Dispatcher.FailAsync;
            foreach (ApiRoute route in RouteTable.All)
            {
                Func<ApiCall, Task<object?>>? handler = _Handlers.Find(route);
                // The listener answers this one itself.
                if (route.Path == "/openapi.json") continue;
                if (handler == null) throw new InvalidOperationException("Nothing handles " + route.Key + ".");
                WatsonWebserver.Core.HttpMethod method = Enum.Parse<WatsonWebserver.Core.HttpMethod>(route.Method);
                if (route.Path.Contains('{', StringComparison.Ordinal)) ret.Routes.PreAuthentication.Parameter.Add(method, route.Path, http => _Dispatcher.HandleAsync(http, route, handler), null, default, null, OpenApiDescriber.Describe(route));
                else ret.Routes.PreAuthentication.Static.Add(method, route.Path, http => _Dispatcher.HandleAsync(http, route, handler), null, default, null, OpenApiDescriber.Describe(route));
            }
            McpRoutes.Bind(ret, _Dispatcher, _Mcp, Services);
            ret.WebSocket(EventSocket.Path, _EventSocket.HandleAsync);
            ret.WebSocket("/" + RunnerProtocol.LinkPath, _RunnerSocket.HandleAsync);
            OpenApiSettings openApi = OpenApiDescriber.Settings(Version);
            WatsonWebserver.Core.OpenApi.WebserverExtensions.UseOpenApi(ret, openApi);
            return ret;
        }

        private void StartTelemetry()
        {
            Core.Settings.MetricsSettings metrics = Services.Settings.Current.Metrics;
            _HttpMetrics = new PrometheusScrapeCollector(WatsonTelemetryNames.MeterName);
            _ServerMetrics = new PrometheusScrapeCollector(Services.Metrics.MeterName);
            Services.Metrics.Gauge("waffle.http.active", "Requests in progress.", () => _Dispatcher.Active);
            Services.Metrics.Gauge("waffle.history.dropped", "Request history entries that were lost.", () => Services.History.Dropped);
            Services.Metrics.Gauge("waffle.events.subscribers", "Clients that receive events.", () => Services.Events.Subscribers);
            if (metrics.OtlpEndpoint == null) return;
            RadiantSettings radiant = new RadiantSettings("waffle-server");
            radiant.ServiceInstanceId = Services.Events.InstanceId;
            radiant.Sources.AddMeter(WatsonTelemetryNames.MeterName);
            radiant.Sources.AddMeter(Services.Metrics.MeterName);
            radiant.Sources.AddActivitySource(WatsonTelemetryNames.ActivitySourceName);
            radiant.Prometheus.Enable = false;
            radiant.Otlp.Enable = true;
            radiant.Otlp.Endpoint = metrics.OtlpEndpoint;
            _Telemetry = RadiantHost.Start(radiant);
        }
    }
}
