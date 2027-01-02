namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// Tools for baselines, stored comparisons and numbers over many runs.
    /// </summary>
    internal static class AnalysisAdminTools
    {
        private const string _Group = "Analysis";

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return McpLists.Create<BaselineFilter, Baseline>(_Group, "waffle_enumerate_baselines", "List baselines",
                "Lists baselines: runs with a name that later runs are compared with.",
                new List<McpParameter> { McpParameter.Id("runId", "Only baselines of this run.", false), McpParameter.Id("subjectId", "Only baselines of this subject.", false) }.Concat(McpLists.Common(new string[] { "created", "name" }, "the name or description")).ToList(),
                Array.Empty<string>(), null, "Pass an id as baselineId to waffle_compare_runs.", false,
                (call, filter) => call.Services.Analysis.ListBaselinesAsync(call.Caller, filter, call.Token), false, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_create_baseline", "Create a baseline", RoleEnum.TenantAdministrator,
                "Makes a run the baseline that later runs are compared with. A run that is a baseline cannot be deleted.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the baseline.", 128, true),
                    McpParameter.Text("description", "What it stands for.", 1024),
                    McpParameter.Id("runId", "Run with results, from waffle_enumerate_runs.")
                },
                async call => McpShape.Object(await call.Services.Analysis.CreateBaselineAsync(call.Caller, call.To<BaselineRequest>(), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict }
            };
            yield return new McpTool(_Group, "waffle_update_baseline", "Change a baseline", RoleEnum.TenantAdministrator,
                "Renames a baseline or points it to another run. Comparisons from before stay. Fields you leave out keep their value. An empty text clears an optional one.",
                new List<McpParameter>
                {
                    McpParameter.Id("baselineId", "Baseline, from waffle_enumerate_baselines."),
                    McpParameter.Text("name", "Name of the baseline.", 128),
                    McpParameter.Text("description", "What it stands for.", 1024),
                    McpParameter.Id("runId", "Run with results.", false)
                },
                async call => McpShape.Object(await call.Services.Analysis.UpdateBaselineAsync(call.Caller, call.Id("baselineId"), call.To<BaselineRequest>("baselineId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict }
            };
            yield return McpLists.Create<ComparisonFilter, Comparison>(_Group, "waffle_enumerate_comparisons", "List comparisons",
                "Lists stored comparisons of two runs, and whether each found a regression.",
                new List<McpParameter> { McpParameter.Id("baselineRunId", "Only comparisons with this run.", false), McpParameter.Id("candidateRunId", "Only comparisons of this run.", false), McpParameter.Flag("regression", "Only comparisons that found a regression, or only ones that did not.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the name")).ToList(),
                Array.Empty<string>(), new string[] { "id", "name", "baselineRunId", "candidateRunId", "baselineId", "tolerance", "regression", "result", "createdUtc" }, "waffle_get_comparison returns the changes of each dimension.", false,
                (call, filter) => call.Services.Analysis.ListComparisonsAsync(call.Caller, filter, call.Token), false, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_update_comparison", "Rename a comparison", RoleEnum.TenantAdministrator,
                "Renames a stored comparison. For other runs or another tolerance, make a new one with waffle_compare_runs.",
                new List<McpParameter>
                {
                    McpParameter.Id("comparisonId", "Comparison, from waffle_enumerate_comparisons."),
                    McpParameter.Text("name", "New name.", 256, true)
                },
                async call => McpShape.Small(McpShape.Object(await call.Services.Analysis.UpdateComparisonAsync(call.Caller, call.Id("comparisonId"), call.To<ComparisonRequest>("comparisonId"), call.Token).ConfigureAwait(false)), new string[] { "id", "name", "baselineRunId", "candidateRunId", "updatedUtc" }))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict }
            };
            yield return new McpTool(_Group, "waffle_get_analytics", "Get scores, speed or use over many runs", RoleEnum.Viewer,
                "Returns numbers over many runs: scores has the score of each dimension in each run, newest first. latency has answer times by model in milliseconds. usage has tokens, requests and cost by model or day. To rank models, use waffle_get_leaderboard.",
                new List<McpParameter>
                {
                    McpParameter.Choice("what", "Numbers to return.", new string[] { "scores", "latency", "usage" }, null, true),
                    McpParameter.Id("subjectId", "Only runs of this subject.", false),
                    McpParameter.Text("model", "Only this model name.", 256),
                    McpParameter.Text("hardware", "Only runs whose model ran on this, such as NVIDIA GB10 or Ollama Cloud.", 128),
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Choice("groupBy", "How to group usage. Default: model.", new string[] { "model", "day" }),
                    McpParameter.Time("createdAfterUtc", "Only runs stored at or after this time."),
                    McpParameter.Time("createdBeforeUtc", "Only runs stored before this time.")
                }.Concat(McpLists.Paging()).ToList(), AnalyticsAsync)
            {
                IsList = true, Errors = new List<string> { ErrorCodes.InvalidContinuationToken }
            };
        }

        private static async Task<JsonObject> AnalyticsAsync(McpCall call)
        {
            string what = call.Id("what");
            if (what != "usage" && call.Text("groupBy") != null) throw ServerException.Invalid("groupBy", "invalid", "`groupBy` goes with usage alone.");
            AnalyticsFilter filter = call.To<AnalyticsFilter>("what");
            if (what == "scores") return McpShape.Page(await call.Services.Analysis.ScoresAsync(call.Caller, filter, call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(ScorePoint)), "Compare only scores with the same selectionHash.");
            if (what == "latency") return McpShape.Page(await call.Services.Analysis.LatencyAsync(call.Caller, filter, call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(LatencyGroup)), null);
            return McpShape.Page(await call.Services.Analysis.UsageAsync(call.Caller, filter, call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(UsageGroup)), null);
        }
    }
}
