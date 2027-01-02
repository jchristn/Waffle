namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Tools that plan, start, follow and stop runs.
    /// </summary>
    internal static class RunTools
    {
        /// <summary>
        /// Fields that describe a run in a list or after an action.
        /// </summary>
        public static IReadOnlyList<string> Fields { get; } = new List<string> { "id", "name", "state", "source", "subjectId", "subjectName", "model", "hardware", "overallScore", "overallLow", "overallHigh", "trialCount", "completedTrials", "errorCount", "packTrials", "completedPackTrials", "passedPackTrials", "inputTokens", "outputTokens", "estimatedCostUsd", "judgeRequests", "judgeInputTokens", "judgeOutputTokens", "judgeCostUsd", "totalRequests", "totalRequestsWithoutJudge", "totalTokens", "totalTokensWithoutJudge", "totalCostUsd", "totalCostWithoutJudgeUsd", "tokensPerSecond", "complete", "incompleteReason", "resume", "errorCode", "startedUtc", "completedUtc", "createdUtc" };

        private const string _Group = "Runs";
        private static readonly string[] _Standard = new string[] { "default" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_plan_run", "Plan a run", RoleEnum.TenantAdministrator,
                "Works out what a run would do without starting it: cases and trials for each dimension, estimated requests, tokens and cost, those of the judge, the performance step and the trials of task packs apart, warnings, limits, and which executors can take it. Sends nothing to the model. Call it before waffle_start_run and show the estimate to the user.",
                Request(), async call =>
                {
                    RunPlanResponse plan = await call.Services.Runs.PlanAsync(call.Caller, Read(call), call.Token).ConfigureAwait(false);
                    JsonObject ret = Describe(plan);
                    ret["nextStep"] = Limited(plan) ? "waffle_start_run with the same arguments starts this run." : "waffle_start_run needs a limit. Add maxTokens" + Suggested(plan) + ", or maxCostUsd when the subject has prices.";
                    return ret;
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.ProfileInvalid, ErrorCodes.SelectionInvalid }
            };
            yield return new McpTool(_Group, "waffle_start_run", "Start a run", RoleEnum.TenantAdministrator,
                "Starts an evaluation and returns at once with its run id. It sends many requests to the model and can cost money, so it needs a limit: give maxTokens or maxCostUsd, or a profile that sets one. maxCostUsd needs a subject with prices. Plan the run first and get the user's agreement to the estimate. Give an idempotencyKey so that a repeated call returns the first run instead of starting another. Follow the run with waffle_get_run.",
                Request().Append(McpParameter.Text("idempotencyKey", "Your own text that names this request. Repeating the call with the same key and arguments returns the first run.", 128)).ToList(), StartAsync)
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.ProfileInvalid, ErrorCodes.SelectionInvalid, ErrorCodes.IdempotencyMismatch, ErrorCodes.NoExecutor }, Changes = true, CallsModel = true
            };
            yield return new McpTool(_Group, "waffle_get_run", "Get a run", RoleEnum.Viewer,
                "Returns one run with every field: state, progress, scores, counts, usage, limits, warnings, environment. While a run is queued or running, call it again after some seconds. The states completed, incomplete, failed and cancelled are final unless the run is resumed.",
                new List<McpParameter> { McpParameter.Id("runId", "Run, from waffle_enumerate_runs or waffle_start_run.") },
                async call =>
                {
                    Run run = await call.Services.Runs.ReadAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
                    JsonObject ret = McpShape.Object(run);
                    ret["nextStep"] = Next(run);
                    return ret;
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_get_run_request", "Get the request of a run", RoleEnum.Viewer,
                "Returns the request that starts the same run again, to change it first. The fields are arguments of waffle_plan_run and waffle_start_run, except profile: a profile that was changed or deleted since the run comes there as the document it was. steps says what the run did. Subjects, suites and packs it names can be gone by now. An import or a repeated judging has no request.",
                new List<McpParameter> { McpParameter.Id("runId", "Run that was started on this server, from waffle_enumerate_runs.") },
                async call =>
                {
                    RunRequest request = await call.Services.Runs.ReadRequestAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
                    JsonObject ret = McpShape.Object(request);
                    // So that the rest can be given to waffle_start_run as it is. It has no argument for a profile document.
                    foreach (string empty in ret.Where(f => f.Value == null).Select(f => f.Key).ToList()) ret.Remove(empty);
                    ret["nextStep"] = request.Profile == null ? "waffle_plan_run with these arguments, changed as needed, shows what the new run would do." : "The profile was changed or deleted since. No tool takes the document in profile: leave it out and give what you need of it in settings, or start the run in the dashboard or with REST.";
                    return ret;
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
            yield return McpLists.Create<RunFilter, Run>(_Group, "waffle_enumerate_runs", "List runs",
                "Lists runs with state, scores and usage, newest first. ordering activeDescending puts the runs that have not ended first. Filter by subject, model, state, score or label.",
                new List<McpParameter>
                {
                    McpParameter.Choice("state", "Only runs in this state.", Enum.GetValues<RunStateEnum>().Select(s => ServerJson.EnumText(s)).ToList()),
                    McpParameter.Choice("stateGroup", "Only runs that have not ended (open), or that failed or are incomplete (unsuccessful).", Enum.GetValues<RunStateGroupEnum>().Select(s => ServerJson.EnumText(s)).ToList()),
                    McpParameter.Choice("source", "Only runs with results from here.", Enum.GetValues<RunSourceEnum>().Select(s => ServerJson.EnumText(s)).ToList()),
                    McpParameter.Id("subjectId", "Only runs of this subject.", false),
                    McpParameter.Id("parentRunId", "Only clones and replays of this run.", false),
                    McpParameter.Text("provider", "Only this provider.", 128),
                    McpParameter.Text("model", "Only this model name.", 256),
                    McpParameter.Text("hardware", "Only runs whose model ran on this, such as NVIDIA GB10 or Ollama Cloud.", 128),
                    McpParameter.Text("configurationHash", "Only runs with these result settings. Runs with one hash can be compared directly.", 128),
                    McpParameter.Number("minOverallScore", "Only runs with at least this overall score.", 0, 1),
                    McpParameter.Number("maxOverallScore", "Only runs with at most this overall score.", 0, 1),
                    McpParameter.Flag("complete", "Only runs in which every planned trial ran, or only ones that miss trials."),
                    McpParameter.Text("labelName", "Only runs with this label.", 128),
                    McpParameter.Text("labelValue", "Only runs whose label labelName has this value.", 256)
                }.Concat(McpLists.Common(new string[] { "created", "name", "score", "duration", "tokens", "cost", "started", "active" }, "the name, model or subject name")).ToList(), Array.Empty<string>(),
                Fields, "waffle_get_run_summary returns the scores of a run, waffle_get_run every field.", false,
                (call, filter) => call.Services.Runs.ListAsync(call.Caller, filter, call.Token));
            yield return Action("waffle_pause_run", "Pause a run", "Pauses a waiting or running run. Trials in progress finish and no new ones start. waffle_resume_run continues it.",
                (runs, caller, id, token) => runs.PauseAsync(caller, id, token), new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState });
            yield return Action("waffle_resume_run", "Resume a run", "Continues a paused, incomplete, failed or cancelled run with the limits it was started with. Finished trials are kept, unless resume.startsOver of the run is true. When errors had ended the run, its errored trials run again: trialsToRepeat says how many. It sends requests to the model again, so ask the user first.",
                (runs, caller, id, token) => runs.ResumeAsync(caller, id, token), new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState, ErrorCodes.NoExecutor }, true);
            yield return Action("waffle_cancel_run", "Cancel a run", "Stops a run that has not ended. Finished trials are kept, and waffle_resume_run can continue it.",
                (runs, caller, id, token) => runs.CancelAsync(caller, id, token), new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }, false, true);
        }

        private static List<McpParameter> Request()
        {
            return new List<McpParameter>
            {
                McpParameter.Id("subjectId", "Subject to evaluate, from waffle_enumerate_subjects."),
                McpParameter.Id("judgeId", "Judge for checks that code cannot decide, from waffle_enumerate_judges. Default: none.", false),
                McpParameter.Id("profileId", "Run profile, from waffle_enumerate_profiles. Default: none.", false),
                McpParameter.Choice("factoryTests", "Tests that ship with Waffle: with the changes of your tenant, or the originals. Only runs with the same changes are ranked with each other. Default: with the changes, when there are any.", Enum.GetValues<FactoryTestsEnum>().Select(f => ServerJson.EnumText(f)).ToList()),
                McpParameter.Texts("steps", "Steps to run: behavior for the cases, performance for speed measurements, packs for the task packs in packIds. Only behavior gives scores. packs alone runs just the packs. A harness cannot be measured. Default: behavior, performance when the profile turns it on, and packs when packIds names some.", 3, 16),
                McpParameter.Texts("selection", "Dimension ids, group names or template ids to run. Default: the selection of the profile, otherwise quick, as in waffle run. all runs every dimension. An empty list is refused.", 500, 256),
                McpParameter.Whole("maxTokens", "Stop when the run has used this many input and output tokens, those of the judge included unless settings.limits.includeJudge is false.", 1, 9000000000000000),
                McpParameter.Number("maxCostUsd", "Stop when the run has cost this many US dollars, the judge included unless settings.limits.includeJudge is false. Needs a subject with prices.", 0.000001m, 1000000000m),
                McpParameter.Json("settings", "Run settings that replace those of the profile, such as {\"trials\": 1, \"minCases\": 5}. waffle_resolve_profile lists the names. A telemetryLevel above the server setting runs.telemetryLevel is refused with validationFailed."),
                McpParameter.Texts("suiteIds", "Stored suites to use beside the built-in ones.", 32, 64),
                McpParameter.Texts("packIds", "Task packs to run. They need a runner, the server does not run them.", 32, 64),
                McpParameter.Choice("executor", "Where to run it.", new string[] { "automatic", "server", "runner" }, "automatic"),
                McpParameter.Id("runnerId", "Runner to use.", false),
                McpParameter.Texts("runnerLabels", "Labels a runner must have.", 32, 64),
                McpParameter.Text("name", "Name of the run. Default: made from the subject and selection.", 256),
                McpParameter.Map("labels", "Your own labels, to find the run again.", 32, 256)
            };
        }

        private static RunRequest Read(McpCall call)
        {
            RunRequest ret = call.To<RunRequest>("maxTokens", "maxCostUsd");
            JsonObject settings = call.Arguments["settings"]?.DeepClone() as JsonObject ?? new JsonObject();
            bool changed = false;
            foreach (string name in new string[] { "maxTokens", "maxCostUsd" })
            {
                JsonNode? limit = call.Arguments[name];
                if (limit == null) continue;
                if (settings["limits"] == null) settings["limits"] = new JsonObject();
                if (settings["limits"] is not JsonObject limits) throw ServerException.Invalid("settings", "invalid", "`settings.limits` must be a JSON object.");
                if (limits[name] != null) throw ServerException.Invalid(name, "invalid", "Give `" + name + "` or `settings.limits." + name + "`, not both.");
                limits[name] = limit.DeepClone();
                changed = true;
            }
            if (changed) ret.Settings = JsonSerializer.SerializeToElement(settings, ServerJson.Options);
            return ret;
        }

        private static async Task<JsonObject> StartAsync(McpCall call)
        {
            RunPlanResponse plan = await call.Services.Runs.PlanAsync(call.Caller, Read(call), call.Token).ConfigureAwait(false);
            if (!Limited(plan))
            {
                ServerException error = new ServerException(ErrorCodes.ValidationFailed, "This run has no limit that can stop it, so it was not started. It would use about " + Tokens(plan) + " tokens in " + (plan.EstimatedRequests + plan.EstimatedJudgeRequests + (plan.Performance?.EstimatedRequests ?? 0)) + " requests.");
                string rule = "Give `maxTokens`" + Suggested(plan) + (plan.EstimatedCostUsd == null ? ". `maxCostUsd` cannot be used here, because the subject has no prices." : ", or `maxCostUsd`.");
                throw error.Field("maxTokens", "required", rule).With("estimatedTokens", Tokens(plan).ToString(System.Globalization.CultureInfo.InvariantCulture)).With("estimatedCostUsd", Cost(plan)?.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            RunCreated created = await call.Services.Runs.CreateAsync(call.Caller, Read(call), call.Token).ConfigureAwait(false);
            JsonObject estimate = Describe(plan);
            estimate.Remove("executors");
            estimate.Remove("settings");
            return new JsonObject
            {
                ["runId"] = created.Run.Id,
                ["repeated"] = created.Repeated,
                ["run"] = McpShape.Small(McpShape.Object(created.Run), Fields),
                ["estimate"] = estimate,
                ["nextStep"] = created.Repeated ? "This key was used before, so nothing new was started. waffle_get_run returns the run." : "waffle_get_run with this runId returns the progress."
            };
        }

        private static JsonObject Describe(RunPlanResponse plan)
        {
            JsonObject ret = McpShape.Object(plan);
            // The full list is long and mostly standard values.
            ret.Remove("settings");
            // Whether the judge counts says nothing where there is no limit.
            HashSet<string> limited = plan.Settings.Where(s => s.Value != null && s.Name.StartsWith("limits.max", StringComparison.Ordinal)).Select(s => s.Step).ToHashSet(StringComparer.Ordinal);
            ret["limits"] = Settings(plan, s => s.Name.StartsWith("limits.", StringComparison.Ordinal) && limited.Contains(s.Step));
            ret["settings"] = Settings(plan, s => !s.Name.StartsWith("limits.", StringComparison.Ordinal) && !_Standard.Contains(s.Origin, StringComparer.OrdinalIgnoreCase));
            return ret;
        }

        private static JsonArray Settings(RunPlanResponse plan, Func<ResolvedSetting, bool> which)
        {
            return McpShape.Small(plan.Settings.Where(s => s.Value != null && which(s)).Take(200), new List<string> { "step", "name", "value", "unit", "origin" });
        }

        private static bool Limited(RunPlanResponse plan)
        {
            bool cases = (plan.Performance == null && plan.Packs == null) || !plan.Settings.Any(s => s.Step == "behavior" && s.Name == "enabled" && s.Value == "false");
            // A limit of one step does not stop the others.
            return (!cases || Limited(plan, "behavior")) && (plan.Performance == null || Limited(plan, "performance")) && (plan.Packs == null || Limited(plan, "packs"));
        }

        private static bool Limited(RunPlanResponse plan, string step)
        {
            List<string> limits = plan.Settings.Where(s => s.Step == step && s.Value != null).Select(s => s.Name).ToList();
            return limits.Contains("limits.maxTokens") || (limits.Contains("limits.maxCostUsd") && plan.EstimatedCostUsd != null);
        }

        private static long Tokens(RunPlanResponse plan)
        {
            return plan.EstimatedInputTokens + plan.EstimatedOutputTokens + plan.EstimatedJudgeInputTokens + plan.EstimatedJudgeOutputTokens + (plan.Performance?.EstimatedInputTokens ?? 0) + (plan.Performance?.EstimatedOutputTokens ?? 0);
        }

        private static decimal? Cost(RunPlanResponse plan)
        {
            return plan.EstimatedCostUsd == null ? null : plan.EstimatedCostUsd + (plan.Performance?.EstimatedCostUsd ?? 0) + (plan.EstimatedJudgeCostUsd ?? 0);
        }

        private static string Suggested(RunPlanResponse plan)
        {
            // Nobody knows how much an agent will use for a task, so any number would be made up.
            if (plan.Packs != null) return " with room for the tasks of the packs, which the estimate leaves out";
            // Half as much again as the estimate, in whole thousands.
            long estimate = Tokens(plan);
            return ", such as " + ((estimate + (estimate / 2) + 1000) / 1000 * 1000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Next(Run run)
        {
            // Continuing costs more or is not possible, and nothing else says so.
            if (run.Resume?.Reason != null && run.Source != RunSourceEnum.Import) return run.Resume.Reason.Text;
            if (run.State == RunStateEnum.WaitingForRunner) return "The run waits for a runner. waffle_enumerate_runners shows which are online.";
            if (RunStates.Active.Contains(run.State) || RunStates.Waiting.Contains(run.State)) return "Call waffle_get_run again after some seconds to follow it.";
            if (run.State == RunStateEnum.Paused) return "waffle_resume_run continues it.";
            if (run.DimensionCount < 1 && run.State == RunStateEnum.Completed) return "waffle_get_performance returns what it measured, waffle_enumerate_task_results the results of task packs.";
            return run.DimensionCount > 0 ? "waffle_get_run_summary returns its scores, waffle_explain_score the reasons for them." : "It has no results. waffle_enumerate_errors with this runId lists trials that failed.";
        }

        private static McpTool Action(string name, string title, string description, Func<RunService, Caller, string, CancellationToken, Task<Run>> action, IReadOnlyList<string> errors, bool callsModel = false, bool destructive = false)
        {
            return new McpTool(_Group, name, title, RoleEnum.TenantAdministrator, description, new List<McpParameter> { McpParameter.Id("runId", "Run, from waffle_enumerate_runs.") }, async call =>
            {
                Run run = await action(call.Services.Runs, call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
                JsonObject ret = McpShape.Small(McpShape.Object(run), Fields);
                // Only the answer to a resume has it.
                if (run.TrialsToRepeat != null) ret["trialsToRepeat"] = run.TrialsToRepeat;
                ret["nextStep"] = Next(run);
                return ret;
            })
            {
                Errors = errors, Changes = true, CallsModel = callsModel, Destructive = destructive
            };
        }
    }
}
