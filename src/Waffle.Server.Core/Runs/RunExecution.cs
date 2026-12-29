namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Execution;
    using Waffle.Reporting;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// One attempt to execute a run: what to do, and the way to store what happens. Everything stored carries the number of
    /// the attempt, so an attempt that lost the run cannot write to it any more.
    /// </summary>
    public sealed class RunExecution
    {
        private static readonly TimeSpan _ProgressInterval = TimeSpan.FromMilliseconds(500);
        private readonly IDatabase _Database;
        private readonly EventHub _Events;
        private readonly SemaphoreSlim _Writing = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _Pause = new CancellationTokenSource();
        private readonly object _Lock = new object();
        private long _Sequence;
        private long _EventSequence = 0;
        private long _LastProgress = 0;
        private IReadOnlyDictionary<string, RunJudge> _NamedJudges = new Dictionary<string, RunJudge>();
        private IReadOnlyList<ISuiteSource> _Suites = new List<ISuiteSource>();
        private RunProgress? _Held = null;
        private RunProgress? _Latest = null;
        private RunProgress? _Most = null;
        private bool _ProgressEnded = false;

        /// <summary>
        /// Run as it was when the attempt started.
        /// </summary>
        public Run Run { get; }

        /// <summary>
        /// Start request, or null for a replay.
        /// </summary>
        public RunRequest? Request { get; init; }

        /// <summary>
        /// Subject, or null for a replay. <see cref="Services.SubjectService.BuildSpecAsync"/> gives its key.
        /// </summary>
        public Subject? Subject { get; init; }

        /// <summary>
        /// Judge, or null.
        /// </summary>
        public Judge? Judge { get; init; }

        /// <summary>
        /// Subject of the judge, or null.
        /// </summary>
        public Subject? JudgeSubject { get; init; }

        /// <summary>
        /// Whether the run had ended as incomplete and a user continues it. Errored trials then run again if it was errors that
        /// ended it. A pause, a cancellation or a restart of the server is not an error, so nothing runs again after it. Default false.
        /// </summary>
        public bool ContinuesIncomplete { get; init; } = false;

        /// <summary>
        /// Judges the profile refers to, by the name used there. Default empty.
        /// Not null.
        /// </summary>
        public IReadOnlyDictionary<string, RunJudge> NamedJudges
        {
            get { return _NamedJudges; }
            init { _NamedJudges = Require.NotNull(value); }
        }

        /// <summary>
        /// Profile, or null for the defaults.
        /// </summary>
        public RunProfile? Profile { get; init; }

        /// <summary>
        /// Explicit settings, or null.
        /// </summary>
        public RunSettings? Settings { get; init; }

        /// <summary>
        /// Stored suites beside the built-in ones.
        /// Not null.
        /// </summary>
        public IReadOnlyList<ISuiteSource> Suites
        {
            get { return _Suites; }
            init { _Suites = Require.NotNull(value); }
        }

        /// <summary>
        /// Report whose conversations a replay judges again, or null.
        /// </summary>
        public EvaluationReport? ReplayOf { get; init; }

        /// <summary>
        /// Collects content of the run. Create one for each batch.
        /// </summary>
        public Func<PayloadBatch> NewPayloads { get; }

        /// <summary>
        /// Cancelled when a user pauses the run. Finish active trials, start no new ones, and return <c>paused</c>.
        /// </summary>
        public CancellationToken PauseRequested
        {
            get { return _Pause.Token; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="events">Events.</param>
        public RunExecution(Run run, IDatabase database, ContentStore store, EventHub events)
        {
            Run = Require.NotNull(run, nameof(run));
            _Database = Require.NotNull(database, nameof(database));
            Require.NotNull(store, nameof(store));
            _Events = Require.NotNull(events, nameof(events));
            _Sequence = run.LastSequence;
            Standings = new RunStandings(this, database);
            NewPayloads = () => new PayloadBatch(store, run.TenantId, run.Id);
        }

        /// <summary>
        /// Store rows of the run. Batches are stored in the order of the calls.
        /// </summary>
        /// <param name="batch">Rows and content.</param>
        /// <param name="kinds">Lists that changed, named like their route, such as <c>trials</c>.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the run belongs to a newer attempt. Stop working then.</returns>
        public async Task<bool> WriteAsync(WriteBatch batch, IReadOnlyList<string> kinds, CancellationToken token = default)
        {
            Require.NotNull(batch, nameof(batch));
            Require.NotNull(kinds, nameof(kinds));
            await _Writing.WaitAsync(token).ConfigureAwait(false);
            try
            {
                BatchOutcomeEnum outcome = await _Database.ApplyAsync(batch.ForRun(Run.Id, Run.Epoch, _Sequence + 1), token).ConfigureAwait(false);
                if (outcome == BatchOutcomeEnum.Stale) return false;
                _Sequence++;
            }
            finally
            {
                _Writing.Release();
            }
            if (!ReferenceEquals(kinds, RunStandings.Kinds) && kinds.Any(k => k == "trials" || k == "sessions" || k == "cases")) Standings.Changed();
            if (kinds.Count > 0) _Events.Publish("run.results", Run.TenantId, Run.Id, new Dictionary<string, object> { { "id", Run.Id }, { "kinds", kinds } });
            return true;
        }

        /// <summary>
        /// Store and announce an event of the run.
        /// </summary>
        /// <param name="item">Event. Tenant, run and sequence are filled in.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the run belongs to a newer attempt.</returns>
        public async Task<bool> RecordAsync(RunEvent item, CancellationToken token = default)
        {
            Require.NotNull(item, nameof(item));
            item.TenantId = Run.TenantId;
            item.RunId = Run.Id;
            // The attempt is part of the number, so events of a resumed run follow those before.
            item.Sequence = Run.Epoch * 1000000000L + Interlocked.Increment(ref _EventSequence);
            bool ret = await WriteAsync(new WriteBatch().Add(new List<RunEvent> { item }), new List<string>(), token).ConfigureAwait(false);
            if (ret) _Events.Publish("run.event", Run.TenantId, Run.Id, item);
            return ret;
        }

        /// <summary>
        /// Store resume records. A record with a known kind and key is left as it is.
        /// </summary>
        /// <param name="entries">Records. Tenant, run and attempt are filled in.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the run belongs to a newer attempt.</returns>
        public Task<bool> JournalAsync(IReadOnlyList<RunJournalEntry> entries, CancellationToken token = default)
        {
            Require.NotNull(entries, nameof(entries));
            foreach (RunJournalEntry entry in entries)
            {
                entry.TenantId = Run.TenantId;
                entry.RunId = Run.Id;
                entry.Epoch = Run.Epoch;
            }
            return WriteAsync(new WriteBatch().AddNew(entries), new List<string>(), token);
        }

        /// <summary>
        /// Read every resume record of earlier attempts, in the order they were written.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        public Task<List<RunJournalEntry>> ReadJournalAsync(CancellationToken token = default)
        {
            return ReadJournalAsync(_Database, Run, token);
        }

        /// <summary>
        /// Names of the own cases of the run, as they were planned.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Name by case key.</returns>
        internal async Task<Dictionary<string, string>> CaseNamesAsync(CancellationToken token)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            // Only suites of a tenant have cases with a name.
            if (Suites.Count < 1) return ret;
            RunCaseFilter filter = new RunCaseFilter { ParentId = Run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            while (true)
            {
                EnumerationResult<RunCase> page = await _Database.RunCases.EnumerateAsync(TenantScope.For(Run.TenantId), filter, false, token).ConfigureAwait(false);
                foreach (RunCase row in page.Objects) if (row.CaseName != null) ret[row.CaseKey] = row.CaseName;
                if (page.ContinuationToken == null) return ret;
                filter.ContinuationToken = page.ContinuationToken;
            }
        }

        /// <summary>
        /// Read the journal of a run.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries, oldest first.</returns>
        internal static async Task<List<RunJournalEntry>> ReadJournalAsync(IDatabase database, Run run, CancellationToken token)
        {
            Require.NotNull(database, nameof(database));
            Require.NotNull(run, nameof(run));
            List<RunJournalEntry> ret = new List<RunJournalEntry>();
            RunJournalEntryFilter filter = new RunJournalEntryFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize, Ordering = Enums.EnumerationOrderEnum.CreatedAscending };
            do
            {
                EnumerationResult<RunJournalEntry> page = await database.RunJournal.EnumerateAsync(TenantScope.For(run.TenantId), filter, true, token).ConfigureAwait(false);
                ret.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return ret;
        }

        /// <summary>
        /// Announce progress. Calls that come faster than twice a second are held back, and only the newest of them follows. The
        /// last phase goes out at once.
        /// </summary>
        /// <param name="progress">Progress.</param>
        public void Progress(RunProgress progress)
        {
            Require.NotNull(progress, nameof(progress));
            lock (_Lock)
            {
                if (_ProgressEnded) return;
                _Latest = progress;
                if (_Most == null || progress.Requests + progress.JudgeRequests >= _Most.Requests + _Most.JudgeRequests) _Most = progress;
                TimeSpan since = _LastProgress == 0 ? _ProgressInterval : Stopwatch.GetElapsedTime(_LastProgress);
                if (progress.Phase == "done" || (since >= _ProgressInterval && _Held == null))
                {
                    Publish(progress);
                    return;
                }
                bool waiting = _Held != null;
                _Held = progress;
                if (!waiting) _ = ReleaseAsync(_ProgressInterval - since);
            }
        }

        /// <summary>
        /// Cases and scores so far.
        /// </summary>
        internal RunStandings Standings { get; }

        /// <summary>
        /// The progress with the most requests since the run started or started over, or null. A runner that starts again counts from 0.
        /// </summary>
        internal RunProgress? Most
        {
            get { lock (_Lock) return _Most; }
        }

        /// <summary>
        /// Begin to count again, because the run starts over.
        /// </summary>
        /// <param name="keepLatest">Whether the latest progress is that of the new start already.</param>
        internal void ForgetProgress(bool keepLatest)
        {
            lock (_Lock)
            {
                if (!keepLatest) _Latest = null;
                _Most = _Latest;
            }
        }

        /// <summary>
        /// Last progress, or null.
        /// </summary>
        internal RunProgress? Latest
        {
            get { lock (_Lock) return _Latest; }
        }

        /// <summary>
        /// Work out the costs of a run that has no report, from its tokens and today's prices.
        /// </summary>
        /// <param name="run">Run with its counts.</param>
        internal void Price(Run run)
        {
            Require.NotNull(run, nameof(run));
            decimal? priceIn = Subject?.InputPricePerMillionTokens;
            decimal? priceOut = Subject?.OutputPricePerMillionTokens;
            // A cost that was reported for the same tokens is right. Trials that arrived after the last report make it too small.
            RunProgress? reported = Latest;
            bool same = reported != null && reported.InputTokens == run.InputTokens && reported.OutputTokens == run.OutputTokens;
            if (run.EstimatedCostUsd == null || !same) run.EstimatedCostUsd = RunBudget.Cost(run.InputTokens, run.OutputTokens, priceIn, priceOut) ?? run.EstimatedCostUsd;
            run.MeasurementCostUsd = run.MeasurementRequests < 1 ? null : RunBudget.Cost(run.MeasurementInputTokens, run.MeasurementOutputTokens, priceIn, priceOut);
            run.PackCostUsd = run.PackInputTokens + run.PackOutputTokens < 1 ? null : RunBudget.Cost(run.PackInputTokens, run.PackOutputTokens, priceIn, priceOut);
            // Several judges can have several prices. Then only the recorded costs are right.
            if (run.JudgeInputTokens != null && NamedJudges.Count < 1) run.JudgeCostUsd = RunBudget.Cost(run.JudgeInputTokens.Value, run.JudgeOutputTokens ?? 0, JudgeSubject?.InputPricePerMillionTokens, JudgeSubject?.OutputPricePerMillionTokens);
        }

        /// <summary>
        /// Announce what was held back, and nothing more after it. Called before the state of the run changes.
        /// </summary>
        internal void EndProgress()
        {
            lock (_Lock)
            {
                if (_Held != null && !_ProgressEnded) Publish(_Held);
                _ProgressEnded = true;
            }
        }

        private async Task ReleaseAsync(TimeSpan delay)
        {
            await Task.Delay(delay > TimeSpan.Zero ? delay : TimeSpan.Zero).ConfigureAwait(false);
            lock (_Lock)
            {
                if (_Held != null && !_ProgressEnded) Publish(_Held);
            }
        }

        private void Publish(RunProgress progress)
        {
            _Held = null;
            _LastProgress = Stopwatch.GetTimestamp();
            _Events.Publish("run.progress", Run.TenantId, Run.Id, progress);
        }

        internal WriteBatch LastBatch()
        {
            return new WriteBatch().ForRun(Run.Id, Run.Epoch, _Sequence + 1);
        }

        internal void RequestPause()
        {
            _Pause.Cancel();
        }
    }
}
