namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Http;
    using Waffle.Server.Mcp;
    using Waffle.Server.Mcp.Tools;

    /// <summary>
    /// Everything that the REST interface can manage can be managed with MCP tools alone.
    /// </summary>
    public static class McpManageTests
    {
        private const string _Key = "hidden-words-of-a-key";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            SharedSampleWorld world = new SharedSampleWorld();
            ApiSuite suite = new ApiSuite("ServerMcpManage", "MCP management tools", kind)
            {
                Options = () =>
                {
                    ScriptedExecutor executor = new ScriptedExecutor();
                    executor.Release.TrySetResult();
                    return new ServerOptions { Executors = new List<Func<ServerServices, Waffle.Server.Core.Runs.IRunExecutor>> { services => executor } };
                }
            };
            suite.Settings["WAFFLE_REQUEST_HISTORY_ENABLED"] = "true";
            suite.Add("World", "One of everything can be created", async (host, ct) => await world.GetAsync(host, ct).ConfigureAwait(false));
            suite.Add("Routes", "Every REST route has a tool with the same role, or a reason why not", (host, ct) => RoutesAsync());
            suite.Add("Subjects", "Secrets, subjects and judges can be made, changed and deleted", SubjectsAsync);
            suite.Add("Runners", "A runner can be enrolled, revoked and deleted", async (host, ct) => await RunnersAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Catalog", "Suites, packs and profiles can be made from files, checked, changed and deleted", CatalogAsync);
            suite.Add("Restore", "All changes to shipped tests can be taken back at once", async (host, ct) =>
            {
                await world.GetAsync(host, ct).ConfigureAwait(false);
                await RestoreAsync(host, ct).ConfigureAwait(false);
            });
            suite.Add("Runs", "A run can be renamed, repeated, pinned and deleted", RunsAsync);
            suite.Add("Tables", "Every table of a run gives the same records as REST, and refuses filters of another", async (host, ct) => await TablesAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Transfer", "A report comes out in parts and goes in again", async (host, ct) => await TransferAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Analysis", "Baselines and comparisons can be made, changed and deleted", async (host, ct) => await AnalysisAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Access", "Tenants, users and access keys can be made, changed and deleted", AccessAsync);
            suite.Add("Kinds", "Kinds of records keep the roles of their routes", async (host, ct) => await KindsAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Settings", "Settings can be read, changed and returned to their default", SettingsAsync);
            suite.Add("History", "Recorded requests can be read and deleted, and hold no secret that went through a tool", HistoryAsync);
            suite.Add("Restart", "The server restarts only after a confirmation", RestartAsync);
            return suite.Build();
        }

        private static Task RoutesAsync()
        {
            List<ApiRoute> routes = RouteTable.All.Where(r => !r.Path.EndsWith("/enumerate", StringComparison.Ordinal)).ToList();
            CoreAssert.Equal("", String.Join(", ", routes.Select(r => r.Method + " " + r.Path).Except(McpRoutes.Tools.Keys)), "routes without a tool or a reason");
            CoreAssert.Equal("", String.Join(", ", McpRoutes.Tools.Keys.Except(routes.Select(r => r.Method + " " + r.Path))), "routes that are gone");
            HashSet<string> used = new HashSet<string>();
            foreach (ApiRoute route in routes)
            {
                string label = route.Method + " " + route.Path;
                string text = McpRoutes.Tools[label];
                if (text.StartsWith("- ", StringComparison.Ordinal)) continue;
                string[] parts = text.Split(' ');
                McpTool tool = McpToolTable.Find(parts[0]) ?? throw new InvalidOperationException(label + ": there is no tool " + parts[0]);
                used.Add(tool.Name);
                RoleEnum role = tool.Role;
                if (tool.Name == "waffle_get_record") role = RecordTools.Kinds.First(k => k.Name == parts[1]).ReadRole;
                if (tool.Name == "waffle_delete_record") role = RecordTools.Kinds.First(k => k.Name == parts[1] && k.Delete != null).DeleteRole;
                if (tool.Name == "waffle_enumerate_run_records") CoreAssert.True(RunAdminTools.Tables.ContainsKey(parts[1]), label + " table");
                CoreAssert.Equal(route.Role, (RoleEnum?)role, label + " and " + text + " need the same role");
                CoreAssert.True(route.Method == "GET" || tool.Changes || route.Role == RoleEnum.Viewer || tool.Name == "waffle_plan_run" || tool.Name == "waffle_list_models", text + " changes something");
            }
            // These answer questions that no single route does.
            CoreAssert.Equal("waffle_explain_score, waffle_get_run_summary", String.Join(", ", McpToolTable.All.Select(t => t.Name).Except(used).OrderBy(n => n, StringComparer.Ordinal)), "tools without a route");
            return Task.CompletedTask;
        }

        private static async Task SubjectsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            McpToolReply secret = await GoodAsync(admin, "waffle_create_secret", new { name = "mcp key", value = _Key }, ct).ConfigureAwait(false);
            string secretId = Id(secret);
            CoreAssert.True(!secret.Text.Contains("hidden", StringComparison.Ordinal), "a stored secret does not come back");
            await GoodAsync(admin, "waffle_update_secret", new { secretId, value = _Key + "-2" }, ct).ConfigureAwait(false);
            JsonElement read = (await GoodAsync(admin, "waffle_get_record", new { kind = "secret", id = secretId }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(read.GetProperty("last4").GetString() == "ey-2" && !read.GetRawText().Contains("hidden", StringComparison.Ordinal), "only the last characters: " + read.GetRawText());
            string subjectId = Id(await GoodAsync(admin, "waffle_create_subject", new { name = "mcp subject", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", secretId, inputPricePerMillionTokens = 1.5, labels = new { team = "a" } }, ct).ConfigureAwait(false));
            JsonElement changed = (await GoodAsync(admin, "waffle_update_subject", new { subjectId, description = "", timeoutSeconds = 30 }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(changed.GetProperty("name").GetString() == "mcp subject" && changed.GetProperty("timeoutSeconds").GetInt32() == 30 && changed.GetProperty("inputPricePerMillionTokens").GetDecimal() == 1.5m && changed.GetProperty("labels").GetProperty("team").GetString() == "a", "other fields stay: " + changed.GetRawText());
            (await admin.CallAsync("waffle_create_subject", new { name = "mcp subject", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.Conflict);
            (await admin.CallAsync("waffle_create_subject", new { name = "with a key", provider = "openai", model = "m", headers = new Dictionary<string, string> { { "Authorization", "Bearer x" } } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "headers");
            (await admin.CallAsync("waffle_list_models", new { subjectId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.EndpointFailed);
            (await admin.CallAsync("waffle_list_models", new { subjectId, provider = "openai" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "provider");
            (await admin.CallAsync("waffle_list_models", new { }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "provider", "required");
            string judgeId = Id(await GoodAsync(admin, "waffle_create_judge", new { name = "mcp judge", subjectId, kappa = 0.7 }, ct).ConfigureAwait(false));
            CoreAssert.Equal(200, (await GoodAsync(admin, "waffle_update_judge", new { judgeId, maxTokens = 200 }, ct).ConfigureAwait(false)).Json.GetProperty("maxTokens").GetInt32(), "changed judge");
            (await admin.CallAsync("waffle_delete_record", new { kind = "secret", id = secretId, confirm = secretId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InUse);
            await DeleteAsync(admin, "judge", judgeId, "mcp judge", ct).ConfigureAwait(false);
            await DeleteAsync(admin, "subject", subjectId, "mcp subject", ct).ConfigureAwait(false);
            await DeleteAsync(admin, "secret", secretId, "mcp key", ct).ConfigureAwait(false);
        }

        private static async Task RunnersAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            JsonElement made = (await GoodAsync(admin, "waffle_enroll_runner", new { name = "mcp runner", labels = new string[] { "gpu" }, expiresMinutes = 5 }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(made.GetProperty("token").GetString()!.StartsWith("wfe_", StringComparison.Ordinal), "the token is given once");
            McpToolReply list = await GoodAsync(admin, "waffle_enumerate_runner_enrollments", new { }, ct).ConfigureAwait(false);
            CoreAssert.True(list.Text.Contains("mcp runner", StringComparison.Ordinal) && !list.Text.Contains("wfe_", StringComparison.Ordinal), "no token in the list");
            string runnerId = world.Ids["runners"];
            (await admin.CallAsync("waffle_delete_record", new { kind = "runner", id = runnerId, confirm = runnerId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InvalidState);
            McpToolReply refused = (await admin.CallAsync("waffle_revoke_runner", new { runnerId, confirm = "yes" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "confirm");
            CoreAssert.True(refused.Text.Contains("revoke the runner runner 3", StringComparison.Ordinal), "the error names the runner: " + refused.Text);
            CoreAssert.Equal("revoked", (await GoodAsync(admin, "waffle_revoke_runner", new { runnerId, confirm = runnerId }, ct).ConfigureAwait(false)).Json.GetProperty("state").GetString(), "state");
            await DeleteAsync(admin, "runner", runnerId, "runner 3", ct).ConfigureAwait(false);
        }

        private static async Task CatalogAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            Dictionary<string, string> files = new Dictionary<string, string> { { "a.json", SampleWorld.SuiteDocument } };
            CoreAssert.True((await GoodAsync(admin, "waffle_validate_suite", new { files }, ct).ConfigureAwait(false)).Json.GetProperty("valid").GetBoolean(), "good files");
            CoreAssert.True(!(await GoodAsync(admin, "waffle_validate_suite", new { files = new Dictionary<string, string> { { "a.json", "{}" } } }, ct).ConfigureAwait(false)).Json.GetProperty("valid").GetBoolean(), "wrong files");
            (await admin.CallAsync("waffle_validate_suite", new { }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "suiteId", "required");
            (await admin.CallAsync("waffle_validate_pack", new { packId = "x", files }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "packId", "invalid");
            string suiteId = Id(await GoodAsync(admin, "waffle_create_suite", new { name = "mcp suite", files }, ct).ConfigureAwait(false));
            JsonElement listed = (await GoodAsync(admin, "waffle_enumerate_suite_files", new { suiteId }, ct).ConfigureAwait(false)).Json.GetProperty("objects")[0];
            CoreAssert.Equal(SampleWorld.SuiteDocument, (await GoodAsync(admin, "waffle_get_suite_file", new { suiteId, fileId = listed.GetProperty("id").GetString() }, ct).ConfigureAwait(false)).Json.GetProperty("content").GetString(), "the file as it was sent");
            CoreAssert.Equal(1, (await GoodAsync(admin, "waffle_update_suite", new { suiteId, name = "mcp suite 2" }, ct).ConfigureAwait(false)).Json.GetProperty("fileCount").GetInt32(), "files stay without files");
            CoreAssert.Equal(2, (await GoodAsync(admin, "waffle_update_suite", new { suiteId, files = new Dictionary<string, string> { { "b.json", SampleWorld.SuiteDocument }, { "notes.txt", "x" } } }, ct).ConfigureAwait(false)).Json.GetProperty("fileCount").GetInt32(), "files replace all files");
            (await admin.CallAsync("waffle_create_suite", new { name = "escape", files = new Dictionary<string, string> { { "../a.json", "{}" } } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.UploadInvalid);
            string shipped = (await GoodAsync(admin, "waffle_enumerate_suites", new { builtIn = true }, ct).ConfigureAwait(false)).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            (await admin.CallAsync("waffle_delete_record", new { kind = "suite", id = shipped, confirm = shipped }, ct).ConfigureAwait(false)).Fails(ErrorCodes.BuiltIn);
            await DeleteAsync(admin, "suite", suiteId, "mcp suite 2", ct).ConfigureAwait(false);

            Dictionary<string, string> pack = new Dictionary<string, string> { { "waffle-pack.json", SampleWorld.PackDocument }, { "t1/task.md", "do" } };
            CoreAssert.True((await GoodAsync(admin, "waffle_validate_pack", new { files = pack }, ct).ConfigureAwait(false)).Json.GetProperty("valid").GetBoolean(), "good pack");
            JsonElement made = (await GoodAsync(admin, "waffle_create_pack", new { name = "mcp pack", files = pack }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(made.GetProperty("taskCount").GetInt32() == 2 && made.GetProperty("fileCount").GetInt32() == 2, "a finished pack: " + made.GetRawText());
            await DeleteAsync(admin, "pack", made.GetProperty("id").GetString()!, "mcp pack", ct).ConfigureAwait(false);

            CoreAssert.True(!(await GoodAsync(admin, "waffle_validate_profile", new { document = new { schemaVersion = "1.0", nonsense = 1 } }, ct).ConfigureAwait(false)).Json.GetProperty("valid").GetBoolean(), "wrong profile");
            string profileId = Id(await GoodAsync(admin, "waffle_create_profile", new { name = "mcp profile", document = new { schemaVersion = "1.0", name = "a", defaults = new { trials = 2 } } }, ct).ConfigureAwait(false));
            JsonElement profile = (await GoodAsync(admin, "waffle_update_profile", new { profileId, document = new { schemaVersion = "1.0", name = "a", defaults = new { trials = 4 } } }, ct).ConfigureAwait(false)).Json;
            CoreAssert.Equal(4, profile.GetProperty("document").GetProperty("defaults").GetProperty("trials").GetInt32(), "changed document");
            await DeleteAsync(admin, "profile", profileId, "mcp profile", ct).ConfigureAwait(false);
        }

        private static async Task RestoreAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            JsonElement before = (await GoodAsync(admin, "waffle_get_test_changes_summary", new { }, ct).ConfigureAwait(false)).Json;
            CoreAssert.Equal(2, before.GetProperty("changedTests").GetInt32(), "changes of the sample world");
            string changesHash = before.GetProperty("changesHash").GetString()!;
            McpToolReply refused = (await admin.CallAsync("waffle_restore_all_tests", new { changesHash, confirm = changesHash }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "confirm");
            CoreAssert.True(refused.Text.Contains("2 tests", StringComparison.Ordinal), refused.Text);
            (await admin.CallAsync("waffle_restore_all_tests", new { changesHash = "old", confirm = "restore" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.Conflict);
            await GoodAsync(admin, "waffle_restore_all_tests", new { changesHash, confirm = "restore" }, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, (await GoodAsync(admin, "waffle_get_test_changes_summary", new { }, ct).ConfigureAwait(false)).Json.GetProperty("changedTests").GetInt32(), "nothing is changed any more");
        }

        private static async Task RunsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string subjectId = Id(await GoodAsync(admin, "waffle_create_subject", new { name = "mcp runs", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false));
            string first = (await GoodAsync(admin, "waffle_start_run", new { subjectId, selection = new string[] { "ambiguity" }, settings = new { trials = 1, variants = 1 }, maxTokens = 90000 }, ct).ConfigureAwait(false)).Json.GetProperty("runId").GetString()!;
            await SampleWorld.WaitRunsAsync(host.Admin, ct).ConfigureAwait(false);
            JsonElement copy = (await GoodAsync(admin, "waffle_clone_run", new { runId = first, name = "mcp copy", idempotencyKey = "mcp-clone" }, ct).ConfigureAwait(false)).Json;
            string second = copy.GetProperty("runId").GetString()!;
            CoreAssert.True(second != first && !copy.GetProperty("repeated").GetBoolean(), "a new run");
            JsonElement same = (await GoodAsync(admin, "waffle_clone_run", new { runId = first, name = "mcp copy", idempotencyKey = "mcp-clone" }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(same.GetProperty("repeated").GetBoolean() && same.GetProperty("runId").GetString() == second, "the same key gives the same run");
            await SampleWorld.WaitRunsAsync(host.Admin, ct).ConfigureAwait(false);
            CoreAssert.Equal(90000L, (await GoodAsync(admin, "waffle_get_run", new { runId = second }, ct).ConfigureAwait(false)).Json.GetProperty("maxTokens").GetInt64(), "the copy keeps the limit");
            JsonElement named = (await GoodAsync(admin, "waffle_update_run", new { runId = second, name = "mcp renamed", hardware = "NVIDIA GB10", labels = new { team = "b" } }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(named.GetProperty("name").GetString() == "mcp renamed" && named.GetProperty("hardware").GetString() == "NVIDIA GB10" && named.GetProperty("labels").GetProperty("team").GetString() == "b", named.GetRawText());
            CoreAssert.True((await GoodAsync(admin, "waffle_pin_run", new { runId = second }, ct).ConfigureAwait(false)).Json.GetProperty("pinned").GetBoolean(), "pinned");
            (await admin.CallAsync("waffle_delete_record", new { kind = "run", id = second, confirm = second }, ct).ConfigureAwait(false)).Fails(ErrorCodes.Pinned);
            await GoodAsync(admin, "waffle_pin_run", new { runId = second, pinned = false }, ct).ConfigureAwait(false);
            await DeleteAsync(admin, "run", second, "mcp renamed", ct).ConfigureAwait(false);
            await GoodAsync(admin, "waffle_get_run", new { runId = first }, ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_replay_run", new { runId = first, judgeId = "jdg_gone" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "judgeId");
        }

        private static async Task TablesAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string runId = world.Ids["runs"];
            foreach (string table in RunAdminTools.Tables.Keys)
            {
                string path = McpRoutes.Tools.First(t => t.Value == "waffle_enumerate_run_records " + table && t.Key.Contains("/runs/", StringComparison.Ordinal)).Key.Substring(4).Replace("{id}", runId, StringComparison.Ordinal);
                JsonElement rest = (await host.Admin.GetAsync(path + "?maxResults=100", ct).ConfigureAwait(false)).Expect(200).Json;
                JsonElement tool = (await GoodAsync(admin, "waffle_enumerate_run_records", new { runId, table, maxResults = 100 }, ct).ConfigureAwait(false)).Json;
                CoreAssert.Equal(Ids(rest), Ids(tool), table);
                CoreAssert.Equal(rest.GetProperty("totalRecords").GetInt64(), tool.GetProperty("totalRecords").GetInt64(), table + " total");
            }
            (await admin.CallAsync("waffle_enumerate_run_records", new { runId, table = "phases", trialId = "x", status = "passed" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "status", "invalid");
            JsonElement checks = (await GoodAsync(admin, "waffle_enumerate_run_records", new { runId, table = "checks", trialId = world.Ids["trials"] }, ct).ConfigureAwait(false)).Json;
            CoreAssert.True(checks.GetProperty("objects").EnumerateArray().All(c => c.GetProperty("trialId").GetString() == world.Ids["trials"]), "the filter is used");
            foreach (string what in new string[] { "scores", "latency", "usage" })
            {
                JsonElement rest = (await host.Admin.GetAsync("/api/v1/analytics/" + what + "?maxResults=100", ct).ConfigureAwait(false)).Expect(200).Json;
                CoreAssert.Equal(rest.GetProperty("totalRecords").GetInt64(), (await GoodAsync(admin, "waffle_get_analytics", new { what }, ct).ConfigureAwait(false)).Json.GetProperty("totalRecords").GetInt64(), what);
            }
            CoreAssert.True((await GoodAsync(admin, "waffle_get_analytics", new { what = "usage", groupBy = "day" }, ct).ConfigureAwait(false)).Json.GetProperty("objects")[0].GetProperty("key").GetString()!.StartsWith("20", StringComparison.Ordinal), "usage by day");
            (await admin.CallAsync("waffle_get_analytics", new { what = "scores", groupBy = "day" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "groupBy");
        }

        private static async Task TransferAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient other = await McpTestClient.ConnectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            byte[] rest = (await host.Admin.GetAsync("/api/v1/runs/" + world.Ids["runs"] + "/report", ct).ConfigureAwait(false)).Expect(200).Bytes;
            string report = await PartsAsync(admin, "waffle_get_run_report", "runId", world.Ids["runs"], ct).ConfigureAwait(false);
            CoreAssert.Equal(Encoding.UTF8.GetString(rest), report, "the report in parts");
            CoreAssert.Equal(0, (await GoodAsync(admin, "waffle_get_run_report", new { runId = world.Ids["runs"], offset = Int32.MaxValue }, ct).ConfigureAwait(false)).Json.GetProperty("length").GetInt32(), "beyond the end");
            JsonElement job = (await GoodAsync(other, "waffle_import_report", new { report = JsonNode.Parse(report), name = "through mcp" }, ct).ConfigureAwait(false)).Json;
            string jobId = job.GetProperty("id").GetString()!;
            await SampleWorld.WaitJobAsync(host.OtherAdmin, jobId, ct).ConfigureAwait(false);
            string runId = (await GoodAsync(other, "waffle_get_record", new { kind = "job", id = jobId }, ct).ConfigureAwait(false)).Json.GetProperty("runId").GetString()!;
            CoreAssert.Equal("through mcp", (await GoodAsync(other, "waffle_get_run", new { runId }, ct).ConfigureAwait(false)).Json.GetProperty("name").GetString(), "the run in the other tenant");
            string exportId = Id(await GoodAsync(other, "waffle_export_runs", new { runIds = new string[] { runId }, format = "markdown" }, ct).ConfigureAwait(false));
            await SampleWorld.WaitJobAsync(host.OtherAdmin, exportId, ct).ConfigureAwait(false);
            byte[] file = (await host.OtherAdmin.GetAsync("/api/v1/exports/" + exportId + "/content", ct).ConfigureAwait(false)).Expect(200).Bytes;
            CoreAssert.Equal(Encoding.UTF8.GetString(file), await PartsAsync(other, "waffle_get_export", "jobId", exportId, ct).ConfigureAwait(false), "the exported file in parts");
            (await other.CallAsync("waffle_get_export", new { jobId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            await DeleteAsync(other, "run", runId, "through mcp", ct).ConfigureAwait(false);
        }

        private static async Task AnalysisAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string runId = world.Ids["runs"];
            string baselineId = Id(await GoodAsync(admin, "waffle_create_baseline", new { name = "mcp baseline", runId }, ct).ConfigureAwait(false));
            await GoodAsync(admin, "waffle_update_baseline", new { baselineId, name = "mcp baseline 2" }, ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_delete_record", new { kind = "run", id = runId, confirm = runId }, ct).ConfigureAwait(false)).Fails(ErrorCodes.InUse);
            string candidateRunId = (await GoodAsync(admin, "waffle_get_comparison", new { comparisonId = world.Ids["comparisons"] }, ct).ConfigureAwait(false)).Json.GetProperty("candidateRunId").GetString()!;
            string comparisonId = Id(await GoodAsync(admin, "waffle_compare_runs", new { baselineId, candidateRunId }, ct).ConfigureAwait(false));
            await GoodAsync(admin, "waffle_update_comparison", new { comparisonId, name = "mcp comparison" }, ct).ConfigureAwait(false);
            CoreAssert.True((await GoodAsync(admin, "waffle_enumerate_comparisons", new { search = "mcp comparison" }, ct).ConfigureAwait(false)).Json.GetProperty("totalRecords").GetInt64() == 1, "renamed");
            await DeleteAsync(admin, "comparison", comparisonId, "mcp comparison", ct).ConfigureAwait(false);
            await DeleteAsync(admin, "baseline", baselineId, "mcp baseline 2", ct).ConfigureAwait(false);
        }

        private static async Task AccessAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string tenantId = Id(await GoodAsync(system, "waffle_create_tenant", new { name = "mcp tenant" }, ct).ConfigureAwait(false));
            CoreAssert.True((await GoodAsync(system, "waffle_update_tenant", new { tenantId, allowViewerContent = true }, ct).ConfigureAwait(false)).Json.GetProperty("allowViewerContent").GetBoolean(), "changed tenant");
            McpToolReply user = await GoodAsync(system, "waffle_create_user", new { email = "mcp@example", password = _Key, role = "tenantAdministrator", tenantId }, ct).ConfigureAwait(false);
            CoreAssert.True(user.Json.GetProperty("tenantId").GetString() == tenantId && !user.Text.Contains("hidden", StringComparison.Ordinal), "a user of the named tenant");
            (await system.CallAsync("waffle_create_user", new { email = "b@example", password = _Key }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "tenantId");
            (await system.CallAsync("waffle_create_user", new { email = "b@example", password = _Key, tenantId = "ten_gone" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.TenantNotFound);
            (await admin.CallAsync("waffle_create_user", new { email = "b@example", password = _Key, role = "systemAdministrator" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.RoleTooHigh);
            McpToolReply elsewhere = await admin.CallAsync("waffle_create_secret", new { name = "b", value = _Key, tenantId }, ct).ConfigureAwait(false);
            CoreAssert.True(elsewhere.IsError || elsewhere.Json.GetProperty("tenantId").GetString() == host.Admin.TenantId, "an administrator cannot write into another tenant: " + elsewhere.Text);
            string userId = Id(user);
            await GoodAsync(system, "waffle_update_user", new { userId, password = _Key + "-2", firstName = "M" }, ct).ConfigureAwait(false);
            (await new ApiClient(host.Admin.BaseUrl).PostAsync("/api/v1/auth/login", new { email = "mcp@example", password = _Key + "-2" }, ct).ConfigureAwait(false)).Expect(200);

            JsonElement made = (await GoodAsync(admin, "waffle_create_credential", new { name = "mcp access", role = "viewer" }, ct).ConfigureAwait(false)).Json;
            string secretKey = made.GetProperty("secretKey").GetString()!;
            string credentialId = made.GetProperty("credential").GetProperty("id").GetString()!;
            CoreAssert.True(secretKey.Length > 20, "the secret key is given once");
            foreach (McpToolReply reply in new McpToolReply[] { await GoodAsync(admin, "waffle_enumerate_credentials", new { }, ct).ConfigureAwait(false), await GoodAsync(admin, "waffle_get_record", new { kind = "credential", id = credentialId }, ct).ConfigureAwait(false) }) CoreAssert.True(!reply.Text.Contains(secretKey, StringComparison.Ordinal), "and never again");
            CoreAssert.True(!(await GoodAsync(admin, "waffle_update_credential", new { credentialId, active = false }, ct).ConfigureAwait(false)).Json.GetProperty("active").GetBoolean(), "turned off");
            await DeleteAsync(admin, "credential", credentialId, "mcp access", ct).ConfigureAwait(false);
            await DeleteAsync(system, "user", userId, "mcp@example", ct).ConfigureAwait(false);
            await DeleteAsync(system, "tenant", tenantId, "mcp tenant", ct).ConfigureAwait(false);
        }

        private static async Task KindsAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient other = await McpTestClient.ConnectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            Dictionary<string, string> ids = new Dictionary<string, string>
            {
                { "judge", "judges" }, { "suite", "suites" }, { "baseline", "baselines" }, { "job", "jobs" }, { "secret", "secrets" }, { "user", "users" }, { "credential", "credentials" }, { "auditEvent", "audit-events" }, { "apiRequest", "request-history" }
            };
            foreach (KeyValuePair<string, string> kind in ids)
            {
                object arguments = new { kind = kind.Key, id = world.Ids[kind.Value] };
                McpRecordKind known = RecordTools.Kinds.First(k => k.Name == kind.Key);
                McpToolReply read = await GoodAsync(admin, "waffle_get_record", arguments, ct).ConfigureAwait(false);
                CoreAssert.Equal(world.Ids[kind.Value], read.Json.GetProperty("id").GetString(), kind.Key);
                CoreAssert.True(read.Json.TryGetProperty(known.Title, out _), kind.Key + " has a name for people");
                foreach (string word in new string[] { "sk-world", "cipher", "tokenHash", "passwordHash", "valueEncrypted" }) CoreAssert.True(!read.Text.Contains(word, StringComparison.OrdinalIgnoreCase), kind.Key + " shows " + word);
                McpToolReply low = await viewer.CallAsync("waffle_get_record", arguments, ct).ConfigureAwait(false);
                if (known.ReadRole == RoleEnum.Viewer) low.Good();
                else CoreAssert.Equal("tenantAdministrator", low.Fails(ErrorCodes.AccessDenied).Json.GetProperty("parameters").GetProperty("requiredRole").GetString(), kind.Key + " for a viewer");
                (await other.CallAsync("waffle_get_record", arguments, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            }
            (await admin.CallAsync("waffle_get_record", new { kind = "tenant", id = world.Ids["tenants"] }, ct).ConfigureAwait(false)).Fails(ErrorCodes.AccessDenied);
            JsonElement denied = (await host.Admin.GetAsync("/api/v1/audit-events?eventType=accessDenied&maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0];
            CoreAssert.Equal("needs systemAdministrator", denied.GetProperty("reason").GetString(), "the audit log names the role of the kind");
            foreach (McpRecordKind kind in RecordTools.Kinds.Where(k => k.Delete != null))
            {
                string id = kind.Name + "_gone";
                using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
                (await system.CallAsync("waffle_delete_record", new { kind = kind.Name, id, confirm = id }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            }
        }

        private static async Task SettingsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            JsonElement before = (await GoodAsync(system, "waffle_enumerate_settings", new { search = "runs.maxModelRequestsPerHost" }, ct).ConfigureAwait(false)).Json.GetProperty("objects")[0];
            JsonElement after = (await GoodAsync(system, "waffle_update_settings", new { values = new Dictionary<string, string?> { { "runs.maxModelRequestsPerHost", "33" } } }, ct).ConfigureAwait(false)).Json.GetProperty("settings");
            CoreAssert.True(after.GetArrayLength() == 1 && after[0].GetProperty("value").GetString() == "33" && host.Server.Services.Settings.Current.Runs.MaxModelRequestsPerHost == 33, "changed: " + after.GetRawText());
            JsonElement back = (await GoodAsync(system, "waffle_update_settings", new { values = new Dictionary<string, string?> { { "runs.maxModelRequestsPerHost", null } } }, ct).ConfigureAwait(false)).Json.GetProperty("settings")[0];
            CoreAssert.Equal(before.GetProperty("defaultValue").GetString(), back.GetProperty("value").GetString(), "null gives the default");
            (await system.CallAsync("waffle_update_settings", new { values = new { nonsense = "1" } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "nonsense", "unknown");
            (await system.CallAsync("waffle_update_settings", new { values = new { } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "values", "required");
            (await system.CallAsync("waffle_update_settings", new { values = new Dictionary<string, object> { { "runs.maxActive", new int[] { 1 } } } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed);
            JsonElement events = (await GoodAsync(system, "waffle_enumerate_audit_events", new { eventType = "settingsChanged" }, ct).ConfigureAwait(false)).Json.GetProperty("objects");
            CoreAssert.True(events.GetArrayLength() >= 2 && events[0].GetProperty("path").GetString() == "/mcp#waffle_update_settings", "the audit log has the change: " + events.GetRawText());
            JsonElement secrets = (await GoodAsync(system, "waffle_enumerate_settings", new { maxResults = 100 }, ct).ConfigureAwait(false)).Json.GetProperty("objects");
            foreach (JsonElement setting in secrets.EnumerateArray().Where(s => s.GetProperty("secret").GetBoolean())) CoreAssert.True(!setting.TryGetProperty("value", out _), setting.GetProperty("name").GetString() + " shows no value");
        }

        private static async Task HistoryAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            string secretId = Id(await GoodAsync(admin, "waffle_create_secret", new { name = "mcp recorded", value = _Key }, ct).ConfigureAwait(false));
            await GoodAsync(admin, "waffle_update_secret", new { secretId, value = _Key }, ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/secrets/" + secretId, new { value = _Key }, ct).ConfigureAwait(false)).Expect(200);
            string userId = Id(await GoodAsync(admin, "waffle_create_user", new { email = "recorded@example", password = _Key }, ct).ConfigureAwait(false));
            string key = (await GoodAsync(admin, "waffle_create_credential", new { name = "mcp recorded" }, ct).ConfigureAwait(false)).Json.GetProperty("secretKey").GetString()!;
            string token = (await GoodAsync(admin, "waffle_enroll_runner", new { name = "mcp recorded" }, ct).ConfigureAwait(false)).Json.GetProperty("token").GetString()!;
            await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
            JsonElement list = (await GoodAsync(admin, "waffle_enumerate_api_requests", new { maxResults = 30 }, ct).ConfigureAwait(false)).Json.GetProperty("objects");
            int named = 0;
            foreach (string id in list.EnumerateArray().Select(r => r.GetProperty("id").GetString()!))
            {
                string text = (await GoodAsync(admin, "waffle_get_record", new { kind = "apiRequest", id }, ct).ConfigureAwait(false)).Text;
                foreach (string word in new string[] { _Key, key, token }) CoreAssert.True(!text.Contains(word, StringComparison.Ordinal), "a recorded request holds a secret: " + text);
                if (text.Contains("mcp recorded", StringComparison.Ordinal)) named++;
            }
            CoreAssert.True(named >= 4, "the calls with secrets were among those read: " + named);
            CoreAssert.True((await GoodAsync(admin, "waffle_get_api_request_summary", new { bucketMinutes = 60 }, ct).ConfigureAwait(false)).Json.GetProperty("totalCount").GetInt64() > 10, "summary");
            string one = list[0].GetProperty("id").GetString()!;
            await DeleteAsync(admin, "apiRequest", one, list[0].GetProperty("path").GetString()!, ct).ConfigureAwait(false);
            (await admin.CallAsync("waffle_delete_api_requests", new { confirm = "delete" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed);
            long count = (await GoodAsync(admin, "waffle_enumerate_api_requests", new { method = "PUT" }, ct).ConfigureAwait(false)).Json.GetProperty("totalRecords").GetInt64();
            McpToolReply refused = (await admin.CallAsync("waffle_delete_api_requests", new { method = "PUT", confirm = "yes" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "confirm");
            CoreAssert.True(count > 0 && refused.Text.Contains("delete " + count + " recorded", StringComparison.Ordinal), "the error says how many: " + refused.Text);
            CoreAssert.Equal(count, (await GoodAsync(admin, "waffle_delete_api_requests", new { method = "PUT", confirm = "delete" }, ct).ConfigureAwait(false)).Json.GetProperty("deletedCount").GetInt64(), "deleted");
            await DeleteAsync(admin, "user", userId, "recorded@example", ct).ConfigureAwait(false);
        }

        private static async Task RestartAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            Task<bool> stop = host.Server.WaitForStopAsync(ct);
            (await system.CallAsync("waffle_restart_server", new { confirm = "yes" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "confirm");
            CoreAssert.True(!stop.IsCompleted, "nothing happened");
            CoreAssert.Equal("restarting", (await GoodAsync(system, "waffle_restart_server", new { confirm = "restart" }, ct).ConfigureAwait(false)).Json.GetProperty("status").GetString(), "answer");
            CoreAssert.True(await stop.WaitAsync(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false), "a restart was asked for");
        }

        private static async Task<McpToolReply> GoodAsync(McpTestClient client, string tool, object arguments, CancellationToken ct)
        {
            return (await client.CallAsync(tool, arguments, ct).ConfigureAwait(false)).Good();
        }

        private static string Id(McpToolReply reply)
        {
            return reply.Json.GetProperty("id").GetString()!;
        }

        private static string Ids(JsonElement page)
        {
            return String.Join(",", page.GetProperty("objects").EnumerateArray().Select(o => o.GetProperty("id").GetString()));
        }

        private static async Task DeleteAsync(McpTestClient client, string kind, string id, string name, CancellationToken ct)
        {
            foreach (string wrong in new string[] { "yes", name, id + " " })
            {
                McpToolReply refused = (await client.CallAsync("waffle_delete_record", new { kind, id, confirm = wrong }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "confirm", "invalid");
                CoreAssert.True(refused.Json.GetProperty("fields")[0].GetProperty("message").GetString()!.Contains(name, StringComparison.Ordinal), kind + ": the error names the record: " + refused.Text);
            }
            await GoodAsync(client, "waffle_delete_record", new { kind, id, confirm = id }, ct).ConfigureAwait(false);
            (await client.CallAsync("waffle_delete_record", new { kind, id, confirm = id }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
        }

        private static async Task<string> PartsAsync(McpTestClient client, string tool, string name, string id, CancellationToken ct)
        {
            StringBuilder ret = new StringBuilder();
            long offset = 0;
            while (true)
            {
                JsonElement part = (await GoodAsync(client, tool, new Dictionary<string, object> { { name, id }, { "offset", offset }, { "length", TraceTools.MaxContent } }, ct).ConfigureAwait(false)).Json;
                CoreAssert.Equal("utf-8", part.GetProperty("encoding").GetString(), tool + " is text");
                ret.Append(part.GetProperty("content").GetString());
                if (!part.TryGetProperty("nextOffset", out JsonElement next)) return ret.ToString();
                CoreAssert.True(next.GetInt64() > offset, "the parts go on");
                offset = next.GetInt64();
            }
        }
    }
}
