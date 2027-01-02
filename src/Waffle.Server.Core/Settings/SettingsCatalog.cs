namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Every setting with its limits. The settings file, the environment and the API all go through it.
    /// </summary>
    public static class SettingsCatalog
    {
        /// <summary>
        /// Every setting, in the order the dashboard shows them.
        /// </summary>
        public static IReadOnlyList<SettingDefinition> All { get; } = new List<SettingDefinition>
        {
            SettingDefinition.Text("rest.hostname", "Listen address", "Address the server listens on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.", false, false, new List<string> {  }, s => s.Rest.Hostname, (s, v) => s.Rest.Hostname = v!),
            SettingDefinition.Number("rest.port", "Port", "Port the server listens on. 0 picks a free port.", null, 0, 65535, false, s => s.Rest.Port, (s, v) => s.Rest.Port = checked((int)v)),
            SettingDefinition.Number("rest.maxBodyBytes", "Largest request body", "Largest JSON body that a request may have.", SettingUnits.Bytes, 1024, 1073741824, true, s => s.Rest.MaxBodyBytes, (s, v) => s.Rest.MaxBodyBytes = v),
            SettingDefinition.Number("rest.maxUploadBytes", "Largest upload", "Largest file for imports, suites and packs.", SettingUnits.Bytes, 1024, 2147483648, false, s => s.Rest.MaxUploadBytes, (s, v) => s.Rest.MaxUploadBytes = v),
            SettingDefinition.List("rest.corsOrigins", "Allowed web origins", "Origins whose pages may call the API. `*` allows every origin.", true, s => s.Rest.CorsOrigins, (s, v) => s.Rest.CorsOrigins = v),
            SettingDefinition.List("rest.trustedProxies", "Trusted proxies", "Addresses of proxies whose `X-Forwarded-For` header is believed.", true, s => s.Rest.TrustedProxies, (s, v) => s.Rest.TrustedProxies = v),
            SettingDefinition.Text("database.type", "Database type", "SQLite keeps everything in one file. PostgreSQL is a server of its own.", false, false, new List<string> { "sqlite", "postgresql" }, s => s.Database.Type, (s, v) => s.Database.Type = v!),
            SettingDefinition.Text("database.filename", "SQLite file", "Path of the database file. Used only with SQLite.", false, false, new List<string> {  }, s => s.Database.Filename, (s, v) => s.Database.Filename = v!),
            SettingDefinition.Text("database.hostname", "PostgreSQL host", "Name or address of the PostgreSQL server.", false, false, new List<string> {  }, s => s.Database.Hostname, (s, v) => s.Database.Hostname = v!),
            SettingDefinition.Number("database.port", "PostgreSQL port", "Port of the PostgreSQL server.", null, 1, 65535, false, s => s.Database.Port, (s, v) => s.Database.Port = checked((int)v)),
            SettingDefinition.Text("database.name", "PostgreSQL database", "Name of the database on the PostgreSQL server.", false, false, new List<string> {  }, s => s.Database.Name, (s, v) => s.Database.Name = v!),
            SettingDefinition.Text("database.username", "PostgreSQL user", "User name on the PostgreSQL server.", false, false, new List<string> {  }, s => s.Database.Username, (s, v) => s.Database.Username = v!),
            SettingDefinition.Text("database.password", "PostgreSQL password", "Password of the PostgreSQL user.", false, true, new List<string> {  }, s => s.Database.Password, (s, v) => s.Database.Password = v!),
            SettingDefinition.Flag("database.requireEncryption", "Require TLS for PostgreSQL", "Whether connections to PostgreSQL must use TLS.", false, s => s.Database.RequireEncryption, (s, v) => s.Database.RequireEncryption = v),
            SettingDefinition.Number("database.maxConnections", "PostgreSQL connections", "Most connections to PostgreSQL at the same time.", null, 5, 1000, false, s => s.Database.MaxConnections, (s, v) => s.Database.MaxConnections = checked((int)v)),
            SettingDefinition.Text("security.masterKey", "Master key", "Key that encrypts stored secrets, 32 to 1,024 characters. Empty uses the development key, which works only on this computer.", false, true, new List<string> {  }, s => s.Security.MasterKey, (s, v) => s.Security.MasterKey = v!),
            SettingDefinition.Text("security.previousMasterKey", "Previous master key", "Former master key, so that secrets encrypted with it can still be read.", false, true, new List<string> {  }, s => s.Security.PreviousMasterKey, (s, v) => s.Security.PreviousMasterKey = v!),
            SettingDefinition.Number("security.passwordIterations", "Password hash iterations", "PBKDF2 iterations of new password hashes.", null, 100000, 10000000, true, s => s.Security.PasswordIterations, (s, v) => s.Security.PasswordIterations = checked((int)v)),
            SettingDefinition.Number("security.sessionHours", "Session lifetime", "How long a session lasts after signing in.", SettingUnits.Hours, 1, 720, true, s => s.Security.SessionHours, (s, v) => s.Security.SessionHours = checked((int)v)),
            SettingDefinition.Number("security.loginMaxFailures", "Failed sign-ins before a wait", "Failed sign-ins of one account before it has to wait.", null, 1, 1000, true, s => s.Security.LoginMaxFailures, (s, v) => s.Security.LoginMaxFailures = checked((int)v)),
            SettingDefinition.Number("security.loginLockoutMinutes", "Wait after failed sign-ins", "How long an account waits, and the time over which failures count.", SettingUnits.Minutes, 1, 1440, true, s => s.Security.LoginLockoutMinutes, (s, v) => s.Security.LoginLockoutMinutes = checked((int)v)),
            SettingDefinition.Number("security.loginMaxPerMinute", "Sign-in attempts per minute", "Most sign-in attempts from one address in a minute. Attempts to enroll a runner have the same limit and are counted on their own.", null, 1, 100000, true, s => s.Security.LoginMaxPerMinute, (s, v) => s.Security.LoginMaxPerMinute = checked((int)v)),
            SettingDefinition.List("security.allowedEndpointHosts", "Allowed endpoint hosts", "Hosts that subjects may use. Empty allows every host except link-local and metadata addresses. `*.example.com` allows subdomains.", true, s => s.Security.AllowedEndpointHosts, (s, v) => s.Security.AllowedEndpointHosts = v),
            SettingDefinition.Flag("runs.serverExecutor", "Run evaluations on the server", "Whether the server itself runs evaluations. If not, only runners do.", true, s => s.Runs.ServerExecutor, (s, v) => s.Runs.ServerExecutor = v),
            SettingDefinition.Number("runs.maxActive", "Runs at once", "Most runs in progress at the same time.", null, 1, 1000, true, s => s.Runs.MaxActive, (s, v) => s.Runs.MaxActive = checked((int)v)),
            SettingDefinition.Number("runs.maxActivePerTenant", "Runs at once per tenant", "Most runs in progress at the same time for one tenant.", null, 1, 1000, true, s => s.Runs.MaxActivePerTenant, (s, v) => s.Runs.MaxActivePerTenant = checked((int)v)),
            SettingDefinition.Number("runs.maxModelRequests", "Model requests at once", "Most model requests in flight over all runs.", null, 1, 10000, true, s => s.Runs.MaxModelRequests, (s, v) => s.Runs.MaxModelRequests = checked((int)v)),
            SettingDefinition.Number("runs.maxModelRequestsPerHost", "Model requests at once per host", "Most model requests in flight to one host.", null, 1, 10000, true, s => s.Runs.MaxModelRequestsPerHost, (s, v) => s.Runs.MaxModelRequestsPerHost = checked((int)v)),
            SettingDefinition.Text("runs.telemetryLevel", "Highest telemetry level", "Highest telemetry level a run may ask for, and the level of runs that name none. A request above it is refused.", true, false, new List<string> { "summary", "standard", "full" }, s => s.Runs.TelemetryLevel, (s, v) => s.Runs.TelemetryLevel = v!),
            SettingDefinition.Text("content.directory", "Content folder", "Folder for captured content, reports and exports.", false, false, new List<string> {  }, s => s.Content.Directory, (s, v) => s.Content.Directory = v!),
            SettingDefinition.Number("content.limitBytes", "Storage limit", "Most storage that content may use. At the limit, new runs capture at `standard`.", SettingUnits.Bytes, 1048576, 1125899906842624, true, s => s.Content.LimitBytes, (s, v) => s.Content.LimitBytes = v),
            SettingDefinition.Number("content.warnPercent", "Storage warning", "Share of the storage limit at which the server warns.", SettingUnits.Percent, 1, 100, true, s => s.Content.WarnPercent, (s, v) => s.Content.WarnPercent = checked((int)v)),
            SettingDefinition.Number("retention.contentDays", "Keep captured content", "How long to keep captured content of runs that are not pinned, with the journal that an unfinished run is continued from.", SettingUnits.Days, 1, 3650, true, s => s.Retention.ContentDays, (s, v) => s.Retention.ContentDays = checked((int)v)),
            SettingDefinition.Number("retention.telemetryDays", "Keep detailed telemetry", "How long to keep detailed telemetry rows. Scores, checks and performance results are kept.", SettingUnits.Days, 1, 3650, true, s => s.Retention.TelemetryDays, (s, v) => s.Retention.TelemetryDays = checked((int)v)),
            SettingDefinition.Number("retention.requestHistoryDays", "Keep request history", "How long to keep request history.", SettingUnits.Days, 1, 3650, true, s => s.Retention.RequestHistoryDays, (s, v) => s.Retention.RequestHistoryDays = checked((int)v)),
            SettingDefinition.Number("retention.auditDays", "Keep audit events", "How long to keep audit events.", SettingUnits.Days, 1, 3650, true, s => s.Retention.AuditDays, (s, v) => s.Retention.AuditDays = checked((int)v)),
            SettingDefinition.Number("retention.jobDays", "Keep finished jobs", "How long to keep finished jobs and exported files.", SettingUnits.Days, 1, 3650, true, s => s.Retention.JobDays, (s, v) => s.Retention.JobDays = checked((int)v)),
            SettingDefinition.Number("retention.pausedRunDays", "Cancel paused runs after", "Time after which a run that is still paused is cancelled, so that its journal can be deleted. 0 never cancels one.", SettingUnits.Days, 0, 3650, true, s => s.Retention.PausedRunDays, (s, v) => s.Retention.PausedRunDays = checked((int)v)),
            SettingDefinition.Number("retention.sweepMinutes", "Time between clean-ups", "How often the server deletes what is past its time.", SettingUnits.Minutes, 1, 1440, true, s => s.Retention.SweepMinutes, (s, v) => s.Retention.SweepMinutes = checked((int)v)),
            SettingDefinition.Flag("requestHistory.enabled", "Record requests", "Whether requests to this server are recorded.", true, s => s.RequestHistory.Enabled, (s, v) => s.RequestHistory.Enabled = v),
            SettingDefinition.Number("requestHistory.maxBodyBytes", "Recorded part of a body", "Largest part of a body to record. 0 records no bodies.", SettingUnits.Bytes, 0, 1048576, true, s => s.RequestHistory.MaxBodyBytes, (s, v) => s.RequestHistory.MaxBodyBytes = checked((int)v)),
            SettingDefinition.Text("logging.level", "Log level", "Lowest severity to log.", true, false, new List<string> { "debug", "info", "warn", "error" }, s => s.Logging.Level, (s, v) => s.Logging.Level = v!),
            SettingDefinition.Flag("logging.console", "Log to the console", "Whether to log to the console.", false, s => s.Logging.Console, (s, v) => s.Logging.Console = v),
            SettingDefinition.Text("logging.filename", "Log file", "Path of the log file. A date is added to the name. Empty writes no file.", false, false, new List<string> {  }, s => s.Logging.Filename, (s, v) => s.Logging.Filename = v!),
            SettingDefinition.Text("logging.syslogHost", "Syslog server", "Name or address of a syslog server. Empty sends nothing.", false, false, new List<string> {  }, s => s.Logging.SyslogHost, (s, v) => s.Logging.SyslogHost = v!),
            SettingDefinition.Number("logging.syslogPort", "Syslog port", "Port of the syslog server.", null, 1, 65535, false, s => s.Logging.SyslogPort, (s, v) => s.Logging.SyslogPort = checked((int)v)),
            SettingDefinition.Number("logging.retentionDays", "Keep log files", "How long to keep log files.", SettingUnits.Days, 1, 3650, false, s => s.Logging.RetentionDays, (s, v) => s.Logging.RetentionDays = checked((int)v)),
            SettingDefinition.Flag("metrics.enabled", "Metrics page", "Whether `/metrics` answers.", true, s => s.Metrics.Enabled, (s, v) => s.Metrics.Enabled = v),
            SettingDefinition.Text("metrics.otlpEndpoint", "OTLP endpoint", "Address of a collector, such as `http://127.0.0.1:4317`. Empty sends nothing.", false, false, new List<string> {  }, s => s.Metrics.OtlpEndpoint, (s, v) => s.Metrics.OtlpEndpoint = v!),
            SettingDefinition.Text("metrics.otlpProtocol", "OTLP protocol", "gRPC usually uses port 4317, and HTTP port 4318.", false, false, new List<string> { "grpc", "http" }, s => s.Metrics.OtlpProtocol, (s, v) => s.Metrics.OtlpProtocol = v!),
            SettingDefinition.Flag("metrics.otlpMetrics", "Send metrics to OTLP", "Whether metrics go to the OTLP endpoint. Turn it off when Prometheus reads `/metrics`.", false, s => s.Metrics.OtlpMetrics, (s, v) => s.Metrics.OtlpMetrics = v),
            SettingDefinition.Flag("metrics.otlpTraces", "Send traces to OTLP", "Whether traces go to the OTLP endpoint.", false, s => s.Metrics.OtlpTraces, (s, v) => s.Metrics.OtlpTraces = v),
            SettingDefinition.Flag("metrics.otlpLogs", "Send logs to OTLP", "Whether log lines go to the OTLP endpoint.", false, s => s.Metrics.OtlpLogs, (s, v) => s.Metrics.OtlpLogs = v),
            SettingDefinition.Number("metrics.sampleSeconds", "Time between counts", "Time between two counts of runs, jobs, runners and storage for the metrics.", SettingUnits.Seconds, 1, 3600, true, s => s.Metrics.SampleSeconds, (s, v) => s.Metrics.SampleSeconds = checked((int)v)),
            SettingDefinition.Flag("publishing.enabled", "Enable waffletest.com publishing", "Whether publishing results to waffletest.com is turned on.", true, s => s.Publishing.Enabled, (s, v) => s.Publishing.Enabled = v),
            SettingDefinition.Text("publishing.endpoint", "Publishing endpoint", "Base URL of waffletest.com or another WaffleSaaS instance.", true, false, new List<string> {  }, s => s.Publishing.Endpoint, (s, v) => s.Publishing.Endpoint = v!),
            SettingDefinition.Text("publishing.apiKey", "Publishing API key", "Bearer API key created in your waffletest.com account.", true, true, new List<string> {  }, s => s.Publishing.ApiKey, (s, v) => s.Publishing.ApiKey = v!),
            SettingDefinition.Flag("publishing.autoPublishAll", "Publish every completed run", "When enabled, every completed run is published to waffletest.com automatically.", true, s => s.Publishing.AutoPublishAll, (s, v) => s.Publishing.AutoPublishAll = v),
            SettingDefinition.Text("publishing.visibility", "Published run visibility", "Whether published runs appear on the public leaderboard or as unlisted links.", true, false, new List<string> { "Public", "Unlisted" }, s => s.Publishing.Visibility, (s, v) => s.Publishing.Visibility = v!),
            SettingDefinition.Text("publishing.label", "Published run label", "Optional label attached to runs published from this server.", true, false, new List<string> {  }, s => s.Publishing.Label, (s, v) => s.Publishing.Label = v!),
            SettingDefinition.Text("publishing.gpuModel", "Hardware GPU model", "Optional GPU model name recorded on published runs, such as `NVIDIA RTX 4090`.", true, false, new List<string> {  }, s => s.Publishing.GpuModel, (s, v) => s.Publishing.GpuModel = v!),
            SettingDefinition.Number("publishing.gpuVramGb", "Hardware GPU VRAM", "Optional GPU memory in gigabytes (0 omits VRAM).", null, 0, 65536, true, s => s.Publishing.GpuVramGb, (s, v) => s.Publishing.GpuVramGb = checked((int)v)),
            SettingDefinition.Text("publishing.hostingType", "Hardware hosting type", "Whether models run locally, in a cloud API, or self-hosted.", true, false, new List<string> { "Unknown", "Local", "Cloud", "SelfHosted" }, s => s.Publishing.HostingType, (s, v) => s.Publishing.HostingType = v!)
        };

        /// <summary>
        /// Find a setting.
        /// </summary>
        /// <param name="name">Name, such as <c>runs.maxActive</c>. Case matters.</param>
        /// <returns>Setting or null.</returns>
        public static SettingDefinition? Find(string? name)
        {
            return All.FirstOrDefault(d => String.Equals(d.Name, name, StringComparison.Ordinal));
        }
    }
}
