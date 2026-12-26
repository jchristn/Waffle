namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// A change of the master key, names that differ only in case, and a database file that goes away.
    /// </summary>
    public static class SecretKeyTests
    {
        private const string _First = "first-master-key-0123456789-abcdef";
        private const string _Second = "second-master-key-0123456789-abcdef";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerStorage", "Stored keys, names and the database file", kind);
            suite.Add("Rotation", "Each secret tells which master key it still needs", RotationAsync);
            suite.Add("Names", "Names that differ only in case are the same name", NamesAsync);
            if (kind == TestDatabaseEnum.Sqlite) suite.Add("Gone", "The server is not ready without its database file, and makes no empty one", GoneAsync);
            return suite.Build();
        }

        private static async Task KeysAsync(ServerHost host, string? current, string? previous, CancellationToken token)
        {
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "security.masterKey", current }, { "security.previousMasterKey", previous } } }, token).ConfigureAwait(false)).Expect(200);
            await host.RestartAsync(token).ConfigureAwait(false);
        }

        private static async Task<string> StatesAsync(ServerHost host, CancellationToken token)
        {
            List<Secret> found = (await host.Admin.GetAsync("/api/v1/secrets?ordering=nameAscending", token).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Secret>>().Objects;
            foreach (Secret secret in found) CoreAssert.Equal(secret.KeyState, (await host.Admin.GetAsync("/api/v1/secrets/" + secret.Id, token).ConfigureAwait(false)).Expect(200).As<Secret>().KeyState, "one secret and the list say the same");
            return String.Join(" ", found.Select(s => s.Name + ":" + s.KeyState));
        }

        private static async Task RotationAsync(ServerHost host, CancellationToken ct)
        {
            async Task<Secret> Store(string name)
            {
                Secret ret = (await host.Admin.PostAsync("/api/v1/secrets", new { name, value = "value of " + name }, ct).ConfigureAwait(false)).Expect(201).As<Secret>();
                CoreAssert.Equal(SecretKeyStateEnum.Current, ret.KeyState, "a new secret uses the key of now");
                return ret;
            }
            Secret a = await Store("a").ConfigureAwait(false);
            CoreAssert.Equal("a:Current", await StatesAsync(host, ct).ConfigureAwait(false), "with the development key");
            await KeysAsync(host, _First, null, ct).ConfigureAwait(false);
            Secret b = await Store("b").ConfigureAwait(false);
            CoreAssert.Equal("a:Development b:Current", await StatesAsync(host, ct).ConfigureAwait(false), "with an own key");
            await KeysAsync(host, _Second, _First, ct).ConfigureAwait(false);
            await Store("c").ConfigureAwait(false);
            CoreAssert.Equal("a:Development b:Previous c:Current", await StatesAsync(host, ct).ConfigureAwait(false), "after a change of the key");
            Secret renamed = (await host.Admin.PutAsync("/api/v1/secrets/" + b.Id, new { description = "same value" }, ct).ConfigureAwait(false)).Expect(200).As<Secret>();
            CoreAssert.Equal(SecretKeyStateEnum.Previous, renamed.KeyState, "a change without a value encrypts nothing again");
            CoreAssert.Equal(SecretKeyStateEnum.Current, (await host.Admin.PutAsync("/api/v1/secrets/" + a.Id, new { value = "new" }, ct).ConfigureAwait(false)).Expect(200).As<Secret>().KeyState, "stored again");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/secrets/" + b.Id, ct).ConfigureAwait(false)).Expect(200).Text.Contains("\"keyState\":\"previous\"", StringComparison.Ordinal), "text of the state");
            await KeysAsync(host, _Second, null, ct).ConfigureAwait(false);
            CoreAssert.Equal("a:Current b:Missing c:Current", await StatesAsync(host, ct).ConfigureAwait(false), "without the former key");
            await KeysAsync(host, _Second, _First, ct).ConfigureAwait(false);
            CoreAssert.Equal("a:Current b:Previous c:Current", await StatesAsync(host, ct).ConfigureAwait(false), "the former key comes back");

            SecretProtector same = new SecretProtector(_First, _First);
            CoreAssert.Equal("Current Missing Missing", String.Join(" ", new string?[] { same.KeyId, null, "nothing" }.Select(k => same.StateOf(k))), "the same key twice, and no key");
            SecretProtector development = new SecretProtector(null, _First);
            CoreAssert.Equal("Current Previous", development.StateOf(development.KeyId) + " " + development.StateOf(same.KeyId), "back to the development key");
        }

        private static async Task NamesAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "for judges", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            Dictionary<string, Func<string, object>> bodies = new Dictionary<string, Func<string, object>>
            {
                { "subjects", name => new { name, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" } },
                { "judges", name => new { name, subjectId = subject } },
                { "secrets", name => new { name, value = "x" } },
                { "profiles", name => new { name, document = new { schemaVersion = "1.0", name = "p" } } },
                { "suites", name => new { name, files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } } },
                { "tenants", name => new { name } }
            };
            foreach (KeyValuePair<string, Func<string, object>> kind in bodies)
            {
                ApiClient client = kind.Key == "tenants" ? host.System : host.Admin;
                string path = "/api/v1/" + kind.Key;
                string first = await SampleWorld.IdAsync(client, kind.Key, kind.Value("Case Test"), ct).ConfigureAwait(false);
                (await client.PostAsync(path, kind.Value("case TEST"), ct).ConfigureAwait(false)).Fails(409, "conflict");
                string second = await SampleWorld.IdAsync(client, kind.Key, kind.Value("Case Test 2"), ct).ConfigureAwait(false);
                (await client.PutAsync(path + "/" + second, new { name = "CASE test" }, ct).ConfigureAwait(false)).Fails(409, "conflict");
                (await client.PutAsync(path + "/" + first, new { name = "CASE TEST" }, ct).ConfigureAwait(false)).Expect(200);
                ApiReply[] race = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => client.PostAsync(path, kind.Value(i % 2 == 0 ? "Race" : "rACE"), ct))).ConfigureAwait(false);
                CoreAssert.Equal(1, race.Count(r => r.Status == 201), kind.Key + ": one of several at the same time: " + String.Join(" ", race.Select(r => r.Status)));
            }
            (await host.OtherAdmin.PostAsync("/api/v1/secrets", new { name = "case test", value = "x" }, ct).ConfigureAwait(false)).Expect(201);
            foreach (IReadOnlyList<string> schema in new IReadOnlyList<string>[] { Waffle.Server.Core.Database.Sqlite.Queries.SchemaV1.Statements, Waffle.Server.Core.Database.Postgresql.Queries.SchemaV1.Statements })
            {
                List<string> names = schema.Where(s => s.Contains("UNIQUE INDEX", StringComparison.Ordinal) && s.Contains("name", StringComparison.Ordinal)).ToList();
                CoreAssert.True(names.Count == 9 && names.All(s => s.Contains("LOWER(name)", StringComparison.Ordinal)), "every unique name, also of baselines, packs and runners: " + String.Join("; ", names));
            }
        }

        private static async Task GoneAsync(ServerHost host, CancellationToken ct)
        {
            string path = host.Server.Services.Settings.Current.Database.Filename;
            string away = path + ".away";
            (await host.Anonymous.GetAsync("/ready", ct).ConfigureAwait(false)).Expect(200);
            if (OperatingSystem.IsWindows())
            {
                // Windows does not let anybody move or delete the file while the server has it open.
                CoreAssert.Throws<IOException>(() => File.Move(path, away), "the open file stays");
                (await host.Anonymous.GetAsync("/ready", ct).ConfigureAwait(false)).Expect(200);
                return;
            }
            File.Move(path, away);
            try
            {
                HealthResponse gone = (await host.Anonymous.GetAsync("/ready", ct).ConfigureAwait(false)).Expect(503).As<HealthResponse>();
                CoreAssert.True(gone.Status == "notReady" && gone.Checks["database"] == "databaseUnavailable" && gone.Checks["server"] == "ok", "the answer tells what is missing");
                // Many requests at once need new connections. None may start an empty database.
                await Task.WhenAll(Enumerable.Range(0, 30).Select(i => host.Admin.GetAsync("/api/v1/subjects", ct))).ConfigureAwait(false);
                CoreAssert.True(!File.Exists(path), "no new file");
                (await host.Anonymous.GetAsync("/health", ct).ConfigureAwait(false)).Expect(200);
            }
            finally
            {
                File.Move(away, path);
            }
            (await host.Anonymous.GetAsync("/ready", ct).ConfigureAwait(false)).Expect(200);
        }
    }
}
