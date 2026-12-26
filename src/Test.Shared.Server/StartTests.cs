namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Npgsql;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// What keeps a server from starting: found before settings are saved, and explained with the setting.
    /// </summary>
    public static class StartTests
    {
        private const string _Suite = "ServerStart";
        private const string _Secret = "hunter2-hunter2-hunter2-hunter2-hunter2";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            return new TestSuiteDescriptor(_Suite, "Start checks", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Problems", "Each setting that prevents a start is named with its value and what to do", ProblemsAsync),
                ServerSuites.Case(_Suite, "Postgresql", "Each reason why PostgreSQL cannot be used names its setting", PostgresqlAsync, ServerSuites.Skip(TestDatabaseEnum.Postgresql)),
                ServerSuites.Case(_Suite, "Scope", "Only what a change affects is checked, and the own port counts as free", ScopeAsync),
                ServerSuites.Case(_Suite, "Save", "Nothing is saved when one value of a change prevents a start, with the values of the environment", SaveAsync),
                ServerSuites.Case(_Suite, "Names", "Unknown variables get a warning with the nearest known name", ct => NamesAsync()),
                ServerSuites.Case(_Suite, "Known", "Every variable that the repository uses is known", ct => KnownAsync(root!, ct), root == null ? "repository not found next to the test binary" : null)
            });
        }

        private static async Task InFolderAsync(Func<string, Task> run)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-start-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                await run(folder).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static ServerSettings Settings(string folder, params string[] values)
        {
            ServerSettings ret = new ServerSettings();
            Dictionary<string, string> all = new Dictionary<string, string> { { "rest.port", "0" }, { "database.filename", Path.Combine(folder, "new", "waffle.db") }, { "content.directory", Path.Combine(folder, "new", "content") } };
            for (int i = 0; i < values.Length; i += 2) all[values[i]] = values[i + 1];
            foreach (KeyValuePair<string, string> value in all) SettingsCatalog.Find(value.Key)!.Set(ret, value.Value);
            return ret;
        }

        private static async Task FailsAsync(ServerSettings settings, string field, string[] parts, CancellationToken token)
        {
            ServerException e = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(settings, null, 0, token), field).ConfigureAwait(false);
            CoreAssert.Equal(field, String.Join(" ", e.Fields.Select(f => f.Field)), e.Message);
            foreach (string part in parts.Append("`" + field + "`")) CoreAssert.True(e.Message.Contains(part, StringComparison.Ordinal), field + " must say " + part + ": " + e.Message);
            CoreAssert.True(!e.Message.Contains(_Secret, StringComparison.Ordinal) && !e.Message.Contains(".waffle-check", StringComparison.Ordinal), "no secret and no name of the check: " + e.Message);
        }

        private static async Task ProblemsAsync(CancellationToken token)
        {
            await InFolderAsync(async folder =>
            {
                await StartChecks.CheckAsync(Settings(folder, "logging.filename", Path.Combine(folder, "new", "log", "w.log"), "logging.syslogHost", "127.0.0.1"), null, 0, token).ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(folder).Length, "a check leaves nothing behind");
                await FailsAsync(Settings(folder, "rest.hostname", "0.0.0.0"), "rest.hostname", new string[] { "0.0.0.0", "development key", "security.masterKey" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "rest.hostname", "192.0.2.7", "security.masterKey", _Secret), "rest.hostname", new string[] { "192.0.2.7", "127.0.0.1" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "rest.hostname", "nothing.invalid", "security.masterKey", _Secret), "rest.hostname", new string[] { "nothing.invalid" }, token).ConfigureAwait(false);
                using (TcpListener busy = new TcpListener(IPAddress.Loopback, 0))
                {
                    busy.Start();
                    string port = ((IPEndPoint)busy.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
                    await FailsAsync(Settings(folder, "rest.port", port), "rest.port", new string[] { "127.0.0.1", port, "another" }, token).ConfigureAwait(false);
                }
                string file = Path.Combine(folder, "file");
                await File.WriteAllTextAsync(file, new string('x', 200), token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "content.directory", file), "content.directory", new string[] { file, "not a folder" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "content.directory", Path.Combine(file, "below")), "content.directory", new string[] { file, "not a folder" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "logging.filename", folder), "logging.filename", new string[] { folder, "folder" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "logging.syslogHost", "nothing.invalid"), "logging.syslogHost", new string[] { "nothing.invalid" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "database.filename", file), "database.filename", new string[] { file, "not a database" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "database.filename", folder), "database.filename", new string[] { folder, "folder" }, token).ConfigureAwait(false);
                await FailsAsync(Settings(folder, "database.type", "postgresql", "database.port", "1", "database.hostname", "127.0.0.1", "database.password", _Secret), "database.hostname", new string[] { "127.0.0.1", "port 1", "waffle" }, token).ConfigureAwait(false);
                if (!OperatingSystem.IsWindows() && Environment.UserName != "root")
                {
                    string closed = Path.Combine(folder, "closed");
                    Directory.CreateDirectory(closed, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                    await FailsAsync(Settings(folder, "content.directory", Path.Combine(closed, "c")), "content.directory", new string[] { closed, "permissions" }, token).ConfigureAwait(false);
                    await FailsAsync(Settings(folder, "database.filename", Path.Combine(closed, "w.db")), "database.filename", new string[] { closed, "permissions" }, token).ConfigureAwait(false);
                    await FailsAsync(Settings(folder, "logging.filename", Path.Combine(closed, "w.log")), "logging.filename", new string[] { closed, "permissions" }, token).ConfigureAwait(false);
                }
                ServerException all = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(Settings(folder, "rest.hostname", "::", "content.directory", file, "database.filename", folder), null, 0, token), "several").ConfigureAwait(false);
                CoreAssert.Equal("rest.hostname content.directory database.filename", String.Join(" ", all.Fields.Select(f => f.Field)), "every problem is reported at once");
                using CancellationTokenSource source = new CancellationTokenSource();
                await source.CancelAsync().ConfigureAwait(false);
                bool cancelled = false;
                try
                {
                    await StartChecks.CheckAsync(Settings(folder, "database.type", "postgresql"), null, 0, source.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }
                CoreAssert.True(cancelled, "a check can be cancelled");
            }).ConfigureAwait(false);
        }

        private static async Task PostgresqlAsync(CancellationToken token)
        {
            DatabaseHost database = await DatabaseHost.CreateAsync(TestDatabaseEnum.Postgresql, token).ConfigureAwait(false);
            await using (database.ConfigureAwait(false))
            {
                NpgsqlConnectionStringBuilder parts = new NpgsqlConnectionStringBuilder(database.ConnectionString);
                string[] Values(params string[] other)
                {
                    return new string[] { "database.type", "postgresql", "database.hostname", parts.Host!, "database.port", parts.Port.ToString(CultureInfo.InvariantCulture), "database.name", parts.Database!, "database.username", parts.Username!, "database.password", String.IsNullOrEmpty(parts.Password) ? _Secret : parts.Password }.Concat(other).ToArray();
                }
                await StartChecks.CheckAsync(Settings(database.Folder, Values()), null, 0, token).ConfigureAwait(false);
                await FailsAsync(Settings(database.Folder, Values("database.name", "waffle_missing")), "database.name", new string[] { "waffle_missing", parts.Host! }, token).ConfigureAwait(false);
                await FailsAsync(Settings(database.Folder, Values("database.hostname", "nothing.invalid")), "database.hostname", new string[] { "nothing.invalid" }, token).ConfigureAwait(false);
                using NpgsqlDataSource source = NpgsqlDataSource.Create(database.ConnectionString);
                await RunAsync(source, "CREATE TABLE schema_migrations (version INTEGER NOT NULL PRIMARY KEY, name TEXT NOT NULL, applied_utc TIMESTAMPTZ NOT NULL)", token).ConfigureAwait(false);
                await RunAsync(source, "INSERT INTO schema_migrations VALUES (9999, 'later', now())", token).ConfigureAwait(false);
                ServerException newer = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(Settings(database.Folder, Values()), null, 0, token), "newer").ConfigureAwait(false);
                CoreAssert.True(newer.Message.Contains("9999", StringComparison.Ordinal), "a database of a newer server: " + newer.Message);
            }
        }

        private static async Task RunAsync(NpgsqlDataSource source, string statement, CancellationToken token)
        {
            using NpgsqlCommand command = source.CreateCommand(statement);
            await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        }

        private static async Task ScopeAsync(CancellationToken token)
        {
            await InFolderAsync(async folder =>
            {
                ServerSettings bad = Settings(folder, "database.filename", folder, "content.directory", Path.Combine(folder, "c"));
                await StartChecks.CheckAsync(bad, new string[] { "logging.level", "content.directory" }, 0, token).ConfigureAwait(false);
                await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(bad, new string[] { "database.filename" }, 0, token), "what changes").ConfigureAwait(false);
                using TcpListener own = new TcpListener(IPAddress.Loopback, 0);
                own.Start();
                int port = ((IPEndPoint)own.LocalEndpoint).Port;
                ServerSettings same = Settings(folder, "rest.port", port.ToString(CultureInfo.InvariantCulture), "rest.hostname", "localhost");
                await StartChecks.CheckAsync(same, new string[] { "rest.hostname" }, port, token).ConfigureAwait(false);
                await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(Settings(folder, "rest.port", port.ToString(CultureInfo.InvariantCulture)), new string[] { "rest.port" }, 0, token), "the port of somebody else").ConfigureAwait(false);
                ServerException key = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => StartChecks.CheckAsync(Settings(folder, "rest.hostname", "0.0.0.0"), new string[] { "security.masterKey" }, 0, token), "a key that goes away").ConfigureAwait(false);
                CoreAssert.Equal("security.masterKey", key.Fields.Single().Field, "the field that changed");
            }).ConfigureAwait(false);
        }

        private static async Task SaveAsync(CancellationToken token)
        {
            await InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "waffle.json");
                Dictionary<string, string> environment = new Dictionary<string, string> { { "WAFFLE_REST_HOSTNAME", "0.0.0.0" } };
                await File.WriteAllTextAsync(path, "{\"security\":{\"masterKey\":\"" + _Secret + "\"},\"rest\":{\"port\":0}}", token).ConfigureAwait(false);
                SettingsManager manager = SettingsManager.Load(path, n => environment.GetValueOrDefault(n));
                manager.StartCheck = (next, changed, ct) => StartChecks.CheckAsync(next, changed, 0, ct);
                string before = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
                ServerException e = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => manager.UpdateAsync(new Dictionary<string, string?> { { "security.masterKey", null }, { "security.sessionHours", "7" } }, token), "the address comes from the environment").ConfigureAwait(false);
                CoreAssert.Equal("security.masterKey", e.Fields.Single().Field, "field");
                CoreAssert.True(before == await File.ReadAllTextAsync(path, token).ConfigureAwait(false) && manager.Current.Security.SessionHours == 24 && !manager.Describe().RestartRequired, "nothing is saved, not even the good value");
                environment.Clear();
                await manager.UpdateAsync(new Dictionary<string, string?> { { "security.masterKey", null }, { "security.sessionHours", "7" } }, token).ConfigureAwait(false);
                CoreAssert.True(before != await File.ReadAllTextAsync(path, token).ConfigureAwait(false) && manager.Current.Security.SessionHours == 7, "on this computer only, the key may go");
                await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => manager.UpdateAsync(new Dictionary<string, string?> { { "rest.hostname", "0.0.0.0" } }, token), "an open address without a key").ConfigureAwait(false);
                await manager.UpdateAsync(new Dictionary<string, string?> { { "rest.hostname", "0.0.0.0" }, { "security.masterKey", _Secret } }, token).ConfigureAwait(false);
                SettingsManager again = SettingsManager.Load(path, n => null);
                CoreAssert.True(again.Current.Rest.Hostname == "0.0.0.0" && again.Current.Security.MasterKey == _Secret, "both together are saved");
            }).ConfigureAwait(false);
        }

        private static Task NamesAsync()
        {
            Dictionary<string, string?> cases = new Dictionary<string, string?>
            {
                { "WAFFLE_REST_PROT", "WAFFLE_REST_PORT" }, { "WAFFLE_PORT", null }, { "WAFFLE_RUNS_MAXACTIVE", "WAFFLE_RUNS_MAX_ACTIVE" }, { "WAFFLE_LOGING_LEVEL", "WAFFLE_LOGGING_LEVEL" },
                { "WAFFLE_SETING", "WAFFLE_SETTINGS" }, { "WAFFLE_SOMETHING_COMPLETELY_DIFFERENT_AND_LONG", null }, { "WAFFLE_" + new string('X', 5000), null }
            };
            foreach (KeyValuePair<string, string?> item in cases)
            {
                string warning = EnvironmentNames.Warnings(new string[] { "PATH", item.Key }).Single();
                CoreAssert.Equal(item.Value != null, warning.Contains("Did you mean", StringComparison.Ordinal), item.Key.Substring(0, Math.Min(item.Key.Length, 60)) + ": " + warning);
                if (item.Value != null) CoreAssert.True(warning.Contains(item.Key + ".", StringComparison.Ordinal) && warning.EndsWith("Did you mean " + item.Value + "?", StringComparison.Ordinal), warning);
                CoreAssert.True(warning.Length < 300, "a warning stays short");
            }
            CoreAssert.Equal(0, EnvironmentNames.Warnings(EnvironmentNames.All.Append("HOME").Append("MY_WAFFLE_X")).Count, "known and other names");
            CoreAssert.Equal(OperatingSystem.IsWindows() ? 0 : 1, EnvironmentNames.Warnings(new string[] { "waffle_rest_port" }).Count, "the case matters where the system says so");
            CoreAssert.True(!EnvironmentNames.Warnings(new string[] { "WAFFLE_A\n[Audit] x" }).Single().Contains('\n', StringComparison.Ordinal), "a name cannot start a new line");
            CoreAssert.Equal("WAFFLE_B1 WAFFLE_B2", String.Join(" ", EnvironmentNames.Warnings(new string[] { "WAFFLE_B2", "WAFFLE_B1", "WAFFLE_B2" }).Select(w => Regex.Match(w, "WAFFLE_B.").Value)), "each once, in order");
            return Task.CompletedTask;
        }

        private static async Task KnownAsync(string root, CancellationToken token)
        {
            HashSet<string> known = EnvironmentNames.All.ToHashSet(StringComparer.Ordinal);
            // Names that a test builds or misspells on purpose are in src/Test.* and not read there.
            string[] folders = new string[] { "scripts", "docker", ".github", "src/Waffle", "src/Waffle.Cli", "src/Waffle.Runner", "src/Waffle.Server", "src/Waffle.Server.Core", "src/Test.Shared/Core", "src/Test.Shared/KnownFlaw", "src/Test.Shared/Telemetry", "src/Test.Shared.Cli/Tui", "dashboard/scripts", "dashboard/mock" };
            string[] endings = new string[] { ".cs", ".sh", ".ps1", ".bat", ".yaml", ".yml", ".ts", ".mjs", ".example", ".template", "Dockerfile" };
            List<string> problems = new List<string>();
            int files = 0;
            foreach (string folder in folders)
            {
                foreach (string file in Directory.GetFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                    if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal) || !endings.Any(e => relative.EndsWith(e, StringComparison.Ordinal))) continue;
                    files++;
                    foreach (Match match in Regex.Matches(await File.ReadAllTextAsync(file, token).ConfigureAwait(false), "\\bWAFFLE_[A-Z0-9_]*[A-Z0-9]\\b")) if (!known.Contains(match.Value)) problems.Add(relative + ": " + match.Value);
                }
            }
            CoreAssert.True(files > 100, "files found: " + files);
            CoreAssert.Equal("", String.Join("; ", problems.Distinct()), "names that EnvironmentNames.Others lacks");
        }
    }
}
