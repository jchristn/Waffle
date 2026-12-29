namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;
    using Waffle.Telemetry;
    using TaskResult = Waffle.Server.Core.Models.TaskResult;

    /// <summary>
    /// Runs work on enrolled runners. A run stays on the runner that took it: nothing here gives it to another one, because
    /// that could repeat paid work.
    /// </summary>
    public sealed class RunnerRunExecutor : IRunExecutor
    {
        /// <summary>
        /// Reason for a runner that has no room now.
        /// </summary>
        public const string AtCapacityReason = "atCapacity";

        /// <summary>
        /// The runner is too old for changed or written cases.
        /// </summary>
        public const string SuiteChangesReason = "suiteChangesUnsupported";

        /// <summary>
        /// The suite files are larger than the runner takes.
        /// </summary>
        public const string SuitesTooLargeReason = "suitesTooLarge";

        private static readonly TimeSpan _Poll = TimeSpan.FromSeconds(1);
        private readonly IDatabase _Database;
        private readonly RunnerHub _Hub;
        private readonly SubjectService _Subjects;
        private readonly CatalogService _Catalog;

        /// <inheritdoc />
        public string Kind
        {
            get { return "runner"; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="hub">Connected runners.</param>
        /// <param name="subjects">Gives keys and addresses for offers.</param>
        /// <param name="catalog">Gives packs.</param>
        public RunnerRunExecutor(IDatabase database, RunnerHub hub, SubjectService subjects, CatalogService catalog)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Hub = Require.NotNull(hub, nameof(hub));
            _Subjects = Require.NotNull(subjects, nameof(subjects));
            _Catalog = Require.NotNull(catalog, nameof(catalog));
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token)
        {
            Require.NotNull(work, nameof(work));
            RunnerLease? lease = work.Run == null ? null : await _Hub.Leases.CurrentAsync(work.Run, token).ConfigureAwait(false);
            // The run was paused, for example, before it reached the runner that had been chosen.
            if (lease != null && work.RunnerId == null && !lease.MayHaveOffer && _Hub.Find(lease.RunnerId) == null) lease = null;
            RunnerFilter filter = new RunnerFilter { MaxResults = EnumerationQuery.MaxPageSize, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<Runner> runners = await _Database.Runners.EnumerateAsync(TenantScope.For(work.TenantId), filter, true, token).ConfigureAwait(false);
            List<Run> active = await _Database.Runs.ReadByStatesAsync(RunStates.Active, token).ConfigureAwait(false);
            List<RunExecutorOption> ret = new List<RunExecutorOption>();
            foreach (Runner runner in runners.Objects)
            {
                RunExecutorOption option = new RunExecutorOption { Executor = Kind, RunnerId = runner.Id, Name = runner.Name };
                if (lease != null)
                {
                    if (lease.RunnerId != runner.Id) continue;
                    // The end is here already, or it can never come. Both are settled without the runner.
                    bool settled = lease.Completed != null || runner.State == RunnerStateEnum.Revoked;
                    if (!settled && _Hub.Find(runner.Id) == null) option.Reason = ExecutorRouter.OfflineReason;
                }
                else
                {
                    if (runner.State == RunnerStateEnum.Revoked) continue;
                    option.Reason = Refusal(work, runner, _Hub.Find(runner.Id), active.Count(r => r.RunnerId == runner.Id));
                }
                option.Eligible = option.Reason == null;
                if (option.Reason != null) option.Remedy = Remedy(work, runner, option.Reason);
                ret.Add(option);
            }
            return ret;
        }

        /// <inheritdoc />
        public async Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            Require.NotNull(execution, nameof(execution));
            Run run = execution.Run;
            RunnerLease? current = await _Hub.Leases.CurrentAsync(run, token).ConfigureAwait(false);
            // A lease that nobody was told about ends when another runner was chosen since.
            if (current != null && !current.MayHaveOffer && current.RunnerId != run.RunnerId) current = null;
            RunnerLease lease = current
                ?? await _Hub.Leases.OpenAsync(run, run.RunnerId ?? throw new InvalidOperationException("The run " + run.Id + " has no runner."), token).ConfigureAwait(false);
            lease.Attach(execution);
            try
            {
                return await FollowAsync(execution, lease, token).ConfigureAwait(false);
            }
            finally
            {
                lease.Attach(null);
            }
        }

        /// <summary>
        /// Why a runner cannot do some work now.
        /// </summary>
        /// <param name="work">Work.</param>
        /// <param name="runner">Runner that is not revoked.</param>
        /// <param name="session">Its link, or null when it is away.</param>
        /// <param name="running">Runs it has now.</param>
        /// <returns>Reason, or null when it can.</returns>
        internal static string? Refusal(RunWork work, Runner runner, RunnerSession? session, int running)
        {
            if (work.Subject == null) return "unsupported";
            if (work.RunnerBlocker != null) return work.RunnerBlocker;
            if (work.SuiteNeeds.TooLarge) return SuitesTooLargeReason;
            if (work.RunnerLabels.Any(l => !runner.Labels.Contains(l))) return "labels";
            // What the runner said in its last handshake. One that never connected is waited for.
            if (runner.ConnectedUtc != null)
            {
                bool Has(string name) => runner.Capabilities.Contains(name);
                if (work.Subject.Access == SubjectAccessEnum.Harness && !Has("harness:" + work.Subject.Harness)) return RunnerErrorCodes.HarnessNotAllowed;
                if (work.Subject.Access == SubjectAccessEnum.Command && !Has("command:" + work.Subject.Command)) return RunnerErrorCodes.CommandNotAllowed;
                if (work.Subject.Access == SubjectAccessEnum.Api && !Has(RunnerCapabilities.Api)) return "unsupported";
                if (work.HasProfile && !Has(RunnerCapabilities.Profiles)) return "profileUnsupported";
                if (work.HasPerformance && !Has(RunnerCapabilities.Performance)) return "performanceUnsupported";
                if (work.JudgeSubject != null && !Has(RunnerCapabilities.Judge)) return "unsupported";
                if (work.HasSuites && !Has(RunnerCapabilities.Suites)) return "unsupported";
                if (work.SuiteNeeds.Changes && !Has(RunnerCapabilities.SuiteChanges)) return SuiteChangesReason;
                if (work.SuiteNeeds.Parts && !Has(RunnerCapabilities.SuiteChanges)) return SuitesTooLargeReason;
                if (work.HasPacks && !Has(RunnerCapabilities.Packs)) return "unsupported";
                if (work.HasPacks && work.Subject.Access == SubjectAccessEnum.Api) return "unsupported";
                if (session != null && work.PackHashes.Any(p => !session.Handshake.Packs.Any(a => a.Sha256 == p))) return RunnerErrorCodes.PackNotAllowed;
            }
            if (runner.State != RunnerStateEnum.Online) return ExecutorRouter.OfflineReason;
            return Math.Max(running, runner.ActiveRuns) >= runner.MaxRuns ? AtCapacityReason : null;
        }

        /// <summary>
        /// The command that removes a reason of Refusal on the computer of the runner.
        /// </summary>
        /// <param name="work">Work.</param>
        /// <param name="runner">Runner.</param>
        /// <param name="reason">Reason.</param>
        /// <returns>Command, or null when no command does.</returns>
        internal static string? Remedy(RunWork work, Runner runner, string reason)
        {
            Require.NotNull(work, nameof(work));
            Require.NotNull(runner, nameof(runner));
            Require.NotNull(reason, nameof(reason));
            if (reason == RunnerErrorCodes.HarnessNotAllowed) return RunnerRemedy.Harness(work.Subject?.Harness);
            if (reason == RunnerErrorCodes.CommandNotAllowed) return RunnerRemedy.Command(work.Subject?.Command);
            if (reason == RunnerErrorCodes.PackNotAllowed) return RunnerRemedy.Pack();
            if (reason != "unsupported" || work.RunnerBlocker != null || work.Subject == null) return null;
            // A runner names these abilities only while its policy allows something of the kind.
            if (work.Subject.Access == SubjectAccessEnum.Api && !runner.Capabilities.Contains(RunnerCapabilities.Api)) return RunnerRemedy.Endpoint(RunnerRemedy.Host(work.Subject.Endpoint));
            if (work.JudgeSubject != null && !runner.Capabilities.Contains(RunnerCapabilities.Judge)) return RunnerRemedy.Endpoint(RunnerRemedy.Host(work.JudgeSubject.Endpoint));
            if (work.HasSuites && !runner.Capabilities.Contains(RunnerCapabilities.Suites)) return null;
            return work.HasPacks && !runner.Capabilities.Contains(RunnerCapabilities.Packs) && work.Subject.Access != SubjectAccessEnum.Api ? RunnerRemedy.Pack() : null;
        }

        private async Task<RunOutcome> FollowAsync(RunExecution execution, RunnerLease lease, CancellationToken token)
        {
            RunnerSession? told = null;
            bool pauseSent = false;
            bool resumeSent = false;
            bool cancelSent = false;
            DateTime? away = null;
            DateTime? retry = null;
            DateTime? cancelled = null;
            DateTime? unsent = null;
            RunnerSuiteFiles? suites = null;
            TimeSpan again = _Poll;
            RunnerTrace trace = new RunnerTrace(execution, _Hub.Leases, lease);
            while (true)
            {
                Task changed = lease.ChangedAsync();
                bool more = false;
                try
                {
                    // A few messages at a time, so that a pause or a cancellation is not held up.
                    more = await trace.StepAsync().ConfigureAwait(false);
                    if (lease.Completed != null) return await EndAsync(execution, lease, trace).ConfigureAwait(false);
                    if (token.IsCancellationRequested && cancelled == null)
                    {
                        // The server stops as well by cancelling. Then the runner goes on, and the run is found again at the next start.
                        if ((await ReadAsync(execution).ConfigureAwait(false))?.State != RunStateEnum.Cancelling) throw new OperationCanceledException(token);
                        cancelled = DateTime.UtcNow;
                    }
                    RunnerSession? session = _Hub.Find(lease.RunnerId);
                    if (session != told)
                    {
                        told = session;
                        // The runner can be another version now.
                        suites = null;
                        // A new link starts without what the old one was told.
                        pauseSent = resumeSent = cancelSent = false;
                        unsent = null;
                    }
                    if (cancelled != null)
                    {
                        if (session != null && !cancelSent) cancelSent = await session.Connection.SendAsync(new RunnerRunCancel { RunId = lease.RunId, LeaseEpoch = lease.Epoch }).ConfigureAwait(false);
                        // Without a link, the runner is told when it returns.
                        if (session == null || lease.NeedsOffer || lease.Refused != null || DateTime.UtcNow - cancelled.Value > _Hub.Times.Cancel) return await StopAsync(execution, lease, trace, RunStateEnum.Cancelled).ConfigureAwait(false);
                    }
                    else if (lease.IsLost)
                    {
                        await execution.RecordAsync(new RunEvent { Kind = "warning", Severity = "warning", Code = RunMessageCodes.RunnerStartsOver, Message = "The runner does not have this run any more, so it starts over. What it used so far stays counted." }, token).ConfigureAwait(false);
                        await trace.StartOverAsync(true).ConfigureAwait(false);
                        await _Hub.Leases.DropAsync(lease.RunId, lease.Epoch, token).ConfigureAwait(false);
                        return new RunOutcome(RunStateEnum.WaitingForRunner, null);
                    }
                    else if (session == null)
                    {
                        away ??= DateTime.UtcNow;
                        if (execution.PauseRequested.IsCancellationRequested) return await StopAsync(execution, lease, trace, RunStateEnum.Paused).ConfigureAwait(false);
                        if (!lease.MayHaveOffer && execution.Request?.RunnerId == null && !RunResumeCheck.HasWork(execution.Run))
                        {
                            // The runner went away before it was told, so another one can take the run without repeating anything.
                            await _Hub.Leases.DropAsync(lease.RunId, lease.Epoch, token).ConfigureAwait(false);
                            return new RunOutcome(RunStateEnum.WaitingForRunner, null) { ReleasesRunner = true };
                        }
                        Runner? runner = await _Database.Runners.ReadAsync(TenantScope.All, lease.RunnerId, token).ConfigureAwait(false);
                        if (runner == null || runner.State == RunnerStateEnum.Revoked)
                        {
                            await StopAsync(execution, lease, trace, RunStateEnum.Failed).ConfigureAwait(false);
                            RunEvent gone = new RunEvent { Kind = "error", Severity = "error", Code = RunMessageCodes.RunnerRevoked, Message = "The runner of this run was revoked, so its report cannot arrive. The trials that came before are kept." };
                            if (execution.Run.ExecutorName != null) gone.Parameters["runner"] = execution.Run.ExecutorName;
                            await execution.RecordAsync(gone, token).ConfigureAwait(false);
                            return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = RunnerErrorCodes.CredentialRevoked, ErrorMessage = "The runner of this run was revoked, so its results cannot arrive." };
                        }
                        if (DateTime.UtcNow - away.Value > _Hub.Times.Away) return await StopAsync(execution, lease, trace, RunStateEnum.WaitingForRunner).ConfigureAwait(false);
                    }
                    else
                    {
                        away = null;
                        if (lease.Refused is RunnerRunRefused refused)
                        {
                            if (!refused.Retryable) return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = Short(refused.Code, 64), ErrorMessage = Short(String.Join(" ", new string?[] { refused.Reason ?? "The runner refused the run.", refused.Remedy }.Where(t => !String.IsNullOrWhiteSpace(t))), 2000) };
                            // Whoever refuses drops the files that came ahead, so they are not sent every second.
                            if (retry == null && suites?.InParts == true) again = TimeSpan.FromSeconds(Math.Min(again.TotalSeconds * 2, 60));
                            retry ??= DateTime.UtcNow.Add(again);
                            if (DateTime.UtcNow >= retry.Value)
                            {
                                retry = null;
                                lease.AskAgain();
                            }
                        }
                        bool held = lease.State != null && lease.State != RunnerRunStateEnum.WaitingForSecret;
                        if (execution.PauseRequested.IsCancellationRequested)
                        {
                            if (lease.State == RunnerRunStateEnum.Paused || (lease.NeedsOffer && !held)) return await StopAsync(execution, lease, trace, RunStateEnum.Paused).ConfigureAwait(false);
                            if (!pauseSent) pauseSent = await session.Connection.SendAsync(new RunnerRunPause { RunId = lease.RunId, LeaseEpoch = lease.Epoch }, token).ConfigureAwait(false);
                        }
                        else if (lease.Refused == null && lease.NeedsOffer)
                        {
                            // The link is still opening, or it could not send the offer a moment ago.
                            if (session.IsReady && (unsent == null || DateTime.UtcNow - unsent.Value >= _Poll))
                            {
                                suites ??= await RunnerSuiteFiles.ReadAsync(execution.Suites, session.Handshake.Capabilities.Contains(RunnerCapabilities.SuiteChanges), token).ConfigureAwait(false);
                                RunnerRunOffer offer = await OfferAsync(execution, lease, suites, token).ConfigureAwait(false);
                                // Files can be large, so none is sent before the runner has room for the run.
                                bool sent = !suites.InParts || (HasRoom(session, lease) && await SendAsync(session, suites, lease, execution, token).ConfigureAwait(false));
                                if (sent && session.Connection.IsOpen)
                                {
                                    // Noted first, because the answer can come before sending returns.
                                    lease.Offered();
                                    unsent = await session.Connection.SendAsync(offer, token).ConfigureAwait(false) ? null : DateTime.UtcNow;
                                }
                                else
                                {
                                    unsent = DateTime.UtcNow;
                                }
                                // While the offer was made, the link can have been replaced. A link that opens after this look finds the lease itself.
                                if (unsent != null || _Hub.Find(lease.RunnerId) != session) lease.TakeBack();
                            }
                        }
                        else if (!resumeSent && (lease.State == RunnerRunStateEnum.Paused || lease.State == RunnerRunStateEnum.Pausing))
                        {
                            resumeSent = await session.Connection.SendAsync(new RunnerRunResume { RunId = lease.RunId, LeaseEpoch = lease.Epoch }, token).ConfigureAwait(false);
                        }
                    }
                    if (more) continue;
                }
                catch (Exception e) when ((e is ServerException known && known.Code == ErrorCodes.DatabaseUnavailable) || (e is IOException && lease.Completed == null))
                {
                    // What the runner did is paid for and stored, there or here, so the run waits. A server that stops does not.
                    if (token.IsCancellationRequested) throw new OperationCanceledException("The run ended while the database was away.", e, token);
                }
                using CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(cancelled == null ? token : CancellationToken.None, execution.PauseRequested.IsCancellationRequested ? CancellationToken.None : execution.PauseRequested);
                await Task.WhenAny(changed, Task.Delay(_Poll, wait.Token)).ConfigureAwait(false);
                await wait.CancelAsync().ConfigureAwait(false);
            }
        }

        // What has come so far is stored first. If the run goes on later, the trace goes on with it.
        private static async Task<RunOutcome> StopAsync(RunExecution execution, RunnerLease lease, RunnerTrace trace, RunStateEnum state)
        {
            await trace.DrainAsync().ConfigureAwait(false);
            bool ended = RunStates.Ended.Contains(state);
            if (lease.LastSequence > 0 && (ended || state == RunStateEnum.WaitingForRunner))
            {
                if (ended) await trace.ClosePhasesAsync().ConfigureAwait(false);
                // The runner has not said how the run ended, so there can be more that nobody will store. When it comes back, the trace is
                // counted again from its start.
                execution.Run.TelemetryComplete = false;
            }
            return new RunOutcome(state, null);
        }

        private static string? Short(string? text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max);
        }

        private Task<Run?> ReadAsync(RunExecution execution)
        {
            return _Database.Runs.ReadAsync(TenantScope.All, execution.Run.Id);
        }

        private static bool HasRoom(RunnerSession session, RunnerLease lease)
        {
            return session.Holds(lease.RunId) || session.Runner.ActiveRuns < session.Runner.MaxRuns;
        }

        // False when the link broke, or when the run is to stop before all is sent.
        private static async Task<bool> SendAsync(RunnerSession session, RunnerSuiteFiles suites, RunnerLease lease, RunExecution execution, CancellationToken token)
        {
            foreach (RunnerSuitePart part in suites.Parts(lease.RunId, lease.Epoch))
                if (token.IsCancellationRequested || execution.PauseRequested.IsCancellationRequested || !session.Connection.IsOpen || !await session.Connection.SendAsync(part, token).ConfigureAwait(false)) return false;
            return true;
        }

        private async Task<RunnerRunOffer> OfferAsync(RunExecution execution, RunnerLease lease, RunnerSuiteFiles suites, CancellationToken token)
        {
            List<RunnerPackRef> packs = new List<RunnerPackRef>();
            foreach (string id in execution.Request?.PackIds ?? new List<string>())
            {
                Pack pack = await _Database.Packs.ReadAsync(TenantScope.For(lease.TenantId), id, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.SubjectInvalid, "A pack of this run was deleted.").With("reason", "packMissing");
                packs.Add(new RunnerPackRef { Name = pack.Name, Sha256 = await _Catalog.RunnerHashAsync(pack, token).ConfigureAwait(false) });
            }
            // Parts that were given up count toward the limits. When the runner lost the trials, so does the last part.
            Run run = execution.Run;
            Run spent = new Run { EarlierRequests = run.EarlierRequests, EarlierInputTokens = run.EarlierInputTokens, EarlierOutputTokens = run.EarlierOutputTokens, EarlierCostUsd = run.EarlierCostUsd };
            if (_Hub.Find(lease.RunnerId)?.Holds(run.Id) != true) spent.GiveUp(run);
            return await RunnerOfferBuilder.BuildAsync(execution, _Subjects, packs, lease.Epoch, spent, suites, token).ConfigureAwait(false);
        }

        // Made from what is stored, so it works the same after a restart, and again after the database was away.
        private async Task<RunOutcome> EndAsync(RunExecution execution, RunnerLease lease, RunnerTrace trace)
        {
            RunnerRunCompleted end = lease.Completed!;
            Run run = execution.Run;
            await trace.DrainAsync().ConfigureAwait(false);
            await trace.ClosePhasesAsync().ConfigureAwait(false);
            // The last attempt's results count.
            EvaluationReport? report = trace.Report(end.Attempt);
            PackEvaluation? packs = trace.Packs(end.Attempt);
            string? damage = trace.Damage;
            if (packs != null) await StorePacksAsync(execution, packs).ConfigureAwait(false);
            run.TelemetryComplete = run.TelemetryComplete && end.TelemetryComplete && trace.Unreadable < 1;
            run.DroppedRecords += end.DroppedRecords + end.DroppedContent + trace.Unreadable;
            // Older runners give the report an id of its own.
            if (report != null) report.RunId = run.Id;
            // The runner may not have known the setting, or not have kept to it.
            if (report != null && !run.CaptureContent)
            {
                RunnerReportContent.Remove(report);
                report.Transcripts.Clear();
            }
            // An error text can quote a prompt or a reply. The code says what happened.
            string? reason = run.CaptureContent ? Short(end.Reason, 2000) : null;
            if (end.Outcome == RunnerRunOutcomeEnum.Cancelled) return new RunOutcome(RunStateEnum.Cancelled, report) { Packs = packs, ErrorCode = Short(end.Code, 64), ErrorMessage = reason };
            if (end.Outcome == RunnerRunOutcomeEnum.Failed) return new RunOutcome(RunStateEnum.Failed, report) { Packs = packs, ErrorCode = Short(end.Code, 64) ?? ErrorCodes.InternalError, ErrorMessage = reason ?? "The run failed on the runner." };
            if (report == null && packs != null && damage == null) return new RunOutcome(end.Outcome == RunnerRunOutcomeEnum.Completed && packs.Complete ? RunStateEnum.Completed : RunStateEnum.Incomplete, null, true) { Packs = packs, ErrorMessage = Short(packs.StopReason, 2000) };
            if (report == null) return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = ErrorCodes.ReportInvalid, ErrorMessage = "The runner ended the run, but its report is missing or damaged." + (damage == null ? "" : " " + Short(damage, 500)) };
            return new RunOutcome(end.Outcome == RunnerRunOutcomeEnum.Completed && report.Complete && PerformanceOutcome.Problem(report) == null && packs?.Complete != false ? RunStateEnum.Completed : RunStateEnum.Incomplete, report) { Packs = packs };
        }

        private async Task StorePacksAsync(RunExecution execution, PackEvaluation packs)
        {
            Run run = execution.Run;
            Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in execution.Request?.PackIds ?? new List<string>())
            {
                Pack? pack = await _Database.Packs.ReadAsync(TenantScope.For(run.TenantId), id).ConfigureAwait(false);
                if (pack == null) continue;
                PackOutline outline = await _Catalog.OutlineAsync(pack).ConfigureAwait(false);
                ids["sha256:" + outline.Hash] = pack.Id;
                // Somebody changed the pack while the run used the files from before. The results keep the hash of those files.
                foreach (PackResult result in packs.Packs.Where(p => p.Id == outline.Id && !String.IsNullOrWhiteSpace(p.ContentHash))) ids.TryAdd(result.ContentHash, pack.Id);
            }
            HashSet<string> trials = new HashSet<string>(StringComparer.Ordinal);
            TrialFilter filter = new TrialFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<Trial> page = await _Database.Trials.EnumerateAsync(TenantScope.For(run.TenantId), filter, true).ConfigureAwait(false);
                trials.UnionWith(page.Objects.Where(PackRows.IsTask).Select(t => t.Id));
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            await execution.WriteAsync(new WriteBatch().DeleteChildren<TaskResult>(run.Id).Add(PackRows.From(run, packs, ids, trials)), new List<string> { "tasks" }).ConfigureAwait(false);
            Run known = new Run { TrialCount = run.TrialCount, PackTrials = run.PackTrials };
            (execution.Latest ?? RunProgress.From(run)).CopyTo(known);
            PackRows.Count(known, packs);
            RunProgress last = RunProgress.From(known);
            last.Phase = PerformanceStep.PacksName;
            execution.Progress(last);
        }
    }
}
