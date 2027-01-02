namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Subjects.Api;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Tools that set up subjects, judges and runners.
    /// </summary>
    internal static class SubjectAdminTools
    {
        private const string _Group = "Subjects, judges and runners";
        private static readonly string[] _Auths = new string[] { "default", "bearer", "header", "query", "none" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_create_subject", "Create a subject", RoleEnum.TenantAdministrator,
                "Adds a model endpoint, agent program or command that runs can evaluate. Store its key first with waffle_create_secret, then try it with waffle_test_subject.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name for people.", 128, true),
                    McpParameter.Text("description", "What it is for.", 1024),
                    McpParameter.Choice("access", "How it is reached: api for a model endpoint, harness for an agent program, command for a program that reads a prompt. Default: api.", Enum.GetValues<SubjectAccessEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Choice("provider", "API style of the endpoint. Needed for api.", ApiProviderNames.All.ToArray()),
                    McpParameter.Text("endpoint", "Address of the endpoint, such as http://192.0.2.10:11434. With ollama, a path other than /v1 is that of Ollama's own API, as behind a gateway. Default: the public one of the provider.", 2048),
                    McpParameter.Text("model", "Model name as the endpoint knows it. waffle_list_models lists them.", 256),
                    McpParameter.Choice("auth", "How the key is sent. default is the way of the provider.", _Auths),
                    McpParameter.Text("authHeader", "Name of the header that holds the key, with auth header.", 128),
                    McpParameter.Id("secretId", "Stored secret with the key, from waffle_enumerate_secrets. A key itself is never an argument here.", false),
                    McpParameter.Text("keyReference", "Where a runner finds the key on its own computer, such as env:NAME.", 256),
                    McpParameter.Map("headers", "Extra headers. Headers that hold keys go into headerSecrets.", 32, 1024),
                    McpParameter.Map("headerSecrets", "Headers that hold keys, with the id of the stored secret for each.", 32, 64),
                    McpParameter.Whole("timeoutSeconds", "Longest wait for one answer, in seconds.", 1, 3600),
                    McpParameter.Flag("enableTools", "Whether tests may offer tools to the model."),
                    McpParameter.Text("harness", "Agent program, for harness, such as claude-code.", 64),
                    McpParameter.Text("command", "Command line, for command.", 4096),
                    McpParameter.Text("hardware", "What the model runs on, such as NVIDIA GB10. Each run keeps it. A known service, such as Ollama Cloud, is named without it.", 128),
                    McpParameter.Flag("runnerOnly", "Whether only a runner may call it, not the server."),
                    McpParameter.Number("inputPricePerMillionTokens", "US dollars for 1,000,000 input tokens.", 0, 1000000),
                    McpParameter.Number("outputPricePerMillionTokens", "US dollars for 1,000,000 output tokens.", 0, 1000000),
                    McpParameter.Map("labels", "Names and values to find it by.", 32, 1024),
                    McpParameter.Flag("active", "Whether new runs can use it."),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                async call => McpShape.Object(await call.Services.Subjects.CreateSubjectAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<SubjectRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.EndpointBlocked, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_subject", "Change a subject", RoleEnum.TenantAdministrator,
                "Changes a subject. Runs from before keep the values they used. Fields you leave out keep their value. An empty text clears an optional one.",
                new List<McpParameter>
                {
                    McpParameter.Id("subjectId", "Subject, from waffle_enumerate_subjects."),
                    McpParameter.Text("name", "Name for people.", 128),
                    McpParameter.Text("description", "What it is for.", 1024),
                    McpParameter.Choice("access", "How it is reached: api for a model endpoint, harness for an agent program, command for a program that reads a prompt.", Enum.GetValues<SubjectAccessEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Choice("provider", "API style of the endpoint. Needed for api.", ApiProviderNames.All.ToArray()),
                    McpParameter.Text("endpoint", "Address of the endpoint, such as http://192.0.2.10:11434. With ollama, a path other than /v1 is that of Ollama's own API, as behind a gateway. Default: the public one of the provider.", 2048),
                    McpParameter.Text("model", "Model name as the endpoint knows it. waffle_list_models lists them.", 256),
                    McpParameter.Choice("auth", "How the key is sent. default is the way of the provider.", _Auths),
                    McpParameter.Text("authHeader", "Name of the header that holds the key, with auth header.", 128),
                    McpParameter.Id("secretId", "Stored secret with the key, from waffle_enumerate_secrets. A key itself is never an argument here.", false),
                    McpParameter.Text("keyReference", "Where a runner finds the key on its own computer, such as env:NAME.", 256),
                    McpParameter.Map("headers", "Extra headers. Headers that hold keys go into headerSecrets.", 32, 1024),
                    McpParameter.Map("headerSecrets", "Headers that hold keys, with the id of the stored secret for each.", 32, 64),
                    McpParameter.Whole("timeoutSeconds", "Longest wait for one answer, in seconds.", 1, 3600),
                    McpParameter.Flag("enableTools", "Whether tests may offer tools to the model."),
                    McpParameter.Text("harness", "Agent program, for harness, such as claude-code.", 64),
                    McpParameter.Text("command", "Command line, for command.", 4096),
                    McpParameter.Text("hardware", "What the model runs on, such as NVIDIA GB10. Each run keeps it. A known service, such as Ollama Cloud, is named without it.", 128),
                    McpParameter.Flag("runnerOnly", "Whether only a runner may call it, not the server."),
                    McpParameter.Number("inputPricePerMillionTokens", "US dollars for 1,000,000 input tokens.", 0, 1000000),
                    McpParameter.Number("outputPricePerMillionTokens", "US dollars for 1,000,000 output tokens.", 0, 1000000),
                    McpParameter.Map("labels", "Names and values to find it by.", 32, 1024),
                    McpParameter.Flag("active", "Whether new runs can use it.")
                },
                async call => McpShape.Object(await call.Services.Subjects.UpdateSubjectAsync(call.Caller, call.Id("subjectId"), call.To<SubjectRequest>("subjectId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.EndpointBlocked }
            };
            yield return new McpTool(_Group, "waffle_list_models", "List the models of an endpoint", RoleEnum.TenantAdministrator,
                "Asks an endpoint which models it has, up to 1,000. Give subjectId for a stored subject, or provider and endpoint for an address that is not stored yet. Stores nothing and uses no tokens.",
                new List<McpParameter>
                {
                    McpParameter.Id("subjectId", "Stored subject whose endpoint to ask. Goes with search alone.", false),
                    McpParameter.Choice("provider", "API style of the endpoint.", ApiProviderNames.All.ToArray()),
                    McpParameter.Text("endpoint", "Address of the endpoint. With ollama, a path other than /v1 is that of Ollama's own API, as behind a gateway.", 2048),
                    McpParameter.Choice("auth", "How the key is sent. default is the way of the provider.", _Auths),
                    McpParameter.Text("authHeader", "Name of the header that holds the key, with auth header.", 128),
                    McpParameter.Id("secretId", "Stored secret with the key.", false),
                    McpParameter.Text("search", "Text that must appear in the name of the model, ignoring case.", 256),
                    McpParameter.Id("tenantId", "Tenant of the secret. Only a system administrator of a server with several tenants needs it, without subjectId.", false)
                },
                ModelsAsync)
            {
                CallsModel = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.SubjectInvalid, ErrorCodes.EndpointBlocked, ErrorCodes.EndpointFailed }
            };
            yield return new McpTool(_Group, "waffle_create_judge", "Create a judge", RoleEnum.TenantAdministrator,
                "Makes a judge from a subject. A judge grades the few checks that code cannot decide. Use a strong model that is not evaluated itself.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name for people.", 128, true),
                    McpParameter.Text("description", "What it is for.", 1024),
                    McpParameter.Id("subjectId", "Subject that judges, from waffle_enumerate_subjects."),
                    McpParameter.Text("family", "Family of the model. A judge should not judge its own family.", 64),
                    McpParameter.Number("kappa", "Measured agreement with people, as Cohen's kappa.", -1, 1),
                    McpParameter.Whole("maxTokens", "Most output tokens of one judgement.", 16, 100000),
                    McpParameter.Whole("maxRetries", "Repeats after an answer that cannot be read.", 0, 20),
                    McpParameter.Flag("active", "Whether new runs can use it.")
                },
                async call => McpShape.Object(await call.Services.Subjects.CreateJudgeAsync(call.Caller, call.To<JudgeRequestBody>(), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict }
            };
            yield return new McpTool(_Group, "waffle_update_judge", "Change a judge", RoleEnum.TenantAdministrator,
                "Changes a judge. Scores from before stay. Fields you leave out keep their value. An empty text clears an optional one.",
                new List<McpParameter>
                {
                    McpParameter.Id("judgeId", "Judge, from waffle_enumerate_judges."),
                    McpParameter.Text("name", "Name for people.", 128),
                    McpParameter.Text("description", "What it is for.", 1024),
                    McpParameter.Id("subjectId", "Subject that judges, from waffle_enumerate_subjects.", false),
                    McpParameter.Text("family", "Family of the model. A judge should not judge its own family.", 64),
                    McpParameter.Number("kappa", "Measured agreement with people, as Cohen's kappa.", -1, 1),
                    McpParameter.Whole("maxTokens", "Most output tokens of one judgement.", 16, 100000),
                    McpParameter.Whole("maxRetries", "Repeats after an answer that cannot be read.", 0, 20),
                    McpParameter.Flag("active", "Whether new runs can use it.")
                },
                async call => McpShape.Object(await call.Services.Subjects.UpdateJudgeAsync(call.Caller, call.Id("judgeId"), call.To<JudgeRequestBody>("judgeId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict }
            };
            yield return McpLists.Create<RunnerEventFilter, RunnerEvent>(_Group, "waffle_enumerate_runner_events", "List events of a runner",
                "Lists when a runner enrolled, connected, lost its connection or was revoked, newest first.",
                new List<McpParameter> { McpParameter.Id("runnerId", "Runner, from waffle_enumerate_runners."), McpParameter.Text("eventType", "Only this event, such as disconnected.", 128) }.Concat(McpLists.Common(new string[] { "created" }, null)).ToList(),
                new string[] { "runnerId" }, null, null, false,
                (call, filter) => call.Services.Runners.ListEventsAsync(call.Caller, call.Id("runnerId"), filter, call.Token), true, RoleEnum.Viewer);
            yield return McpLists.Create<RunnerEnrollmentFilter, RunnerEnrollment>(_Group, "waffle_enumerate_runner_enrollments", "List enrollments of runners",
                "Lists one-time enrollments of runners: open, used and expired ones. It never returns a token.",
                McpLists.Common(new string[] { "created" }, null),
                Array.Empty<string>(), new string[] { "id", "name", "labels", "expiresUtc", "usedUtc", "runnerId", "createdUtc" }, null, false,
                (call, filter) => call.Services.Runners.ListEnrollmentsAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return new McpTool(_Group, "waffle_enroll_runner", "Enroll a runner", RoleEnum.TenantAdministrator,
                "Makes a one-time token that turns a computer into a runner of this server. The token is returned only here and works once. Give the user the command waffle runner enroll to run on that computer.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the runner.", 128, true),
                    McpParameter.Texts("labels", "Labels that runs can ask for, such as gpu.", 32, 64),
                    McpParameter.Whole("expiresMinutes", "Minutes until the token expires.", 1, 1440),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                async call => McpShape.Object(await call.Services.Runners.EnrollAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<RunnerEnrollmentRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_revoke_runner", "Revoke a runner", RoleEnum.TenantAdministrator,
                "Takes the access of a runner away for good. Its active runs fail and keep the trials that arrived. Repeat its id in confirm after the user agreed.",
                new List<McpParameter>
                {
                    McpParameter.Id("runnerId", "Runner, from waffle_enumerate_runners."),
                    McpParameter.Confirm("the id of the runner once more")
                },
                RevokeAsync)
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
        }

        private static async Task<JsonObject> ModelsAsync(McpCall call)
        {
            string? id = call.Text("subjectId");
            EnumerationResult<ModelInfo> found;
            if (id != null)
            {
                foreach (string name in new string[] { "provider", "endpoint", "auth", "authHeader", "secretId", "tenantId" }) if (call.Text(name) != null) throw ServerException.Invalid(name, "invalid", "`" + name + "` does not go with `subjectId`.");
                found = await call.Services.Subjects.ListModelsAsync(call.Caller, id, new EnumerationQuery { MaxResults = 1000, Search = call.Text("search") }, call.Token).ConfigureAwait(false);
            }
            else
            {
                if (call.Text("provider") == null) throw ServerException.Invalid("provider", "required", "Give `subjectId`, or `provider` and `endpoint`.");
                found = await call.Services.Subjects.ListEndpointModelsAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<SubjectModelsRequest>("subjectId", "search", "tenantId"), call.Token).ConfigureAwait(false);
            }
            string search = call.Text("search") ?? "";
            JsonArray models = new JsonArray(found.Objects.Select(m => m.Id).Where(m => m.Contains(search, StringComparison.OrdinalIgnoreCase)).Select(m => (JsonNode?)JsonValue.Create(m)).ToArray());
            return new JsonObject { ["count"] = models.Count, ["models"] = models };
        }

        private static async Task<JsonObject> RevokeAsync(McpCall call)
        {
            string id = call.Id("runnerId");
            Runner runner = await call.Services.Runners.ReadAsync(call.Caller, id, call.Token).ConfigureAwait(false);
            call.Confirm(id, "revoke the runner " + runner.Name + " for good" + (runner.ActiveRuns > 0 ? " and fail its active runs" : ""));
            return McpShape.Object(await call.Services.Runners.RevokeAsync(call.Caller, id, call.Token).ConfigureAwait(false));
        }
    }
}
