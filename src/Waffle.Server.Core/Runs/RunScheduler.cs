namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Reporting;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Suites;

    /// <summary>
    /// Starts waiting runs when there is room for them, and records how they end.
    /// </summary>
    public sealed class RunScheduler
    {
        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly ReportStore _Reports;
        private readonly CatalogService _Catalog;
        private readonly ExecutorRouter _Router;
        private readonly RunnerLeaseStore _Leases;
        private readonly RunsSettings _Settings;
        private readonly EventHub _Events;
        private readonly ServerMetrics _Metrics;
        private readonly LoggingModule _Logging;
        private readonly ConcurrentDictionary<string, ActiveRun> _Active = new ConcurrentDictionary<string, ActiveRun>();
        private readonly ConcurrentDictionary<string, SuiteNeeds> _Needs = new ConcurrentDictionary<string, SuiteNeeds>();
        private readonly SemaphoreSlim _Signal = new SemaphoreSlim(0);
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private Task _Loop = Task.CompletedTask;
        private long _Counted = Stopwatch.GetTimestamp();
        private TimeSpan _CountInterval = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Time between two stores of the counters of runs in progress, which the analytics read.
        /// </summary>
        internal TimeSpan CountInterval
        {
            get { return _CountInterval; }
            set { _CountInterval = value < TimeSpan.Zero ? TimeSpan.Zero : value; }
        }

        /// <summary>
        /// Runs in progress in this process.
        /// </summary>
        public int ActiveCount
        {
            get { return _Active.Count; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="catalog">Catalog.</param>
        /// <param name="leases">Leases of runners.</param>
        /// <param name="router">Executor router.</param>
        /// <param name="settings">Settings, read at every start.</param>
        /// <param name="events">Events.</param>
        /// <param name="metrics">Metrics.</param>
        /// <param name="logging">Log.</param>
        public RunScheduler(IDatabase database, ContentStore store, ReportStore reports, CatalogService catalog, ExecutorRouter router, RunnerLeaseStore leases, RunsSettings settings, EventHub events, ServerMetrics metrics, LoggingModule logging)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Router = Require.NotNull(router, nameof(router));
            _Leases = Require.NotNull(leases, nameof(leases));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Events = Require.NotNull(events, nameof(events));
            _Metrics = Require.NotNull(metrics, nameof(metrics));
            _Logging = Require.NotNull(logging, nameof(logging));
        }

        /// <summary>
        /// Take over runs of a server that stopped, then start working.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            foreach (Run run in await _Database.Runs.ReadByStatesAsync(RunStates.Active, token).ConfigureAwait(false))
            {
                RunStateEnum next = run.State == RunStateEnum.Running ? RunStateEnum.Queued : run.State == RunStateEnum.Pausing ? RunStateEnum.Paused : RunStateEnum.Cancelled;
                await MoveAsync(run.Id, new List<RunStateEnum> { run.State }, next).ConfigureAwait(false);
                _Logging.Info("[Runs] " + run.Id + " was " + ServerJson.EnumText(run.State) + " when the server stopped and is " + ServerJson.EnumText(next) + " now");
            }
            _Loop = Task.Run(LoopAsync, CancellationToken.None);
        }

        /// <summary>
        /// Stop working. Runs in progress go back to the queue and continue at the next start.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            await _Stop.CancelAsync().ConfigureAwait(false);
            await _Loop.ConfigureAwait(false);
            await Task.WhenAll(_Active.Values.Select(a => a.Task)).ConfigureAwait(false);
        }

        /// <summary>
        /// Optional callback invoked after a run finishes and persists in Completed state.
        /// </summary>
        public Action<Run>? OnRunCompleted { get; set; } = null;

        /// <summary>
        /// Look for waiting runs now.
        /// </summary>
        public void Wake()
        {
            if (_Signal.CurrentCount < 1) _Signal.Release();
        }

        /// <summary>
        /// Give a run that is in progress the counters of this moment. The database gets them only now and then and when the run
        /// stops. Other runs are not changed.
        /// </summary>
        /// <param name="run">Run as it is stored.</param>
        /// <returns>The same run.</returns>
        public Run CountLive(Run run)
        {
            Require.NotNull(run, nameof(run));
            if (run.State != RunStateEnum.Running && run.State != RunStateEnum.Pausing && run.State != RunStateEnum.Cancelling) return run;
            RunExecution? execution = _Active.TryGetValue(run.Id, out ActiveRun? active) ? active.Execution : null;
            if (execution != null && execution.Run.Epoch == run.Epoch)
            {
                run.Progress = execution.Latest;
                run.Progress?.CopyTo(run);
            }
            return run;
        }

        /// <summary>
        /// Pass a pause or cancellation on to a run in progress, after its stored state changed.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <returns>Task.</returns>
        public async Task SignalAsync(string runId)
        {
            Require.NotBlank(runId, nameof(runId));
            Run? run = await _Database.Runs.ReadAsync(TenantScope.All, runId).ConfigureAwait(false);
            if (run == null) return;
            if (_Active.TryGetValue(runId, out ActiveRun? active))
            {
                if (run.State == RunStateEnum.Pausing) active.Pause();
                if (run.State == RunStateEnum.Cancelling) await CancelAsync(active).ConfigureAwait(false);
                return;
            }
            // Nobody works on it, so nobody else would finish the change.
            if (run.State == RunStateEnum.Pausing) await MoveAsync(runId, new List<RunStateEnum> { RunStateEnum.Pausing }, RunStateEnum.Paused).ConfigureAwait(false);
            if (run.State == RunStateEnum.Cancelling) await MoveAsync(runId, new List<RunStateEnum> { RunStateEnum.Cancelling }, RunStateEnum.Cancelled).ConfigureAwait(false);
        }

        /// <summary>
        /// Describe what a stored run needs from an executor.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Work.</returns>
        /// <exception cref="ServerException"><c>subjectInvalid</c>: its subject or judge was deleted.</exception>
        public async Task<RunWork> WorkAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            RunRequest? request = run.RequestDocument == null ? null : RunService.ReadRequest(run);
            Judge? judge = await JudgeAsync(run, token).ConfigureAwait(false);
            List<Subject> named = (await JudgesAsync(run, ProfileOf(request), token).ConfigureAwait(false)).Values.Select(j => j.Subject).OrderByDescending(s => s.RunnerOnly).ToList();
            return new RunWork(run.TenantId)
            {
                Subject = run.Source == RunSourceEnum.Replay ? null : await SubjectAsync(run.TenantId, run.SubjectId, token).ConfigureAwait(false),
                JudgeSubject = judge == null ? named.FirstOrDefault() : named.FirstOrDefault(s => s.RunnerOnly) ?? await SubjectAsync(run.TenantId, judge.SubjectId, token).ConfigureAwait(false),
                Run = run,
                HasPacks = request?.PackIds?.Count > 0,
                PackHashes = await PackHashesAsync(run.TenantId, request?.PackIds, token).ConfigureAwait(false),
                HasProfile = request?.Profile != null,
                HasPerformance = PerformanceStep.IsOn(ProfileOf(request)) && run.Source != RunSourceEnum.Replay && run.SubjectAccess != ServerJson.EnumText(SubjectAccessEnum.Harness),
                HasSuites = request?.SuiteIds?.Count > 0 || run.FactoryTests == FactoryTestsEnum.Changed,
                SuiteNeeds = run.Source == RunSourceEnum.Replay ? SuiteNeeds.None : await NeedsAsync(run, request, token).ConfigureAwait(false),
                RunnerBlocker = RunnerOfferBuilder.Blocker(named.Count),
                // A run stays with whoever has its finished trials.
                Executor = RunResumeCheck.HasWork(run) && run.RunnerId == null && run.Source != RunSourceEnum.Replay ? "server" : run.Executor,
                RunnerId = RunResumeCheck.HasWork(run) ? run.RunnerId ?? request?.RunnerId : request?.RunnerId,
                RunnerLabels = request?.RunnerLabels ?? new List<string>()
            };
        }

        private async Task<List<string>> PackHashesAsync(string tenantId, List<string>? ids, CancellationToken token)
        {
            List<string> ret = new List<string>();
            foreach (string id in ids ?? new List<string>())
            {
                Pack? pack = await _Database.Packs.ReadAsync(TenantScope.For(tenantId), id, token).ConfigureAwait(false);
                if (pack != null) ret.Add(await _Catalog.RunnerHashAsync(pack, token).ConfigureAwait(false));
            }
            return ret;
        }

        private static RunProfile? ProfileOf(RunRequest? request)
        {
            return request?.Profile == null ? null : RunProfileJson.Parse(request.Profile.Value.GetRawText());
        }

        private async Task<Dictionary<string, RunJudge>> JudgesAsync(Run run, RunProfile? profile, CancellationToken token)
        {
            Dictionary<string, RunJudge> ret = await RunJudge.FindAsync(_Database, run.TenantId, profile, token).ConfigureAwait(false);
            string? missing = RunJudge.Names(profile).FirstOrDefault(n => !ret.ContainsKey(n));
            return missing == null ? ret : throw new ServerException(ErrorCodes.SubjectInvalid, "The judge " + missing + " of the profile was deleted or turned off.").With("reason", "judgeMissing");
        }

        // The files the run was created with. A run from before that reads its own suites as they are now, because nobody kept them.
        private async Task<List<ISuiteSource>> SuitesAsync(Run run, List<string>? suiteIds, CancellationToken token)
        {
            if (run.TestsStored) return TestSets.Sources(await _Database.TestSets.ReadOfRunAsync(run.Id, token).ConfigureAwait(false));
            return await _Catalog.SourcesAsync(TenantScope.For(run.TenantId), suiteIds ?? new List<string>(), token).ConfigureAwait(false);
        }

        // Asked for every waiting run again and again, and the kept files never change.
        private async Task<SuiteNeeds> NeedsAsync(Run run, RunRequest? request, CancellationToken token)
        {
            if (!(request?.SuiteIds?.Count > 0) && run.FactoryTests == FactoryTestsEnum.Original) return SuiteNeeds.None;
            if (_Needs.TryGetValue(run.Id, out SuiteNeeds? known)) return known;
            List<string> files = new List<string>();
            try
            {
                foreach (ISuiteSource source in await SuitesAsync(run, request?.SuiteIds, token).ConfigureAwait(false)) files.AddRange((await source.ReadAllAsync(token).ConfigureAwait(false)).Select(d => d.Content));
            }
            catch (ServerException e) when (e.Code == ErrorCodes.NotFound)
            {
                // The suite of an old run was deleted. The start of the run says so.
                return SuiteNeeds.None;
            }
            SuiteNeeds ret = SuiteNeeds.Of(files);
            if (!run.TestsStored) return ret;
            if (_Needs.Count >= 1000) _Needs.Clear();
            _Needs[run.Id] = ret;
            return ret;
        }

        private async Task<List<ISuiteSource>> SuitesOfAsync(Run parent, CancellationToken token)
        {
            if (parent.TestsStored) return await SuitesAsync(parent, null, token).ConfigureAwait(false);
            // Suites deleted since then are left out. Their cases keep the grades they had, and the report says so.
            List<string> ids = new List<string>();
            foreach (string id in parent.RequestDocument == null ? new List<string>() : RunService.ReadRequest(parent).SuiteIds ?? new List<string>())
                if (await _Database.Suites.ReadAsync(TenantScope.For(parent.TenantId), id, token).ConfigureAwait(false) != null) ids.Add(id);
            return await _Catalog.SourcesAsync(TenantScope.For(parent.TenantId), ids, token).ConfigureAwait(false);
        }

        private static async Task CancelAsync(ActiveRun active)
        {
            try
            {
                await active.Cancel.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // It ended at the same moment.
            }
        }

        private async Task<Subject> SubjectAsync(string tenantId, string? id, CancellationToken token)
        {
            Subject? ret = id == null ? null : await _Database.Subjects.ReadAsync(TenantScope.For(tenantId), id, token).ConfigureAwait(false);
            return ret ?? throw new ServerException(ErrorCodes.SubjectInvalid, "The subject of this run was deleted.").With("reason", "subjectMissing");
        }

        private async Task<Judge?> JudgeAsync(Run run, CancellationToken token)
        {
            if (run.JudgeId == null) return null;
            return await _Database.Judges.ReadAsync(TenantScope.For(run.TenantId), run.JudgeId, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.SubjectInvalid, "The judge of this run was deleted.").With("reason", "judgeMissing");
        }

        private async Task<Run?> MoveAsync(string runId, IReadOnlyCollection<RunStateEnum> from, RunStateEnum to, bool newEpoch = false)
        {
            Run? ret = await _Database.Runs.TransitionAsync(runId, from, to, newEpoch).ConfigureAwait(false);
            if (ret == null) return null;
            CountLive(ret);
            _Events.Publish("run.stateChanged", ret.TenantId, ret.Id, ret);
            if (RunStates.Ended.Contains(to)) _Metrics.RunEnded(ServerJson.EnumText(to), ret.StartedUtc == null ? null : (Require.Now() - ret.StartedUtc.Value).TotalSeconds, ret.TelemetryComplete);
            return ret;
        }

        private async Task LoopAsync()
        {
            while (!_Stop.IsCancellationRequested)
            {
                try
                {
                    await FillAsync().ConfigureAwait(false);
                    await CountAsync().ConfigureAwait(false);
                    await _Signal.WaitAsync(TimeSpan.FromSeconds(2), _Stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (_Stop.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception e)
                {
                    // A database that is away must not end the scheduler.
                    _Logging.Error("[Runs] " + e.Message);
                    await Task.Delay(1000).ConfigureAwait(false);
                }
            }
        }

        private async Task CountAsync()
        {
            if (Stopwatch.GetElapsedTime(_Counted) < CountInterval) return;
            _Counted = Stopwatch.GetTimestamp();
            foreach (KeyValuePair<string, ActiveRun> active in _Active)
            {
                await active.Value.SaveAsync(async () =>
                {
                    Run? run = await _Database.Runs.ReadAsync(TenantScope.All, active.Key, _Stop.Token).ConfigureAwait(false);
                    if (run != null && CountLive(run).Progress != null) await _Database.Runs.UpdateCountersAsync(run, _Stop.Token).ConfigureAwait(false);
                }, _Stop.Token).ConfigureAwait(false);
            }
        }

        private async Task FillAsync()
        {
            if (_Active.Count >= _Settings.MaxActive) return;
            foreach (Run run in await _Database.Runs.ReadByStatesAsync(RunStates.Waiting, _Stop.Token).ConfigureAwait(false))
            {
                if (_Active.Count >= _Settings.MaxActive) return;
                if (_Active.Values.Count(a => a.TenantId == run.TenantId) >= _Settings.MaxActivePerTenant) continue;
                RunExecutorOption option;
                try
                {
                    option = await _Router.ChooseAsync(await WorkAsync(run, _Stop.Token).ConfigureAwait(false), _Stop.Token).ConfigureAwait(false);
                }
                catch (ServerException e) when (e.Code == ErrorCodes.NoExecutor)
                {
                    // Settings or runners may change, so the run keeps its place.
                    continue;
                }
                catch (ServerException e) when (e.Code == ErrorCodes.SubjectInvalid)
                {
                    await FailAsync(run, e).ConfigureAwait(false);
                    continue;
                }
                if (!option.Eligible)
                {
                    if (run.State == RunStateEnum.Queued) await MoveAsync(run.Id, new List<RunStateEnum> { RunStateEnum.Queued }, RunStateEnum.WaitingForRunner).ConfigureAwait(false);
                    continue;
                }
                await BeginAsync(run, option).ConfigureAwait(false);
            }
        }

        private async Task FailAsync(Run run, ServerException error)
        {
            // The reason is stored first, so that nobody sees a failed run without it.
            run.ErrorCode = error.Code;
            run.ErrorMessage = error.Message;
            run.CompletedUtc = Require.Now();
            await _Database.Runs.UpdateResultAsync(run).ConfigureAwait(false);
            await MoveAsync(run.Id, RunStates.Waiting, RunStateEnum.Failed).ConfigureAwait(false);
        }

        private async Task BeginAsync(Run waiting, RunExecutorOption option)
        {
            ActiveRun active = new ActiveRun(waiting.TenantId, _Stop.Token);
            // Registered before the state changes, so a pause or cancellation always finds it.
            if (!_Active.TryAdd(waiting.Id, active))
            {
                active.Dispose();
                return;
            }
            Run? run = null;
            try
            {
                run = await MoveAsync(waiting.Id, RunStates.Waiting, RunStateEnum.Running, true).ConfigureAwait(false);
            }
            finally
            {
                if (run == null)
                {
                    _Active.TryRemove(waiting.Id, out ActiveRun? _);
                    active.Dispose();
                }
            }
            if (run != null) active.Task = Task.Run(() => ExecuteAsync(run, option, active), CancellationToken.None);
        }

        private async Task ExecuteAsync(Run run, RunExecutorOption option, ActiveRun active)
        {
            RunExecution? execution = null;
            RunOutcome? outcome = null;
            try
            {
                if (run.StartedUtc == null) _Metrics.RunStarted((Require.Now() - run.CreatedUtc).TotalSeconds);
                run.StartedUtc ??= Require.Now();
                run.ExecutorName = option.Name;
                run.RunnerId = option.RunnerId;
                // Cleared now, so that an attempt after a crash does not look like one that a user asked for.
                bool incomplete = run.IncompleteReason != null;
                run.IncompleteReason = null;
                run.ErrorCode = null;
                run.ErrorMessage = null;
                run.CompletedUtc = null;
                await _Database.Runs.UpdateResultAsync(run).ConfigureAwait(false);
                execution = await PrepareAsync(run, incomplete, active.Cancel.Token).ConfigureAwait(false);
                active.Attach(execution);
                outcome = await _Router.Find(option).ExecuteAsync(execution, active.Cancel.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (active.Cancel.IsCancellationRequested)
            {
                outcome = null;
            }
            catch (Exception e)
            {
                ServerException? known = e as ServerException;
                bool clear = known != null || e is WaffleException;
                outcome = new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = known?.Code ?? ErrorCodes.InternalError, ErrorMessage = clear ? e.Message : "Something went wrong. The log has details under the run id." };
                _Logging.Error("[Runs] " + run.Id + " failed: " + (clear ? e.Message : e.ToString()));
            }
            await active.EndAsync().ConfigureAwait(false);
            try
            {
                await FinishAsync(run, execution, outcome).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                _Logging.Error("[Runs] the end of " + run.Id + " could not be stored: " + e);
                await GiveUpAsync(run, e).ConfigureAwait(false);
            }
            finally
            {
                _Active.TryRemove(run.Id, out ActiveRun? _);
                active.Dispose();
                Wake();
            }
        }

        private async Task GiveUpAsync(Run run, Exception reason)
        {
            try
            {
                run.ErrorCode = (reason as ServerException)?.Code ?? ErrorCodes.InternalError;
                run.ErrorMessage = "The results could not be stored.";
                run.CompletedUtc = Require.Now();
                await _Database.Runs.UpdateResultAsync(run).ConfigureAwait(false);
                await MoveAsync(run.Id, RunStates.Active, RunStateEnum.Failed).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                // The database is away. The next start finds the run and continues it.
                _Logging.Error("[Runs] " + run.Id + " stays as it is: " + e.Message);
            }
        }

        private async Task<RunExecution> PrepareAsync(Run run, bool continuesIncomplete, CancellationToken token)
        {
            Judge? judge = await JudgeAsync(run, token).ConfigureAwait(false);
            Subject? judgeSubject = judge == null ? null : await SubjectAsync(run.TenantId, judge.SubjectId, token).ConfigureAwait(false);
            if (run.Source == RunSourceEnum.Replay)
            {
                Run? parent = run.ParentRunId == null ? null : await _Database.Runs.ReadAsync(TenantScope.For(run.TenantId), run.ParentRunId, token).ConfigureAwait(false);
                if (parent == null) throw new ServerException(ErrorCodes.ContentExpired, "The run to judge again was deleted.");
                return new RunExecution(run, _Database, _Store, _Events) { Suites = await SuitesOfAsync(run.TestsStored ? run : parent, token).ConfigureAwait(false), Judge = judge, JudgeSubject = judgeSubject, ReplayOf = ReportStore.Parse(await _Reports.ReadAsync(parent, true, true, token).ConfigureAwait(false)) };
            }
            RunRequest request = RunService.ReadRequest(run);
            RunProfile? profile = ProfileOf(request);
            RunSettings settings = ProfileService.ParseSettings(request.Settings) ?? new RunSettings();
            // The seed was drawn when the run was created, so every attempt generates the same cases.
            settings.Seed = run.Seed;
            return new RunExecution(run, _Database, _Store, _Events)
            {
                Request = request,
                ContinuesIncomplete = continuesIncomplete,
                NamedJudges = await JudgesAsync(run, profile, token).ConfigureAwait(false),
                Subject = await SubjectAsync(run.TenantId, run.SubjectId, token).ConfigureAwait(false),
                Judge = judge,
                JudgeSubject = judgeSubject,
                Profile = profile,
                Settings = settings,
                Suites = await SuitesAsync(run, request.SuiteIds, token).ConfigureAwait(false)
            };
        }

        private async Task FinishAsync(Run run, RunExecution? execution, RunOutcome? outcome)
        {
            execution?.EndProgress();
            // Nothing else may write from here on, because the result has a fixed place in the order of the writes.
            if (execution != null) await execution.Standings.EndAsync(outcome?.Report == null).ConfigureAwait(false);
            Run? stored = await _Database.Runs.ReadAsync(TenantScope.All, run.Id).ConfigureAwait(false);
            if (stored == null || stored.Epoch != run.Epoch) return;
            // A server that stops looks like a cancellation to the executor. The run goes on after the start.
            if (outcome?.State == RunStateEnum.Cancelled && stored.State != RunStateEnum.Cancelling && _Stop.IsCancellationRequested) outcome = null;
            RunStateEnum state = outcome?.State ?? (stored.State == RunStateEnum.Cancelling ? RunStateEnum.Cancelled : stored.State == RunStateEnum.Pausing ? RunStateEnum.Paused : RunStateEnum.Queued);
            // A pause or cancellation that came last wins over waiting.
            if (state == RunStateEnum.WaitingForRunner && stored.State != RunStateEnum.Running) state = stored.State == RunStateEnum.Cancelling ? RunStateEnum.Cancelled : RunStateEnum.Paused;
            if (RunStates.Ended.Contains(state))
            {
                stored.CompletedUtc = Require.Now();
                stored.DurationMs = (long)Math.Max((stored.CompletedUtc.Value - (stored.StartedUtc ?? stored.CompletedUtc.Value)).TotalMilliseconds, 0);
            }
            // Without a report, these are the only counters of this attempt.
            if (outcome?.Report == null)
            {
                (execution?.Latest ?? RunProgress.From(stored)).CopyTo(stored);
                // The last progress can be older than the trials that arrived, for example those of a runner that was revoked.
                await _Database.Analytics.CountStoredAsync(stored).ConfigureAwait(false);
                execution?.Price(stored);
                if (outcome?.Packs != null)
                {
                    // It names what every task used, those from before too, so nothing that was counted on the way is added to it.
                    stored.JudgeRequests = 0;
                    stored.JudgeInputTokens = null;
                    stored.JudgeOutputTokens = null;
                    stored.JudgeCostUsd = null;
                    PackRows.AddUsage(stored, outcome.Packs);
                }
            }
            else
            {
                execution?.Latest?.CopyPacksTo(stored);
            }

            if (outcome?.ReleasesRunner == true)
            {
                stored.RunnerId = null;
                stored.ExecutorName = null;
            }
            stored.TelemetryComplete = run.TelemetryComplete;
            stored.DroppedRecords = run.DroppedRecords;
            stored.ErrorCode = outcome?.ErrorCode;
            stored.ErrorMessage = outcome?.ErrorMessage;
            if (outcome?.Report != null && execution != null)
            {
                byte[] json = Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(outcome.Report));
                WriteBatch batch = execution.LastBatch();
                // A completed run cannot be continued, and its journal repeats what the report holds.
                if (state == RunStateEnum.Completed) batch.DeleteChildren<RunJournalEntry>(run.Id);
                BatchOutcomeEnum result = await _Reports.StoreAsync(stored, outcome.Report, json, false, batch, outcome.Packs).ConfigureAwait(false);
                if (result != BatchOutcomeEnum.Applied) return;
                _Events.Publish("run.results", run.TenantId, run.Id, new Dictionary<string, object> { { "id", run.Id }, { "kinds", new List<string> { "dimensions", "subdimensions", "cases", "trials", "checks", "performance", "report" } } });
            }
            else
            {
                // A run of task packs alone has no report that says it.
                stored.Complete = state == RunStateEnum.Completed;
                // Nothing is estimated any more.
                foreach (RunMessage over in stored.Messages.Where(m => stored.Complete && m.Code == RunMessageCodes.PackTasksLeftOut).ToList())
                {
                    stored.Messages.Remove(over);
                    stored.Warnings.Remove(over.Text);
                }
                await _Database.Runs.UpdateResultAsync(stored).ConfigureAwait(false);
            }
            await MoveAsync(run.Id, RunStates.Active, state).ConfigureAwait(false);
            // The results are stored, so what the runner sent for them is not needed any more.
            if (RunStates.Ended.Contains(state)) await _Leases.SettleAsync(stored, state).ConfigureAwait(false);
            if (state == RunStateEnum.Completed)
            {
                stored.State = RunStateEnum.Completed;
                OnRunCompleted?.Invoke(stored);
            }
        }
    }
}
