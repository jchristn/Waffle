namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;

    internal abstract class DatabaseBase : IDatabase
    {
        private int _SchemaVersion = 0;

        public abstract DatabaseTypeEnum Type { get; }

        public int SchemaVersion
        {
            get { return _SchemaVersion; }
        }

        public IEntityMethods<Tenant> Tenants { get; }

        public IUserMethods Users { get; }

        public ICredentialMethods Credentials { get; }

        public ISessionMethods Sessions { get; }

        public IEntityMethods<AuditEvent> AuditEvents { get; }

        public IEntityMethods<Secret> Secrets { get; }

        public IEntityMethods<Subject> Subjects { get; }

        public IEntityMethods<Judge> Judges { get; }

        public IEntityMethods<Profile> Profiles { get; }

        public IEntityMethods<Suite> Suites { get; }

        public IEntityMethods<SuiteFile> SuiteFiles { get; }

        /// <inheritdoc/>
        public IEntityMethods<StoredTestChange> TestChanges { get; }

        /// <inheritdoc/>
        public ITestSetMethods TestSets { get; }

        public IEntityMethods<Pack> Packs { get; }

        public IEntityMethods<PackFile> PackFiles { get; }

        public IEntityMethods<Runner> Runners { get; }

        public IEntityMethods<RunnerEvent> RunnerEvents { get; }

        public IRunnerEnrollmentMethods RunnerEnrollments { get; }

        public IRunMethods Runs { get; }

        public IEntityMethods<RunSetting> RunSettings { get; }

        public IEntityMethods<RunPhase> RunPhases { get; }

        public IEntityMethods<RunEvent> RunEvents { get; }

        public IEntityMethods<RunJournalEntry> RunJournal { get; }

        public IEntityMethods<RunLabel> RunLabels { get; }

        public IEntityMethods<RunDimension> RunDimensions { get; }

        public IEntityMethods<RunSubDimension> RunSubDimensions { get; }

        public IEntityMethods<RunCase> RunCases { get; }

        public IEntityMethods<Trial> Trials { get; }

        public IEntityMethods<Check> Checks { get; }

        public IEntityMethods<JudgeVote> JudgeVotes { get; }

        public IEntityMethods<TaskResult> TaskResults { get; }

        public IEntityMethods<PerformanceSample> PerformanceSamples { get; }

        public IEntityMethods<PerformanceSummary> PerformanceSummaries { get; }

        public IEntityMethods<TrialSession> TrialSessions { get; }

        public IEntityMethods<Turn> Turns { get; }

        public IEntityMethods<ModelRequest> ModelRequests { get; }

        public IEntityMethods<RequestAttempt> RequestAttempts { get; }

        public IEntityMethods<ToolCallRecord> ToolCalls { get; }

        public IEntityMethods<WorkspaceCommand> WorkspaceCommands { get; }

        public IEntityMethods<FileChange> FileChanges { get; }

        public IEntityMethods<HarnessEvent> HarnessEvents { get; }

        public IPayloadMethods Payloads { get; }

        public IEntityMethods<PayloadReference> PayloadReferences { get; }

        public IEntityMethods<Baseline> Baselines { get; }

        public IEntityMethods<Comparison> Comparisons { get; }

        public IJobMethods Jobs { get; }

        public IRequestHistoryMethods RequestHistory { get; }

        public IAnalyticsMethods Analytics { get; }

        internal abstract SqlDialect Dialect { get; }

        protected abstract IReadOnlyList<Migration> Migrations { get; }

        protected abstract string MigrationTable { get; }

        protected DatabaseBase()
        {
            Tenants = new EntityMethods<Tenant>(this, Tables.TenantTable.Map);
            Users = new UserMethods(this);
            Credentials = new CredentialMethods(this);
            Sessions = new SessionMethods(this);
            AuditEvents = new EntityMethods<AuditEvent>(this, Tables.AuditEventTable.Map);
            Secrets = new EntityMethods<Secret>(this, Tables.SecretTable.Map);
            Subjects = new EntityMethods<Subject>(this, Tables.SubjectTable.Map);
            Judges = new EntityMethods<Judge>(this, Tables.JudgeTable.Map);
            Profiles = new EntityMethods<Profile>(this, Tables.ProfileTable.Map);
            Suites = new EntityMethods<Suite>(this, Tables.SuiteTable.Map);
            SuiteFiles = new EntityMethods<SuiteFile>(this, Tables.SuiteFileTable.Map);
            TestChanges = new EntityMethods<StoredTestChange>(this, Tables.StoredTestChangeTable.Map);
            TestSets = new TestSetMethods(this);
            Packs = new EntityMethods<Pack>(this, Tables.PackTable.Map);
            PackFiles = new EntityMethods<PackFile>(this, Tables.PackFileTable.Map);
            Runners = new EntityMethods<Runner>(this, Tables.RunnerTable.Map);
            RunnerEvents = new EntityMethods<RunnerEvent>(this, Tables.RunnerEventTable.Map);
            RunnerEnrollments = new RunnerEnrollmentMethods(this);
            Runs = new RunMethods(this);
            RunSettings = new EntityMethods<RunSetting>(this, Tables.RunSettingTable.Map);
            RunPhases = new EntityMethods<RunPhase>(this, Tables.RunPhaseTable.Map);
            RunEvents = new EntityMethods<RunEvent>(this, Tables.RunEventTable.Map);
            RunJournal = new EntityMethods<RunJournalEntry>(this, Tables.RunJournalEntryTable.Map);
            RunLabels = new EntityMethods<RunLabel>(this, Tables.RunLabelTable.Map);
            RunDimensions = new EntityMethods<RunDimension>(this, Tables.RunDimensionTable.Map);
            RunSubDimensions = new EntityMethods<RunSubDimension>(this, Tables.RunSubDimensionTable.Map);
            RunCases = new EntityMethods<RunCase>(this, Tables.RunCaseTable.Map);
            Trials = new EntityMethods<Trial>(this, Tables.TrialTable.Map);
            Checks = new EntityMethods<Check>(this, Tables.CheckTable.Map);
            JudgeVotes = new EntityMethods<JudgeVote>(this, Tables.JudgeVoteTable.Map);
            TaskResults = new EntityMethods<TaskResult>(this, Tables.TaskResultTable.Map);
            PerformanceSamples = new EntityMethods<PerformanceSample>(this, Tables.PerformanceSampleTable.Map);
            PerformanceSummaries = new EntityMethods<PerformanceSummary>(this, Tables.PerformanceSummaryTable.Map);
            TrialSessions = new EntityMethods<TrialSession>(this, Tables.TrialSessionTable.Map);
            Turns = new EntityMethods<Turn>(this, Tables.TurnTable.Map);
            ModelRequests = new EntityMethods<ModelRequest>(this, Tables.ModelRequestTable.Map);
            RequestAttempts = new EntityMethods<RequestAttempt>(this, Tables.RequestAttemptTable.Map);
            ToolCalls = new EntityMethods<ToolCallRecord>(this, Tables.ToolCallRecordTable.Map);
            WorkspaceCommands = new EntityMethods<WorkspaceCommand>(this, Tables.WorkspaceCommandTable.Map);
            FileChanges = new EntityMethods<FileChange>(this, Tables.FileChangeTable.Map);
            HarnessEvents = new EntityMethods<HarnessEvent>(this, Tables.HarnessEventTable.Map);
            Payloads = new PayloadMethods(this);
            PayloadReferences = new EntityMethods<PayloadReference>(this, Tables.PayloadReferenceTable.Map);
            Baselines = new EntityMethods<Baseline>(this, Tables.BaselineTable.Map);
            Comparisons = new EntityMethods<Comparison>(this, Tables.ComparisonTable.Map);
            Jobs = new JobMethods(this);
            RequestHistory = new RequestHistoryMethods(this);
            Analytics = new AnalyticsMethods(this);
        }

        public Task InitializeAsync(CancellationToken token = default)
        {
            return InitializeAsync(Migrations.Max(m => m.Version), token);
        }

        // A lower version than the newest gives the tables of an earlier server, for tests of the upgrade.
        internal async Task InitializeAsync(int version, CancellationToken token)
        {
            Require.Range(version, 1, Migrations.Max(m => m.Version), nameof(version));
            await PrepareAsync(token).ConfigureAwait(false);
            await WriteAsync(async sql =>
            {
                await LockSchemaAsync(sql).ConfigureAwait(false);
                await sql.ExecuteAsync(MigrationTable).ConfigureAwait(false);
                List<int> applied = await sql.QueryAsync("SELECT version FROM schema_migrations ORDER BY version", Array.Empty<object?>(), r => r.Int(0)).ConfigureAwait(false);
                CheckVersion(applied, Migrations.Max(m => m.Version));
                foreach (Migration migration in Migrations.OrderBy(m => m.Version).Where(m => m.Version <= version && !applied.Contains(m.Version)))
                {
                    foreach (string statement in migration.Statements) await sql.ExecuteAsync(statement).ConfigureAwait(false);
                    await sql.ExecuteAsync("INSERT INTO schema_migrations (version, name, applied_utc) VALUES (@p0, @p1, @p2)", migration.Version, migration.Name, Require.Now()).ConfigureAwait(false);
                }
                _SchemaVersion = Math.Max(version, applied.DefaultIfEmpty(0).Max());
                return true;
            }, token).ConfigureAwait(false);
        }

        // The statements of each version, for the test that published ones never change.
        internal IReadOnlyList<string> SchemaTexts()
        {
            return Migrations.OrderBy(m => m.Version).Select(m => String.Join("\n;\n", m.Statements)).ToList();
        }

        public Task CheckAsync(CancellationToken token = default)
        {
            return ReadAsync(async sql =>
            {
                int known = Migrations.Max(m => m.Version);
                List<int> applied = new List<int>();
                if (await HasMigrationsAsync(sql).ConfigureAwait(false)) applied = await sql.QueryAsync("SELECT version FROM schema_migrations ORDER BY version", Array.Empty<object?>(), r => r.Int(0)).ConfigureAwait(false);
                CheckVersion(applied, known);
                if (applied.Count < Migrations.Count && !await CanCreateAsync(sql).ConfigureAwait(false)) throw new InvalidOperationException("The user may not create tables in the database.");
                return true;
            }, token);
        }

        public async Task<bool> PingAsync(CancellationToken token = default)
        {
            try
            {
                return IsPresent() && await ReadAsync(sql => sql.ScalarAsync("SELECT 1", Array.Empty<object?>()), token).ConfigureAwait(false) == 1;
            }
            catch (ServerException e) when (e.Code == ErrorCodes.DatabaseUnavailable)
            {
                return false;
            }
        }

        public Task<DatabaseLoad> LoadAsync(CancellationToken token = default)
        {
            return ReadAsync(async sql => new DatabaseLoad
            {
                Runs = await CountAsync(sql, "runs", Enum.GetValues<RunStateEnum>().Except(RunStates.Ended)).ConfigureAwait(false),
                Jobs = await CountAsync(sql, "jobs", new List<JobStateEnum> { JobStateEnum.Queued, JobStateEnum.Running }).ConfigureAwait(false),
                Runners = await CountAsync(sql, "runners", Enum.GetValues<RunnerStateEnum>()).ConfigureAwait(false),
                ContentBytes = await sql.ScalarAsync("SELECT COALESCE(SUM(stored_bytes), 0) FROM payloads WHERE expired_utc IS NULL", Array.Empty<object?>()).ConfigureAwait(false),
                SizeBytes = await SizeAsync(sql).ConfigureAwait(false)
            }, token);
        }

        public Task<BatchOutcomeEnum> ApplyAsync(WriteBatch batch, CancellationToken token = default)
        {
            Require.NotNull(batch, nameof(batch));
            return WriteAsync(batch.RunAsync, token);
        }

        public abstract ValueTask DisposeAsync();

        internal async Task<TResult> ReadAsync<TResult>(Func<SqlSession, Task<TResult>> work, CancellationToken token)
        {
            try
            {
                using DbConnection connection = await OpenAsync(token).ConfigureAwait(false);
                return await work(new SqlSession(connection, null, Dialect, token)).ConfigureAwait(false);
            }
            catch (DbException e)
            {
                throw Translate(e, token);
            }
        }

        internal async Task<TResult> WriteAsync<TResult>(Func<SqlSession, Task<TResult>> work, CancellationToken token)
        {
            await EnterWriteAsync(token).ConfigureAwait(false);
            try
            {
                using DbConnection connection = await OpenAsync(token).ConfigureAwait(false);
                using DbTransaction transaction = await connection.BeginTransactionAsync(token).ConfigureAwait(false);
                TResult ret = await work(new SqlSession(connection, transaction, Dialect, token)).ConfigureAwait(false);
                await transaction.CommitAsync(token).ConfigureAwait(false);
                return ret;
            }
            catch (DbException e)
            {
                throw Translate(e, token);
            }
            finally
            {
                ExitWrite();
            }
        }

        /// <summary>
        /// Whether the storage is still there, for a database whose open connections would not notice that it is gone.
        /// </summary>
        /// <returns>True when it is there.</returns>
        protected virtual bool IsPresent()
        {
            return true;
        }

        protected abstract Task<long> SizeAsync(SqlSession sql);

        protected abstract Task<DbConnection> OpenAsync(CancellationToken token);

        protected abstract Task PrepareAsync(CancellationToken token);

        protected abstract Task LockSchemaAsync(SqlSession sql);

        protected abstract Task<bool> HasMigrationsAsync(SqlSession sql);

        protected abstract Task<bool> CanCreateAsync(SqlSession sql);

        protected abstract Task EnterWriteAsync(CancellationToken token);

        protected abstract void ExitWrite();

        private static void CheckVersion(List<int> applied, int known)
        {
            if (applied.Count > 0 && applied.Max() > known) throw new InvalidOperationException("The database has schema version " + applied.Max() + ", but this server knows only version " + known + ". Use a newer server.");
        }

        private static async Task<IReadOnlyDictionary<string, long>> CountAsync<T>(SqlSession sql, string table, IEnumerable<T> states) where T : struct, Enum
        {
            Dictionary<string, long> ret = states.ToDictionary(s => ServerJson.EnumText(s), s => 0L);
            SqlConditions conditions = new SqlConditions();
            conditions.In("state", ret.Keys.ToList());
            foreach (KeyValuePair<string, long> row in await sql.QueryAsync("SELECT state, COUNT(*) FROM " + table + conditions.Where + " GROUP BY state", conditions.Values, r => new KeyValuePair<string, long>(r.Text(0), r.Long(1))).ConfigureAwait(false)) ret[row.Key] = row.Value;
            return ret;
        }

        private static ServerException Taken(string index, DbException exception)
        {
            const string text = "Another record already has this name or key. Capital and small letters count as the same.";
            ServerException ret = new ServerException(ErrorCodes.Conflict, text, null, null, exception);
            string? field = index.Contains("_name", StringComparison.Ordinal) ? "name" : index.Contains("email", StringComparison.Ordinal) ? "email" : null;
            return field == null ? ret : ret.Field(field, "duplicate", text);
        }

        private Exception Translate(DbException exception, CancellationToken token)
        {
            if (token.IsCancellationRequested) return new OperationCanceledException("The database call was cancelled.", exception, token);
            if (Dialect.IsUniqueViolation(exception)) return Taken(Dialect.UniqueIndex(exception), exception);
            if (Dialect.IsForeignKeyViolation(exception)) return new ServerException(ErrorCodes.Conflict, "A record this one refers to does not exist.", null, null, exception);
            if (Dialect.IsUnavailable(exception)) return new ServerException(ErrorCodes.DatabaseUnavailable, "The database cannot be reached.", null, 5, exception);
            return new InvalidOperationException("The database refused a statement: " + exception.Message, exception);
        }
    }
}
