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
            SettingDefinition.Text("rest.hostname", "Address to listen on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.", false, false, new List<string> {  }, s => s.Rest.Hostname, (s, v) => s.Rest.Hostname = v!),
            SettingDefinition.Number("rest.port", "Port. 0 picks a free port.", 0, 65535, false, s => s.Rest.Port, (s, v) => s.Rest.Port = checked((int)v)),
            SettingDefinition.Number("rest.maxBodyBytes", "Largest JSON request body in bytes.", 1024, 1073741824, true, s => s.Rest.MaxBodyBytes, (s, v) => s.Rest.MaxBodyBytes = v),
            SettingDefinition.Number("rest.maxUploadBytes", "Largest upload in bytes, for imports, suites and packs.", 1024, 2147483648, false, s => s.Rest.MaxUploadBytes, (s, v) => s.Rest.MaxUploadBytes = v),
            SettingDefinition.List("rest.corsOrigins", "Origins whose pages may call the API. `*` allows every origin.", true, s => s.Rest.CorsOrigins, (s, v) => s.Rest.CorsOrigins = v),
            SettingDefinition.List("rest.trustedProxies", "Addresses of proxies whose `X-Forwarded-For` header is believed.", true, s => s.Rest.TrustedProxies, (s, v) => s.Rest.TrustedProxies = v),
            SettingDefinition.Text("database.type", "`sqlite` or `postgresql`.", false, false, new List<string> { "sqlite", "postgresql" }, s => s.Database.Type, (s, v) => s.Database.Type = v!),
            SettingDefinition.Text("database.filename", "SQLite file.", false, false, new List<string> {  }, s => s.Database.Filename, (s, v) => s.Database.Filename = v!),
            SettingDefinition.Text("database.hostname", "PostgreSQL host.", false, false, new List<string> {  }, s => s.Database.Hostname, (s, v) => s.Database.Hostname = v!),
            SettingDefinition.Number("database.port", "PostgreSQL port.", 1, 65535, false, s => s.Database.Port, (s, v) => s.Database.Port = checked((int)v)),
            SettingDefinition.Text("database.name", "PostgreSQL database.", false, false, new List<string> {  }, s => s.Database.Name, (s, v) => s.Database.Name = v!),
            SettingDefinition.Text("database.username", "PostgreSQL user.", false, false, new List<string> {  }, s => s.Database.Username, (s, v) => s.Database.Username = v!),
            SettingDefinition.Text("database.password", "PostgreSQL password.", false, true, new List<string> {  }, s => s.Database.Password, (s, v) => s.Database.Password = v!),
            SettingDefinition.Flag("database.requireEncryption", "Whether PostgreSQL must use TLS.", false, s => s.Database.RequireEncryption, (s, v) => s.Database.RequireEncryption = v),
            SettingDefinition.Number("database.maxConnections", "Largest number of PostgreSQL connections.", 5, 1000, false, s => s.Database.MaxConnections, (s, v) => s.Database.MaxConnections = checked((int)v)),
            SettingDefinition.Text("security.masterKey", "Key that encrypts stored secrets, 32 to 1,024 characters. Empty uses the development key, which works only on this computer.", false, true, new List<string> {  }, s => s.Security.MasterKey, (s, v) => s.Security.MasterKey = v!),
            SettingDefinition.Text("security.previousMasterKey", "Former master key, so that secrets encrypted with it can still be read.", false, true, new List<string> {  }, s => s.Security.PreviousMasterKey, (s, v) => s.Security.PreviousMasterKey = v!),
            SettingDefinition.Number("security.passwordIterations", "PBKDF2 iterations of new password hashes.", 100000, 10000000, true, s => s.Security.PasswordIterations, (s, v) => s.Security.PasswordIterations = checked((int)v)),
            SettingDefinition.Number("security.sessionHours", "Lifetime of a session in hours.", 1, 720, true, s => s.Security.SessionHours, (s, v) => s.Security.SessionHours = checked((int)v)),
            SettingDefinition.Number("security.loginMaxFailures", "Failed sign-ins of one account before it has to wait.", 1, 1000, true, s => s.Security.LoginMaxFailures, (s, v) => s.Security.LoginMaxFailures = checked((int)v)),
            SettingDefinition.Number("security.loginLockoutMinutes", "Minutes an account waits, and the time over which failures count.", 1, 1440, true, s => s.Security.LoginLockoutMinutes, (s, v) => s.Security.LoginLockoutMinutes = checked((int)v)),
            SettingDefinition.Number("security.loginMaxPerMinute", "Sign-in attempts from one address in a minute. Attempts to enroll a runner have the same limit and are counted on their own.", 1, 100000, true, s => s.Security.LoginMaxPerMinute, (s, v) => s.Security.LoginMaxPerMinute = checked((int)v)),
            SettingDefinition.List("security.allowedEndpointHosts", "Hosts that subjects may use. Empty allows every host except link-local and metadata addresses. `*.example.com` allows subdomains.", true, s => s.Security.AllowedEndpointHosts, (s, v) => s.Security.AllowedEndpointHosts = v),
            SettingDefinition.Flag("runs.serverExecutor", "Whether the server itself runs evaluations. When false, only runners do.", true, s => s.Runs.ServerExecutor, (s, v) => s.Runs.ServerExecutor = v),
            SettingDefinition.Number("runs.maxActive", "Runs in progress at the same time.", 1, 1000, true, s => s.Runs.MaxActive, (s, v) => s.Runs.MaxActive = checked((int)v)),
            SettingDefinition.Number("runs.maxActivePerTenant", "Runs in progress at the same time for one tenant.", 1, 1000, true, s => s.Runs.MaxActivePerTenant, (s, v) => s.Runs.MaxActivePerTenant = checked((int)v)),
            SettingDefinition.Number("runs.maxModelRequests", "Model requests in flight over all runs.", 1, 10000, true, s => s.Runs.MaxModelRequests, (s, v) => s.Runs.MaxModelRequests = checked((int)v)),
            SettingDefinition.Number("runs.maxModelRequestsPerHost", "Model requests in flight to one host.", 1, 10000, true, s => s.Runs.MaxModelRequestsPerHost, (s, v) => s.Runs.MaxModelRequestsPerHost = checked((int)v)),
            SettingDefinition.Text("runs.telemetryLevel", "Highest telemetry level a run may ask for, and the level of runs that name none. A request above it is refused.", true, false, new List<string> { "summary", "standard", "full" }, s => s.Runs.TelemetryLevel, (s, v) => s.Runs.TelemetryLevel = v!),
            SettingDefinition.Text("content.directory", "Folder for captured content, reports and exports.", false, false, new List<string> {  }, s => s.Content.Directory, (s, v) => s.Content.Directory = v!),
            SettingDefinition.Number("content.limitBytes", "Storage limit in bytes. At the limit, new runs capture at `standard`.", 1048576, 1125899906842624, true, s => s.Content.LimitBytes, (s, v) => s.Content.LimitBytes = v),
            SettingDefinition.Number("content.warnPercent", "Share of the limit at which the server warns, in percent.", 1, 100, true, s => s.Content.WarnPercent, (s, v) => s.Content.WarnPercent = checked((int)v)),
            SettingDefinition.Number("retention.contentDays", "Days to keep captured content of runs that are not pinned, with the journal that an unfinished run is continued from.", 1, 3650, true, s => s.Retention.ContentDays, (s, v) => s.Retention.ContentDays = checked((int)v)),
            SettingDefinition.Number("retention.telemetryDays", "Days to keep detailed telemetry rows. Scores, checks and performance results are kept.", 1, 3650, true, s => s.Retention.TelemetryDays, (s, v) => s.Retention.TelemetryDays = checked((int)v)),
            SettingDefinition.Number("retention.requestHistoryDays", "Days to keep request history.", 1, 3650, true, s => s.Retention.RequestHistoryDays, (s, v) => s.Retention.RequestHistoryDays = checked((int)v)),
            SettingDefinition.Number("retention.auditDays", "Days to keep audit events.", 1, 3650, true, s => s.Retention.AuditDays, (s, v) => s.Retention.AuditDays = checked((int)v)),
            SettingDefinition.Number("retention.jobDays", "Days to keep finished jobs and exported files.", 1, 3650, true, s => s.Retention.JobDays, (s, v) => s.Retention.JobDays = checked((int)v)),
            SettingDefinition.Number("retention.pausedRunDays", "Days after which a run that is still paused is cancelled, so that its journal can be deleted. 0 never cancels one.", 0, 3650, true, s => s.Retention.PausedRunDays, (s, v) => s.Retention.PausedRunDays = checked((int)v)),
            SettingDefinition.Number("retention.sweepMinutes", "Minutes between clean-ups.", 1, 1440, true, s => s.Retention.SweepMinutes, (s, v) => s.Retention.SweepMinutes = checked((int)v)),
            SettingDefinition.Flag("requestHistory.enabled", "Whether requests to this server are recorded.", true, s => s.RequestHistory.Enabled, (s, v) => s.RequestHistory.Enabled = v),
            SettingDefinition.Number("requestHistory.maxBodyBytes", "Largest part of a body to record in bytes. 0 records no bodies.", 0, 1048576, true, s => s.RequestHistory.MaxBodyBytes, (s, v) => s.RequestHistory.MaxBodyBytes = checked((int)v)),
            SettingDefinition.Text("logging.level", "Lowest severity to log: `debug`, `info`, `warn` or `error`.", true, false, new List<string> { "debug", "info", "warn", "error" }, s => s.Logging.Level, (s, v) => s.Logging.Level = v!),
            SettingDefinition.Flag("logging.console", "Whether to log to the console.", false, s => s.Logging.Console, (s, v) => s.Logging.Console = v),
            SettingDefinition.Text("logging.filename", "Log file. Empty writes no file. A date is added to the name.", false, false, new List<string> {  }, s => s.Logging.Filename, (s, v) => s.Logging.Filename = v!),
            SettingDefinition.Text("logging.syslogHost", "Syslog server. Empty sends nothing.", false, false, new List<string> {  }, s => s.Logging.SyslogHost, (s, v) => s.Logging.SyslogHost = v!),
            SettingDefinition.Number("logging.syslogPort", "Syslog port.", 1, 65535, false, s => s.Logging.SyslogPort, (s, v) => s.Logging.SyslogPort = checked((int)v)),
            SettingDefinition.Number("logging.retentionDays", "Days to keep log files.", 1, 3650, false, s => s.Logging.RetentionDays, (s, v) => s.Logging.RetentionDays = checked((int)v)),
            SettingDefinition.Flag("metrics.enabled", "Whether `/metrics` answers.", true, s => s.Metrics.Enabled, (s, v) => s.Metrics.Enabled = v),
            SettingDefinition.Text("metrics.otlpEndpoint", "OTLP endpoint of a collector, such as `http://127.0.0.1:4317`. Empty sends nothing.", false, false, new List<string> {  }, s => s.Metrics.OtlpEndpoint, (s, v) => s.Metrics.OtlpEndpoint = v!),
            SettingDefinition.Text("metrics.otlpProtocol", "`grpc`, usually on port 4317, or `http`, usually on port 4318.", false, false, new List<string> { "grpc", "http" }, s => s.Metrics.OtlpProtocol, (s, v) => s.Metrics.OtlpProtocol = v!),
            SettingDefinition.Flag("metrics.otlpMetrics", "Whether metrics go to the OTLP endpoint. Turn it off when Prometheus reads `/metrics`.", false, s => s.Metrics.OtlpMetrics, (s, v) => s.Metrics.OtlpMetrics = v),
            SettingDefinition.Flag("metrics.otlpTraces", "Whether traces go to the OTLP endpoint.", false, s => s.Metrics.OtlpTraces, (s, v) => s.Metrics.OtlpTraces = v),
            SettingDefinition.Flag("metrics.otlpLogs", "Whether log lines go to the OTLP endpoint.", false, s => s.Metrics.OtlpLogs, (s, v) => s.Metrics.OtlpLogs = v),
            SettingDefinition.Number("metrics.sampleSeconds", "Seconds between two counts of runs, jobs, runners and storage for the metrics.", 1, 3600, true, s => s.Metrics.SampleSeconds, (s, v) => s.Metrics.SampleSeconds = checked((int)v))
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
