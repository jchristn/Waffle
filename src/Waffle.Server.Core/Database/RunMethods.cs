namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal sealed class RunMethods : EntityMethods<Run>, IRunMethods
    {
        private static readonly string[] _TelemetryTables = new string[]
        {
            "request_attempts", "model_requests", "tool_calls", "workspace_commands", "file_changes", "harness_events", "turns", "trial_sessions", "run_events", "run_journal"
        };

        private const string _Evaluate = "evaluate";
        private const string _Packs = "packs";

        /// <summary>
        /// Ends the steps of run `@p0` that are still open, with what they had done, because nobody else will say it.
        /// </summary>
        internal const string ClosePhases = "UPDATE run_phases SET status = 'cancelled', completed_count = " + _Done + " WHERE run_id = @p0 AND status = 'running'";

        private const string _Finished = "CASE name WHEN 'performance' THEN (SELECT COUNT(*) FROM performance_samples p WHERE p.run_id = @p0)"
            + " WHEN 'evaluate' THEN (SELECT COUNT(*) FROM trials t WHERE t.run_id = @p0 AND t.status IN ('graded', 'error', 'notApplicable') AND t.dimension NOT LIKE 'pack:%')"
            + " WHEN 'packs' THEN (SELECT COUNT(*) FROM trials t WHERE t.run_id = @p0 AND t.status IN ('graded', 'error', 'notApplicable') AND t.dimension LIKE 'pack:%') ELSE completed_count END";
        private const string _Done = "CASE WHEN item_count > 0 AND (" + _Finished + ") > item_count THEN item_count ELSE (" + _Finished + ") END";

        /// <summary>
        /// Columns that change while a run executes, by users or the scheduler.
        /// </summary>
        internal static IReadOnlyCollection<string> LiveColumns { get; } = new HashSet<string> { "name", "labels", "hardware", "pinned", "state", "epoch", "last_sequence", "content_expired_utc" };

        internal RunMethods(DatabaseBase database) : base(database, RunTable.Map)
        {
        }

        public Task<Run?> ReadByIdempotencyKeyAsync(string tenantId, string key, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotBlank(key, nameof(key));
            return FirstAsync(TenantScope.For(tenantId), "idempotency_key", key, token);
        }

        public Task<Run?> ReadByReportHashAsync(string tenantId, string reportHash, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotBlank(reportHash, nameof(reportHash));
            return FirstAsync(TenantScope.For(tenantId), "report_hash", reportHash, token);
        }

        public Task<List<Run>> ReadByStatesAsync(IReadOnlyCollection<RunStateEnum> states, CancellationToken token = default)
        {
            Require.NotNull(states, nameof(states));
            SqlConditions conditions = new SqlConditions();
            conditions.In("state", states);
            return Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, " ORDER BY created_utc, id LIMIT 1000", true), token);
        }

        public Task<long> CountAsync(TenantScope scope, IReadOnlyCollection<RunStateEnum> states, CancellationToken token = default)
        {
            Require.NotNull(states, nameof(states));
            SqlConditions conditions = new SqlConditions();
            conditions.Tenant(Table.Mode, scope);
            conditions.In("state", states);
            return Database.ReadAsync(sql => sql.ScalarAsync("SELECT COUNT(*) FROM runs" + conditions.Where, conditions.Values), token);
        }

        public Task<Run?> TransitionAsync(string id, IReadOnlyCollection<RunStateEnum> from, RunStateEnum to, bool newEpoch = false, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            Require.NotNull(from, nameof(from));
            SqlConditions conditions = new SqlConditions();
            string set = "state = " + conditions.Add(Require.Defined(to, nameof(to))) + ", updated_utc = " + conditions.Add(Require.Now());
            // How it ended before says nothing about a run that is on its way again.
            if (to == RunStateEnum.Queued || to == RunStateEnum.WaitingForRunner) set += ", error_code = NULL, error_message = NULL";
            if (newEpoch) set += ", epoch = epoch + 1, last_sequence = 0";
            conditions.Equal("id", id);
            conditions.In("state", from);
            return Database.WriteAsync(async sql =>
            {
                if (await sql.ExecuteAsync("UPDATE runs SET " + set + conditions.Where, conditions.Values.ToArray()).ConfigureAwait(false) < 1) return null;
                // Nothing works on a run that waited or was paused, so nobody else would end its steps.
                if (to == RunStateEnum.Cancelled) await sql.ExecuteAsync(ClosePhases, id).ConfigureAwait(false);
                SqlConditions read = new SqlConditions();
                read.Equal("id", id);
                return (await TableSql.SelectAsync(sql, Table, read, "", true).ConfigureAwait(false)).FirstOrDefault();
            }, token);
        }

        public Task<bool> UpdateDetailsAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            return Database.WriteAsync(async sql =>
            {
                if (await sql.ExecuteAsync("UPDATE runs SET name = @p0, labels = @p1, hardware = @p2, updated_utc = @p3 WHERE id = @p4", run.Name, run.Labels, run.Hardware, Require.Now(), run.Id).ConfigureAwait(false) < 1) return false;
                await sql.ExecuteAsync("DELETE FROM run_labels WHERE run_id = @p0", run.Id).ConfigureAwait(false);
                await TableSql.InsertAsync(sql, RunLabelTable.Map, run.Labels.Select(l => new RunLabel { TenantId = run.TenantId, RunId = run.Id, Name = l.Key, Value = l.Value }).ToList()).ConfigureAwait(false);
                return true;
            }, token);
        }

        public Task<bool> UpdateCountersAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            SqlConditions conditions = new SqlConditions();
            Dictionary<string, object?> counters = new Dictionary<string, object?>
            {
                { "completed_trials", run.CompletedTrials }, { "error_count", run.ErrorCount }, { "checks_total", run.ChecksTotal }, { "checks_passed", run.ChecksPassed },
                { "requests", run.Requests }, { "retries", run.Retries }, { "input_tokens", run.InputTokens }, { "output_tokens", run.OutputTokens }, { "estimated_cost_usd", run.EstimatedCostUsd },
                { "judge_requests", run.JudgeRequests }, { "judge_input_tokens", run.JudgeInputTokens }, { "judge_output_tokens", run.JudgeOutputTokens }, { "judge_cost_usd", run.JudgeCostUsd },
                { "pack_requests", run.PackRequests }, { "pack_input_tokens", run.PackInputTokens }, { "pack_output_tokens", run.PackOutputTokens }, { "pack_cost_usd", run.PackCostUsd }
            };
            string set = String.Join(", ", counters.Select(c => c.Key + " = " + (c.Value == null ? "NULL" : conditions.Add(c.Value))));
            conditions.Equal("id", run.Id);
            conditions.Equal("epoch", run.Epoch);
            conditions.In("state", RunStates.Active);
            return Database.WriteAsync(async sql => await sql.ExecuteAsync("UPDATE runs SET " + set + conditions.Where, conditions.Values.ToArray()).ConfigureAwait(false) > 0, token);
        }

        public async Task<bool> SetPinnedAsync(string id, bool pinned, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            return await Database.WriteAsync(sql => sql.ExecuteAsync("UPDATE runs SET pinned = @p0, updated_utc = @p1 WHERE id = @p2", pinned, Require.Now(), id), token).ConfigureAwait(false) > 0;
        }

        public Task<List<Run>> ReadContentExpiredAsync(DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            SqlConditions conditions = new SqlConditions();
            conditions.Equal("pinned", false);
            conditions.Raw("content_expired_utc IS NULL");
            conditions.In("state", RunStates.Ended);
            // An imported run may have ended long ago, but its content is new here.
            conditions.Below("created_utc", utc);
            conditions.Raw("(completed_utc IS NULL OR completed_utc < " + conditions.Add(utc) + ")");
            return Database.ReadAsync(sql => TableSql.SelectAsync(sql, Table, conditions, " ORDER BY created_utc, id LIMIT 1000", true), token);
        }

        public Task<long> DeleteTelemetryAsync(DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            return Database.WriteAsync(async sql =>
            {
                long ret = 0;
                foreach (string table in _TelemetryTables)
                {
                    SqlConditions conditions = new SqlConditions();
                    conditions.Equal("pinned", false);
                    conditions.In("state", RunStates.Ended);
                    conditions.Below("created_utc", utc);
                    conditions.Raw("(completed_utc IS NULL OR completed_utc < " + conditions.Add(utc) + ")");
                    ret += await sql.ExecuteAsync("DELETE FROM " + table + " WHERE run_id IN (SELECT id FROM runs" + conditions.Where + ")", conditions.Values.ToArray()).ConfigureAwait(false);
                }
                return ret;
            }, token);
        }

        /// <inheritdoc />
        public Task<bool> ExpireContentAsync(string id, DateTime utc, CancellationToken token = default)
        {
            utc = Require.Utc(utc);
            Require.NotBlank(id, nameof(id));
            SqlConditions conditions = new SqlConditions();
            string time = conditions.Add(utc);
            conditions.Equal("id", id);
            conditions.Equal("pinned", false);
            // Someone may have continued the run since it was found, and it then needs its journal.
            conditions.In("state", RunStates.Ended);
            return Database.WriteAsync(async sql =>
            {
                if (await sql.ExecuteAsync("UPDATE runs SET replay_blocked_by = CASE WHEN report_payload_id IS NULL THEN 'noReport' ELSE 'noConversations' END, content_expired_utc = " + time + ", updated_utc = " + time + conditions.Where, conditions.Values.ToArray()).ConfigureAwait(false) < 1) return false;
                await sql.ExecuteAsync("DELETE FROM payload_references WHERE run_id = @p0 AND field <> 'report'", id).ConfigureAwait(false);
                // The journal of a run that did not complete repeats its conversations.
                await sql.ExecuteAsync("DELETE FROM run_journal WHERE run_id = @p0", id).ConfigureAwait(false);
                return true;
            }, token);
        }

        /// <inheritdoc />
        public Task<bool> DeleteEndedAsync(string id, CancellationToken token = default)
        {
            Require.NotBlank(id, nameof(id));
            SqlConditions conditions = new SqlConditions();
            conditions.Equal("id", id);
            conditions.Equal("pinned", false);
            conditions.In("state", RunStates.Ended);
            conditions.Raw("NOT EXISTS (SELECT 1 FROM baselines WHERE baselines.run_id = runs.id)");
            return Database.WriteAsync(async sql =>
            {
                List<string> sets = await TestSetMethods.IdsAsync(sql, id).ConfigureAwait(false);
                if (await sql.ExecuteAsync("DELETE FROM runs" + conditions.Where, conditions.Values.ToArray()).ConfigureAwait(false) < 1) return false;
                await TestSetMethods.ReleaseAsync(sql, sets).ConfigureAwait(false);
                await sql.ExecuteAsync("DELETE FROM payload_references WHERE run_id = @p0", id).ConfigureAwait(false);
                return true;
            }, token);
        }

        /// <inheritdoc />
        public Task<bool> UpdateResultAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            run.UpdatedUtc = Require.Now();
            return Database.WriteAsync(sql => TableSql.UpdateAsync(sql, Table, run, LiveColumns), token);
        }

        /// <inheritdoc />
        public async Task AddRatesAsync(IReadOnlyCollection<Run> runs, CancellationToken token = default)
        {
            Require.NotNull(runs, nameof(runs));
            // A replay repeats the numbers of its original run and sends nothing to the model.
            List<Run> ended = runs.Where(r => r != null && RunStates.Ended.Contains(r.State) && r.Source != RunSourceEnum.Replay && (r.OutputTokens > 0 || r.PackOutputTokens > 0)).ToList();
            if (ended.Count < 1) return;
            SqlConditions conditions = new SqlConditions();
            conditions.In("run_id", ended.Select(r => r.Id).Distinct(StringComparer.Ordinal).ToList());
            conditions.In("name", new List<string> { _Evaluate, _Packs });
            conditions.Raw("status <> 'skipped'");
            List<RunPhase> steps = await Database.ReadAsync(sql => sql.QueryAsync("SELECT run_id, name, duration_ms FROM run_phases" + conditions.Where, conditions.Values, r => new RunPhase { RunId = r.Text(0), Name = r.Text(1), DurationMs = r.NumberOrNull(2) }), token).ConfigureAwait(false);
            ILookup<string, RunPhase> known = steps.ToLookup(p => p.RunId, StringComparer.Ordinal);
            foreach (Run run in ended) run.TokensPerSecond = Rate(run, known[run.Id].ToList());
        }

        private static double? Rate(Run run, List<RunPhase> steps)
        {
            // A report that was imported has no steps, only the time of everything it did. With measurements in it, that says nothing about the cases.
            if (steps.Count < 1) return run.Source == RunSourceEnum.Import && run.MeasurementRequests < 1 && run.DurationMs > 0 ? RunTotals.Sum(run.OutputTokens, run.PackOutputTokens) / (run.DurationMs.Value / 1000.0) : null;
            // The time of a step that did not say what it used would make the other one look slow. A continued run has a row for each part.
            List<RunPhase> counted = steps.Where(p => p.Name == _Evaluate ? run.OutputTokens > 0 : run.PackOutputTokens > 0).ToList();
            // The time of a step that a crash cut off is not known, and its tokens are in the sum.
            if (counted.Count < 1 || counted.Any(p => p.DurationMs == null)) return null;
            double ms = counted.Sum(p => p.DurationMs!.Value);
            long tokens = RunTotals.Sum(counted.Any(p => p.Name == _Evaluate) ? run.OutputTokens : 0, counted.Any(p => p.Name == _Packs) ? run.PackOutputTokens : 0);
            return ms > 0 ? tokens / (ms / 1000) : null;
        }
    }
}
