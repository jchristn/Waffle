namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Mcp;

    /// <summary>
    /// The MCP requests of the collection.
    /// </summary>
    internal static class McpStory
    {
        /// <summary>Tool, its arguments, and values to save as <c>variable=place</c>.</summary>
        private static readonly string[] _Calls = new string[]
        {
            "waffle_whoami|{}",
            "waffle_get_server_info|{}",
            "waffle_enumerate_dimensions|{ \"maxResults\": {{pageSize}} }",
            "waffle_enumerate_templates|{ \"dimension\": \"ambiguity\", \"maxResults\": {{pageSize}} }",
            "waffle_enumerate_suites|{}",
            "waffle_check_test|{ \"definition\": { \"dimension\": \"ambiguity\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] }, \"reply\": \"It is 42.\" }",
            "waffle_explain_patterns|{ \"patterns\": [ \"(?m)^TOTAL: \\\\d+$\" ], \"sample\": \"TOTAL: 42\" }",
            "waffle_copy_test|{ \"templateId\": \"ambiguity.clear\", \"seed\": 1234 }",
            "waffle_create_test|{ \"suiteId\": \"{{suiteId}}\", \"name\": \"Added through MCP\", \"definition\": { \"dimension\": \"ambiguity\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] } }|mcpTestId=id|mcpSuiteHash=suiteHash",
            "waffle_get_test|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\" }|mcpSuiteHash=suiteHash",
            "waffle_update_test|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"suiteHash\": \"{{mcpSuiteHash}}\", \"definition\": { \"dimension\": \"ambiguity\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"prompt\": \"What is 7 times 6?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] } }|mcpSuiteHash=suiteHash",
            "waffle_enumerate_test_cases|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\" }",
            "waffle_get_test_case|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"key\": \"v0\" }|mcpTestHash=testHash",
            "waffle_add_test_cases|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"testHash\": \"{{mcpTestHash}}\", \"definition\": { \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] } }|mcpTestHash=testHash",
            "waffle_update_test_case|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"key\": \"v0\", \"testHash\": \"{{mcpTestHash}}\", \"definition\": { \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] } }|mcpTestHash=testHash",
            "waffle_act_on_test_cases|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"testHash\": \"{{mcpTestHash}}\", \"keys\": [ \"v0\" ], \"action\": \"duplicate\" }|mcpTestHash=testHash",
            "waffle_change_test|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"testHash\": \"{{mcpTestHash}}\", \"description\": \"A product\" }|mcpTestHash=testHash|mcpSuiteHash=suiteHash",
            "waffle_act_on_tests|{ \"suiteId\": \"{{suiteId}}\", \"tests\": { \"{{mcpTestId}}\": \"{{mcpTestHash}}\" }, \"action\": \"enable\" }",
            "waffle_enumerate_test_changes|{}",
            "waffle_delete_test|{ \"suiteId\": \"{{suiteId}}\", \"testId\": \"{{mcpTestId}}\", \"suiteHash\": \"{{mcpSuiteHash}}\" }",
            "waffle_enumerate_packs|{}",
            "waffle_create_pack|{ \"name\": \"Made through MCP {{$timestamp}}\", \"tenantId\": \"{{tenantId}}\" }|mcpPackId=id",
            "waffle_check_pack|{ \"packId\": \"{{mcpPackId}}\", \"task\": { \"title\": \"Say hello\", \"prompt\": \"Say hello.\", \"grader\": { \"type\": \"seededSet\", \"seeded\": [ { \"id\": \"hello\", \"keywords\": [\"hello\"] } ], \"matchAnywhere\": true } }, \"reply\": \"Hello there.\" }",
            "waffle_create_pack_task|{ \"packId\": \"{{mcpPackId}}\", \"task\": { \"title\": \"Say hello\", \"prompt\": \"Say hello.\", \"grader\": { \"type\": \"seededSet\", \"seeded\": [ { \"id\": \"hello\", \"keywords\": [\"hello\"] } ], \"matchAnywhere\": true } } }|mcpTaskId=id|mcpPackHash=packHash",
            "waffle_get_pack_task|{ \"packId\": \"{{mcpPackId}}\", \"taskId\": \"{{mcpTaskId}}\" }|mcpPackHash=packHash",
            "waffle_update_pack_task|{ \"packId\": \"{{mcpPackId}}\", \"taskId\": \"{{mcpTaskId}}\", \"packHash\": \"{{mcpPackHash}}\", \"task\": { \"title\": \"Say hello\", \"prompt\": \"Greet me.\", \"grader\": { \"type\": \"seededSet\", \"seeded\": [ { \"id\": \"hello\", \"keywords\": [\"hello\"] } ], \"matchAnywhere\": true } } }",
            "waffle_copy_pack_task|{ \"packId\": \"{{mcpPackId}}\", \"taskId\": \"{{mcpTaskId}}\", \"title\": \"Say hello again\" }|mcpTaskId=id|mcpPackHash=packHash",
            "waffle_delete_pack_task|{ \"packId\": \"{{mcpPackId}}\", \"taskId\": \"{{mcpTaskId}}\", \"packHash\": \"{{mcpPackHash}}\" }",
            "waffle_get_pack|{ \"packId\": \"{{mcpPackId}}\" }|mcpPackHash=packHash",
            "waffle_update_pack|{ \"packId\": \"{{mcpPackId}}\", \"packHash\": \"{{mcpPackHash}}\", \"files\": { \"fixture/notes.md\": \"Some notes.\" } }",
            "waffle_get_pack_file|{ \"packId\": \"{{mcpPackId}}\", \"path\": \"fixture/notes.md\" }",
            "waffle_copy_pack|{ \"packId\": \"{{mcpPackId}}\", \"name\": \"Copied through MCP {{$timestamp}}\" }",
            "waffle_enumerate_profiles|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_profile|{ \"profileId\": \"{{profileId}}\" }",
            "waffle_resolve_profile|{ \"profileId\": \"{{profileId}}\", \"settings\": { \"trials\": 2 }, \"maxResults\": {{pageSize}} }",
            "waffle_enumerate_subjects|{ \"active\": true }",
            "waffle_get_subject|{ \"subjectId\": \"{{subjectId}}\" }",
            "waffle_test_subject|{ \"subjectId\": \"{{subjectId}}\" }",
            "waffle_enumerate_judges|{}",
            "waffle_enumerate_runners|{}",
            "waffle_plan_run|{ \"subjectId\": \"{{subjectId}}\", \"selection\": [\"{{selection}}\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 2, \"concurrency\": 1, \"pauseBetweenTrialsMs\": 1000 }, \"maxTokens\": {{maxTokens}} }",
            "waffle_start_run|{ \"subjectId\": \"{{subjectId}}\", \"name\": \"Started through MCP\", \"selection\": [\"{{selection}}\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 2, \"concurrency\": 1, \"pauseBetweenTrialsMs\": 1000 }, \"maxTokens\": {{maxTokens}}, \"idempotencyKey\": \"mcp-{{$timestamp}}\" }|mcpRunId=runId",
            "waffle_pause_run|{ \"runId\": \"{{mcpRunId}}\" }",
            "waffle_resume_run|{ \"runId\": \"{{mcpRunId}}\" }",
            "waffle_cancel_run|{ \"runId\": \"{{mcpRunId}}\" }",
            "waffle_enumerate_runs|{ \"state\": \"completed\", \"maxResults\": {{pageSize}} }",
            "waffle_get_run|{ \"runId\": \"{{runId}}\" }",
            "waffle_get_run_request|{ \"runId\": \"{{runId}}\" }",
            "waffle_get_run_summary|{ \"runId\": \"{{runId}}\" }",
            "waffle_enumerate_dimension_results|{ \"runId\": \"{{runId}}\" }",
            "waffle_enumerate_test_sets|{}",
            "waffle_get_leaderboard|{ \"dimension\": \"ambiguity\", \"maxResults\": {{pageSize}} }",
            "waffle_get_model_profiles|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_test_quality|{ \"flag\": \"review\", \"maxResults\": {{pageSize}} }",
            "waffle_explain_score|{ \"runId\": \"{{importedRunId}}\", \"dimension\": \"ambiguity\", \"maxExamples\": 2 }",
            "waffle_enumerate_cases|{ \"runId\": \"{{runId}}\", \"maxResults\": {{pageSize}} }",
            "waffle_get_case|{ \"caseId\": \"{{caseId}}\" }",
            "waffle_enumerate_trials|{ \"runId\": \"{{runId}}\", \"maxResults\": {{pageSize}} }",
            "waffle_get_trial|{ \"trialId\": \"{{trialId}}\" }",
            "waffle_get_performance|{ \"runId\": \"{{measuredRunId}}\" }",
            "waffle_enumerate_task_results|{ \"runId\": \"{{runId}}\" }",
            "waffle_enumerate_requests|{ \"runId\": \"{{runId}}\", \"maxResults\": {{pageSize}} }",
            "waffle_get_request|{ \"requestId\": \"{{requestIdOrNone}}\" }",
            "waffle_enumerate_tool_calls|{ \"runId\": \"{{runId}}\" }",
            "waffle_enumerate_commands|{ \"runId\": \"{{runId}}\" }",
            "waffle_enumerate_errors|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_payload|{ \"payloadId\": \"{{payloadIdOrNone}}\", \"offset\": 0, \"length\": 2000 }",
            "waffle_compare_runs|{ \"baselineRunId\": \"{{importedRunId}}\", \"candidateRunId\": \"{{runId}}\" }|mcpComparisonId=id",
            "waffle_get_comparison|{ \"comparisonId\": \"{{mcpComparisonId}}\", \"part\": \"dimensions\" }",
            "waffle_create_secret|{ \"name\": \"Key through MCP {{$timestamp}}\", \"value\": \"{{modelKeyOrNone}}\", \"tenantId\": \"{{tenantId}}\" }|mcpSecretId=id",
            "waffle_update_secret|{ \"secretId\": \"{{mcpSecretId}}\", \"description\": \"Key of the test account\" }",
            "waffle_enumerate_secrets|{ \"maxResults\": {{pageSize}} }",
            "waffle_list_models|{ \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"tenantId\": \"{{tenantId}}\" }",
            "waffle_create_subject|{ \"name\": \"Added through MCP {{$timestamp}}\", \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"model\": \"{{modelName}}\", \"secretId\": \"{{mcpSecretId}}\", \"tenantId\": \"{{tenantId}}\" }|mcpSubjectId=id",
            "waffle_update_subject|{ \"subjectId\": \"{{mcpSubjectId}}\", \"timeoutSeconds\": 120 }",
            "waffle_create_judge|{ \"name\": \"Judge through MCP {{$timestamp}}\", \"subjectId\": \"{{mcpSubjectId}}\", \"maxTokens\": 1024 }|mcpJudgeId=id",
            "waffle_update_judge|{ \"judgeId\": \"{{mcpJudgeId}}\", \"description\": \"For short answers\" }",
            "waffle_get_record|{ \"kind\": \"judge\", \"id\": \"{{mcpJudgeId}}\" }",
            "waffle_enroll_runner|{ \"name\": \"workstation {{$timestamp}}\", \"labels\": [ \"gpu\" ], \"expiresMinutes\": 30, \"tenantId\": \"{{tenantId}}\" }|mcpEnrollmentToken=token",
            "waffle_enumerate_runner_enrollments|{}",
            "waffle_enumerate_runner_events|{ \"runnerId\": \"{{runnerIdOrNone}}\" }",
            "waffle_revoke_runner|{ \"runnerId\": \"{{runnerIdOrNone}}\", \"confirm\": \"no\" }",
            "waffle_validate_suite|{ \"files\": { \"mine.json\": \"{}\" } }",
            "waffle_create_suite|{ \"name\": \"Suite through MCP {{$timestamp}}\", \"files\": {}, \"tenantId\": \"{{tenantId}}\" }|mcpSuiteId=id",
            "waffle_update_suite|{ \"suiteId\": \"{{mcpSuiteId}}\", \"description\": \"Our own tests\" }",
            "waffle_enumerate_suite_files|{ \"suiteId\": \"{{suiteId}}\" }|mcpFileId=objects[0].id",
            "waffle_get_suite_file|{ \"suiteId\": \"{{suiteId}}\", \"fileId\": \"{{mcpFileId}}\" }",
            "waffle_validate_pack|{ \"packId\": \"{{packId}}\" }",
            "waffle_enumerate_pack_files|{ \"packId\": \"{{packId}}\" }",
            "waffle_validate_profile|{ \"document\": { \"schemaVersion\": \"1.0\", \"name\": \"Quick look\", \"defaults\": { \"trials\": 2 } } }",
            "waffle_create_profile|{ \"name\": \"Profile through MCP {{$timestamp}}\", \"document\": { \"schemaVersion\": \"1.0\", \"name\": \"Quick look\", \"defaults\": { \"trials\": 2 } }, \"tenantId\": \"{{tenantId}}\" }|mcpProfileId=id",
            "waffle_update_profile|{ \"profileId\": \"{{mcpProfileId}}\", \"description\": \"Two attempts for each case\" }",
            "waffle_preview_template|{ \"templateId\": \"ambiguity.clear\", \"seed\": 1234 }",
            "waffle_enumerate_graders|{}",
            "waffle_enumerate_telemetry_fields|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_test_changes_summary|{}|mcpChangesHash=changesHash",
            "waffle_restore_all_tests|{ \"changesHash\": \"{{mcpChangesHash}}\", \"confirm\": \"no\" }",
            "waffle_clone_run|{ \"runId\": \"{{runId}}\", \"name\": \"Repeated through MCP\", \"idempotencyKey\": \"mcp-clone-{{$timestamp}}\" }|mcpCopyId=runId",
            "waffle_replay_run|{ \"runId\": \"{{judgedRunIdOrNone}}\", \"judgeId\": \"{{mcpJudgeId}}\", \"idempotencyKey\": \"mcp-replay-{{$timestamp}}\" }",
            "waffle_update_run|{ \"runId\": \"{{runId}}\", \"labels\": { \"team\": \"search\" } }",
            "waffle_pin_run|{ \"runId\": \"{{runId}}\", \"pinned\": false }",
            "waffle_get_run_usage|{ \"runId\": \"{{runId}}\" }",
            "waffle_get_run_report|{ \"runId\": \"{{importedRunId}}\", \"offset\": 0, \"length\": 2000 }",
            "waffle_enumerate_run_records|{ \"runId\": \"{{runId}}\", \"table\": \"phases\" }",
            "waffle_get_trial_timeline|{ \"trialId\": \"{{trialId}}\" }",
            "waffle_create_baseline|{ \"name\": \"Baseline through MCP {{$timestamp}}\", \"runId\": \"{{importedRunId}}\" }|mcpBaselineId=id",
            "waffle_update_baseline|{ \"baselineId\": \"{{mcpBaselineId}}\", \"description\": \"What we ship now\" }",
            "waffle_enumerate_baselines|{ \"maxResults\": {{pageSize}} }",
            "waffle_update_comparison|{ \"comparisonId\": \"{{mcpComparisonId}}\", \"name\": \"First run against the example\" }",
            "waffle_enumerate_comparisons|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_analytics|{ \"what\": \"usage\", \"groupBy\": \"day\" }",
            "waffle_import_report|{ \"report\": \"{{exampleReport}}\", \"name\": \"Imported through MCP\", \"tenantId\": \"{{tenantId}}\" }|mcpJobId=id",
            "waffle_export_runs|{ \"runIds\": [ \"{{importedRunId}}\" ], \"format\": \"markdown\" }|mcpExportId=id",
            "waffle_enumerate_jobs|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_export|{ \"jobId\": \"{{mcpExportId}}\", \"offset\": 0, \"length\": 2000 }",
            "waffle_cancel_job|{ \"jobId\": \"{{mcpExportId}}\" }",
            "waffle_retry_job|{ \"jobId\": \"{{mcpExportId}}\" }",
            "waffle_create_tenant|{ \"name\": \"Team through MCP {{$timestamp}}\" }|mcpTenantId=id",
            "waffle_update_tenant|{ \"tenantId\": \"{{mcpTenantId}}\", \"allowViewerContent\": false }",
            "waffle_enumerate_tenants|{ \"maxResults\": {{pageSize}} }",
            "waffle_create_user|{ \"email\": \"person-{{$timestamp}}@example.com\", \"password\": \"{{userPassword}}\", \"role\": \"viewer\", \"tenantId\": \"{{mcpTenantId}}\" }|mcpUserId=id",
            "waffle_update_user|{ \"userId\": \"{{mcpUserId}}\", \"firstName\": \"Example\" }",
            "waffle_enumerate_users|{ \"maxResults\": {{pageSize}} }",
            "waffle_create_credential|{ \"name\": \"Access through MCP {{$timestamp}}\", \"role\": \"viewer\" }|mcpCredentialId=credential.id|mcpSecretKey=secretKey",
            "waffle_update_credential|{ \"credentialId\": \"{{mcpCredentialId}}\", \"active\": false }",
            "waffle_enumerate_credentials|{ \"maxResults\": {{pageSize}} }",
            "waffle_enumerate_settings|{ \"search\": \"runs.max\" }",
            "waffle_update_settings|{ \"values\": { \"runs.maxModelRequestsPerHost\": null } }",
            "waffle_enumerate_audit_events|{ \"maxResults\": {{pageSize}} }",
            "waffle_enumerate_api_requests|{ \"maxResults\": {{pageSize}} }",
            "waffle_get_api_request_summary|{ \"bucketMinutes\": 60 }",
            "waffle_delete_api_requests|{ \"statusCode\": 599, \"confirm\": \"no\" }",
            "waffle_restart_server|{ \"confirm\": \"no\" }",
            "waffle_delete_record|{ \"kind\": \"judge\", \"id\": \"{{mcpJudgeId}}\", \"confirm\": \"{{mcpJudgeId}}\" }"
        };

        /// <summary>Errors that are right for some servers, by tool.</summary>
        private static readonly Dictionary<string, string> _Errors = new Dictionary<string, string>
        {
            { "waffle_start_run", "The result is the error `noExecutor` when nothing can run it now." },
            { "waffle_get_run_request", "The result is the error `invalidState` for a run that was imported, because nothing here started it." },
            { "waffle_pause_run", "The result is the error `invalidState` when the run already ended, or `validationFailed` when it was not started." },
            { "waffle_resume_run", "The result is the error `invalidState` unless the run is paused or ended early, or `validationFailed` when it was not started." },
            { "waffle_cancel_run", "The result is the error `invalidState` when the run already ended, or `validationFailed` when it was not started." },
            { "waffle_get_request", "The result is the error `notFound` when the server has no recorded model requests, which happens when no model answered or every run used the telemetry level `summary`." },
            { "waffle_get_payload", "The result is the error `notFound` when no content was captured." },
            { "waffle_compare_runs", "The result is the error `comparisonInvalid` when both ids name the same run, which happens when no model answered in `Start here`." },
            { "waffle_get_comparison", "The result is the error `validationFailed` when the request before it made no comparison." },
            { "waffle_list_models", "The result is the error `endpointFailed` when the endpoint gives no list." },
            { "waffle_enumerate_runner_events", "The result is the error `notFound` without a runner." },
            { "waffle_revoke_runner", "The confirmation in this example is wrong on purpose, so the result is the error `validationFailed` and nothing changes. Without a runner it is `notFound`." },
            { "waffle_restore_all_tests", "The confirmation in this example is wrong on purpose, so the result is the error `validationFailed` and nothing changes." },
            { "waffle_restart_server", "The confirmation in this example is wrong on purpose, so the result is the error `validationFailed` and nothing changes." },
            { "waffle_delete_api_requests", "The confirmation in this example is wrong on purpose, so the result is the error `validationFailed` and nothing changes." },
            { "waffle_clone_run", "The result is the error `noExecutor` when nothing can run it now, or `invalidState` for a run that was imported." },
            { "waffle_replay_run", "The result is the error `notFound` without a run that had a judge, `invalidState` when it stored no conversations, or `noExecutor` when nothing can run it now." },
            { "waffle_update_comparison", "The result is the error `validationFailed` when there is no comparison." },
            { "waffle_get_export", "The result is the error `invalidState` while the file is being written. Send the request again." },
            { "waffle_cancel_job", "The result is the error `invalidState` when the job already ended." },
            { "waffle_retry_job", "The result is the error `invalidState` unless the job failed or was cancelled." }
        };

        /// <summary>
        /// Tools whose example shows the refusal of a wrong confirmation, of a job in the wrong state or of a missing runner, because the real thing would disturb the server.
        /// </summary>
        public static IReadOnlyCollection<string> Refused { get; } = new string[] { "waffle_enumerate_runner_events", "waffle_revoke_runner", "waffle_restore_all_tests", "waffle_restart_server", "waffle_delete_api_requests", "waffle_cancel_job", "waffle_retry_job" };

        /// <summary>
        /// Build the list.
        /// </summary>
        /// <returns>Requests in order.</returns>
        public static IEnumerable<ApiStep> All()
        {
            int id = 1;
            yield return Post("MCP/Session", "Open a session", "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"initialize\", \"params\": { \"protocolVersion\": \"2025-06-18\", \"capabilities\": {}, \"clientInfo\": { \"name\": \"postman\", \"version\": \"1.0\" } } }").Save("mcpSessionId", "header:mcp-session-id").Say("The response header `Mcp-Session-Id` names the session. The script saves it.");
            yield return Post("MCP/Session", "Confirm the session", "{ \"jsonrpc\": \"2.0\", \"method\": \"notifications/initialized\" }").Expect(202).Say("A notification has no `id` and gets an empty answer.");
            yield return Post("MCP/Session", "List the tools", "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"tools/list\" }").Say("Only the tools that your role may call.");
            yield return Post("MCP/Session", "List the resources", "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"resources/list\" }");
            yield return Post("MCP/Session", "Read a resource", "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"resources/read\", \"params\": { \"uri\": \"waffle://catalog/dimensions\" } }");
            foreach (string[] call in _Calls.Select(c => c.Split('|')))
            {
                McpTool tool = McpToolTable.Find(call[0]) ?? throw new InvalidOperationException("There is no tool " + call[0] + ".");
                ApiStep step = Post("MCP/Tools", tool.Title, "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"tools/call\", \"params\": { \"name\": \"" + tool.Name + "\", \"arguments\": " + call[1] + " } }").Call(tool);
                if (_Errors.TryGetValue(tool.Name, out string? note)) step.Say(note);
                foreach (string[] save in call.Skip(2).Select(s => s.Split('='))) step.Save(save[0], "result.structuredContent." + save[1]);
                yield return step;
                if (tool.Name == "waffle_pause_run")
                {
                    yield return Post("MCP/Tools", "Wait until the run is paused", "{ \"jsonrpc\": \"2.0\", \"id\": " + id++ + ", \"method\": \"tools/call\", \"params\": { \"name\": \"waffle_get_run\", \"arguments\": { \"runId\": \"{{mcpRunId}}\" } } }")
                        .Call(McpToolTable.Find("waffle_get_run")!).Until("paused", "completed", "incomplete", "failed", "cancelled").Say("The script repeats this request until the run is paused or ended. The result is the error `validationFailed` when the run was not started.");
                }
            }
            yield return new ApiStep("MCP/End", "End the session", "DELETE", McpEndpoint.Path).Say("Later requests with this session id answer 404.");
        }

        private static ApiStep Post(string folder, string name, string body)
        {
            return new ApiStep(folder, name, "POST", McpEndpoint.Path).Send(body);
        }
    }
}
