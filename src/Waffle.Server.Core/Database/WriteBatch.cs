namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Changes to several tables that are stored together or not at all. Not thread safe.
    /// </summary>
    public sealed class WriteBatch
    {
        private readonly List<Func<SqlSession, Task>> _Steps = new List<Func<SqlSession, Task>>();
        private string? _RunId = null;
        private int _Epoch = 0;
        private long _Sequence = 0;

        /// <summary>
        /// Number of steps.
        /// </summary>
        public int Count
        {
            get { return _Steps.Count; }
        }

        /// <summary>
        /// Apply the batch only when it belongs to the current execution attempt of a run and was not applied before.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Execution attempt, 0 or more.</param>
        /// <param name="sequence">Number of the batch in the attempt, rising from 1.</param>
        /// <returns>This batch.</returns>
        public WriteBatch ForRun(string runId, int epoch, long sequence)
        {
            _RunId = Require.NotBlank(runId, nameof(runId));
            _Epoch = Require.Range(epoch, 0, Int32.MaxValue, nameof(epoch));
            _Sequence = Require.Range(sequence, 1L, Int64.MaxValue, nameof(sequence));
            return this;
        }

        /// <summary>
        /// Insert records.
        /// </summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="records">Records.</param>
        /// <returns>This batch.</returns>
        public WriteBatch Add<T>(IReadOnlyList<T> records) where T : class, IEntity, new()
        {
            Require.NotNull(records, nameof(records));
            if (records.Count > 0) _Steps.Add(sql => TableSql.InsertAsync(sql, TableRegistry.For<T>(), records));
            return this;
        }

        /// <summary>
        /// Insert records, or replace those whose id exists.
        /// </summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="records">Records.</param>
        /// <returns>This batch.</returns>
        public WriteBatch Save<T>(IReadOnlyList<T> records) where T : class, IEntity, new()
        {
            Require.NotNull(records, nameof(records));
            if (records.Count > 0) _Steps.Add(async sql =>
            {
                Table<T> table = TableRegistry.For<T>();
                foreach (T record in records)
                {
                    if (!await TableSql.UpdateAsync(sql, table, record).ConfigureAwait(false)) await TableSql.InsertAsync(sql, table, new List<T> { record }).ConfigureAwait(false);
                }
            });
            return this;
        }

        /// <summary>
        /// Replace the fields of a record.
        /// </summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="record">Record.</param>
        /// <returns>This batch.</returns>
        public WriteBatch Update<T>(T record) where T : class, IEntity, new()
        {
            Require.NotNull(record, nameof(record));
            _Steps.Add(sql => TableSql.UpdateAsync(sql, TableRegistry.For<T>(), record));
            return this;
        }

        /// <summary>
        /// Delete the records that belong to a parent.
        /// </summary>
        /// <typeparam name="T">Record type. Its table must have a parent.</typeparam>
        /// <param name="parentId">Parent.</param>
        /// <returns>This batch.</returns>
        public WriteBatch DeleteChildren<T>(string parentId) where T : class, IEntity, new()
        {
            Require.NotBlank(parentId, nameof(parentId));
            Table<T> table = TableRegistry.For<T>();
            if (table.Parent == null) throw new InvalidOperationException("Table " + table.Name + " has no parent.");
            _Steps.Add(sql => sql.ExecuteAsync("DELETE FROM " + table.Name + " WHERE " + table.Parent + " = @p0", parentId));
            return this;
        }

        /// <summary>
        /// Remove the payload references of a record. Cleanup deletes payloads without references later.
        /// </summary>
        /// <param name="ownerType">Kind of record.</param>
        /// <param name="ownerId">Record.</param>
        /// <returns>This batch.</returns>
        public WriteBatch ReleaseOwner(string ownerType, string ownerId)
        {
            Require.NotBlank(ownerType, nameof(ownerType));
            Require.NotBlank(ownerId, nameof(ownerId));
            return Step(sql => sql.ExecuteAsync("DELETE FROM payload_references WHERE owner_type = @p0 AND owner_id = @p1", ownerType, ownerId));
        }

        /// <summary>
        /// Insert records, leaving out those that break a unique rule of the table because they are stored already.
        /// </summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="records">Records.</param>
        /// <returns>This batch.</returns>
        public WriteBatch AddNew<T>(IReadOnlyList<T> records) where T : class, IEntity, new()
        {
            Require.NotNull(records, nameof(records));
            if (records.Count > 0) _Steps.Add(sql => TableSql.InsertAsync(sql, TableRegistry.For<T>(), records, " ON CONFLICT DO NOTHING"));
            return this;
        }

        /// <summary>
        /// Delete the conversation, checks and content uses of a trial that ran again. Its requests stay, because they were sent.
        /// </summary>
        /// <param name="trialId">Trial.</param>
        /// <returns>This batch.</returns>
        public WriteBatch DeleteTrace(string trialId)
        {
            Require.NotBlank(trialId, nameof(trialId));
            foreach (string table in new string[] { "trial_sessions", "turns", "tool_calls", "workspace_commands", "file_changes", "harness_events", "checks", "judge_votes" })
            {
                _Steps.Add(sql => sql.ExecuteAsync("DELETE FROM payload_references WHERE owner_id IN (SELECT id FROM " + table + " WHERE trial_id = @p0)", trialId));
                _Steps.Add(sql => sql.ExecuteAsync("DELETE FROM " + table + " WHERE trial_id = @p0", trialId));
            }
            _Steps.Add(sql => sql.ExecuteAsync("UPDATE model_requests SET turn_id = NULL, check_id = NULL WHERE trial_id = @p0", trialId));
            return this;
        }

        /// <summary>
        /// Delete the telemetry of a run that was stored since a time, with its content uses. Cases stay, because an attempt that
        /// follows has the same ones.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="sinceUtc">Rows created before this time stay.</param>
        /// <returns>This batch.</returns>
        internal WriteBatch DeleteTelemetry(string runId, DateTime sinceUtc)
        {
            Require.NotBlank(runId, nameof(runId));
            DateTime since = Require.Utc(sinceUtc);
            foreach (string table in new string[] { "trial_sessions", "turns", "tool_calls", "workspace_commands", "file_changes", "harness_events", "checks", "judge_votes", "request_attempts", "model_requests", "performance_samples", "run_phases", "trials" })
            {
                _Steps.Add(sql => sql.ExecuteAsync("DELETE FROM payload_references WHERE run_id = @p0 AND owner_id IN (SELECT id FROM " + table + " WHERE run_id = @p0 AND created_utc >= @p1)", runId, since));
                _Steps.Add(sql => sql.ExecuteAsync("DELETE FROM " + table + " WHERE run_id = @p0 AND created_utc >= @p1", runId, since));
            }
            return this;
        }

        /// <summary>
        /// Replace the fields of a run that its execution fills in. Fields that users and the scheduler change meanwhile,
        /// such as the name and the state, stay as they are.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>This batch.</returns>
        public WriteBatch UpdateResult(Run run)
        {
            Require.NotNull(run, nameof(run));
            _Steps.Add(sql => TableSql.UpdateAsync(sql, TableRegistry.For<Run>(), run, RunMethods.LiveColumns));
            return this;
        }

        /// <summary>
        /// Mark the phases of a run that are still running as cancelled, because what ran them ended without saying so.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="first">Whether to do it before everything else in this batch, which can hold new phases. Default false.</param>
        /// <returns>This batch.</returns>
        internal WriteBatch ClosePhases(string runId, bool first = false)
        {
            Require.NotBlank(runId, nameof(runId));
            _Steps.Insert(first ? 0 : _Steps.Count, sql => sql.ExecuteAsync(RunMethods.ClosePhases, runId));
            return this;
        }

        internal WriteBatch UseTestSets(Run run, IReadOnlyList<TestSet> sets)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(sets, nameof(sets));
            return sets.Count < 1 ? this : Step(sql => TestSetMethods.UseAsync(sql, run, sets));
        }

        internal WriteBatch Step(Func<SqlSession, Task> step)
        {
            _Steps.Add(Require.NotNull(step, nameof(step)));
            return this;
        }

        internal async Task<BatchOutcomeEnum> RunAsync(SqlSession sql)
        {
            if (_RunId != null)
            {
                int current = await sql.ExecuteAsync("UPDATE runs SET last_sequence = @p0 WHERE id = @p1 AND epoch = @p2 AND last_sequence < @p0", _Sequence, _RunId, _Epoch).ConfigureAwait(false);
                if (current < 1)
                {
                    long same = await sql.ScalarAsync("SELECT COUNT(*) FROM runs WHERE id = @p0 AND epoch = @p1", new object?[] { _RunId, _Epoch }).ConfigureAwait(false);
                    return same > 0 ? BatchOutcomeEnum.Duplicate : BatchOutcomeEnum.Stale;
                }
            }
            foreach (Func<SqlSession, Task> step in _Steps.ToList()) await step(sql).ConfigureAwait(false);
            return BatchOutcomeEnum.Applied;
        }
    }
}
