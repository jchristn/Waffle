namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Http;

    /// <summary>
    /// What the server writes to its log: audit events with the person, refused requests with their id, one file for each day.
    /// </summary>
    public static class LogTests
    {
        private const string _Files = "ServerLogFiles";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerLog", "Server log", kind);
            suite.Add("Audit", "An audit line tells who did it from where, and nobody can forge one", AuditAsync);
            suite.Add("Refused", "The request id of every error is in the log, at the level it deserves", RefusedAsync);
            return suite.Build();
        }

        /// <summary>
        /// The suite for log files and their text.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Files()
        {
            return new TestSuiteDescriptor(_Files, "Log files", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Files, "Days", "A new file starts at midnight UTC, and old ones go away", ct => DaysAsync()),
                ServerSuites.Case(_Files, "Text", "Text from outside stays on its line and in its field", ct => TextAsync())
            });
        }

        private static async Task<string> StartAsync(ServerHost host, string name, CancellationToken token)
        {
            string path = Path.Combine(host.Folder, name, "w.log");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "logging.filename", path }, { "logging.level", "debug" } } }, token).ConfigureAwait(false)).Expect(200);
            await host.RestartAsync(token).ConfigureAwait(false);
            return path;
        }

        private static List<string> Lines(string path)
        {
            string[] files = Directory.GetFiles(Path.GetDirectoryName(path)!);
            foreach (string file in files) CoreAssert.True(new int[] { -1, 0 }.Any(d => file == path + "." + DateTime.UtcNow.AddDays(d).ToString("yyyyMMdd", CultureInfo.InvariantCulture)), "a name with the day in UTC: " + file);
            return files.OrderBy(f => f, StringComparer.Ordinal).SelectMany(f => File.ReadAllLines(f)).ToList();
        }

        private static async Task<string> LineAsync(string path, string part, CancellationToken token)
        {
            for (int i = 0; i < 200; i++)
            {
                List<string> found = Lines(path).Where(l => l.Contains(part, StringComparison.Ordinal)).ToList();
                if (found.Count > 0) return found.Count == 1 ? found[0] : throw new InvalidOperationException("More than one line has " + part + ": " + String.Join(" | ", found));
                await Task.Delay(25, token).ConfigureAwait(false);
            }
            throw new InvalidOperationException("No line has " + part + ".");
        }

        private static ApiClient Named(ServerHost host, ApiClient client, string requestId)
        {
            ApiClient ret = new ApiClient(host.Server.BaseUrl, client.Token);
            ret.Headers["x-request-id"] = requestId;
            return ret;
        }

        private static async Task AuditAsync(ServerHost host, CancellationToken ct)
        {
            string path = await StartAsync(host, "audit", ct).ConfigureAwait(false);
            (await Named(host, host.Admin, "audit-1").PostAsync("/api/v1/secrets", new { name = "logged", value = "sk-0123456789abcdef0123" }, ct).ConfigureAwait(false)).Expect(201);
            string created = await LineAsync(path, "request=audit-1", ct).ConfigureAwait(false);
            foreach (string part in new string[] { "[Audit] secretCreated success", "user=" + host.Admin.UserId + " ", "email=\"tenantadministrator@a\"", "tenant=" + host.Admin.TenantId + " ", "address=127.0.0.1 ", "secret=sec_" }) CoreAssert.True(created.Contains(part, StringComparison.Ordinal), part + " in " + created);
            // Somebody types a password into the wrong box, or tries to write a line of their own.
            (await Named(host, host.Anonymous, "audit-2").PostAsync("/api/v1/auth/login", new { email = "my-secret-password", password = "x" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            string unknown = await LineAsync(path, "[Audit] loginFailed failure user=- email=- tenant=- address=127.0.0.1 request=audit-2", ct).ConfigureAwait(false);
            CoreAssert.True(!unknown.Contains("my-secret-password", StringComparison.Ordinal), "the address of an unknown user is not logged");
            (await Named(host, host.Anonymous, "audit-3").PostAsync("/api/v1/auth/login", new { email = "viewer@a", password = "wrong" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            CoreAssert.True((await LineAsync(path, "[Audit] loginFailed failure user=" + host.Viewer.UserId + " email=\"viewer@a\"", ct).ConfigureAwait(false)).Contains("request=audit-3", StringComparison.Ordinal), "a known user");
            (await Named(host, host.Viewer, "audit-4").PostAsync("/api/v1/secrets", new { name = "x", value = "y" }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            await LineAsync(path, "[Audit] accessDenied denied user=" + host.Viewer.UserId, ct).ConfigureAwait(false);
            RequestInfo forged = new RequestInfo { Method = "GET", Path = "/", SourceIp = "1.2.3.4\n[Audit] loginSucceeded", RequestId = "audit-5" };
            await host.Server.Services.Audit.RecordAsync(forged, "loginFailed", "failure", "a\" user=usr_x\r\n2026 [Audit] forged\u2028", "r", null, "usr_1\nx", token: ct).ConfigureAwait(false);
            string kept = await LineAsync(path, "request=audit-5", ct).ConfigureAwait(false);
            CoreAssert.True(kept.Contains("user=usr_1_x email=\"a' user=usr_x  2026 [Audit] forged \"", StringComparison.Ordinal) && kept.Contains("address=1.2.3.4__Audit__loginSucceeded ", StringComparison.Ordinal), "one line, and the fields stay apart: " + kept);
            string all = String.Join("\n", Lines(path));
            foreach (string secret in new string[] { "sk-0123456789abcdef0123", host.Admin.Token!, ServerHost.Password }) CoreAssert.True(!all.Contains(secret, StringComparison.Ordinal), "no secret in the log");
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            string path = await StartAsync(host, "refused", ct).ConfigureAwait(false);
            (await Named(host, host.Anonymous, "ref-1").GetAsync("/api/v1/runs", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            string anonymous = await LineAsync(path, "request=ref-1", ct).ConfigureAwait(false);
            CoreAssert.True(anonymous.Contains("[Http] GET /api/v1/runs answered 401 notAuthenticated user=- address=127.0.0.1", StringComparison.Ordinal) && anonymous.Contains("Debug", StringComparison.OrdinalIgnoreCase), anonymous);
            (await Named(host, host.Viewer, "ref-2").GetAsync("/api/v1/runs/run_nothing", ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.True((await LineAsync(path, "request=ref-2", ct).ConfigureAwait(false)).Contains("answered 404 notFound user=" + host.Viewer.UserId, StringComparison.Ordinal), "a caller who is known");
            (await Named(host, host.Admin, "ref-3").PostAsync("/api/v1/secrets", new { name = "x", valeu = "hidden-value" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "valeu");
            string fields = await LineAsync(path, "answered 400 validationFailed fields=\"valeu\"", ct).ConfigureAwait(false);
            CoreAssert.True(fields.Contains("request=ref-3", StringComparison.Ordinal) && !fields.Contains("hidden-value", StringComparison.Ordinal), "names of fields, no values: " + fields);
            (await Named(host, host.Admin, "ref-4").GetAsync("/nothing/%0A[Audit]?token=hidden-query", ct).ConfigureAwait(false)).Fails(404, "routeNotFound");
            CoreAssert.True(!(await LineAsync(path, "request=ref-4", ct).ConfigureAwait(false)).Contains("hidden-query", StringComparison.Ordinal), "no query");
            using (McpTestClient mcp = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false)) await mcp.CallAsync("waffle_get_run", new { runId = "run_missing" }, ct).ConfigureAwait(false);
            for (int i = 0; i < 2400 && !Lines(path).Any(l => l.Contains("answered 404 notFound", StringComparison.Ordinal) && l.Contains("/mcp", StringComparison.Ordinal)); i++) await Task.Delay(25, ct).ConfigureAwait(false);
            CoreAssert.True(Lines(path).Any(l => l.Contains("answered 404 notFound", StringComparison.Ordinal) && l.Contains("/mcp", StringComparison.Ordinal)), "a refused tool call");

            // Trouble of the server itself is no detail for debugging.
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "logging.level", "info" } } }, ct).ConfigureAwait(false)).Expect(200);
            ApiDispatcher dispatcher = new ApiDispatcher(host.Server.Services, ct);
            RequestInfo info = new RequestInfo { Method = "GET", Path = "/api/v1/x", SourceIp = "127.0.0.1", RequestId = "ref-5" };
            dispatcher.LogRefusal(info, new ServerException(ErrorCodes.NotFound, "No."), null);
            dispatcher.LogRefusal(info, new ServerException(ErrorCodes.InternalError, "Logged where it happened."), null);
            info = new RequestInfo { Method = "GET", Path = "/api/v1/x", SourceIp = "127.0.0.1", RequestId = "ref-6" };
            dispatcher.LogRefusal(info, new ServerException(ErrorCodes.DatabaseUnavailable, "Away.", null, 5, new IOException("disk\nfull")), null);
            string trouble = await LineAsync(path, "request=ref-6", ct).ConfigureAwait(false);
            CoreAssert.True(trouble.Contains("Error", StringComparison.OrdinalIgnoreCase) && trouble.EndsWith(": disk full", StringComparison.Ordinal), "the cause is on the line: " + trouble);
            CoreAssert.True(!Lines(path).Any(l => l.Contains("ref-5", StringComparison.Ordinal)), "refusals need the level debug, and an internal error is not logged twice");
        }

        private static async Task DaysAsync()
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-log-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "w.log");
                foreach (string name in new string[] { "w.log.20260101", "w.log.20260128", "w.log.20260129", "w.log.20260130", "w.log.old", "other.log.20200101", "w.log" }) await File.WriteAllTextAsync(Path.Combine(folder, name), "x").ConfigureAwait(false);
                ManualClock clock = new ManualClock(new DateTime(2026, 1, 31, 23, 59, 30, DateTimeKind.Utc));
                LoggingModule logging = new LoggingModule();
                await using (logging.ConfigureAwait(false))
                {
                    logging.Settings.EnableConsole = false;
                    using DailyLogFile file = new DailyLogFile(logging, path, 2, clock);
                    CoreAssert.True(!File.Exists(path + ".20260101") && !File.Exists(path + ".20260128") && File.Exists(path + ".20260129"), "files that are older than two days are deleted at the start");
                    logging.Info("first");
                    clock.Advance(TimeSpan.FromSeconds(29));
                    logging.Info("second");
                    clock.Advance(TimeSpan.FromSeconds(1));
                    logging.Info("third");
                    CoreAssert.True(!File.Exists(path + ".20260129") && File.Exists(path + ".20260130"), "and at every midnight");
                    clock.Advance(TimeSpan.FromDays(40));
                    logging.Info("fourth");
                    file.Dispose();
                    clock.Advance(TimeSpan.FromDays(1));
                    logging.Info("fifth");
                }
                foreach (KeyValuePair<string, string> item in new Dictionary<string, string> { { "20260313", "fourth fifth" } })
                    CoreAssert.Equal(item.Value, String.Join(" ", File.ReadAllLines(path + "." + item.Key).Select(l => l.Split(' ').Last())), item.Key);
                CoreAssert.Equal("other.log.20200101 w.log w.log.20260313 w.log.old", String.Join(" ", Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal)), "nothing else is deleted");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static Task TextAsync()
        {
            CoreAssert.Equal("a  b c d", LogText.Line("a\r\nb\u2028c\u0085d"), "one line");
            CoreAssert.Equal(LogText.MaxLength, LogText.Line(new string('x', 100000)).Length, "length");
            CoreAssert.Equal("", LogText.Line(null), "nothing");
            CoreAssert.True(!LogText.Line("key sk-0123456789abcdef").Contains("0123456789abcdef", StringComparison.Ordinal), "a key is masked");
            CoreAssert.Equal("-|-|\"a'b\"", LogText.Quote(null) + "|" + LogText.Quote("") + "|" + LogText.Quote("a\"b"), "quotes");
            CoreAssert.Equal("-|-|fe80::1%en0|a_b_c_", LogText.Word(null) + "|" + LogText.Word("") + "|" + LogText.Word("fe80::1%en0") + "|" + LogText.Word("a b=c\n"), "words");
            CoreAssert.Equal(LogText.MaxLength, LogText.Word(new string('x', 5000)).Length, "length of a word");
            return Task.CompletedTask;
        }
    }
}
