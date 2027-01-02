namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Comparison;
    using Waffle.Ranking;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Comparison = Waffle.Server.Core.Models.Comparison;

    /// <summary>
    /// Tools that compare runs and explain scores.
    /// </summary>
    internal static class AnalysisTools
    {
        // Converted by its text: a cast of the constant gives 0.0200000000000000004163336342 where the compiler runs on Linux.
        private static readonly decimal _Tolerance = Decimal.Parse(ComparisonOptions.DefaultTolerance.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>
        /// Fields that describe a check.
        /// </summary>
        public static IReadOnlyList<string> CheckFields { get; } = new List<string> { "id", "trialId", "caseId", "checkKey", "status", "grader", "judged", "required", "evidence", "expected", "observed", "confidence", "contentWithheld" };

        private const string _Group = "Analysis";
        private static readonly string[] _Header = new string[] { "id", "name", "baselineRunId", "candidateRunId", "baselineId", "tolerance", "regression", "result", "createdUtc" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_compare_runs", "Compare two runs", RoleEnum.TenantAdministrator,
                "Compares the cases two runs share, stores the comparison and returns it: the change of each dimension with its interval, and whether it is a regression. A dimension regressed when its score fell by more than the tolerance and the change is significant. A dimension with uncertain or tooFewCases may have changed: too few cases changed in one direction to tell. neededChanges is the fewest that must. Sends nothing to a model.",
                new List<McpParameter>
                {
                    McpParameter.Id("baselineRunId", "Run to compare with. Give this or baselineId.", false),
                    McpParameter.Id("baselineId", "Stored baseline to compare with, instead of baselineRunId.", false),
                    McpParameter.Id("candidateRunId", "Run under test."),
                    McpParameter.Number("tolerance", "Largest fall of a score that is not a regression.", 0, 1, _Tolerance),
                    McpParameter.Text("name", "Name of the comparison. Default: made from both runs.", 256)
                }, async call =>
                {
                    Comparison item = await call.Services.Analysis.CreateComparisonAsync(call.Caller, call.To<ComparisonRequest>(), call.Token).ConfigureAwait(false);
                    JsonObject ret = Describe(item);
                    ret["dimensions"] = Rows(item, "dimensions");
                    ret["nextStep"] = "waffle_get_comparison with this id returns the sub-dimensions, the cases that changed or the cases only one run has.";
                    return ret;
                })
            {
                Changes = true, Errors = new List<string> { ErrorCodes.ComparisonInvalid }
            };
            yield return new McpTool(_Group, "waffle_get_comparison", "Get a comparison", RoleEnum.Viewer,
                "Returns a stored comparison with one part of its details: the change of each dimension, the change of each sub-dimension, the cases whose score changed with both scores, or the keys of cases that only one run has. In a row, uncertain or tooFewCases means that the comparison shows neither a change nor that nothing changed. Report it that way.",
                new List<McpParameter>
                {
                    McpParameter.Id("comparisonId", "Comparison, from waffle_compare_runs."),
                    McpParameter.Choice("part", "Part to return.", new string[] { "dimensions", "subDimensions", "changedCases", "unmatchedCases" }, "dimensions")
                }.Concat(McpLists.Paging()).ToList(), async call =>
                {
                    Comparison item = await call.Services.Analysis.ReadComparisonAsync(call.Caller, call.Id("comparisonId"), call.Token).ConfigureAwait(false);
                    string part = call.Text("part")!;
                    // A page holds records, so a case key becomes one.
                    List<JsonObject> rows = Rows(item, part).Select(n => n as JsonObject ?? new JsonObject { ["caseKey"] = n?.DeepClone() }).ToList();
                    EnumerationResult<JsonObject> page = McpShape.PageOf(rows, call);
                    JsonObject ret = Describe(item);
                    ret["part"] = part;
                    ret["page"] = McpShape.Page(page, rows.Count < 1 ? Array.Empty<string>() : rows[0].Select(p => p.Key).ToList(), null);
                    return ret;
                })
            {
                IsList = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidContinuationToken }
            };
            yield return new McpTool(_Group, "waffle_get_leaderboard", "Rank the evaluated models", RoleEnum.Viewer,
                "Ranks the models that were evaluated on the same cases. The score is the mean over the dimensions that measure what a model is able to do, or that of one dimension when it is given. A rank is a range, rankFrom to rankTo, because models that share a group cannot be told apart: never name a single best model unless its rankTo is 1. Models are ranked only within their pool, where all scores cover the same dimensions. A model without a rank has reasons, and notMeasured names dimensions it could not be given, which is not a score of 0. smallestDifference is what the runs could find. The score holds for the build and settings in setup. It does not say how safe, fast or good for another task a model is.",
                new List<McpParameter>
                {
                    McpParameter.Text("dimension", "Rank by this dimension id alone, such as instructions.", 128),
                    McpParameter.Text("model", "Only this model name. It keeps the rank it has among all.", 256),
                    McpParameter.Text("hardware", "Only runs whose model ran on this, such as NVIDIA GB10 or Ollama Cloud.", 128),
                    McpParameter.Text("tests", "Runs with these versions of the tests that ship with Waffle: original, or a value from waffle_enumerate_test_sets.", 64),
                    McpParameter.Id("subjectId", "Only runs of this subject.", false)
                }.Concat(McpLists.Paging()).ToList(), async call =>
                    McpShape.Page(await call.Services.Analysis.LeaderboardAsync(call.Caller, call.To<AnalyticsFilter>(), call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(LeaderboardEntry)).Except(new string[] { "comparisons" }, StringComparer.Ordinal).ToList(), "waffle_get_test_quality shows which tests need a look. GET /api/v1/analytics/leaderboard has every pair of models with its p-value. waffle_explain_score with the runId of a score shows how it was made."))
            {
                IsList = true, Errors = new List<string> { ErrorCodes.InvalidContinuationToken }
            };
            yield return new McpTool(_Group, "waffle_get_model_profiles", "Compare speed and use of models", RoleEnum.Viewer,
                "Returns how fast each model on the leaderboard answers, how many tokens and how much money it uses, and how many trials it solved, in part or not at all. All numbers come from the tests behind its place, so models of one pool were measured in the same ones. answerMs, answerTokensPerSecond and answerTokens show the spread over the trials. Speeds on different endpointHosts say little about the models. Scores by sub-dimension and test are at GET /api/v1/analytics/models.",
                new List<McpParameter>
                {
                    McpParameter.Text("dimension", "Only the tests of this dimension id, such as instructions.", 128),
                    McpParameter.Text("model", "Only this model name.", 256),
                    McpParameter.Text("hardware", "Only runs whose model ran on this, such as NVIDIA GB10 or Ollama Cloud.", 128),
                    McpParameter.Text("tests", "Runs with these versions of the tests that ship with Waffle: original, or a value from waffle_enumerate_test_sets.", 64),
                    McpParameter.Id("subjectId", "Only runs of this subject.", false)
                }.Concat(McpLists.Paging()).ToList(), async call =>
                    McpShape.Page(await call.Services.Analysis.ModelProfilesAsync(call.Caller, call.To<AnalyticsFilter>(), call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(ModelProfile)).Except(new string[] { "subDimensions", "tests" }, StringComparer.Ordinal).ToList(), "waffle_get_leaderboard has the scores with their intervals."))
            {
                IsList = true, Errors = new List<string> { ErrorCodes.InvalidContinuationToken }
            };
            yield return new McpTool(_Group, "waffle_get_test_quality", "Check the quality of tests", RoleEnum.Viewer,
                "Returns how each test did over at least 5 models: the share that solved it, and its discrimination, the correlation with the score in all other tests. nobodySolves and negativeDiscrimination mark a template for review, because its key or its check may be wrong. everybodySolves means that it separates nobody. A flag is no proof, and flagged tests stay in every score: removing tests after seeing results would fit the test to the models. With few models a discrimination is uncertain.",
                new List<McpParameter>
                {
                    McpParameter.Text("dimension", "Only tests of this dimension id, such as instructions.", 128),
                    McpParameter.Text("template", "Return the cases of this template id instead of the templates.", 256),
                    McpParameter.Choice("flag", "Only tests with this flag. review means every template that needs a look.", new string[] { "review" }.Concat(TestFlags.All).ToArray(), null),
                    McpParameter.Text("tests", "Runs with these versions of the tests that ship with Waffle: original, or a value from waffle_enumerate_test_sets.", 64),
                    McpParameter.Id("subjectId", "Only runs of this subject.", false)
                }.Concat(McpLists.Paging()).ToList(), async call =>
                    McpShape.Page(await call.Services.Analysis.TestQualityAsync(call.Caller, call.To<TestQualityFilter>(), call.Token).ConfigureAwait(false), McpShape.FieldsOf(typeof(TestQualityEntry)), "Read a flagged test before you trust it: waffle_enumerate_cases with its template shows runs of it, and waffle_get_trial the replies."))
            {
                IsList = true, Errors = new List<string> { ErrorCodes.InvalidContinuationToken, ErrorCodes.ValidationFailed }
            };
            yield return McpLists.Create<EnumerationQuery, TestSetInfo>(_Group, "waffle_enumerate_test_sets", "List versions of the tests",
                "Lists the versions of the tests that ship with Waffle that runs with scores used: the originals and each set of changes, with the number of runs. Scores of different versions are never ranked together. Pass one as tests to the ranking tools.",
                new List<McpParameter>(), Array.Empty<string>(), null, null, false,
                (call, filter) => call.Services.Analysis.TestSetsAsync(call.Caller, filter, call.Token));
            yield return new McpTool(_Group, "waffle_explain_score", "Explain a score", RoleEnum.Viewer,
                "Explains how a run got its score. Without a dimension it shows how the overall score is made up, lowest dimension first. With a dimension it shows the sub-dimensions, why the confidence label is not higher, the cases that lost most and the failed checks with their evidence.",
                new List<McpParameter>
                {
                    McpParameter.Id("runId", "Run, from waffle_enumerate_runs."),
                    McpParameter.Text("dimension", "Dimension id, such as instructions. Default: explain the overall score.", 128),
                    McpParameter.Whole("maxExamples", "Most cases and most failed checks to show.", 1, 20, 5)
                }, ExplainAsync)
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
        }

        private static JsonObject Describe(Comparison item)
        {
            JsonObject ret = McpShape.Small(McpShape.Object(item), _Header);
            ret["warnings"] = McpShape.First(item.Warnings, 20);
            ret["dimensionCount"] = Rows(item, "dimensions").Count;
            ret["subDimensionCount"] = Rows(item, "subDimensions").Count;
            ret["neededChanges"] = item.Report != null && item.Report.Value.TryGetProperty("neededChanges", out JsonElement needed) && needed.ValueKind == JsonValueKind.Number ? needed.GetInt32() : 0;
            ret["changedCaseCount"] = Rows(item, "changedCases").Count;
            ret["unmatchedCaseCount"] = Rows(item, "unmatchedCases").Count;
            return ret;
        }

        private static JsonArray Rows(Comparison item, string name)
        {
            if (item.Report == null || !item.Report.Value.TryGetProperty(name, out JsonElement rows) || rows.ValueKind != JsonValueKind.Array) return new JsonArray();
            return JsonArray.Create(rows) ?? new JsonArray();
        }

        private static async Task<JsonObject> ExplainAsync(McpCall call)
        {
            ServerServices services = call.Services;
            Run run = await services.Runs.ReadAsync(call.Caller, call.Id("runId"), call.Token).ConfigureAwait(false);
            EnumerationResult<RunDimension> found = await services.Results.ListAsync(call.Caller, services.Database.RunDimensions, run.Id, new RunDimensionFilter { MaxResults = McpLists.MaxPage, Ordering = EnumerationOrderEnum.ScoreAscending }, call.Token).ConfigureAwait(false);
            bool over = RunStates.Ended.Contains(run.State);
            // A run that goes on has rows for what is planned.
            if (found.Objects.Count < 1 || (!over && found.Objects.TrueForAll(d => d.Score == null))) throw ServerException.InvalidState(ServerJson.EnumText(run.State), "The run has no scores yet.");
            string? id = call.Text("dimension");
            if (id == null)
            {
                return new JsonObject
                {
                    ["runId"] = run.Id,
                    ["final"] = over,
                    ["overallScore"] = run.OverallScore,
                    ["overallLow"] = run.OverallLow,
                    ["overallHigh"] = run.OverallHigh,
                    ["how"] = "The overall score is the plain mean of the dimension scores. A dimension without a score is left out. The interval is a 95% bootstrap interval over the cases."
                        + (over ? "" : " The run goes on: these are the scores so far, from completedCases of plannedCases, and the overall score follows at the end."),
                    ["dimensions"] = McpShape.Small(found.Objects, ResultTools.DimensionFields),
                    ["strengths"] = McpShape.First(run.Strengths, 10),
                    ["weaknesses"] = McpShape.First(run.Weaknesses, 10),
                    ["incompleteReason"] = run.IncompleteReason,
                    ["nextStep"] = "Call it again with a dimension to see its sub-dimensions, weakest cases and failed checks."
                };
            }
            RunDimension dimension = found.Objects.FirstOrDefault(d => d.Dimension == id) ?? throw ServerException.NotFound("dimension in this run", id).With("available", String.Join(", ", found.Objects.Select(d => d.Dimension).OrderBy(d => d, StringComparer.Ordinal)));
            int max = (int)call.Whole("maxExamples");
            EnumerationResult<RunSubDimension> parts = await services.Results.ListAsync(call.Caller, services.Database.RunSubDimensions, run.Id, new RunSubDimensionFilter { Dimension = id, MaxResults = McpLists.MaxPage, Ordering = EnumerationOrderEnum.ScoreAscending }, call.Token).ConfigureAwait(false);
            EnumerationResult<RunCase> cases = await services.Results.ListAsync(call.Caller, services.Database.RunCases, run.Id, new RunCaseFilter { Dimension = id, PassAll = false, MaxScore = 1, MaxResults = max, Ordering = EnumerationOrderEnum.ScoreAscending }, call.Token).ConfigureAwait(false);
            EnumerationResult<Check> checks = await services.Results.ListAsync(call.Caller, services.Database.Checks, run.Id, new CheckFilter { Dimension = id, Status = "failed", MaxResults = max }, call.Token).ConfigureAwait(false);
            bool calibration = parts.Objects.Any(p => p.Calibration != null);
            return new JsonObject
            {
                ["runId"] = run.Id,
                ["final"] = over,
                ["dimension"] = McpShape.Small(McpShape.Object(dimension), ResultTools.DimensionFields),
                ["how"] = "The dimension score is the plain mean of its sub-dimension scores. "
                    + (calibration ? "A sub-dimension with calibration measurements is scored by the Brier skill of the stated confidence, not by the share of right answers. " : "A sub-dimension score is the mean of its trap, control and standard case groups. ")
                    + "A case scores the mean of its trials, a trial the share of its required checks that passed. A trial that ended in an error scores 0. A check that could not be graded does not count.",
                ["confidenceReasons"] = McpShape.First(dimension.ConfidenceReasons, 20),
                ["subDimensions"] = McpShape.Small(parts.Objects, new List<string> { "subDimension", "score", "low", "high", "cases", "plannedCases", "completedCases", "trials", "indicative", "trapScore", "controlScore", "confidence", "metrics" }),
                ["weakestCases"] = McpShape.Small(cases.Objects, ResultTools.CaseFields),
                ["casesNotPassed"] = cases.TotalRecords,
                ["failedChecks"] = McpShape.Small(checks.Objects, CheckFields),
                ["failedCheckCount"] = checks.TotalRecords,
                ["nextStep"] = "waffle_enumerate_cases with this dimension and ordering scoreAscending lists more cases. waffle_get_trial shows every check of a trial."
            };
        }
    }
}
