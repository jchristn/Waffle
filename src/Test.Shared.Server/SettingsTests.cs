namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Settings file, environment, limits and the process entry point.
    /// </summary>
    public static class SettingsTests
    {
        private const string _Suite = "ServerSettings";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Server settings", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Catalog", "Every setting reads, writes, checks its limits and has its own variable", ct =>
                {
                    CoreAssert.Equal(SettingsCatalog.All.Count, SettingsCatalog.All.Select(d => d.EnvironmentVariable).Distinct().Count(), "distinct variables");
                    CoreAssert.Equal("WAFFLE_REQUEST_HISTORY_MAX_BODY_BYTES", SettingsCatalog.Find("requestHistory.maxBodyBytes")!.EnvironmentVariable, "variable name");
                    int properties = typeof(ServerSettings).GetProperties().Sum(g => g.PropertyType.GetProperties().Length);
                    CoreAssert.Equal(properties, SettingsCatalog.All.Count, "every property is in the catalog");
                    foreach (SettingDefinition definition in SettingsCatalog.All)
                    {
                        ServerSettings settings = new ServerSettings();
                        string? standard = definition.Get(settings);
                        if (definition.Type == "integer")
                        {
                            foreach (long good in new long[] { definition.Minimum!.Value, definition.Maximum!.Value })
                            {
                                definition.Set(settings, good.ToString(System.Globalization.CultureInfo.InvariantCulture));
                                CoreAssert.Equal(good.ToString(System.Globalization.CultureInfo.InvariantCulture), definition.Get(settings), definition.Name);
                            }
                            foreach (string bad in new string[] { (definition.Minimum.Value - 1).ToString(System.Globalization.CultureInfo.InvariantCulture), (definition.Maximum.Value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "", "x", "1.5", "99999999999999999999" }) Rejects(definition, settings, bad);
                        }
                        else if (definition.Type == "boolean")
                        {
                            definition.Set(settings, standard == "true" ? "false" : "true");
                            CoreAssert.True(definition.Get(settings) != standard, definition.Name + " must change");
                            Rejects(definition, settings, "yes");
                        }
                        else if (definition.AllowedValues.Count > 0)
                        {
                            foreach (string good in definition.AllowedValues) definition.Set(settings, good);
                            Rejects(definition, settings, "x");
                            Rejects(definition, settings, "");
                        }
                        else if (definition.Type == "list")
                        {
                            definition.Set(settings, " a, b,,a ");
                            CoreAssert.Equal("a,b", definition.Get(settings), definition.Name);
                        }
                        else
                        {
                            bool address = definition.Name == "metrics.otlpEndpoint";
                            string value = address ? "http://collector:4317" : new string('k', 40);
                            definition.Set(settings, value);
                            CoreAssert.Equal(value, definition.Get(settings), definition.Name);
                            Rejects(definition, settings, new string('k', 1025));
                            if (!address) continue;
                            foreach (string bad in new string[] { "collector:4317", "ftp://collector", "/path", "http://", "http://c/" + new string('k', 1024) }) Rejects(definition, settings, bad);
                            definition.Set(settings, "");
                            CoreAssert.Equal(null, definition.Get(settings), "empty turns it off");
                        }
                    }
                    return Task.CompletedTask;
                }),
                ServerSuites.Case(_Suite, "Words", "Every setting has a name in words of its own, a description, and the unit that its key names", ct =>
                {
                    CoreAssert.Equal(SettingsCatalog.All.Count, SettingsCatalog.All.Select(d => d.Title).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "distinct names");
                    foreach (SettingDefinition definition in SettingsCatalog.All)
                    {
                        CoreAssert.True(definition.Title.Length < 41 && Char.IsUpper(definition.Title[0]) && !definition.Title.EndsWith('.') && !definition.Title.Contains('`', StringComparison.Ordinal), definition.Name + " name: " + definition.Title);
                        CoreAssert.True(definition.Description.EndsWith('.') && definition.Description.Count(c => c == '`') % 2 == 0, definition.Name + " description: " + definition.Description);
                        string? named = definition.Type == "integer" ? SettingUnits.All.FirstOrDefault(u => definition.Name.EndsWith(Char.ToUpperInvariant(u[0]) + u.Substring(1), StringComparison.Ordinal)) : null;
                        CoreAssert.Equal(named, definition.Unit, definition.Name + " unit");
                        CoreAssert.True(definition.AllowedValues.All(v => !definition.Description.Contains("`" + v + "`", StringComparison.Ordinal)), definition.Name + " repeats its allowed values");
                    }
                    List<SettingInfo> sent = SettingsManager.Load(null, n => null).Describe().Settings;
                    CoreAssert.Equal(String.Join("|", SettingsCatalog.All.Select(d => d.Title + d.Unit + d.Description)), String.Join("|", sent.Select(s => s.Title + s.Unit + s.Description)), "the API sends all of them");
                    CoreAssert.True(sent.Count(s => s.Unit == "bytes") == 4 && sent.Count(s => s.Unit == "days") == 7, "units");
                    return Task.CompletedTask;
                }),
                ServerSuites.Case(_Suite, "Sources", "The environment beats the file, and the file beats the defaults", async ct =>
                {
                    await InFolderAsync(async folder =>
                    {
                        string path = Path.Combine(folder, "waffle.json");
                        await File.WriteAllTextAsync(path, "{ // comment\n \"rest\": { \"port\": 9001, \"corsOrigins\": [\"http://a\", \"http://b\"] }, \"runs\": { \"maxActive\": 7, \"serverExecutor\": false }, }", ct).ConfigureAwait(false);
                        SettingsManager manager = SettingsManager.Load(path, n => n == "WAFFLE_RUNS_MAX_ACTIVE" ? "9" : null);
                        CoreAssert.Equal(9001, manager.Current.Rest.Port, "from the file");
                        CoreAssert.Equal("http://a|http://b", String.Join("|", manager.Current.Rest.CorsOrigins), "list from the file");
                        CoreAssert.Equal(false, manager.Current.Runs.ServerExecutor, "flag from the file");
                        CoreAssert.Equal(9, manager.Current.Runs.MaxActive, "from the environment");
                        CoreAssert.Equal(2, manager.Current.Runs.MaxActivePerTenant, "default");
                        CoreAssert.Equal(8840, SettingsManager.Load(Path.Combine(folder, "missing.json"), n => null).Current.Rest.Port, "a missing file");
                    }).ConfigureAwait(false);
                }),
                ServerSuites.Case(_Suite, "BadFiles", "A file or variable with a mistake stops the start and names every problem", async ct =>
                {
                    await InFolderAsync(async folder =>
                    {
                        string path = Path.Combine(folder, "waffle.json");
                        foreach (KeyValuePair<string, string> bad in new Dictionary<string, string>
                        {
                            { "{", "not valid JSON" }, { "[]", "JSON object" }, { "{\"rest\":5}", "rest" }, { "{\"rest\":{\"prot\":1}}", "rest.prot" }, { "{\"rest\":{\"port\":70000}}", "rest.port" },
                            { "{\"rest\":{\"port\":{}}}", "rest.port" }, { "{\"security\":{\"masterKey\":\"short\"}}", "security.masterKey" }
                        })
                        {
                            await File.WriteAllTextAsync(path, bad.Key, ct).ConfigureAwait(false);
                            ServerException e = CoreAssert.Throws<ServerException>(() => SettingsManager.Load(path, n => null), bad.Key);
                            CoreAssert.True(e.Message.Contains(bad.Value, StringComparison.Ordinal), "message for " + bad.Key + ": " + e.Message);
                            CoreAssert.True(!e.Message.Contains("short", StringComparison.Ordinal), "a message never repeats a secret");
                        }
                        ServerException two = CoreAssert.Throws<ServerException>(() => SettingsManager.Load(null, n => n == "WAFFLE_REST_PORT" ? "x" : n == "WAFFLE_RUNS_MAX_ACTIVE" ? "0" : null), "variables");
                        CoreAssert.Equal("rest.port runs.maxActive", String.Join(" ", two.Fields.Select(f => f.Field)), "every problem is named");
                    }).ConfigureAwait(false);
                }),
                ServerSuites.Case(_Suite, "Update", "Live settings apply at once, others wait for a restart, and a bad value changes nothing", async ct =>
                {
                    await InFolderAsync(async folder =>
                    {
                        string path = Path.Combine(folder, "sub", "waffle.json");
                        SettingsManager manager = SettingsManager.Load(path, n => n == "WAFFLE_CONTENT_WARN_PERCENT" ? "50" : null);
                        SecuritySettings held = manager.Current.Security;
                        List<string> changed = await manager.UpdateAsync(new Dictionary<string, string?> { { "security.sessionHours", "5" }, { "rest.port", "9000" }, { "security.masterKey", new string('z', 32) }, { "runs.maxActive", "4" } }, ct).ConfigureAwait(false);
                        CoreAssert.Equal(5, held.SessionHours, "a service that holds the settings sees the change");
                        CoreAssert.Equal(8840, manager.Current.Rest.Port, "the port waits");
                        SettingsResponse view = manager.Describe();
                        CoreAssert.True(view.RestartRequired, "restart required");
                        SettingInfo port = view.Settings.First(s => s.Name == "rest.port");
                        CoreAssert.True(port.Value == "9000" && port.PendingRestart && port.Applies == "restart" && port.DefaultValue == "8840", "pending port");
                        SettingInfo key = view.Settings.First(s => s.Name == "security.masterKey");
                        CoreAssert.True(key.Secret && key.IsSet && key.Value == null && key.DefaultValue == null, "masked key");
                        if (!OperatingSystem.IsWindows()) CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path), "only the owner may read the file");
                        CoreAssert.Equal(9000, SettingsManager.Load(path, n => null).Current.Rest.Port, "after a restart");
                        CoreAssert.Equal(JsonValueKind.Number, JsonDocument.Parse(await File.ReadAllTextAsync(path, ct).ConfigureAwait(false)).RootElement.GetProperty("rest").GetProperty("port").ValueKind, "numbers stay numbers in the file");

                        string before = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
                        ServerException e = await ServerAssert.CodeAsync(ErrorCodes.ValidationFailed, () => manager.UpdateAsync(new Dictionary<string, string?> { { "security.sessionHours", "6" }, { "runs.maxActive", "0" }, { "x.y", "1" } }, ct), "one bad value").ConfigureAwait(false);
                        CoreAssert.Equal("x.y runs.maxActive", String.Join(" ", e.Fields.Select(f => f.Field)), "bad fields");
                        CoreAssert.True(held.SessionHours == 5 && before == await File.ReadAllTextAsync(path, ct).ConfigureAwait(false), "nothing changed");
                        await ServerAssert.CodeAsync(ErrorCodes.SettingOverridden, () => manager.UpdateAsync(new Dictionary<string, string?> { { "content.warnPercent", "60" } }, ct), "set by the environment").ConfigureAwait(false);
                        await manager.UpdateAsync(new Dictionary<string, string?> { { "security.sessionHours", null }, { "rest.port", null } }, ct).ConfigureAwait(false);
                        CoreAssert.Equal(24, held.SessionHours, "null restores the default");
                        CoreAssert.True(!manager.Describe().Settings.First(s => s.Name == "rest.port").PendingRestart, "the port is back at the running value");
                    }).ConfigureAwait(false);
                }),
                ServerSuites.Case(_Suite, "EntryPoint", "The process entry reports mistakes, stops on request and never listens openly with the development key", async ct =>
                {
                    await InFolderAsync(async folder =>
                    {
                        async Task<string> Run(int code, string[] args, Dictionary<string, string> variables, bool stop)
                        {
                            using StringWriter output = new StringWriter();
                            using StringWriter error = new StringWriter();
                            using System.Threading.CancellationTokenSource source = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(ct);
                            variables["WAFFLE_LOGGING_CONSOLE"] = "false";
                            variables["WAFFLE_REST_PORT"] = "0";
                            variables["WAFFLE_SECURITY_PASSWORD_ITERATIONS"] = "100000";
                            variables["WAFFLE_DATABASE_FILENAME"] = Path.Combine(folder, "w.db");
                            variables["WAFFLE_CONTENT_DIRECTORY"] = Path.Combine(folder, "content");
                            Task<int> run = ServerRunner.RunAsync(args, n => variables.GetValueOrDefault(n), variables.Keys, output, error, source.Token);
                            if (stop)
                            {
                                while (!run.IsCompleted && output.ToString().Length < 1) await Task.Delay(20, ct).ConfigureAwait(false);
                                await source.CancelAsync().ConfigureAwait(false);
                            }
                            CoreAssert.Equal(code, await run.ConfigureAwait(false), "exit code: " + error);
                            return output.ToString() + error;
                        }
                        string settings = Path.Combine(folder, "s.json");
                        string absent = await Run(1, new string[] { "--settings", settings }, new Dictionary<string, string>(), false).ConfigureAwait(false);
                        CoreAssert.True(absent.Contains(settings, StringComparison.Ordinal) && absent.Contains("--settings names, does not exist", StringComparison.Ordinal) && !File.Exists(Path.Combine(folder, "w.db")), "a path that is wrong starts nothing: " + absent);
                        CoreAssert.True((await Run(1, Array.Empty<string>(), new Dictionary<string, string> { { "WAFFLE_SETTINGS", settings } }, false).ConfigureAwait(false)).Contains("WAFFLE_SETTINGS names, does not exist", StringComparison.Ordinal), "the same for the variable");
                        CoreAssert.True((await Run(1, new string[] { "--settings", folder }, new Dictionary<string, string>(), false).ConfigureAwait(false)).Contains("is a folder", StringComparison.Ordinal), "a folder is no settings file");
                        await File.WriteAllTextAsync(settings, "{}", ct).ConfigureAwait(false);
                        CoreAssert.True((await Run(0, Array.Empty<string>(), new Dictionary<string, string> { { "WAFFLE_SETTINGS", settings } }, true).ConfigureAwait(false)).Contains("listening", StringComparison.Ordinal), "the variable names a file that exists");
                        CoreAssert.True((await Run(0, new string[] { "--settings", settings }, new Dictionary<string, string> { { "WAFFLE_SETTINGS", Path.Combine(folder, "other.json") } }, true).ConfigureAwait(false)).Contains("listening", StringComparison.Ordinal), "the option wins over the variable");
                        CoreAssert.True((await Run(0, Array.Empty<string>(), new Dictionary<string, string> { { "WAFFLE_SETTINGS", "" } }, true).ConfigureAwait(false)).Contains("listening", StringComparison.Ordinal), "without a path the file may be missing");
                        string help = await Run(0, new string[] { "--help" }, new Dictionary<string, string>(), false).ConfigureAwait(false);
                        CoreAssert.True(help.Contains("--settings <file>", StringComparison.Ordinal) && help.Contains("--version", StringComparison.Ordinal) && help == await Run(0, new string[] { "-h" }, new Dictionary<string, string>(), false).ConfigureAwait(false), "help");
                        CoreAssert.True((await Run(0, new string[] { "--version" }, new Dictionary<string, string>(), false).ConfigureAwait(false)).StartsWith("Waffle server " + WaffleServer.ReadVersion(), StringComparison.Ordinal), "version");
                        foreach (string[] bad in new string[][] { new string[] { "--settings" }, new string[] { "--settings", " " }, new string[] { "--settings", settings, "more" }, new string[] { "serve" } })
                        {
                            string usage = await Run(1, bad, new Dictionary<string, string>(), false).ConfigureAwait(false);
                            CoreAssert.True(usage.Contains("Usage", StringComparison.Ordinal) && !usage.Contains("listening", StringComparison.Ordinal), String.Join(" ", bad) + ": " + usage);
                        }
                        CoreAssert.True((await Run(0, new string[] { "--settings", settings }, new Dictionary<string, string> { { "WAFFLE_REST_PROT", "9000" } }, true).ConfigureAwait(false)).Contains("WAFFLE_REST_PROT. Did you mean WAFFLE_REST_PORT?", StringComparison.Ordinal), "a misspelled variable is mentioned");
                        string typo = await Run(1, new string[] { "--settings", settings }, new Dictionary<string, string> { { "WAFFLE_SECURITY_MASTERKEY", "hidden" + new string('q', 32) }, { "WAFFLE_REST_HOSTNAME", "0.0.0.0" } }, false).ConfigureAwait(false);
                        CoreAssert.True(typo.Contains("Did you mean WAFFLE_SECURITY_MASTER_KEY?", StringComparison.Ordinal) && typo.Contains("development key", StringComparison.Ordinal) && !typo.Contains("hidden", StringComparison.Ordinal), "also when it is the reason why the server does not start: " + typo);
                        CoreAssert.True((await Run(1, new string[] { "--what" }, new Dictionary<string, string>(), false).ConfigureAwait(false)).Contains("Usage", StringComparison.Ordinal), "usage");
                        CoreAssert.True((await Run(1, new string[] { "--settings", settings }, new Dictionary<string, string> { { "WAFFLE_REST_HOSTNAME", "0.0.0.0" } }, false).ConfigureAwait(false)).Contains("development key", StringComparison.Ordinal), "open address with the development key");
                        CoreAssert.True((await Run(0, new string[] { "--settings", settings }, new Dictionary<string, string>(), true).ConfigureAwait(false)).Contains("listening on http://127.0.0.1:", StringComparison.Ordinal), "normal start and stop");
                        CoreAssert.True((await Run(0, new string[] { "--settings", settings }, new Dictionary<string, string> { { "WAFFLE_REST_HOSTNAME", "0.0.0.0" }, { "WAFFLE_SECURITY_MASTER_KEY", new string('q', 32) } }, true).ConfigureAwait(false)).Contains("listening", StringComparison.Ordinal), "an own key allows an open address, whatever the password is");
                    }).ConfigureAwait(false);
                })
            });
        }

        private static void Rejects(SettingDefinition definition, ServerSettings settings, string value)
        {
            string? before = definition.Get(settings);
            FieldException e = CoreAssert.Throws<FieldException>(() => definition.Set(settings, value), definition.Name + " = " + value);
            CoreAssert.Equal(definition.Name, e.Field, "field");
            CoreAssert.Equal(before, definition.Get(settings), definition.Name + " keeps its value");
        }

        private static async Task InFolderAsync(Func<string, Task> run)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-settings-" + Guid.NewGuid().ToString("N"));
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
    }
}
