namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Ranking;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;

    internal sealed class AnalyticsMethods : IAnalyticsMethods
    {
        /// <summary>
        /// Newest runs of a model that the leaderboard looks at.
        /// </summary>
        internal const int LeaderboardRuns = 50;

        /// <summary>
        /// Runs of one query for profiles, below the limit of parameters of a statement.
        /// </summary>
        internal const int ProfileRuns = 200;

        // Tasks of packs are scored on their own. Their trials are kept for their trace and are not counted with those of the cases.
        private const string _NoTasks = "t.dimension NOT LIKE 'pack:%'";
        private const string _NoReplays = "runs.source <> 'replay'";
        private const string _Statistics = "COUNT(*), MIN(ms), AVG(CASE WHEN rn * 2 IN (n, n + 1, n + 2) THEN ms END), AVG(ms), MIN(CASE WHEN rn * 100 >= n * 95 THEN ms END), MAX(ms)";
        private readonly DatabaseBase _Database;
        private readonly ResultCache<RankingResult> _Rankings = new ResultCache<RankingResult>(16);
        private readonly ResultCache<List<TestQualityRow>> _Tests = new ResultCache<List<TestQualityRow>>(4);

        internal AnalyticsMethods(DatabaseBase database)
        {
            _Database = Require.NotNull(database, nameof(database));
        }

        public Task<EnumerationResult<ScorePoint>> ScoresAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            SqlConditions conditions = Runs(scope, filter);
            Tests(conditions, filter);
            conditions.Equal("s.dimension", filter.Dimension);
            // A run that goes on has only the scores so far.
            conditions.Raw("runs.overall_score IS NOT NULL AND runs.state NOT IN (" + String.Join(", ", RunStates.Active.Concat(RunStates.Waiting).Select(x => "'" + ServerJson.EnumText(x) + "'")) + ")");
            int offset = Offset(filter);
            string from = " FROM runs JOIN (SELECT run_id, dimension, score, low, high, cases, position FROM run_dimensions UNION ALL SELECT id, 'overall', overall_score, overall_low, overall_high, case_count, -1 FROM runs WHERE overall_score IS NOT NULL) s ON s.run_id = runs.id";
            string where = conditions.Where;
            return _Database.ReadAsync(async sql =>
            {
                Stopwatch watch = Stopwatch.StartNew();
                long total = await sql.ScalarAsync("SELECT COUNT(*)" + from + where, conditions.Values).ConfigureAwait(false);
                string text = "SELECT runs.id, runs.name, runs.subject_id, runs.model, s.dimension, s.score, s.low, s.high, s.cases, COALESCE(runs.started_utc, runs.created_utc), runs.selection, runs.judge_model, runs.complete" + from + where
                    + " ORDER BY COALESCE(runs.started_utc, runs.created_utc) DESC, runs.id DESC, s.position, s.dimension LIMIT " + conditions.Add(filter.MaxResults) + " OFFSET " + conditions.Add(offset);
                List<ScorePoint> page = await sql.QueryAsync(text, conditions.Values, r => new ScorePoint
                {
                    RunId = r.Text(0), RunName = r.Text(1), SubjectId = r.TextOrNull(2), Model = r.TextOrNull(3), Dimension = r.Text(4),
                    Score = r.NumberOrNull(5), Low = r.NumberOrNull(6), High = r.NumberOrNull(7), Cases = r.Int(8), AtUtc = r.Time(9), Selection = r.Texts(10), Judged = r.TextOrNull(11) != null, Complete = r.Flag(12)
                }).ConfigureAwait(false);
                await AddHashesAsync(sql, page).ConfigureAwait(false);
                long next = offset + page.Count;
                bool more = page.Count > 0 && next < total;
                return new EnumerationResult<ScorePoint>
                {
                    MaxResults = filter.MaxResults, Skip = filter.ContinuationToken == null ? filter.Skip : 0, Objects = page, TotalRecords = total, EndOfResults = !more,
                    RecordsRemaining = more ? total - next : 0, ContinuationToken = more ? "o" + next.ToString(CultureInfo.InvariantCulture) : null, TotalMs = watch.Elapsed.TotalMilliseconds
                };
            }, token);
        }

        /// <summary>
        /// Adds what each score covers: the scored sub-dimensions of its dimension, or all of the run for the overall score.
        /// </summary>
        private static async Task AddHashesAsync(SqlSession sql, List<ScorePoint> points)
        {
            if (points.Count < 1) return;
            SqlConditions conditions = new SqlConditions();
            conditions.In("run_id", points.Select(p => p.RunId).Distinct(StringComparer.Ordinal).ToList());
            conditions.Raw("score IS NOT NULL");
            List<string[]> rows = await sql.QueryAsync("SELECT run_id, dimension, sub_dimension FROM run_subdimensions" + conditions.Where, conditions.Values, r => new string[] { r.Text(0), r.Text(1), r.Text(2) }).ConfigureAwait(false);
            ILookup<string, string[]> runs = rows.ToLookup(r => r[0], StringComparer.Ordinal);
            foreach (ScorePoint point in points)
            {
                List<string> parts = runs[point.RunId].Where(r => point.Dimension == "overall" || r[1] == point.Dimension).Select(r => r[1] + "/" + r[2]).Order(StringComparer.Ordinal).ToList();
                point.SubDimensions = parts.Count;
                point.SelectionHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(String.Join('\n', parts))), 0, 8).ToLowerInvariant();
            }
        }

        public async Task<List<LatencyGroup>> LatencyAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            SqlConditions attempts = Runs(scope, filter);
            attempts.Raw("t.total_ms IS NOT NULL");
            // A request that failed has no response to time. One that ran into a time limit would count as the slowest of all.
            attempts.Raw("t.error_class IS NULL");
            attempts.Equal("q.purpose", "subject");
            string attemptText = Latency("t.total_ms", "request_attempts t JOIN model_requests q ON q.id = t.request_id JOIN runs ON runs.id = t.run_id", attempts.Where);
            // A replay has the trials of its parent, whose time counts there. Model time leaves out waits inside Waffle, which a report cannot tell.
            SqlConditions trials = Runs(scope, filter);
            trials.Equal("t.status", "graded");
            trials.Raw(_NoTasks);
            trials.Raw(_NoReplays);
            string known = "trials t JOIN runs ON runs.id = t.run_id";
            string trialText = Latency("t.model_ms", known, trials.Where + " AND t.model_ms IS NOT NULL");
            string reportText = Latency("t.duration_ms", known, trials.Where + " AND t.model_ms IS NULL");
            return await _Database.ReadAsync(async sql =>
            {
                List<LatencyGroup> ret = await sql.QueryAsync(attemptText, attempts.Values, r => ReadLatency(r, "attempts")).ConfigureAwait(false);
                ret.AddRange(await sql.QueryAsync(trialText, trials.Values, r => ReadLatency(r, "trials")).ConfigureAwait(false));
                ret.AddRange(await sql.QueryAsync(reportText, trials.Values, r => ReadLatency(r, "reports")).ConfigureAwait(false));
                return ret.OrderBy(g => g.Key, StringComparer.Ordinal).ThenBy(g => g.Source, StringComparer.Ordinal).ToList();
            }, token).ConfigureAwait(false);
        }

        public Task<List<UsageGroup>> UsageAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            SqlConditions conditions = Runs(scope, filter);
            string group = filter.GroupBy ?? "model";
            if (group != "model" && group != "day") throw ServerException.Invalid("groupBy", "invalid", "Group by `model` or `day`.");
            string key = group == "day" ? _Database.Dialect.Day("runs.created_utc") : "COALESCE(runs.model, 'unknown')";
            // A run has a cost when all it used has prices. What one part cost still counts when the other part has none.
            // These are the parts of Run.TotalTokens and Run.TotalCostUsd.
            string parts = "(estimated_cost_usd IS NULL AND input_tokens + output_tokens > 0) OR (measurement_cost_usd IS NULL AND measurement_input_tokens + measurement_output_tokens > 0) OR (pack_cost_usd IS NULL AND pack_input_tokens + pack_output_tokens > 0)";
            string own = "COALESCE(estimated_cost_usd, 0) + COALESCE(measurement_cost_usd, 0) + COALESCE(pack_cost_usd, 0)";
            string unpricedOwn = "(" + parts + " OR (earlier_cost_without_judge_usd IS NULL AND earlier_input_tokens + earlier_output_tokens > earlier_judge_input_tokens + earlier_judge_output_tokens))";
            string knownOwn = "COALESCE(estimated_cost_usd, measurement_cost_usd, pack_cost_usd, earlier_cost_without_judge_usd) IS NOT NULL";
            // What was given up has its cost with and without the judge, so the difference is that of the judge.
            string judgeCost = "CASE WHEN judge_cost_usd IS NOT NULL OR (earlier_judge_requests > 0 AND earlier_cost_usd IS NOT NULL) THEN COALESCE(judge_cost_usd, 0) + CASE WHEN earlier_judge_requests > 0 AND earlier_cost_usd IS NOT NULL THEN earlier_cost_usd - COALESCE(earlier_cost_without_judge_usd, 0) ELSE 0 END END";
            string unpriced = "(" + parts
                + " OR (judge_cost_usd IS NULL AND judge_requests + COALESCE(judge_input_tokens, 0) + COALESCE(judge_output_tokens, 0) > 0) OR (earlier_cost_usd IS NULL AND earlier_input_tokens + earlier_output_tokens > 0))";
            string known = "COALESCE(estimated_cost_usd, measurement_cost_usd, pack_cost_usd, judge_cost_usd, earlier_cost_usd) IS NOT NULL";
            string text = "SELECT " + key + ", COUNT(*), SUM(CASE WHEN " + _NoReplays + " THEN completed_trials ELSE 0 END), SUM(requests + measurement_requests + pack_requests + judge_requests + earlier_requests), "
                + "SUM(input_tokens + measurement_input_tokens + pack_input_tokens + COALESCE(judge_input_tokens, 0) + earlier_input_tokens), SUM(output_tokens + measurement_output_tokens + pack_output_tokens + COALESCE(judge_output_tokens, 0) + earlier_output_tokens), "
                + "SUM(CASE WHEN " + known + " THEN " + own + " + COALESCE(judge_cost_usd, 0) + COALESCE(earlier_cost_usd, 0) END), SUM(CASE WHEN " + known + " AND NOT " + unpriced + " THEN 1 ELSE 0 END), SUM(CASE WHEN " + unpriced + " THEN 1 ELSE 0 END), "
                + "SUM(measurement_requests), SUM(measurement_input_tokens), SUM(measurement_output_tokens), SUM(measurement_cost_usd), SUM(judge_requests + earlier_judge_requests), SUM(COALESCE(judge_input_tokens, 0) + earlier_judge_input_tokens), SUM(COALESCE(judge_output_tokens, 0) + earlier_judge_output_tokens), SUM(" + judgeCost + "), "
                + "SUM(CASE WHEN " + knownOwn + " THEN " + own + " + COALESCE(earlier_cost_without_judge_usd, 0) END), SUM(CASE WHEN " + unpricedOwn + " THEN 1 ELSE 0 END) FROM runs" + conditions.Where + " GROUP BY " + key + " ORDER BY " + key + (group == "day" ? " DESC" : "");
            return _Database.ReadAsync(sql => sql.QueryAsync(text, conditions.Values, r => new UsageGroup
            {
                Key = r.Text(0), Runs = r.Long(1), Trials = r.Long(2), Requests = r.Long(3), InputTokens = r.Long(4), OutputTokens = r.Long(5), CostUsd = r.MoneyOrNull(6), PricedRuns = r.Long(7), UnpricedRuns = r.Long(8),
                MeasurementRequests = r.Long(9), MeasurementInputTokens = r.Long(10), MeasurementOutputTokens = r.Long(11), MeasurementCostUsd = r.MoneyOrNull(12),
                JudgeRequests = r.Long(13), JudgeInputTokens = r.Long(14), JudgeOutputTokens = r.Long(15), JudgeCostUsd = r.MoneyOrNull(16), CostWithoutJudgeUsd = r.MoneyOrNull(17), UnpricedRunsWithoutJudge = r.Long(18)
            }), token);
        }

        // The newest runs of every model with their scores and settings, and without their cases.
        private async Task<List<LeaderboardCandidate>> CandidatesAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token)
        {
            SqlConditions conditions = Runs(scope, filter, true);
            Tests(conditions, filter);
            // A run that ended early is listed with its reason. One that goes on has no scores yet.
            conditions.In("runs.state", RunStates.Ended);
            conditions.Raw("runs.overall_score IS NOT NULL");
            // A replay grades the conversations of another run again.
            conditions.Raw(_NoReplays);
            string window = " OVER (PARTITION BY COALESCE(runs.model, runs.subject_name, 'unknown'), COALESCE(runs.harness, '')";
            string found = "WITH found AS (SELECT * FROM (SELECT runs.id, runs.name, runs.subject_id, runs.subject_name, runs.model, runs.harness, runs.provider, runs.judge_model, runs.source, runs.output_tokens, runs.pack_output_tokens, runs.measurement_requests, runs.duration_ms, runs.complete, runs.trials, runs.seed, runs.suite_hashes, runs.suite_versions, runs.quantization, runs.parameter_size, runs.context_tokens, runs.report_hash, runs.changes_hash, runs.suite_phrases, runs.hardware, COALESCE(runs.started_utc, runs.created_utc) AS at_utc, "
                + "ROW_NUMBER()" + window + " ORDER BY COALESCE(runs.started_utc, runs.created_utc) DESC, runs.id DESC) AS place, COUNT(*)" + window + ") AS total FROM runs" + conditions.Where + ") numbered WHERE place <= " + LeaderboardRuns.ToString(CultureInfo.InvariantCulture) + ") ";
            List<LeaderboardCandidate> runs = await _Database.ReadAsync(async sql =>
            {
                List<LeaderboardCandidate> ret = await sql.QueryAsync(found + "SELECT id, name, subject_id, subject_name, model, harness, provider, judge_model, source, output_tokens, pack_output_tokens, measurement_requests, duration_ms, at_utc, total, complete, trials, seed, suite_hashes, suite_versions, quantization, parameter_size, context_tokens, report_hash, changes_hash, suite_phrases, hardware FROM found", conditions.Values, r => new LeaderboardCandidate(new Run
                {
                    Id = r.Text(0), Name = r.Text(1), SubjectId = r.TextOrNull(2), SubjectName = r.TextOrNull(3), Model = r.TextOrNull(4), Harness = r.TextOrNull(5), Provider = r.TextOrNull(6), JudgeModel = r.TextOrNull(7), Source = r.Enum<RunSourceEnum>(8),
                    OutputTokens = r.Long(9), PackOutputTokens = r.Long(10), MeasurementRequests = r.Long(11), DurationMs = r.LongOrNull(12), StartedUtc = r.Time(13), State = RunStateEnum.Completed,
                    Complete = r.Flag(15), Trials = r.Int(16), Seed = r.IntOrNull(17), SuiteHashes = r.Map(18), SuiteVersions = r.Map(19), Quantization = r.TextOrNull(20), ParameterSize = r.TextOrNull(21), ContextTokens = r.IntOrNull(22), ReportHash = r.TextOrNull(23), ChangesHash = r.TextOrNull(24), SuitePhrases = r.Map(25), Hardware = r.TextOrNull(26)
                }, r.Long(14))).ConfigureAwait(false);
                Dictionary<string, LeaderboardCandidate> byId = ret.ToDictionary(c => c.Run.Id, StringComparer.Ordinal);
                await sql.QueryAsync(found + "SELECT s.run_id, s.dimension, s.sub_dimension FROM found JOIN run_subdimensions s ON s.run_id = found.id WHERE s.score IS NOT NULL", conditions.Values, r =>
                {
                    // A run that finished since the first query is left for the next request.
                    if (!byId.TryGetValue(r.Text(0), out LeaderboardCandidate? run)) return false;
                    Dictionary<string, SortedSet<string>> parts = run.SubDimensions;
                    if (!parts.TryGetValue(r.Text(1), out SortedSet<string>? names)) parts[r.Text(1)] = names = new SortedSet<string>(StringComparer.Ordinal);
                    return names.Add(r.Text(2));
                }).ConfigureAwait(false);
                await sql.QueryAsync(found + "SELECT d.run_id, d.dimension, d.score, d.low, d.high, d.cases, d.confidence FROM found JOIN run_dimensions d ON d.run_id = found.id", conditions.Values, r =>
                {
                    if (!byId.TryGetValue(r.Text(0), out LeaderboardCandidate? run)) return false;
                    string dimension = r.Text(1);
                    run.Planned.Add(dimension);
                    if (r.NumberOrNull(2) == null) return true;
                    run.Scores[dimension] = new LeaderboardScore
                    {
                        Dimension = dimension, Score = r.Number(2), Low = r.NumberOrNull(3), High = r.NumberOrNull(4), Cases = r.Int(5), Confidence = r.TextOrNull(6) ?? "", JudgeModel = run.Run.JudgeModel,
                        SubDimensions = run.SubDimensions.TryGetValue(dimension, out SortedSet<string>? names) ? names.Count : 0, RunId = run.Run.Id, RunName = run.Run.Name, AtUtc = run.Run.StartedUtc!.Value
                    };
                    return true;
                }).ConfigureAwait(false);
                await sql.QueryAsync(found + "SELECT s.run_id, s.name, s.value FROM found JOIN run_settings s ON s.run_id = found.id WHERE s.step = 'behavior' AND s.scope IS NULL AND s.value IS NOT NULL AND s.name IN ('maxContextTokens', 'maxToolIterations', 'temperature', 'topP', 'maxTokens', 'reasoningEffort')", conditions.Values,
                    r => byId.TryGetValue(r.Text(0), out LeaderboardCandidate? run) && run.Settings.TryAdd(r.Text(1), r.Text(2))).ConfigureAwait(false);
                return ret;
            }, token).ConfigureAwait(false);
            foreach (LeaderboardCandidate run in runs) run.Describe();
            await _Database.Runs.AddRatesAsync(runs.Select(r => r.Run).ToList(), token).ConfigureAwait(false);
            return runs;
        }

        /// <inheritdoc />
        public async Task<List<LeaderboardEntry>> LeaderboardAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(filter, nameof(filter));
            List<LeaderboardCandidate> runs = await CandidatesAsync(scope, filter, token).ConfigureAwait(false);
            List<string> counted = Leaderboard.Counted(filter.Dimension);
            List<LeaderboardCandidate> chosen = Leaderboard.Choose(runs, counted);
            RankingResult ranking = await _Rankings.GetAsync(KeyOf("ranking " + filter.Dimension, chosen), async () =>
            {
                await AddCasesAsync(scope, chosen, counted, token).ConfigureAwait(false);
                return ModelRanker.Rank(chosen.Select(r => r.Ranking), new RankingOptions { Dimensions = counted });
            }).ConfigureAwait(false);
            // One model keeps the rank it has among all of them.
            return Leaderboard.Build(runs, ranking, counted).Where(e => filter.Model == null || e.Model == filter.Model).ToList();
        }

        /// <inheritdoc />
        public Task<List<TestSetInfo>> TestSetsAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(filter, nameof(filter));
            SqlConditions conditions = Runs(scope, filter);
            conditions.In("runs.state", RunStates.Ended);
            conditions.Raw("runs.overall_score IS NOT NULL");
            conditions.Raw(_NoReplays);
            // Runs with one hash have one list of changes.
            string text = "SELECT runs.changes_hash, COUNT(*), MAX(COALESCE(runs.started_utc, runs.created_utc)), MIN(runs.changed_tests) FROM runs" + conditions.Where + " GROUP BY runs.changes_hash ORDER BY CASE WHEN runs.changes_hash IS NULL THEN 0 ELSE 1 END, 3 DESC, 1";
            return _Database.ReadAsync(sql => sql.QueryAsync(text, conditions.Values, r => new TestSetInfo { Tests = r.TextOrNull(0) ?? "original", Runs = r.Int(1), LastUtc = r.TimeOrNull(2), ChangedTests = r.TextOrNull(0) == null ? new List<ChangedTest>() : r.ChangedTests(3) }), token);
        }

        /// <inheritdoc />
        public async Task<List<TestQualityEntry>> TestQualityAsync(TenantScope scope, TestQualityFilter filter, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(filter, nameof(filter));
            if (filter.Flag != null && filter.Flag != "review" && !TestFlags.All.Contains(filter.Flag)) throw ServerException.Invalid("flag", "invalid", "Use one of: review, " + String.Join(", ", TestFlags.All) + ".");
            List<LeaderboardCandidate> runs = (await CandidatesAsync(scope, filter, token).ConfigureAwait(false)).Where(r => r.Run.Complete).ToList();
            // Runs of the most common seed, because only they have the same cases, and of each model the newest.
            int? seed = runs.GroupBy(r => r.Run.Seed).OrderByDescending(g => g.Select(r => r.Key).Distinct(StringComparer.Ordinal).Count()).ThenByDescending(g => g.Max(r => r.Run.StartedUtc)).FirstOrDefault()?.Key;
            List<LeaderboardCandidate> chosen = runs.Where(r => r.Run.Seed == seed).GroupBy(r => r.Key, StringComparer.Ordinal).SelectMany(g => g.OrderByDescending(r => r.Run.StartedUtc).ThenByDescending(r => r.Run.Id, StringComparer.Ordinal).Take(Leaderboard.RunsPerModel)).ToList();
            List<TestQualityRow> rows = await _Tests.GetAsync(KeyOf("tests", chosen), async () =>
            {
                await AddCasesAsync(scope, chosen, null, token).ConfigureAwait(false);
                return TestQuality.Compute(chosen.Select(r => r.Ranking));
            }).ConfigureAwait(false);
            return rows.Where(r => (filter.Template == null ? r.CaseId == null : r.CaseId != null && r.Template == filter.Template) && (filter.Dimension == null || r.Dimension == filter.Dimension) && (filter.Flag == null || (filter.Flag == "review" ? r.Review : r.Flags.Contains(filter.Flag))))
                .Select(r => new TestQualityEntry
                {
                    Template = r.Template, CaseKey = r.CaseId, Dimension = r.Dimension, SubDimension = r.SubDimension, Models = r.Models, Cases = r.Cases, SolveRate = r.SolveRate, MeanScore = r.MeanScore, Discrimination = r.Discrimination, Flags = r.Flags.ToList(), Review = r.Review
                }).ToList();
        }

        // A report that is stored again has another hash, so a ranking is computed again as soon as anything in it changed.
        private static string KeyOf(string what, IEnumerable<LeaderboardCandidate> runs)
        {
            return what + "\n" + String.Join('\n', runs.OrderBy(r => r.Run.Id, StringComparer.Ordinal).Select(r => r.Run.Id + " " + r.Run.ReportHash + " " + r.Run.Complete));
        }

        private Task AddCasesAsync(TenantScope scope, IReadOnlyCollection<LeaderboardCandidate> runs, IReadOnlyCollection<string>? dimensions, CancellationToken token)
        {
            Dictionary<string, LeaderboardCandidate> byId = runs.ToDictionary(r => r.Run.Id, StringComparer.Ordinal);
            if (byId.Count < 1) return Task.CompletedTask;
            return _Database.ReadAsync(async sql =>
            {
                foreach (string[] some in byId.Keys.Order(StringComparer.Ordinal).Chunk(ProfileRuns))
                {
                    SqlConditions conditions = Of(scope, "c", "run_id", some);
                    if (dimensions != null) conditions.In("c.dimension", dimensions);
                    else conditions.Raw("c.dimension NOT LIKE 'pack:%'");
                    await sql.QueryAsync("SELECT c.run_id, c.case_key, c.template, c.dimension, c.sub_dimension, c.kind, c.score, c.pass_all, c.pass_any, c.status, c.completed_trials, c.error_count, c.truncated_trials, c.prompt_too_long FROM run_cases c" + conditions.Where, conditions.Values, r =>
                    {
                        // Trials of a case that does not apply count for nothing, as in a report.
                        bool applies = r.Text(9) != "notApplicable";
                        byId[r.Text(0)].Ranking.Cases.Add(new RankingCase
                        {
                            CaseId = r.Text(1), Template = r.Text(2), Dimension = r.Text(3), SubDimension = r.Text(4), Kind = r.Text(5), Score = r.NumberOrNull(6), Solved = r.Flag(7), SolvedOnce = r.Flag(8), NotApplicable = !applies,
                            Trials = applies ? r.Int(10) : 0, Errors = applies ? r.Int(11) : 0, Truncated = applies ? r.Int(12) : 0, PromptTooLong = r.Flag(13)
                        });
                        return true;
                    }).ConfigureAwait(false);
                }
                return true;
            }, token);
        }

        /// <inheritdoc />
        public Task<List<ModelProfile>> ModelProfilesAsync(TenantScope scope, IReadOnlyCollection<LeaderboardEntry> entries, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            List<LeaderboardEntry> wanted = Require.NotNull(entries, nameof(entries)).Where(e => e != null).ToList();
            List<string> ids = wanted.SelectMany(ModelProfiles.Measured).Select(d => d.RunId).Distinct(StringComparer.Ordinal).ToList();
            if (ids.Count < 1) return Task.FromResult(wanted.Select(e => ModelProfiles.Create(e, Array.Empty<ProfileTrial>().ToLookup(t => t.RunId), new Dictionary<string, double>(), new Dictionary<string, string>())).ToList());
            return _Database.ReadAsync(async sql =>
            {
                Dictionary<string, ProfileTrial> trials = new Dictionary<string, ProfileTrial>(StringComparer.Ordinal);
                Dictionary<string, double> parts = new Dictionary<string, double>(StringComparer.Ordinal);
                Dictionary<string, string> hosts = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string[] some in ids.Chunk(ProfileRuns))
                {
                    SqlConditions known = Of(scope, "t", "run_id", some);
                    known.In("t.status", new List<string> { "graded", "error" });
                    known.Raw(_NoTasks);
                    await sql.QueryAsync("SELECT t.id, t.run_id, t.case_id, t.dimension, t.sub_dimension, t.template, t.status, t.score, t.model_ms, t.first_output_wait_ms, t.input_tokens, t.output_tokens, t.reasoning_tokens, t.requests, t.retries, t.checks_total, t.checks_passed FROM trials t" + known.Where, known.Values, r => trials.TryAdd(r.Text(0), new ProfileTrial(r.Text(1), r.Text(2), r.Text(3))
                    {
                        SubDimension = r.TextOrNull(4) ?? "", Template = r.TextOrNull(5) ?? "", Graded = r.Text(6) == "graded", Score = r.NumberOrNull(7) ?? 0, AnswerMs = r.NumberOrNull(8), FirstOutputMs = r.NumberOrNull(9),
                        InputTokens = r.Long(10), OutputTokens = r.Long(11), ReasoningTokens = r.LongOrNull(12), Requests = r.Long(13), Retries = r.Long(14), ChecksTotal = r.Long(15), ChecksPassed = r.Long(16)
                    })).ConfigureAwait(false);
                    SqlConditions priced = Of(scope, "q", "run_id", some);
                    priced.Equal("q.purpose", "subject");
                    priced.Raw("q.trial_id IS NOT NULL");
                    // The cost of some requests is not the cost of all.
                    await sql.QueryAsync("SELECT q.trial_id, CASE WHEN COUNT(*) = COUNT(q.cost_usd) THEN SUM(q.cost_usd) END FROM model_requests q" + priced.Where + " GROUP BY q.trial_id", priced.Values, r =>
                    {
                        if (trials.TryGetValue(r.Text(0), out ProfileTrial? trial)) trial.CostUsd = r.MoneyOrNull(1);
                        return true;
                    }).ConfigureAwait(false);
                    SqlConditions scored = Of(scope, "s", "run_id", some);
                    scored.Raw("s.score IS NOT NULL");
                    await sql.QueryAsync("SELECT s.run_id, s.dimension, s.sub_dimension, s.score FROM run_subdimensions s" + scored.Where, scored.Values, r => parts.TryAdd(r.Text(0) + "\n" + r.Text(1) + "\n" + r.Text(2), r.Number(3))).ConfigureAwait(false);
                    SqlConditions named = Of(scope, "runs", "id", some);
                    named.Raw("runs.endpoint_host IS NOT NULL");
                    await sql.QueryAsync("SELECT runs.id, runs.endpoint_host FROM runs" + named.Where, named.Values, r => hosts.TryAdd(r.Text(0), r.Text(1))).ConfigureAwait(false);
                }
                ILookup<string, ProfileTrial> byRun = trials.Values.ToLookup(t => t.RunId, StringComparer.Ordinal);
                return wanted.Select(e => ModelProfiles.Create(e, byRun, parts, hosts)).ToList();
            }, token);
        }

        private static SqlConditions Of(TenantScope scope, string table, string column, string[] runs)
        {
            SqlConditions ret = new SqlConditions();
            ret.Equal(table + ".tenant_id", scope.TenantId);
            ret.In(table + "." + column, runs);
            return ret;
        }

        public Task<List<ErrorGroup>> ErrorsAsync(TenantScope scope, AnalyticsFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            SqlConditions conditions = Runs(scope, filter);
            conditions.Equal("t.status", "error");
            conditions.Equal("t.dimension", filter.Dimension);
            conditions.Raw(_NoTasks);
            // A replay repeats the errors of its parent.
            conditions.Raw(_NoReplays);
            string text = "SELECT COALESCE(t.error_class, 'unknown'), runs.model, COUNT(*), COUNT(DISTINCT t.run_id), MAX(runs.created_utc), MIN(t.error) FROM trials t JOIN runs ON runs.id = t.run_id" + conditions.Where
                + " GROUP BY COALESCE(t.error_class, 'unknown'), runs.model ORDER BY COUNT(*) DESC, 1, 2";
            return _Database.ReadAsync(sql => sql.QueryAsync(text, conditions.Values, r => new ErrorGroup
            {
                ErrorClass = r.Text(0), Model = r.TextOrNull(1), Count = r.Long(2), Runs = r.Long(3), LastUtc = r.TimeOrNull(4), Example = r.TextOrNull(5)
            }), token);
        }

        public Task CountStoredAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            object?[] values = new object?[] { run.Id };
            return _Database.ReadAsync(async sql =>
            {
                await sql.QueryAsync("SELECT COUNT(*), COALESCE(SUM(CASE WHEN t.status = 'error' THEN 1 ELSE 0 END), 0), COALESCE(SUM(t.checks_total), 0), COALESCE(SUM(t.checks_passed), 0), COALESCE(SUM(t.input_tokens), 0), COALESCE(SUM(t.output_tokens), 0), COALESCE(SUM(t.requests), 0), COALESCE(SUM(t.retries), 0) FROM trials t WHERE t.run_id = @p0 AND t.status IN ('graded', 'error') AND " + _NoTasks, values, r =>
                {
                    run.CompletedTrials = Math.Max(run.CompletedTrials, r.Int(0));
                    run.ErrorCount = Math.Max(run.ErrorCount, r.Int(1));
                    run.ChecksTotal = Math.Max(run.ChecksTotal, r.Long(2));
                    run.ChecksPassed = Math.Max(run.ChecksPassed, r.Long(3));
                    run.InputTokens = Math.Max(run.InputTokens, r.Long(4));
                    run.OutputTokens = Math.Max(run.OutputTokens, r.Long(5));
                    run.Requests = Math.Max(run.Requests, r.Long(6));
                    run.Retries = Math.Max(run.Retries, r.Long(7));
                    return true;
                }).ConfigureAwait(false);
                // Trials that were cut off have requests too.
                await sql.QueryAsync("SELECT CASE WHEN q.purpose = 'judge' THEN 'judge' WHEN t.dimension LIKE 'pack:%' THEN 'packs' ELSE 'cases' END, COUNT(*), COALESCE(SUM(q.input_tokens), 0), COALESCE(SUM(q.output_tokens), 0), SUM(q.cost_usd), COUNT(q.cost_usd) FROM model_requests q LEFT JOIN trials t ON t.id = q.trial_id WHERE q.run_id = @p0 AND q.purpose <> 'performance' GROUP BY 1", values, r =>
                {
                    if (r.Text(0) == "judge")
                    {
                        // The cost of some requests is not the cost of all.
                        if (r.Long(1) > run.JudgeRequests || run.JudgeCostUsd == null) run.JudgeCostUsd = r.Long(5) == r.Long(1) ? r.MoneyOrNull(4) : null;
                        run.JudgeRequests = Math.Max(run.JudgeRequests, r.Long(1));
                        run.JudgeInputTokens = Math.Max(run.JudgeInputTokens ?? 0, r.Long(2));
                        run.JudgeOutputTokens = Math.Max(run.JudgeOutputTokens ?? 0, r.Long(3));
                    }
                    else if (r.Text(0) == "packs")
                    {
                        run.PackRequests = Math.Max(run.PackRequests, r.Long(1));
                        run.PackInputTokens = Math.Max(run.PackInputTokens, r.Long(2));
                        run.PackOutputTokens = Math.Max(run.PackOutputTokens, r.Long(3));
                    }
                    else
                    {
                        run.Requests = Math.Max(run.Requests, r.Long(1));
                        run.InputTokens = Math.Max(run.InputTokens, r.Long(2));
                        run.OutputTokens = Math.Max(run.OutputTokens, r.Long(3));
                    }
                    return true;
                }).ConfigureAwait(false);
                await sql.QueryAsync("SELECT COALESCE(SUM(t.input_tokens), 0), COALESCE(SUM(t.output_tokens), 0), COALESCE(SUM(t.requests), 0) FROM trials t WHERE t.run_id = @p0 AND NOT (" + _NoTasks + ")", values, r =>
                {
                    run.PackInputTokens = Math.Max(run.PackInputTokens, r.Long(0));
                    run.PackOutputTokens = Math.Max(run.PackOutputTokens, r.Long(1));
                    run.PackRequests = Math.Max(run.PackRequests, r.Long(2));
                    return true;
                }).ConfigureAwait(false);
                await sql.QueryAsync("SELECT COUNT(*), COALESCE(SUM(input_tokens), 0), COALESCE(SUM(output_tokens), 0) FROM performance_samples WHERE run_id = @p0", values, r =>
                {
                    run.MeasurementRequests = Math.Max(run.MeasurementRequests, r.Long(0));
                    run.MeasurementInputTokens = Math.Max(run.MeasurementInputTokens, r.Long(1));
                    run.MeasurementOutputTokens = Math.Max(run.MeasurementOutputTokens, r.Long(2));
                    return true;
                }).ConfigureAwait(false);
                return true;
            }, token);
        }

        public Task<RunUsage> RunUsageAsync(string runId, CancellationToken token = default)
        {
            Require.NotBlank(runId, nameof(runId));
            object?[] values = new object?[] { runId };
            return _Database.ReadAsync(async sql =>
            {
                RunUsage ret = new RunUsage();
                foreach (string column in new string[] { "dimension", "template" })
                {
                    List<UsageGroup> groups = await sql.QueryAsync("SELECT " + column + ", COUNT(*), SUM(requests), SUM(input_tokens), SUM(output_tokens) FROM trials t WHERE t.run_id = @p0 AND " + _NoTasks + " GROUP BY " + column + " ORDER BY SUM(input_tokens) + SUM(output_tokens) DESC, " + column + " LIMIT 100", values,
                        r => new UsageGroup { Key = r.Text(0), Runs = 1, Trials = r.Long(1), Requests = r.Long(2), InputTokens = r.Long(3), OutputTokens = r.Long(4) }).ConfigureAwait(false);
                    if (column == "dimension") ret.ByDimension = groups;
                    else ret.ByTemplate = groups;
                }
                return ret;
            }, token);
        }

        public Task<List<TimelineItem>> TimelineAsync(string trialId, CancellationToken token = default)
        {
            Require.NotBlank(trialId, nameof(trialId));
            string text = "SELECT id, parent_id, kind, name, status, start_ms, duration_ms, position FROM ("
                + "SELECT id, session_id AS parent_id, 'turn' AS kind, NULL AS name, NULL AS status, start_offset_ms AS start_ms, duration_ms, turn_index AS position, 0 AS rank FROM turns WHERE trial_id = @p0"
                + " UNION ALL SELECT id, turn_id, 'request', COALESCE(served_model, requested_model), status, start_offset_ms, duration_ms, 0, 1 FROM model_requests WHERE trial_id = @p0"
                + " UNION ALL SELECT id, request_id, 'attempt', provider_request_id, error_class, start_offset_ms, total_ms, number, 2 FROM request_attempts WHERE trial_id = @p0"
                + " UNION ALL SELECT id, session_id, 'toolCall', name, CASE WHEN is_error THEN 'error' WHEN malformed THEN 'malformed' ELSE 'succeeded' END, start_offset_ms, duration_ms, position, 3 FROM tool_calls WHERE trial_id = @p0"
                + " UNION ALL SELECT id, trial_id, 'command', executable, CASE WHEN timed_out THEN 'timedOut' ELSE NULL END, start_offset_ms, duration_ms, position, 4 FROM workspace_commands WHERE trial_id = @p0"
                + " UNION ALL SELECT id, trial_id, 'check', check_key, status, NULL, duration_ms, position, 5 FROM checks WHERE trial_id = @p0"
                + " UNION ALL SELECT id, check_id, 'judgeVote', judge_model, CASE WHEN passed THEN 'passed' WHEN NOT passed THEN 'failed' ELSE NULL END, NULL, NULL, vote_number, 6 FROM judge_votes WHERE trial_id = @p0"
                + ") items ORDER BY CASE WHEN start_ms IS NULL THEN 1 ELSE 0 END, start_ms, rank, position, id";
            return _Database.ReadAsync(sql => sql.QueryAsync(text, new object?[] { trialId }, r => new TimelineItem
            {
                Id = r.Text(0), ParentId = r.TextOrNull(1), Kind = r.Text(2), Name = r.TextOrNull(3), Status = r.TextOrNull(4), StartOffsetMs = r.NumberOrNull(5), DurationMs = r.NumberOrNull(6), Position = r.Int(7)
            }), token);
        }

        private static string Latency(string value, string from, string where)
        {
            return "WITH v AS (SELECT COALESCE(runs.model, 'unknown') AS k, " + value + " AS ms, ROW_NUMBER() OVER (PARTITION BY COALESCE(runs.model, 'unknown') ORDER BY " + value + ") AS rn, COUNT(*) OVER (PARTITION BY COALESCE(runs.model, 'unknown')) AS n FROM " + from + where
                + ") SELECT k, " + _Statistics + " FROM v GROUP BY k";
        }

        private static LatencyGroup ReadLatency(RowReader r, string source)
        {
            long count = r.Long(1);
            return new LatencyGroup
            {
                Key = r.Text(0), Source = source, Count = count, MinimumMs = r.NumberOrNull(2), MedianMs = r.NumberOrNull(3), MeanMs = r.NumberOrNull(4),
                P95Ms = count < 20 ? null : r.NumberOrNull(5), MaximumMs = r.NumberOrNull(6)
            };
        }

        private static SqlConditions Runs(TenantScope scope, AnalyticsFilter filter, bool everyModel = false)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(filter, nameof(filter));
            if (filter.Ordering != null) throw ServerException.Invalid("ordering", "invalid", "Analytics have a fixed order.");
            SqlConditions ret = new SqlConditions();
            ret.Equal("runs.tenant_id", scope.TenantId);
            ret.Equal("runs.subject_id", filter.SubjectId);
            if (!everyModel) ret.Equal("runs.model", filter.Model);
            ret.Equal("runs.hardware", filter.Hardware);
            ret.AtLeast("runs.created_utc", filter.CreatedAfterUtc);
            ret.Below("runs.created_utc", filter.CreatedBeforeUtc);
            if (filter.Search != null) ret.Search(new List<string> { "runs.name", "runs.model" }, filter.Search);
            return ret;
        }

        // Scores from changed tests are never mixed with those from the originals or from other changes.
        private static void Tests(SqlConditions conditions, AnalyticsFilter filter)
        {
            string tests = filter.Tests ?? "original";
            if (tests == "original") conditions.Raw("runs.changes_hash IS NULL");
            else conditions.Equal("runs.changes_hash", tests);
        }

        private static int Offset(AnalyticsFilter filter)
        {
            if (filter.ContinuationToken == null) return filter.Skip;
            if (filter.ContinuationToken.StartsWith('o') && Int32.TryParse(filter.ContinuationToken.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int offset)) return offset;
            throw new ServerException(ErrorCodes.InvalidContinuationToken, "The continuation token does not belong to this list.");
        }
    }
}
