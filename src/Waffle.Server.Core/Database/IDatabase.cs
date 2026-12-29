namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// The database of the server. One driver for each supported database implements it. Thread safe.
    /// </summary>
    public interface IDatabase : IAsyncDisposable
    {
        /// <summary>
        /// Database product.
        /// </summary>
        DatabaseTypeEnum Type { get; }

        /// <summary>
        /// Version of the schema after <see cref="InitializeAsync"/>.
        /// </summary>
        int SchemaVersion { get; }

        /// <summary>
        /// Storage of tenants.
        /// </summary>
        IEntityMethods<Tenant> Tenants { get; }

        /// <summary>
        /// Storage of users.
        /// </summary>
        IUserMethods Users { get; }

        /// <summary>
        /// Storage of credentials.
        /// </summary>
        ICredentialMethods Credentials { get; }

        /// <summary>
        /// Storage of sessions.
        /// </summary>
        ISessionMethods Sessions { get; }

        /// <summary>
        /// Storage of audit events.
        /// </summary>
        IEntityMethods<AuditEvent> AuditEvents { get; }

        /// <summary>
        /// Storage of secrets.
        /// </summary>
        IEntityMethods<Secret> Secrets { get; }

        /// <summary>
        /// Storage of subjects.
        /// </summary>
        IEntityMethods<Subject> Subjects { get; }

        /// <summary>
        /// Storage of judges.
        /// </summary>
        IEntityMethods<Judge> Judges { get; }

        /// <summary>
        /// Storage of profiles.
        /// </summary>
        IEntityMethods<Profile> Profiles { get; }

        /// <summary>
        /// Storage of suites.
        /// </summary>
        IEntityMethods<Suite> Suites { get; }

        /// <summary>
        /// Storage of suite files.
        /// </summary>
        IEntityMethods<SuiteFile> SuiteFiles { get; }

        /// <summary>
        /// Storage of changes of tests that ship with Waffle.
        /// </summary>
        IEntityMethods<StoredTestChange> TestChanges { get; }

        /// <summary>
        /// Storage of the suite files of runs.
        /// </summary>
        ITestSetMethods TestSets { get; }

        /// <summary>
        /// Storage of packs.
        /// </summary>
        IEntityMethods<Pack> Packs { get; }

        /// <summary>
        /// Storage of pack files.
        /// </summary>
        IEntityMethods<PackFile> PackFiles { get; }

        /// <summary>
        /// Storage of runners.
        /// </summary>
        IEntityMethods<Runner> Runners { get; }

        /// <summary>
        /// Storage of runner events.
        /// </summary>
        IEntityMethods<RunnerEvent> RunnerEvents { get; }

        /// <summary>
        /// Storage of runner enrollments.
        /// </summary>
        IRunnerEnrollmentMethods RunnerEnrollments { get; }

        /// <summary>
        /// Storage of runs.
        /// </summary>
        IRunMethods Runs { get; }

        /// <summary>
        /// Storage of run settings.
        /// </summary>
        IEntityMethods<RunSetting> RunSettings { get; }

        /// <summary>
        /// Storage of run phases.
        /// </summary>
        IEntityMethods<RunPhase> RunPhases { get; }

        /// <summary>
        /// Storage of run events.
        /// </summary>
        IEntityMethods<RunEvent> RunEvents { get; }

        /// <summary>
        /// Storage of run journal.
        /// </summary>
        IEntityMethods<RunJournalEntry> RunJournal { get; }

        /// <summary>
        /// Storage of run labels.
        /// </summary>
        IEntityMethods<RunLabel> RunLabels { get; }

        /// <summary>
        /// Storage of run dimensions.
        /// </summary>
        IEntityMethods<RunDimension> RunDimensions { get; }

        /// <summary>
        /// Storage of run subdimensions.
        /// </summary>
        IEntityMethods<RunSubDimension> RunSubDimensions { get; }

        /// <summary>
        /// Storage of run cases.
        /// </summary>
        IEntityMethods<RunCase> RunCases { get; }

        /// <summary>
        /// Storage of trials.
        /// </summary>
        IEntityMethods<Trial> Trials { get; }

        /// <summary>
        /// Storage of checks.
        /// </summary>
        IEntityMethods<Check> Checks { get; }

        /// <summary>
        /// Storage of judge votes.
        /// </summary>
        IEntityMethods<JudgeVote> JudgeVotes { get; }

        /// <summary>
        /// Storage of task results.
        /// </summary>
        IEntityMethods<TaskResult> TaskResults { get; }

        /// <summary>
        /// Storage of performance samples.
        /// </summary>
        IEntityMethods<PerformanceSample> PerformanceSamples { get; }

        /// <summary>
        /// Storage of performance summaries.
        /// </summary>
        IEntityMethods<PerformanceSummary> PerformanceSummaries { get; }

        /// <summary>
        /// Storage of trial sessions.
        /// </summary>
        IEntityMethods<TrialSession> TrialSessions { get; }

        /// <summary>
        /// Storage of turns.
        /// </summary>
        IEntityMethods<Turn> Turns { get; }

        /// <summary>
        /// Storage of model requests.
        /// </summary>
        IEntityMethods<ModelRequest> ModelRequests { get; }

        /// <summary>
        /// Storage of request attempts.
        /// </summary>
        IEntityMethods<RequestAttempt> RequestAttempts { get; }

        /// <summary>
        /// Storage of tool calls.
        /// </summary>
        IEntityMethods<ToolCallRecord> ToolCalls { get; }

        /// <summary>
        /// Storage of workspace commands.
        /// </summary>
        IEntityMethods<WorkspaceCommand> WorkspaceCommands { get; }

        /// <summary>
        /// Storage of file changes.
        /// </summary>
        IEntityMethods<FileChange> FileChanges { get; }

        /// <summary>
        /// Storage of harness events.
        /// </summary>
        IEntityMethods<HarnessEvent> HarnessEvents { get; }

        /// <summary>
        /// Storage of payloads.
        /// </summary>
        IPayloadMethods Payloads { get; }

        /// <summary>
        /// Storage of payload references.
        /// </summary>
        IEntityMethods<PayloadReference> PayloadReferences { get; }

        /// <summary>
        /// Storage of baselines.
        /// </summary>
        IEntityMethods<Baseline> Baselines { get; }

        /// <summary>
        /// Storage of comparisons.
        /// </summary>
        IEntityMethods<Comparison> Comparisons { get; }

        /// <summary>
        /// Storage of jobs.
        /// </summary>
        IJobMethods Jobs { get; }

        /// <summary>
        /// Storage of request history.
        /// </summary>
        IRequestHistoryMethods RequestHistory { get; }

        /// <summary>
        /// Queries that summarize results.
        /// </summary>
        IAnalyticsMethods Analytics { get; }

        /// <summary>
        /// Create or update the schema. Safe to repeat, and safe when two servers start together.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task InitializeAsync(CancellationToken token = default);

        /// <summary>
        /// Check that <see cref="InitializeAsync"/> can succeed: that the database can be opened, is not newer than this
        /// server and takes missing tables. Changes nothing.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="InvalidOperationException">The database cannot be used. The message tells why.</exception>
        Task CheckAsync(CancellationToken token = default);

        /// <summary>
        /// Check that the database answers.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when it answers.</returns>
        Task<bool> PingAsync(CancellationToken token = default);

        /// <summary>
        /// Count what waits and runs, and measure the storage.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Load.</returns>
        Task<DatabaseLoad> LoadAsync(CancellationToken token = default);

        /// <summary>
        /// Apply every change of a batch in one transaction.
        /// </summary>
        /// <param name="batch">Changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Whether the batch was applied, or why not.</returns>
        Task<BatchOutcomeEnum> ApplyAsync(WriteBatch batch, CancellationToken token = default);
    }
}
