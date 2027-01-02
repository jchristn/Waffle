namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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
    using Waffle.Server.Mcp;

    /// <summary>
    /// Every MCP tool: schema, roles, tenants, arguments and paging.
    /// </summary>
    public static class McpToolTests
    {
        private const string _Definition = "{\"dimension\":\"ambiguity\",\"subDimension\":\"ambiguity.clear\",\"prompt\":\"What is 6 times 7?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"number\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}";

        private const string _Case = "{\"prompt\":\"What is 6 times 7?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"n\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}";
        private const string _Task = "{\"title\":\"Made by a tool\",\"prompt\":\"Do it.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}}";

        /// <summary>
        /// Role and working arguments of every tool. A new tool needs an entry here.
        /// </summary>
        private static readonly Dictionary<string, KeyValuePair<RoleEnum, string>> _Matrix = new Dictionary<string, KeyValuePair<RoleEnum, string>>
        {
            { "waffle_whoami", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_server_info", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_dimensions", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_templates", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_suites", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_packs", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_profiles", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_profile", Row(RoleEnum.Viewer, "{\"profileId\":\"@profiles\"}") },
            { "waffle_resolve_profile", Row(RoleEnum.Viewer, "{\"profileId\":\"@profiles\"}") },
            { "waffle_get_test", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\"}") },
            { "waffle_check_test", Row(RoleEnum.Viewer, "{\"definition\":" + _Definition + "}") },
            { "waffle_explain_patterns", Row(RoleEnum.Viewer, "{\"patterns\":[\"^A+$\"],\"sample\":\"AAA\"}") },
            { "waffle_copy_test", Row(RoleEnum.Viewer, "{\"templateId\":\"ambiguity.mine\",\"suiteIds\":[\"@suites\"]}") },
            { "waffle_create_test", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"name\":\"Made by a tool\",\"definition\":" + _Definition + "}") },
            // Nobody can know the hash after the tools before it. TestEditorApiTests changes and deletes with the right one.
            { "waffle_update_test", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"suiteHash\":\"old\",\"definition\":" + _Definition + "}") },
            { "waffle_delete_test", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"suiteHash\":\"old\"}") },
            { "waffle_enumerate_test_cases", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\"}") },
            { "waffle_get_test_case", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"key\":\"v0\"}") },
            // As above. TestCasesApiTests uses the right hash over REST, and Cases below over MCP.
            { "waffle_add_test_cases", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"testHash\":\"old\",\"definition\":" + _Case + "}") },
            { "waffle_update_test_case", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"key\":\"v0\",\"testHash\":\"old\",\"definition\":" + _Case + "}") },
            { "waffle_act_on_test_cases", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"testHash\":\"old\",\"keys\":[\"v0\"],\"action\":\"duplicate\"}") },
            { "waffle_change_test", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"testId\":\"ambiguity.mine\",\"testHash\":\"old\",\"enabled\":true}") },
            { "waffle_act_on_tests", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@suites\",\"tests\":{\"ambiguity.mine\":\"old\"},\"action\":\"disable\"}") },
            { "waffle_enumerate_test_changes", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_test_sets", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_pack", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\"}") },
            { "waffle_get_pack_task", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\",\"taskId\":\"t1\"}") },
            { "waffle_get_pack_file", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\",\"path\":\"t1/task.md\"}") },
            { "waffle_check_pack", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\",\"task\":" + _Task + "}") },
            { "waffle_copy_pack", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"name\":\"Copy #\"}") },
            { "waffle_create_pack", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\"}") },
            { "waffle_create_pack_task", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"task\":" + _Task + "}") },
            { "waffle_copy_pack_task", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"taskId\":\"t1\"}") },
            // As above. PackEditorApiTests changes and deletes with the right hash.
            { "waffle_update_pack", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"packHash\":\"old\"}") },
            { "waffle_update_pack_task", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"taskId\":\"t1\",\"packHash\":\"old\",\"task\":" + _Task + "}") },
            { "waffle_delete_pack_task", Row(RoleEnum.TenantAdministrator, "{\"packId\":\"@packs\",\"taskId\":\"t1\",\"packHash\":\"old\"}") },
            { "waffle_enumerate_subjects", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_subject", Row(RoleEnum.Viewer, "{\"subjectId\":\"@subjects\"}") },
            { "waffle_test_subject", Row(RoleEnum.TenantAdministrator, "{\"subjectId\":\"@subjects\"}") },
            { "waffle_enumerate_judges", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_runners", Row(RoleEnum.Viewer, "{}") },
            { "waffle_plan_run", Row(RoleEnum.TenantAdministrator, "{\"subjectId\":\"@subjects\",\"selection\":[\"ambiguity\"]}") },
            { "waffle_start_run", Row(RoleEnum.TenantAdministrator, "{\"subjectId\":\"@subjects\",\"selection\":[\"ambiguity\"],\"maxTokens\":1000}") },
            { "waffle_get_run", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_run_request", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_runs", Row(RoleEnum.Viewer, "{}") },
            { "waffle_pause_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@runs\"}") },
            { "waffle_resume_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@runs\"}") },
            { "waffle_cancel_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@runs\"}") },
            { "waffle_get_run_summary", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_dimension_results", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_cases", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_case", Row(RoleEnum.Viewer, "{\"caseId\":\"@cases\"}") },
            { "waffle_enumerate_trials", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_trial", Row(RoleEnum.Viewer, "{\"trialId\":\"@trials\"}") },
            { "waffle_get_performance", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_task_results", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_requests", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_request", Row(RoleEnum.Viewer, "{\"requestId\":\"@requests\"}") },
            { "waffle_enumerate_tool_calls", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_commands", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_errors", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_payload", Row(RoleEnum.Viewer, "{\"payloadId\":\"@payloads\"}") },
            { "waffle_compare_runs", Row(RoleEnum.TenantAdministrator, "{\"baselineRunId\":\"@runs\",\"candidateRunId\":\"@worse\"}") },
            { "waffle_get_comparison", Row(RoleEnum.Viewer, "{\"comparisonId\":\"@comparisons\"}") },
            { "waffle_get_leaderboard", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_model_profiles", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_test_quality", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_record", Row(RoleEnum.Viewer, "{\"kind\":\"judge\",\"id\":\"@judges\"}") },
            // A wrong confirmation changes nothing. McpManageTests uses the right one.
            { "waffle_delete_record", Row(RoleEnum.TenantAdministrator, "{\"kind\":\"judge\",\"id\":\"@judges\",\"confirm\":\"no\"}") },
            { "waffle_get_suite_file", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\",\"fileId\":\"@suiteFiles\"}") },
            { "waffle_enumerate_suite_files", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\"}") },
            { "waffle_create_suite", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\"}") },
            { "waffle_update_suite", Row(RoleEnum.TenantAdministrator, "{\"suiteId\":\"@spareSuites\",\"description\":\"Changed\"}") },
            { "waffle_validate_suite", Row(RoleEnum.Viewer, "{\"suiteId\":\"@suites\"}") },
            { "waffle_validate_pack", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\"}") },
            { "waffle_enumerate_pack_files", Row(RoleEnum.Viewer, "{\"packId\":\"@packs\"}") },
            { "waffle_create_profile", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"document\":{\"schemaVersion\":\"1.0\",\"name\":\"w\",\"defaults\":{\"trials\":2}}}") },
            { "waffle_update_profile", Row(RoleEnum.TenantAdministrator, "{\"profileId\":\"@spareProfiles\",\"description\":\"Changed\"}") },
            { "waffle_validate_profile", Row(RoleEnum.Viewer, "{\"document\":{\"schemaVersion\":\"1.0\",\"name\":\"w\"}}") },
            { "waffle_preview_template", Row(RoleEnum.Viewer, "{\"templateId\":\"ambiguity.mine\",\"suiteIds\":[\"@suites\"]}") },
            { "waffle_enumerate_graders", Row(RoleEnum.Viewer, "{}") },
            { "waffle_enumerate_telemetry_fields", Row(RoleEnum.Viewer, "{}") },
            { "waffle_get_test_changes_summary", Row(RoleEnum.Viewer, "{}") },
            { "waffle_restore_all_tests", Row(RoleEnum.TenantAdministrator, "{\"changesHash\":\"old\",\"confirm\":\"no\"}") },
            { "waffle_create_subject", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"provider\":\"openai\",\"endpoint\":\"http://127.0.0.1:9/v1\",\"model\":\"m\"}") },
            { "waffle_update_subject", Row(RoleEnum.TenantAdministrator, "{\"subjectId\":\"@spareSubjects\",\"description\":\"Changed\"}") },
            { "waffle_list_models", Row(RoleEnum.TenantAdministrator, "{\"provider\":\"openai\",\"endpoint\":\"http://127.0.0.1:9/v1\"}") },
            { "waffle_create_judge", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"subjectId\":\"@subjects\"}") },
            { "waffle_update_judge", Row(RoleEnum.TenantAdministrator, "{\"judgeId\":\"@spareJudges\",\"description\":\"Changed\"}") },
            { "waffle_enumerate_runner_events", Row(RoleEnum.Viewer, "{\"runnerId\":\"@runners\"}") },
            { "waffle_enumerate_runner_enrollments", Row(RoleEnum.TenantAdministrator, "{}") },
            { "waffle_enroll_runner", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\"}") },
            { "waffle_revoke_runner", Row(RoleEnum.TenantAdministrator, "{\"runnerId\":\"@runners\",\"confirm\":\"no\"}") },
            { "waffle_update_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@worse\",\"labels\":{\"team\":\"x\"}}") },
            { "waffle_clone_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@runs\"}") },
            { "waffle_replay_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@runs\",\"judgeId\":\"@judges\"}") },
            { "waffle_pin_run", Row(RoleEnum.TenantAdministrator, "{\"runId\":\"@worse\"}") },
            { "waffle_get_run_report", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_get_run_usage", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") },
            { "waffle_enumerate_run_records", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\",\"table\":\"phases\"}") },
            { "waffle_get_trial_timeline", Row(RoleEnum.Viewer, "{\"trialId\":\"@trials\"}") },
            { "waffle_enumerate_baselines", Row(RoleEnum.Viewer, "{}") },
            { "waffle_create_baseline", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"runId\":\"@runs\"}") },
            { "waffle_update_baseline", Row(RoleEnum.TenantAdministrator, "{\"baselineId\":\"@baselines\",\"description\":\"Changed\"}") },
            { "waffle_enumerate_comparisons", Row(RoleEnum.Viewer, "{}") },
            { "waffle_update_comparison", Row(RoleEnum.TenantAdministrator, "{\"comparisonId\":\"@comparisons\",\"name\":\"Changed #\"}") },
            { "waffle_get_analytics", Row(RoleEnum.Viewer, "{\"what\":\"usage\"}") },
            { "waffle_import_report", Row(RoleEnum.TenantAdministrator, "{\"report\":{\"schemaVersion\":\"1.0\"}}") },
            { "waffle_export_runs", Row(RoleEnum.TenantAdministrator, "{\"runIds\":[\"@runs\"]}") },
            { "waffle_get_export", Row(RoleEnum.TenantAdministrator, "{\"jobId\":\"@exports\"}") },
            { "waffle_enumerate_jobs", Row(RoleEnum.Viewer, "{}") },
            { "waffle_cancel_job", Row(RoleEnum.TenantAdministrator, "{\"jobId\":\"@jobs\"}") },
            { "waffle_retry_job", Row(RoleEnum.TenantAdministrator, "{\"jobId\":\"@jobs\"}") },
            { "waffle_enumerate_users", Row(RoleEnum.TenantAdministrator, "{}") },
            { "waffle_create_user", Row(RoleEnum.TenantAdministrator, "{\"email\":\"made-#\",\"password\":\"long enough\"}") },
            { "waffle_update_user", Row(RoleEnum.TenantAdministrator, "{\"userId\":\"@people\",\"firstName\":\"Changed\"}") },
            { "waffle_enumerate_credentials", Row(RoleEnum.TenantAdministrator, "{}") },
            { "waffle_create_credential", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"userId\":\"@users\"}") },
            { "waffle_update_credential", Row(RoleEnum.TenantAdministrator, "{\"credentialId\":\"@credentials\",\"name\":\"Changed #\"}") },
            { "waffle_enumerate_secrets", Row(RoleEnum.TenantAdministrator, "{}") },
            { "waffle_create_secret", Row(RoleEnum.TenantAdministrator, "{\"name\":\"Made by a tool #\",\"value\":\"sk-world-tool\"}") },
            { "waffle_update_secret", Row(RoleEnum.TenantAdministrator, "{\"secretId\":\"@secrets\",\"description\":\"Changed\"}") },
            { "waffle_enumerate_tenants", Row(RoleEnum.SystemAdministrator, "{}") },
            { "waffle_create_tenant", Row(RoleEnum.SystemAdministrator, "{\"name\":\"Made by a tool #\"}") },
            { "waffle_update_tenant", Row(RoleEnum.SystemAdministrator, "{\"tenantId\":\"@spareTenants\",\"name\":\"Changed #\"}") },
            { "waffle_enumerate_settings", Row(RoleEnum.SystemAdministrator, "{}") },
            { "waffle_update_settings", Row(RoleEnum.SystemAdministrator, "{\"values\":{\"runs.maxModelRequests\":\"77\"}}") },
            { "waffle_restart_server", Row(RoleEnum.SystemAdministrator, "{\"confirm\":\"no\"}") },
            { "waffle_enumerate_audit_events", Row(RoleEnum.TenantAdministrator, "{\"createdBeforeUtc\":\"~now\"}") },
            { "waffle_enumerate_api_requests", Row(RoleEnum.TenantAdministrator, "{\"createdBeforeUtc\":\"~now\"}") },
            { "waffle_get_api_request_summary", Row(RoleEnum.TenantAdministrator, "{}") },
            { "waffle_delete_api_requests", Row(RoleEnum.TenantAdministrator, "{\"statusCode\":599,\"confirm\":\"no\"}") },
            { "waffle_explain_score", Row(RoleEnum.Viewer, "{\"runId\":\"@runs\"}") }
        };

        /// <summary>Tools outside of administration that change nothing and still need an administrator, as their routes do.</summary>
        private static readonly string[] _Guarded = new string[] { "waffle_plan_run", "waffle_list_models", "waffle_enumerate_runner_enrollments", "waffle_get_export" };

        /// <summary>
        /// A value for each optional parameter that is not an id, a choice, a flag, a number or a time.
        /// </summary>
        private static readonly Dictionary<string, string> _Values = new Dictionary<string, string>
        {
            { "settings", "{\"trials\":1}" }, { "selection", "[\"agency\"]" }, { "steps", "[\"behavior\",\"performance\"]" }, { "runnerLabels", "[\"gpu\"]" }, { "labels", "{\"team\":\"x\"}" }, { "subDimension", "\"ambiguity.clear\"" }, { "template", "\"ambiguity.clear.basic\"" },
            { "case", _Case }, { "definition", _Case }, { "from", "[\"v0\"]" }, { "options", "{\"levels\":[1]}" }, { "tests", "{\"ambiguity.mine\":\"old\"}" },
            { "task", _Task }, { "pack", "{\"id\":\"p\",\"name\":\"Pack\",\"fixture\":{\"path\":\"t1\"}}" }, { "files", "{\"notes/a.md\":\"x\"}" }, { "removeFiles", "[\"t1/task.md\"]" }, { "taskOrder", "[\"t1\"]" },
            { "headers", "{\"x-team\":\"a\"}" }, { "headerSecrets", "{}" }, { "document", "{\"schemaVersion\":\"1.0\",\"name\":\"w\"}" }, { "password", "\"long enough\"" }, { "email", "\"someone@example\"" },
            { "tenantId", "\"\"" }, { "endpoint", "\"http://127.0.0.1:9/v1\"" }
        };

        /// <summary>
        /// Answers that are right for a sample although they are errors.
        /// </summary>
        private static readonly Dictionary<string, string> _Expected = new Dictionary<string, string>
        {
            { "waffle_update_test", ErrorCodes.Conflict }, { "waffle_delete_test", ErrorCodes.Conflict }, { "waffle_add_test_cases", ErrorCodes.Conflict }, { "waffle_update_test_case", ErrorCodes.Conflict },
            { "waffle_act_on_test_cases", ErrorCodes.Conflict }, { "waffle_change_test", ErrorCodes.Conflict }, { "waffle_act_on_tests", ErrorCodes.Conflict },
            { "waffle_update_pack", ErrorCodes.Conflict }, { "waffle_update_pack_task", ErrorCodes.Conflict }, { "waffle_delete_pack_task", ErrorCodes.Conflict },
            { "waffle_pause_run", ErrorCodes.InvalidState }, { "waffle_resume_run", ErrorCodes.InvalidState }, { "waffle_cancel_run", ErrorCodes.InvalidState },
            // The run of the sample world is an import. McpApiTests reads the request of runs that started here.
            { "waffle_get_run_request", ErrorCodes.InvalidState }, { "waffle_clone_run", ErrorCodes.InvalidState }, { "waffle_replay_run", ErrorCodes.InvalidState },
            { "waffle_delete_record", ErrorCodes.ValidationFailed }, { "waffle_revoke_runner", ErrorCodes.ValidationFailed }, { "waffle_restart_server", ErrorCodes.ValidationFailed },
            { "waffle_delete_api_requests", ErrorCodes.ValidationFailed }, { "waffle_restore_all_tests", ErrorCodes.ValidationFailed },
            { "waffle_list_models", ErrorCodes.EndpointFailed }, { "waffle_import_report", ErrorCodes.ReportInvalid }, { "waffle_cancel_job", ErrorCodes.InvalidState }, { "waffle_retry_job", ErrorCodes.InvalidState }
        };

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            SharedSampleWorld world = new SharedSampleWorld(async (host, created, ct) =>
            {
                await RankedRuns.AddFiveAsync(host.Server.Services.Database, host.Admin.TenantId, new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), ct).ConfigureAwait(false);
                created.Ids["worse"] = (await host.Admin.GetAsync("/api/v1/comparisons/" + created.Ids["comparisons"], ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("candidateRunId").GetString()!;
                created.Ids["suiteFiles"] = created.FileIds["suites"];
                // Tools change these, so that the records of the other tests stay as they are.
                ApiClient admin = host.Admin;
                created.Ids["spareSubjects"] = await SampleWorld.IdAsync(admin, "subjects", new { name = "world spare", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "spare" }, ct).ConfigureAwait(false);
                created.Ids["spareJudges"] = await SampleWorld.IdAsync(admin, "judges", new { name = "world spare", subjectId = created.Ids["spareSubjects"] }, ct).ConfigureAwait(false);
                created.Ids["spareSuites"] = await SampleWorld.IdAsync(admin, "suites", new { name = "world spare", files = Array.Empty<object>() }, ct).ConfigureAwait(false);
                created.Ids["spareProfiles"] = await SampleWorld.IdAsync(admin, "profiles", new { name = "world spare", document = new { schemaVersion = "1.0", name = "w" } }, ct).ConfigureAwait(false);
                created.Ids["people"] = await SampleWorld.IdAsync(admin, "users", new { email = "world.spare@example", password = "long enough", role = "viewer" }, ct).ConfigureAwait(false);
                created.Ids["spareTenants"] = await SampleWorld.IdAsync(host.System, "tenants", new { name = "world spare" }, ct).ConfigureAwait(false);
            });
            ApiSuite suite = new ApiSuite("ServerMcpTools", "MCP tools", kind) { Options = () => new ServerOptions { Executors = new List<Func<ServerServices, Waffle.Server.Core.Runs.IRunExecutor>> { services => new ScriptedExecutor() } } };
            suite.Add("World", "One of everything can be created", async (host, ct) => await world.GetAsync(host, ct).ConfigureAwait(false));
            suite.Add("Matrix", "The authorization matrix, the tool table and the plan name the same tools and roles", (host, ct) => MatrixAsync());
            suite.Add("Definitions", "Every listed tool has a description and a schema with limits", DefinitionsAsync);
            suite.Add("Roles", "Every tool works from its role on and refuses the role below, in the audit log too", async (host, ct) => await RolesAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("OtherTenant", "No tool shows or changes anything of another tenant", async (host, ct) => await OtherTenantAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Missing", "Every tool with an id reports notFound for an id that does not exist", MissingAsync);
            suite.Add("Invalid", "Every parameter refuses a wrong type and values beyond its limits, by name", async (host, ct) => await InvalidAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Parameters", "Every optional parameter is read", async (host, ct) => await ParametersAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Cases", "Cases and changes of tests can be made and taken back with tools alone", CasesAsync);
            suite.Add("Paging", "Every list gives the same records in one page, in many pages and with skip", async (host, ct) => await PagingAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Withheld", "Viewers get no captured content from any tool", async (host, ct) => await WithheldAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            return suite.Build();
        }

        private static KeyValuePair<RoleEnum, string> Row(RoleEnum role, string arguments)
        {
            return new KeyValuePair<RoleEnum, string>(role, arguments);
        }

        private static JsonObject Arguments(string tool, SampleWorld world)
        {
            // Names of packs are unique in a tenant, and the tests call the tool more than once.
            string text = _Matrix[tool].Value.Replace(" #\"", " " + Guid.NewGuid().ToString("N") + "\"", StringComparison.Ordinal);
            text = text.Replace("made-#", Guid.NewGuid().ToString("N") + "(at)example", StringComparison.Ordinal).Replace("~now", world.CreatedUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            foreach (KeyValuePair<string, string> id in world.Ids) text = text.Replace("\"@" + id.Key + "\"", "\"" + id.Value + "\"", StringComparison.Ordinal);
            CoreAssert.True(!text.Contains('@', StringComparison.Ordinal), "The sample world lacks an id for " + text);
            return (JsonObject)JsonNode.Parse(text.Replace("(at)", "@", StringComparison.Ordinal))!;
        }

        private static void Check(string tool, McpToolReply result)
        {
            if (_Expected.TryGetValue(tool, out string? code)) result.Fails(code);
            else result.Good();
        }

        private static Task MatrixAsync()
        {
            SortedSet<string> table = new SortedSet<string>(McpToolTable.All.Select(t => t.Name + " " + t.Role), StringComparer.Ordinal);
            SortedSet<string> matrix = new SortedSet<string>(_Matrix.Select(m => m.Key + " " + m.Value.Key), StringComparer.Ordinal);
            CoreAssert.Equal(String.Join("\n", table), String.Join("\n", matrix), "tools and roles");
            CoreAssert.Equal(134, table.Count, "tools of the plan");
            foreach (McpTool tool in McpToolTable.All)
            {
                bool takesAway = new string[] { "delete_record", "delete_api", "revoke", "restart", "restore_all" }.Any(w => tool.Name.Contains(w, StringComparison.Ordinal));
                CoreAssert.Equal(takesAway, tool.Parameters.Any(p => p.Name == "confirm" && p.Required), tool.Name + " asks for a confirmation");
                CoreAssert.True(!takesAway || tool.Destructive, tool.Name + " is marked as destructive");
                foreach (string code in tool.Errors.Concat(McpErrors.Common)) CoreAssert.True(McpErrors.NextSteps.ContainsKey(code), "no next step for " + code);
            }
            CoreAssert.Equal(String.Join("\n", ErrorCodes.Statuses.Keys.OrderBy(k => k, StringComparer.Ordinal)), String.Join("\n", McpErrors.NextSteps.Keys.OrderBy(k => k, StringComparer.Ordinal)), "every code has a next step");
            return Task.CompletedTask;
        }

        private static async Task DefinitionsAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            JsonElement all = (await system.RequestAsync("tools/list", new { }, ct).ConfigureAwait(false)).GetProperty("tools");
            CoreAssert.Equal(String.Join(",", McpToolTable.All.Select(t => t.Name)), String.Join(",", all.EnumerateArray().Select(t => t.GetProperty("name").GetString())), "tools for a system administrator");
            CoreAssert.Equal(String.Join(",", McpToolTable.All.Where(t => t.Role != RoleEnum.SystemAdministrator).Select(t => t.Name)), String.Join(",", (await admin.RequestAsync("tools/list", new { }, ct).ConfigureAwait(false)).GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString())), "tools for an administrator");
            CoreAssert.Equal(String.Join(",", McpToolTable.All.Where(t => t.Role == RoleEnum.Viewer).Select(t => t.Name)), String.Join(",", (await viewer.RequestAsync("tools/list", new { }, ct).ConfigureAwait(false)).GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString())), "tools for a viewer");
            foreach (JsonElement tool in all.EnumerateArray())
            {
                string name = tool.GetProperty("name").GetString()!;
                McpTool known = McpToolTable.Find(name)!;
                CoreAssert.True(tool.GetProperty("description").GetString()!.Length > 60 && tool.GetProperty("title").GetString()!.Length > 3, name + " needs a description and a title");
                JsonElement hints = tool.GetProperty("annotations");
                CoreAssert.True(hints.GetProperty("readOnlyHint").GetBoolean() == !known.Changes && hints.GetProperty("openWorldHint").GetBoolean() == known.CallsModel && hints.GetProperty("destructiveHint").GetBoolean() == known.Destructive, name + " hints");
                CoreAssert.True(known.Changes || known.Role == RoleEnum.Viewer || known.Group == "Administration" || _Guarded.Contains(name), name + ": a tool that changes nothing needs no higher role");
                JsonElement schema = tool.GetProperty("inputSchema");
                CoreAssert.True(schema.GetProperty("type").GetString() == "object" && !schema.GetProperty("additionalProperties").GetBoolean(), name + " schema");
                foreach (JsonProperty parameter in schema.GetProperty("properties").EnumerateObject())
                {
                    string label = name + "." + parameter.Name;
                    CoreAssert.True(parameter.Value.GetProperty("description").GetString()!.Length > 5, label + " needs a description");
                    string type = parameter.Value.GetProperty("type").GetString()!;
                    bool limited = type switch
                    {
                        "integer" or "number" => parameter.Value.TryGetProperty("minimum", out _) && parameter.Value.TryGetProperty("maximum", out _),
                        "string" => parameter.Value.TryGetProperty("maxLength", out _) || parameter.Value.TryGetProperty("enum", out _) || parameter.Value.TryGetProperty("format", out _),
                        "array" => parameter.Value.TryGetProperty("maxItems", out _) && parameter.Value.GetProperty("items").TryGetProperty("maxLength", out _),
                        _ => true
                    };
                    CoreAssert.True(limited, label + " has no limits");
                }
                if (known.IsList) CoreAssert.True(schema.GetProperty("properties").GetProperty("maxResults").GetProperty("maximum").GetInt32() == 100 && schema.GetProperty("properties").TryGetProperty("continuationToken", out _), name + " pages");
            }
        }

        private static async Task RolesAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct, "/mcp?tenantId=" + world.Ids["tenants"]).ConfigureAwait(false);
            foreach (KeyValuePair<string, KeyValuePair<RoleEnum, string>> entry in _Matrix)
            {
                JsonObject arguments = Arguments(entry.Key, world);
                McpToolReply low = await viewer.CallAsync(entry.Key, arguments, ct).ConfigureAwait(false);
                if (entry.Value.Key != RoleEnum.Viewer)
                {
                    CoreAssert.Equal(ServerJson.EnumText(entry.Value.Key), low.Fails(ErrorCodes.AccessDenied).Json.GetProperty("parameters").GetProperty("requiredRole").GetString(), entry.Key + " required role");
                    JsonElement events = (await host.Admin.GetAsync("/api/v1/audit-events?eventType=accessDenied&maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0];
                    CoreAssert.True(events.GetProperty("path").GetString() == "/mcp#" + entry.Key && events.GetProperty("outcome").GetString() == "denied" && events.GetProperty("userId").GetString() == host.Viewer.UserId, "audit of " + entry.Key + ": " + events.GetRawText());
                }
                else if (entry.Key == "waffle_get_payload")
                {
                    low.Fails(ErrorCodes.ContentForbidden);
                }
                else
                {
                    Check(entry.Key, low);
                }
                McpToolReply middle = await admin.CallAsync(entry.Key, Arguments(entry.Key, world), ct).ConfigureAwait(false);
                if (entry.Value.Key == RoleEnum.SystemAdministrator) middle.Fails(ErrorCodes.AccessDenied);
                else Check(entry.Key, middle);
                Check(entry.Key, await system.CallAsync(entry.Key, Arguments(entry.Key, world), ct).ConfigureAwait(false));
            }
        }

        private static async Task OtherTenantAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            List<string> hidden = world.Ids.Where(i => i.Key != "tenants").Select(i => i.Value).Append("world ").ToList();
            using McpTestClient other = await McpTestClient.ConnectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            foreach (string tool in _Matrix.Keys)
            {
                JsonObject arguments = Arguments(tool, world);
                McpToolReply result = await other.CallAsync(tool, arguments, ct).ConfigureAwait(false);
                if (_Matrix[tool].Key == RoleEnum.SystemAdministrator) result.Fails(ErrorCodes.AccessDenied);
                else if (!_Matrix[tool].Value.Contains("\"@", StringComparison.Ordinal)) Check(tool, result);
                else if (tool == "waffle_create_judge") result.Fails(ErrorCodes.ValidationFailed, "subjectId");
                else if (tool == "waffle_create_credential") result.Fails(ErrorCodes.ValidationFailed, "userId");
                else if (tool == "waffle_create_baseline") result.Fails(ErrorCodes.ValidationFailed, "runId");
                else if (tool == "waffle_plan_run" || tool == "waffle_start_run") result.Fails(ErrorCodes.ValidationFailed, "subjectId");
                else if (tool == "waffle_act_on_tests") result.Fails(ErrorCodes.ValidationFailed, "tests[0]", "notFound");
                else if (tool == "waffle_compare_runs") result.Fails(ErrorCodes.ValidationFailed, "baselineRunId");
                else result.Fails(ErrorCodes.NotFound);
                // A notFound error repeats the id that was asked for, which the caller knew already.
                if (!result.IsError) foreach (string id in hidden) CoreAssert.True(!result.Text.Contains(id, StringComparison.Ordinal), tool + " shows another tenant's " + id);
            }
            foreach (string tool in new string[] { "waffle_enumerate_requests", "waffle_enumerate_tool_calls", "waffle_enumerate_commands", "waffle_enumerate_errors" })
            {
                CoreAssert.Equal(0L, (await other.CallAsync(tool, new { }, ct).ConfigureAwait(false)).Good().Json.GetProperty("totalRecords").GetInt64(), tool + " over all runs");
            }
            (await other.CallAsync("waffle_enumerate_templates", new { suiteId = world.Ids["suites"] }, ct).ConfigureAwait(false)).Fails(ErrorCodes.NotFound);
            bool refused = false;
            try
            {
                using McpTestClient wrong = await McpTestClient.ConnectAsync(host.OtherAdmin, ct, "/mcp?tenantId=" + world.Ids["tenants"]).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }
            CoreAssert.True(refused, "a tenant administrator must not choose another tenant");
        }

        private static async Task MissingAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient tenant = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            int count = 0;
            foreach (McpTool tool in McpToolTable.All.Where(t => t.Parameters.Any(p => p.Required && (p.Name == "id" || p.Name.EndsWith("Id", StringComparison.Ordinal) || p.Name.EndsWith("Ids", StringComparison.Ordinal))) && t.Name != "waffle_act_on_tests"))
            {
                McpTestClient admin = tool.Role == RoleEnum.SystemAdministrator ? system : tenant;
                JsonObject arguments = new JsonObject();
                foreach (McpParameter parameter in tool.Parameters.Where(p => p.Required)) arguments[parameter.Name] = parameter.Values != null ? JsonValue.Create(parameter.Values[0]) : parameter.Type == McpParameterTypeEnum.Json ? new JsonObject() : parameter.Type == McpParameterTypeEnum.Texts ? new JsonArray("nothing_here") : JsonValue.Create("nothing_here");
                if (tool.Name == "waffle_compare_runs") arguments["baselineRunId"] = "nothing_either";
                McpToolReply result = await admin.CallAsync(tool.Name, arguments, ct).ConfigureAwait(false);
                if (tool.Errors.Contains(ErrorCodes.NotFound) && tool.Name != "waffle_plan_run" && tool.Name != "waffle_start_run") result.Fails(ErrorCodes.NotFound);
                else CoreAssert.True(result.IsError && result.Text.Contains("\"code\":\"notFound\"", StringComparison.Ordinal), tool.Name + " with an id that does not exist: " + result.Text);
                foreach (string name in arguments.Select(a => a.Key).ToList())
                {
                    JsonObject less = (JsonObject)arguments.DeepClone();
                    less.Remove(name);
                    if (tool.Parameters.First(p => p.Name == name).Required) (await admin.CallAsync(tool.Name, less, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, name, "required");
                }
                count++;
            }
            CoreAssert.True(count > 20, "tools with an id: " + count);
        }

        private static async Task InvalidAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient tenant = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            int checkedValues = 0;
            foreach (McpTool tool in McpToolTable.All)
            {
                McpTestClient admin = tool.Role == RoleEnum.SystemAdministrator ? system : tenant;
                (await admin.CallAsync(tool.Name, With(tool, world, "nonsense", JsonValue.Create(1)), ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "nonsense", "unknown");
                foreach (McpParameter parameter in tool.Parameters)
                {
                    Dictionary<string, string> wrong = new Dictionary<string, string>();
                    wrong[parameter.Type == McpParameterTypeEnum.Flag ? "\"yes\"" : "true"] = "invalid";
                    if (parameter.Values != null) wrong["\"nonsense\""] = "invalid";
                    else if (parameter.Type == McpParameterTypeEnum.Text) wrong["\"" + new string('x', parameter.MaxLength!.Value + 1) + "\""] = "tooLong";
                    if (parameter.Type == McpParameterTypeEnum.Text && parameter.Required) wrong["\" \""] = parameter.Values != null ? "invalid" : "required";
                    if (parameter.Type == McpParameterTypeEnum.Time) wrong["\"yesterday\""] = "invalid";
                    if (parameter.Type == McpParameterTypeEnum.Whole) wrong["1.5"] = "invalid";
                    if (parameter.Minimum != null) wrong[(parameter.Minimum.Value - 1).ToString(System.Globalization.CultureInfo.InvariantCulture)] = "outOfRange";
                    if (parameter.Maximum != null) wrong[(parameter.Maximum.Value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)] = "outOfRange";
                    if (parameter.Maximum != null) wrong["1e300"] = "outOfRange";
                    if (parameter.Type == McpParameterTypeEnum.Texts)
                    {
                        wrong["[1]"] = "invalid";
                        wrong["[\"\"]"] = "invalid";
                        wrong["[\"" + new string('x', parameter.MaxLength!.Value + 1) + "\"]"] = "tooLong";
                        wrong[JsonSerializer.Serialize(Enumerable.Repeat("x", parameter.MaxItems!.Value + 1))] = "tooMany";
                    }
                    if (parameter.Type == McpParameterTypeEnum.Map)
                    {
                        wrong["{\"a\":1}"] = "invalid";
                        wrong["{\"a\":\"" + new string('x', parameter.MaxLength!.Value + 1) + "\"}"] = "tooLong";
                        wrong[JsonSerializer.Serialize(Enumerable.Range(0, parameter.MaxItems!.Value + 1).ToDictionary(i => "k" + i, i => "v"))] = "tooMany";
                    }
                    foreach (KeyValuePair<string, string> item in wrong)
                    {
                        (await admin.CallAsync(tool.Name, With(tool, world, parameter.Name, JsonNode.Parse(item.Key)), ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, parameter.Name, item.Value);
                        checkedValues++;
                    }
                }
            }
            CoreAssert.True(checkedValues > 600, "wrong values: " + checkedValues);
            McpToolReply both = (await tenant.CallAsync("waffle_enumerate_runs", new { maxResults = 0, state = "gone", nonsense = 1 }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "maxResults");
            CoreAssert.Equal(3, both.Json.GetProperty("fields").GetArrayLength(), "every wrong field is named at once");
        }

        private static JsonObject With(McpTool tool, SampleWorld world, string name, JsonNode? value)
        {
            JsonObject ret = Arguments(tool.Name, world);
            ret[name] = value;
            return ret;
        }

        private static async Task ParametersAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient tenant = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            HashSet<string> allowed = new HashSet<string> { ErrorCodes.ValidationFailed, ErrorCodes.NotFound, ErrorCodes.InvalidState, ErrorCodes.NoExecutor, ErrorCodes.Conflict, ErrorCodes.EndpointFailed, ErrorCodes.ReportInvalid, ErrorCodes.RoleTooHigh };
            int read = 0;
            foreach (McpTool tool in McpToolTable.All)
            {
                McpTestClient admin = tool.Role == RoleEnum.SystemAdministrator ? system : tenant;
                foreach (McpParameter parameter in tool.Parameters.Where(p => !p.Required && p.Name != "continuationToken"))
                {
                    List<string> values = new List<string>();
                    if (parameter.Values != null) values.AddRange(parameter.Values.Select(v => "\"" + v + "\""));
                    else if (_Values.TryGetValue(parameter.Name, out string? known)) values.Add(known);
                    else if (world.Ids.TryGetValue(parameter.Name.Replace("parentRunId", "runs", StringComparison.Ordinal).Replace("Ids", "s", StringComparison.Ordinal).Replace("Id", "s", StringComparison.Ordinal), out string? id)) values.Add(parameter.Type == McpParameterTypeEnum.Texts ? "[\"" + id + "\"]" : "\"" + id + "\"");
                    else if (parameter.Type == McpParameterTypeEnum.Flag) values.AddRange(new string[] { "true", "false" });
                    else if (parameter.Type == McpParameterTypeEnum.Time) values.Add("\"2026-01-01T00:00:00Z\"");
                    else if (parameter.Minimum != null) values.Add(parameter.Minimum.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    else if (parameter.Type == McpParameterTypeEnum.Text) values.Add("\"x\"");
                    if (parameter.Maximum != null) values.Add(parameter.Maximum.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    CoreAssert.True(values.Count > 0, "no sample for " + tool.Name + "." + parameter.Name);
                    foreach (string value in values)
                    {
                        McpToolReply result = await admin.CallAsync(tool.Name, With(tool, world, parameter.Name, JsonNode.Parse(value)), ct).ConfigureAwait(false);
                        if (result.IsError) CoreAssert.True(allowed.Contains(result.Json.GetProperty("code").GetString()!), tool.Name + "." + parameter.Name + " = " + value + ": " + result.Text);
                        read++;
                    }
                }
            }
            CoreAssert.True(read > 250, "values tried: " + read);
        }

        private static async Task CasesAsync(ServerHost host, CancellationToken ct)
        {
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.OtherAdmin, ct).ConfigureAwait(false);
            async Task<JsonElement> CallAsync(string tool, object arguments) => (await admin.CallAsync(tool, arguments, ct).ConfigureAwait(false)).Good().Json;
            string suiteId = (await host.OtherViewer.GetAsync("/api/v1/suites?builtIn=true", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            string testId = "ambiguity.clear";
            string original = (await CallAsync("waffle_get_test", new { suiteId, testId }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            JsonElement one = await CallAsync("waffle_get_test_case", new { suiteId, testId, key = "v0" }).ConfigureAwait(false);
            JsonObject definition = (JsonObject)JsonNode.Parse(one.GetProperty("definition").GetRawText())!;
            definition["name"] = "by a tool";
            string testHash = (await CallAsync("waffle_update_test_case", new { suiteId, testId, key = "v0", testHash = original, definition }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            testHash = (await CallAsync("waffle_add_test_cases", new { suiteId, testId, testHash, definition = JsonNode.Parse(_Case) }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            testHash = (await CallAsync("waffle_add_test_cases", new { suiteId, testId, testHash, from = new string[] { "v1" } }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            (await admin.CallAsync("waffle_add_test_cases", new { suiteId, testId, testHash, definition = JsonNode.Parse(_Case), count = 2 }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "cases");
            testHash = (await CallAsync("waffle_act_on_test_cases", new { suiteId, testId, testHash, keys = new string[] { "v2" }, action = "delete" }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            JsonElement cases = await CallAsync("waffle_enumerate_test_cases", new { suiteId, testId, origin = "changed" }).ConfigureAwait(false);
            CoreAssert.Equal(2L, cases.GetProperty("totalRecords").GetInt64(), "changed cases");
            CoreAssert.Equal(1L, (await CallAsync("waffle_enumerate_test_cases", new { suiteId, testId, enabled = false }).ConfigureAwait(false)).GetProperty("totalRecords").GetInt64(), "left out");
            testHash = (await CallAsync("waffle_change_test", new { suiteId, testId, testHash, enabled = false }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            JsonElement changes = await CallAsync("waffle_enumerate_test_changes", new { }).ConfigureAwait(false);
            CoreAssert.True(changes.GetProperty("totalRecords").GetInt64() == 1 && changes.GetProperty("objects")[0].GetProperty("testId").GetString() == testId, "one change");
            JsonElement done = await CallAsync("waffle_act_on_tests", new { suiteId, tests = new Dictionary<string, string> { { testId, testHash } }, action = "restore" }).ConfigureAwait(false);
            CoreAssert.Equal(original, done.GetProperty("results")[0].GetProperty("testHash").GetString(), "the original is back");
            // Numbers of a generator.
            testId = "context.needle.depth";
            JsonElement needle = await CallAsync("waffle_get_test", new { suiteId, testId }).ConfigureAwait(false);
            JsonElement option = needle.GetProperty("options").EnumerateArray().First(o => o.GetProperty("list").GetBoolean());
            JsonObject options = new JsonObject { [option.GetProperty("name").GetString()!] = new JsonArray(option.GetProperty("values")[0].GetInt32()) };
            testHash = (await CallAsync("waffle_change_test", new { suiteId, testId, testHash = needle.GetProperty("testHash").GetString(), options }).ConfigureAwait(false)).GetProperty("testHash").GetString()!;
            (await admin.CallAsync("waffle_change_test", new { suiteId, testId, testHash, options = new JsonObject { ["levels"] = "many" } }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "options", "invalid");
            await CallAsync("waffle_act_on_tests", new { suiteId, tests = new Dictionary<string, string> { { testId, testHash } }, action = "restore" }).ConfigureAwait(false);
        }

        private static async Task PagingAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient tenant = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            using McpTestClient system = await McpTestClient.ConnectAsync(host.System, ct).ConfigureAwait(false);
            // The tests before this one started runs. A run that is still at work changes between two readings of a list.
            await SampleWorld.WaitRunsAsync(host.Admin, ct).ConfigureAwait(false);
            int walkedLists = 0;
            foreach (McpTool tool in McpToolTable.All.Where(t => t.IsList))
            {
                McpTestClient admin = tool.Role == RoleEnum.SystemAdministrator ? system : tenant;
                JsonElement first = Page((await admin.CallAsync(tool.Name, With(tool, world, "maxResults", JsonValue.Create(100)), ct).ConfigureAwait(false)).Good());
                long total = first.GetProperty("totalRecords").GetInt64();
                CoreAssert.True(total > 0, tool.Name + " has no sample");
                int size = (int)Math.Clamp((total / 6) + 1, 1, 100);
                List<string> walked = new List<string>();
                string? token = null;
                do
                {
                    JsonObject arguments = With(tool, world, "maxResults", JsonValue.Create(size));
                    if (token != null) arguments["continuationToken"] = token;
                    JsonElement page = Page((await admin.CallAsync(tool.Name, arguments, ct).ConfigureAwait(false)).Good());
                    List<string> rows = page.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText()).ToList();
                    CoreAssert.True(rows.Count <= size, tool.Name + " page size");
                    walked.AddRange(rows);
                    token = page.GetProperty("continuationToken").GetString();
                    CoreAssert.Equal(token == null, page.GetProperty("endOfResults").GetBoolean(), tool.Name + " end");
                    CoreAssert.Equal(total - walked.Count, page.GetProperty("recordsRemaining").GetInt64(), tool.Name + " remaining");
                    CoreAssert.Equal(token != null, page.TryGetProperty("nextStep", out JsonElement step) && step.GetString()!.Contains("continuationToken", StringComparison.Ordinal), tool.Name + " says how to get the next page");
                }
                while (token != null && walked.Count < total + 5);
                CoreAssert.Equal(total, (long)walked.Count, tool.Name + " records in pages");
                CoreAssert.Equal(String.Join("\n", first.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText())), String.Join("\n", walked.Take(100)), tool.Name + " page by page");
                if (total > 1)
                {
                    JsonObject skip = With(tool, world, "skip", JsonValue.Create(1));
                    skip["maxResults"] = 1;
                    CoreAssert.Equal(walked[1], Page((await admin.CallAsync(tool.Name, skip, ct).ConfigureAwait(false)).Good()).GetProperty("objects")[0].GetRawText(), tool.Name + " with skip");
                }
                (await admin.CallAsync(tool.Name, With(tool, world, "continuationToken", JsonValue.Create("nonsense")), ct).ConfigureAwait(false)).Fails(ErrorCodes.InvalidContinuationToken);
                walkedLists++;
            }
            CoreAssert.True(walkedLists > 18, "lists: " + walkedLists);
        }

        private static JsonElement Page(McpToolReply result)
        {
            return result.Json.TryGetProperty("page", out JsonElement page) ? page : result.Json;
        }

        private static async Task WithheldAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            using McpTestClient viewer = await McpTestClient.ConnectAsync(host.Viewer, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            int notices = 0;
            foreach (McpTool tool in McpToolTable.All.Where(t => t.Role == RoleEnum.Viewer))
            {
                McpToolReply result = await viewer.CallAsync(tool.Name, With(tool, world, tool.IsList ? "maxResults" : "none", JsonValue.Create(100)), ct).ConfigureAwait(false);
                if (!tool.IsList) result = await viewer.CallAsync(tool.Name, Arguments(tool.Name, world), ct).ConfigureAwait(false);
                foreach (string word in new string[] { "private words", "sk-world", "cipher", "tokenHash", "passwordHash" }) CoreAssert.True(!result.Text.Contains(word, StringComparison.OrdinalIgnoreCase), tool.Name + " shows " + word);
                // The evidence of a tried test comes only from the definition and the reply of the caller, and a copy or a case of a test from a suite. None is captured.
                foreach (string field in new string[] { "evidence", "expected", "observed", "argumentsPreview", "resultPreview", "example" }.Where(f => tool.Name != "waffle_check_test" && tool.Name != "waffle_copy_test" && tool.Name != "waffle_get_test_case" && tool.Name != "waffle_preview_template")) CoreAssert.True(!result.Text.Contains("\"" + field + "\":\"", StringComparison.Ordinal), tool.Name + " shows " + field);
                if (!result.IsError) CoreAssert.Equal(tool.HasContent, result.Json.TryGetProperty("notice", out _), tool.Name + " marks text from outside");
                if (tool.HasContent) notices++;
            }
            CoreAssert.True(notices > 5, "tools with content: " + notices);
            CoreAssert.True((await admin.CallAsync("waffle_enumerate_errors", new { runId = world.Ids["runs"] }, ct).ConfigureAwait(false)).Good().Text.Contains("private words", StringComparison.Ordinal), "an administrator sees the text");
            (await viewer.CallAsync("waffle_enumerate_trials", new { runId = world.Ids["runs"], search = "private" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ContentForbidden);
            (await host.System.PutAsync("/api/v1/tenants/" + world.Ids["tenants"], new { allowViewerContent = true }, ct).ConfigureAwait(false)).Expect(200);
            (await viewer.CallAsync("waffle_get_payload", new { payloadId = world.Ids["payloads"] }, ct).ConfigureAwait(false)).Good();
            (await host.System.PutAsync("/api/v1/tenants/" + world.Ids["tenants"], new { allowViewerContent = false }, ct).ConfigureAwait(false)).Expect(200);
            (await viewer.CallAsync("waffle_get_payload", new { payloadId = world.Ids["payloads"] }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ContentForbidden);
        }
    }
}
