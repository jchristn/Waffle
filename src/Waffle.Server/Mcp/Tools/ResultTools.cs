namespace Waffle.Server.Mcp.Tools
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Tools that read the results of a run.
    /// </summary>
    internal static class ResultTools
    {
        /// <summary>
        /// Fields that describe a dimension in a list.
        /// </summary>
        public static IReadOnlyList<string> DimensionFields { get; } = new List<string> { "dimension", "name", "score", "low", "high", "cases", "trials", "checksPassed", "checksTotal", "checksNotGraded", "errors", "notApplicable", "confidence" };

        /// <summary>
        /// Fields that describe a case in a list.
        /// </summary>
        public static IReadOnlyList<string> CaseFields { get; } = new List<string> { "id", "caseKey", "template", "dimension", "subDimension", "kind", "status", "reason", "score", "passAll", "trialCount", "errorCount" };

        private const string _Group = "Results";
        private static readonly string[] _Run = new string[] { "runId" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            McpParameter run = McpParameter.Id("runId", "Run, from waffle_enumerate_runs.");
            yield return new McpTool(_Group, "waffle_get_run_summary", "Summarize a run", RoleEnum.Viewer,
                "Returns the result of a run on one page: state, overall score with its 95% interval, the score and confidence of every dimension, strengths, weaknesses, warnings and usage. Start here to answer how a model did.",
                new List<McpParameter> { run }, async call =>
                {
                    Run item = await call.Services.Runs.ReadAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
                    EnumerationResult<RunDimension> dimensions = await call.Services.Results.ListAsync(call.Caller, call.Services.Database.RunDimensions, item.Id, new RunDimensionFilter { MaxResults = McpLists.MaxPage }, call.Token).ConfigureAwait(false);
                    JsonObject ret = new JsonObject
                    {
                        ["run"] = McpShape.Small(McpShape.Object(item), RunTools.Fields),
                        ["dimensions"] = McpShape.Small(dimensions.Objects, DimensionFields),
                        ["strengths"] = McpShape.First(item.Strengths, 10),
                        ["weaknesses"] = McpShape.First(item.Weaknesses, 10),
                        ["warnings"] = McpShape.First(item.Warnings, 10),
                        ["nextStep"] = dimensions.Objects.Count > 0 ? "waffle_explain_score with a dimension shows why it got its score." : "The run has no results yet. waffle_get_run shows its state."
                    };
                    return ret;
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return McpLists.Create<RunDimensionFilter, RunDimension>(_Group, "waffle_enumerate_dimension_results", "List dimension results",
                "Lists the result of a run for each dimension: score, interval, cases, checks, confidence label and the reasons for it.",
                new List<McpParameter>
                {
                    run,
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Choice("confidence", "Only this confidence label.", new string[] { "high", "medium", "low", "insufficient" })
                }.Concat(McpLists.Common(new string[] { "position", "name", "score", "created" }, null)).ToList(), _Run,
                DimensionFields.Concat(new string[] { "confidenceReasons", "trialAgreement", "paraphraseSpread" }).ToList(), "waffle_explain_score shows sub-dimensions and failed checks.", false,
                (call, filter) => call.Services.Results.ListAsync(call.Caller, call.Services.Database.RunDimensions, call.Id("runId"), filter, call.Token), true);
            yield return McpLists.Create<RunCaseFilter, RunCase>(_Group, "waffle_enumerate_cases", "List cases",
                "Lists the cases of a run with their scores. For the worst cases of a dimension, give dimension, ordering scoreAscending and maxScore 0.99.",
                new List<McpParameter>
                {
                    run,
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Text("subDimension", "Only this sub-dimension id.", 128),
                    McpParameter.Text("template", "Only this template id.", 256),
                    McpParameter.Text("caseKey", "Only this case key. It is the same in every run with the same seed.", 512),
                    McpParameter.Choice("kind", "Only this kind.", new string[] { "trap", "control", "standard" }),
                    McpParameter.Text("status", "Only this status, such as graded, notApplicable or notRun.", 64),
                    McpParameter.Number("minScore", "Only cases with at least this score.", 0, 1),
                    McpParameter.Number("maxScore", "Only cases with at most this score.", 0, 1),
                    McpParameter.Flag("passAll", "Only cases in which every trial passed, or only ones in which one did not.")
                }.Concat(McpLists.Common(new string[] { "position", "score", "duration", "tokens", "name", "created" }, "the case key or template")).ToList(), _Run,
                CaseFields, "waffle_get_case returns every field of a case, waffle_enumerate_trials with caseId its trials.", false,
                (call, filter) => call.Services.Results.ListAsync(call.Caller, call.Services.Database.RunCases, call.Id("runId"), filter, call.Token), true);
            yield return new McpTool(_Group, "waffle_get_case", "Get a case", RoleEnum.Viewer,
                "Returns one case with its generated parameters, score, counts and usage.",
                new List<McpParameter> { McpParameter.Id("caseId", "Case, by the id field from waffle_enumerate_cases. The caseKey is something else.") },
                async call =>
                {
                    JsonObject ret = McpShape.Object(await call.Services.Results.ReadAsync(call.Caller, call.Services.Database.RunCases, "case", call.Id("caseId"), call.Token).ConfigureAwait(false));
                    ret["nextStep"] = "waffle_enumerate_trials with this runId and caseId lists its trials.";
                    return ret;
                })
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return McpLists.Create<TrialFilter, Trial>(_Group, "waffle_enumerate_trials", "List trials",
                "Lists the trials of a run: single attempts at a case, with score, time, tokens and error.",
                new List<McpParameter>
                {
                    run,
                    McpParameter.Id("caseId", "Only trials of this case, by the id field of the case.", false),
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Text("subDimension", "Only this sub-dimension id.", 128),
                    McpParameter.Text("template", "Only this template id.", 256),
                    McpParameter.Choice("status", "Only this status.", new string[] { "graded", "error", "notApplicable", "notRun" }),
                    McpParameter.Number("minScore", "Only trials with at least this score.", 0, 1),
                    McpParameter.Number("maxScore", "Only trials with at most this score.", 0, 1),
                    McpParameter.Text("errorClass", "Only this kind of error, from waffle_enumerate_errors.", 128)
                }.Concat(McpLists.Common(new string[] { "position", "score", "duration", "tokens", "created" }, "the case key, template or error")).ToList(), _Run,
                new string[] { "id", "caseId", "caseKey", "trialNumber", "status", "score", "durationMs", "inputTokens", "outputTokens", "checksPassed", "checksTotal", "errorClass", "error", "contentWithheld" },
                "waffle_get_trial returns one trial with its checks.", true,
                (call, filter) => call.Services.Results.ListAsync(call.Caller, call.Services.Database.Trials, call.Id("runId"), filter, call.Token), true);
            yield return new McpTool(_Group, "waffle_get_trial", "Get a trial", RoleEnum.Viewer,
                "Returns one trial with its timing and usage, and its checks with the evidence for each. Long evidence is cut.",
                new List<McpParameter>
                {
                    McpParameter.Id("trialId", "Trial, from waffle_enumerate_trials."),
                    McpParameter.Choice("checkStatus", "Only checks with this status.", new string[] { "passed", "failed", "notGraded" })
                }.Concat(McpLists.Paging()).ToList(), async call =>
                {
                    Trial trial = await call.Services.Results.ReadAsync(call.Caller, call.Services.Database.Trials, "trial", call.Id("trialId"), call.Token).ConfigureAwait(false);
                    CheckFilter filter = new CheckFilter { TrialId = trial.Id, Status = call.Text("checkStatus"), MaxResults = (int)call.Whole("maxResults"), Skip = (int)call.Whole("skip"), ContinuationToken = call.Text("continuationToken") };
                    EnumerationResult<Check> checks = await call.Services.Results.ListAsync(call.Caller, call.Services.Database.Checks, trial.RunId, filter, call.Token).ConfigureAwait(false);
                    JsonObject ret = new JsonObject
                    {
                        ["trial"] = McpShape.Object(trial),
                        ["checks"] = McpShape.Page(checks, AnalysisTools.CheckFields, null),
                        ["nextStep"] = "waffle_enumerate_requests and waffle_enumerate_tool_calls with this trialId show what happened, when the run recorded it."
                    };
                    return ret;
                })
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidContinuationToken }
            };
            yield return McpLists.Create<PerformanceSummaryFilter, PerformanceSummary>(_Group, "waffle_get_performance", "Get performance results",
                "Returns the speed measurements of a run: median, mean, percentiles and spread for each probe, workload, metric and concurrency. p95 needs 20 samples and p99 needs 100, otherwise they are left out. Runs have them when their performance step ran: name it in `steps` of waffle_start_run, or use a profile that turns it on. Other runs give an empty list. waffle_get_performance_overview returns suggested timeouts, the context size and what was skipped.",
                new List<McpParameter>
                {
                    run,
                    McpParameter.Choice("probe", "Only this probe.", new string[] { "latency", "throughput", "inputScaling", "concurrency", "contextWindow", "cached" }),
                    McpParameter.Text("workload", "Only this workload.", 128),
                    McpParameter.Text("metric", "Only this measurement.", 128)
                }, _Run, new string[] { "probe", "workload", "metric", "unit", "concurrency", "sampleCount", "failureCount", "minimum", "median", "mean", "maximum", "standardDeviation", "p95", "p99" }, null, false,
                (call, filter) => call.Services.Results.ListAsync(call.Caller, call.Services.Database.PerformanceSummaries, call.Id("runId"), filter, call.Token), true);
            yield return new McpTool(_Group, "waffle_get_performance_overview", "Get performance overview", RoleEnum.Viewer,
                "Returns what the performance step of a run found besides its statistics: whether it is complete and why not, suggested timeouts, the context size the endpoint reports, the effect of its prompt cache, usage, and each workload with its failures or the reason it was skipped. measured is false when the run measured nothing. The numbers never change a score.",
                new List<McpParameter> { run },
                async call =>
                {
                    JsonObject ret = McpShape.Object(await call.Services.Results.PerformanceAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false));
                    ret["nextStep"] = "waffle_get_performance with this runId returns medians, percentiles and spread.";
                    return ret;
                })
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.ContentExpired }
            };
            yield return McpLists.Create<TaskResultFilter, TaskResult>(_Group, "waffle_enumerate_task_results", "List pack task results",
                "Lists the results of task pack tasks in a run, with outcome, score and explanation. The server does not run packs itself, so its own runs give an empty list.",
                new List<McpParameter>
                {
                    run,
                    McpParameter.Text("packName", "Only this pack.", 128),
                    McpParameter.Text("task", "Only this task id.", 256),
                    McpParameter.Choice("outcome", "Only this outcome.", new string[] { "passed", "failed", "couldNotRun", "notGraded" })
                }.Concat(McpLists.Common(new string[] { "created", "name", "score" }, "the task id")).ToList(), _Run,
                new string[] { "id", "packName", "task", "trialNumber", "outcome", "score", "reason", "durationMs", "trialId" }, "waffle_get_trial with the trialId returns the checks.", true,
                (call, filter) => call.Services.Results.ListAsync(call.Caller, call.Services.Database.TaskResults, call.Id("runId"), filter, call.Token), true);
        }
    }
}
