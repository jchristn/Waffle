namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// Tools that name, repeat and keep runs, and return everything a run recorded.
    /// </summary>
    internal static class RunAdminTools
    {
        private const string _Group = "Runs";
        private static readonly string[] _Changed = new string[] { "id", "name", "hardware", "labels", "state", "pinned", "updatedUtc" };

        /// <summary>
        /// Lists of records by the name of their table.
        /// </summary>
        public static IReadOnlyDictionary<string, Func<McpCall, Task<JsonObject>>> Tables { get; } = new Dictionary<string, Func<McpCall, Task<JsonObject>>>
        {
            { "settings", call => ListAsync<RunSettingFilter, RunSetting>(call, call.Services.Database.RunSettings) },
            { "phases", call => ListAsync<RunPhaseFilter, RunPhase>(call, call.Services.Database.RunPhases) },
            { "events", call => ListAsync<RunEventFilter, RunEvent>(call, call.Services.Database.RunEvents) },
            { "subDimensions", call => ListAsync<RunSubDimensionFilter, RunSubDimension>(call, call.Services.Database.RunSubDimensions) },
            { "checks", call => ListAsync<CheckFilter, Check>(call, call.Services.Database.Checks) },
            { "performance", call => ListAsync<PerformanceSummaryFilter, PerformanceSummary>(call, call.Services.Database.PerformanceSummaries) },
            { "performanceSamples", call => ListAsync<PerformanceSampleFilter, PerformanceSample>(call, call.Services.Database.PerformanceSamples) },
            { "attempts", call => ListAsync<RequestAttemptFilter, RequestAttempt>(call, call.Services.Database.RequestAttempts) },
            { "fileChanges", call => ListAsync<FileChangeFilter, FileChange>(call, call.Services.Database.FileChanges) },
            { "judgeVotes", call => ListAsync<JudgeVoteFilter, JudgeVote>(call, call.Services.Database.JudgeVotes) },
            { "sessions", call => ListAsync<TrialSessionFilter, TrialSession>(call, call.Services.Database.TrialSessions) },
            { "turns", call => ListAsync<TurnFilter, Turn>(call, call.Services.Database.Turns) },
            { "harnessEvents", call => ListAsync<HarnessEventFilter, HarnessEvent>(call, call.Services.Database.HarnessEvents) }
        };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_update_run", "Change the name, hardware or labels of a run", RoleEnum.TenantAdministrator,
                "Changes the name, the hardware or the labels of a run. hardware is what the model ran on. labels replaces all labels. Results stay as they are.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs."),
                    McpParameter.Text("name", "New name.", 256),
                    McpParameter.Text("hardware", "What the model ran on, such as NVIDIA GB10. Empty text removes it.", 128),
                    McpParameter.Map("labels", "Every label of the run.", 32, 1024)
                },
                async call => McpShape.Small(McpShape.Object(await call.Services.Runs.UpdateAsync(call.Caller, call.Id("runId"), call.To<RunUpdateRequest>("runId"), call.Token).ConfigureAwait(false)), _Changed))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_clone_run", "Start a run again", RoleEnum.TenantAdministrator,
                "Starts a new run with the same request, for the same or another subject, with the limits of the first run. It sends requests to the model and can cost money, so ask the user first. To change more, use waffle_get_run_request and waffle_start_run. Imported runs cannot be cloned.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run to repeat, from waffle_enumerate_runs."),
                    McpParameter.Text("name", "Name of the new run.", 256),
                    McpParameter.Id("subjectId", "Another subject to evaluate. Default: the same.", false),
                    McpParameter.Text("idempotencyKey", "Your own text that names this request. Repeating the call with the same key returns the first run.", 128)
                },
                async call => Created(await call.Services.Runs.CloneAsync(call.Caller, call.Id("runId"), call.To<RunCloneRequest>("runId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, CallsModel = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState, ErrorCodes.NoExecutor, ErrorCodes.IdempotencyMismatch }
            };
            yield return new McpTool(_Group, "waffle_replay_run", "Judge a run again", RoleEnum.TenantAdministrator,
                "Starts a run that repeats only the judging over the stored answers of another run, for example with another judge. It sends requests to the judge, not to the evaluated model. Needs captured conversations.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run with stored conversations, from waffle_enumerate_runs."),
                    McpParameter.Id("judgeId", "Judge to use, from waffle_enumerate_judges."),
                    McpParameter.Text("name", "Name of the new run.", 256),
                    McpParameter.Text("idempotencyKey", "Your own text that names this request. Repeating the call with the same key returns the first run.", 128)
                },
                async call => Created(await call.Services.Runs.ReplayAsync(call.Caller, call.Id("runId"), call.To<RunReplayRequest>("runId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, CallsModel = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState, ErrorCodes.NoExecutor, ErrorCodes.IdempotencyMismatch }
            };
            yield return new McpTool(_Group, "waffle_pin_run", "Keep or release the content of a run", RoleEnum.TenantAdministrator,
                "Pins a run, so that retention keeps its captured content and nobody can delete it, or releases it again.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs."),
                    McpParameter.Flag("pinned", "true pins the run, false releases it.", true)
                },
                async call => McpShape.Small(McpShape.Object(await call.Services.Runs.PinAsync(call.Caller, call.Id("runId"), call.Flag("pinned"), call.Token).ConfigureAwait(false)), _Changed))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_get_run_report", "Get the report of a run", RoleEnum.Viewer,
                "Returns the full report of a run as JSON text, in parts. It is long: waffle_get_run_summary and waffle_explain_score answer most questions. The same report can be imported on another server.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs."),
                    McpParameter.Whole("offset", "First byte to return.", 0, Int32.MaxValue, 0),
                    McpParameter.Whole("length", "Most bytes to return.", 4, TraceTools.MaxContent, 16384)
                },
                ReportAsync)
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
            yield return new McpTool(_Group, "waffle_get_run_usage", "Get tokens and cost of a run", RoleEnum.Viewer,
                "Returns requests, tokens and cost of a run, also by dimension, template and purpose, with those of the judge, of speed measurements and of task packs apart.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs.")
                },
                async call => McpShape.Object(await call.Services.Results.UsageAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_enumerate_run_records", "List detailed records of a run", RoleEnum.Viewer,
                "Lists the detailed records of a run that have no list of their own: settings, phases, events, subDimensions, checks, performance, performanceSamples, attempts, fileChanges, judgeVotes, sessions, turns and harnessEvents. A filter that does not go with the table is an error.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs."),
                    McpParameter.Choice("table", "Kind of the records.", Tables.Keys.ToList(), null, true),
                    McpParameter.Id("trialId", "Only this trial. For checks, attempts, fileChanges, judgeVotes, sessions, turns and harnessEvents.", false),
                    McpParameter.Id("caseId", "Only this case. For checks.", false),
                    McpParameter.Text("dimension", "Only this dimension. For subDimensions and checks.", 128),
                    McpParameter.Text("status", "Only this status. For checks and performanceSamples.", 64),
                    McpParameter.Text("severity", "Only this severity. For events.", 64),
                    McpParameter.Text("step", "Only settings of this step. For settings.", 64),
                    McpParameter.Text("name", "Only this setting. For settings.", 256)
                }.Concat(McpLists.Common(new string[] { "position", "created" }, null)).Concat(McpLists.Paging()).ToList(),
                call => Tables[call.Id("table")](call))
            {
                IsList = true, HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidContinuationToken }
            };
            yield return McpLists.Create<EnumerationQuery, TimelineItem>(_Group, "waffle_get_trial_timeline", "Get the timeline of a trial",
                "Lists what happened in a trial in order: requests, tool calls, commands and judging, with start and duration in milliseconds.",
                new List<McpParameter> { McpParameter.Id("trialId", "Trial, from waffle_enumerate_trials.") },
                new string[] { "trialId" }, null, "waffle_get_request, waffle_enumerate_tool_calls and waffle_enumerate_commands have the details.", false,
                (call, filter) => call.Services.Results.TimelineAsync(call.Caller, call.Id("trialId"), filter, call.Token), true, RoleEnum.Viewer);
        }

        private static async Task<JsonObject> ListAsync<TFilter, TItem>(McpCall call, IEntityMethods<TItem> table) where TFilter : EnumerationQuery, new() where TItem : class, IEntity, new()
        {
            TFilter filter = call.ToGiven<TFilter>("table", "runId");
            return McpShape.Page(await call.Services.Results.ListAsync(call.Caller, table, call.Id("runId"), filter, call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(TItem)).Except(new string[] { "tenantId", "runId" }, StringComparer.Ordinal).ToList(), null);
        }

        private static JsonObject Created(RunCreated created)
        {
            return new JsonObject
            {
                ["runId"] = created.Run.Id,
                ["repeated"] = created.Repeated,
                ["run"] = McpShape.Small(McpShape.Object(created.Run), RunTools.Fields),
                ["nextStep"] = "Call waffle_get_run with this runId until the run ends."
            };
        }

        private static async Task<JsonObject> ReportAsync(McpCall call)
        {
            byte[] report = await call.Services.Results.ReportAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
            int offset = (int)Math.Min(call.Whole("offset"), report.Length);
            int length = (int)Math.Min(call.Whole("length"), report.Length - offset);
            JsonObject ret = new JsonObject { ["runId"] = call.Id("runId"), ["contentType"] = "application/json" };
            return TraceTools.Part(ret, report.AsSpan(offset, length).ToArray(), offset, report.Length);
        }
    }
}
