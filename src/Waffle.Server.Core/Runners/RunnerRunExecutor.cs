namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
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
                ret.Add(option);
            }
            return ret;
        }

        /// <inheritdoc />
        public async Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            Require.NotNull(execution, nameof(execution));
            Run run = execution.Run;
            RunnerLease lease = await _Hub.Leases.CurrentAsync(run, token).ConfigureAwait(false)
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
            if (work.RunnerLabels.Any(l => !runner.Labels.Contains(l))) return "labels";
            // What the runner said in its last handshake. One that never connected is waited for.
            if (runner.ConnectedUtc != null)
            {
                bool Has(string name) => runner.Capabilities.Contains(name);
                if (work.Subject.Access == SubjectAccessEnum.Harness && !Has("harness:" + work.Subject.Harness)) return RunnerErrorCodes.HarnessNotAllowed;
                if (work.Subject.Access == SubjectAccessEnum.Command && !Has("command:" + work.Subject.Command)) return RunnerErrorCodes.CommandNotAllowed;
                if (work.Subject.Access == SubjectAccessEnum.Api && !Has(RunnerCapabilities.Api)) return "unsupported";
                if (work.HasProfile && !Has(RunnerCapabilities.Profiles)) return "profileUnsupported";
                if (work.JudgeSubject != null && !Has(RunnerCapabilities.Judge)) return "unsupported";
                if (work.HasSuites && !Has(RunnerCapabilities.Suites)) return "unsupported";
                if (work.HasPacks && !Has(RunnerCapabilities.Packs)) return "unsupported";
                if (work.HasPacks && work.Subject.Access == SubjectAccessEnum.Api) return "unsupported";
                if (session != null && work.PackHashes.Any(p => !session.Handshake.Packs.Any(a => a.Sha256 == p))) return RunnerErrorCodes.PackNotAllowed;
            }
            if (runner.State != RunnerStateEnum.Online) return ExecutorRouter.OfflineReason;
            return Math.Max(running, runner.ActiveRuns) >= runner.MaxRuns ? AtCapacityReason : null;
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
            while (true)
            {
                Task changed = lease.ChangedAsync();
                if (lease.Completed != null) return await EndAsync(execution, lease).ConfigureAwait(false);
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
                    // A new link starts without what the old one was told.
                    pauseSent = resumeSent = cancelSent = false;
                }
                if (cancelled != null)
                {
                    if (session != null && !cancelSent) cancelSent = await session.Connection.SendAsync(new RunnerRunCancel { RunId = lease.RunId, LeaseEpoch = lease.Epoch }).ConfigureAwait(false);
                    // Without a link, the runner is told when it returns.
                    if (session == null || lease.NeedsOffer || lease.Refused != null || DateTime.UtcNow - cancelled.Value > _Hub.Times.Cancel) return new RunOutcome(RunStateEnum.Cancelled, null);
                }
                else if (lease.IsLost)
                {
                    await execution.RecordAsync(new RunEvent { Kind = "warning", Severity = "warning", Message = "The runner does not have this run any more, so it starts over." }, token).ConfigureAwait(false);
                    await _Hub.Leases.DropAsync(lease.RunId, lease.Epoch, token).ConfigureAwait(false);
                    return new RunOutcome(RunStateEnum.WaitingForRunner, null);
                }
                else if (session == null)
                {
                    away ??= DateTime.UtcNow;
                    if (execution.PauseRequested.IsCancellationRequested) return new RunOutcome(RunStateEnum.Paused, null);
                    Runner? runner = await _Database.Runners.ReadAsync(TenantScope.All, lease.RunnerId, token).ConfigureAwait(false);
                    if (runner == null || runner.State == RunnerStateEnum.Revoked) return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = RunnerErrorCodes.CredentialRevoked, ErrorMessage = "The runner of this run was revoked, so its results cannot arrive." };
                    if (DateTime.UtcNow - away.Value > _Hub.Times.Away) return new RunOutcome(RunStateEnum.WaitingForRunner, null);
                }
                else
                {
                    away = null;
                    if (lease.Refused is RunnerRunRefused refused)
                    {
                        if (!refused.Retryable) return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = Short(refused.Code, 64), ErrorMessage = Short(String.Join(" ", new string?[] { refused.Reason ?? "The runner refused the run.", refused.Remedy }.Where(t => !String.IsNullOrWhiteSpace(t))), 2000) };
                        retry ??= DateTime.UtcNow.Add(_Poll);
                        if (DateTime.UtcNow >= retry.Value)
                        {
                            retry = null;
                            lease.AskAgain();
                        }
                    }
                    bool held = lease.State != null && lease.State != RunnerRunStateEnum.WaitingForSecret;
                    if (execution.PauseRequested.IsCancellationRequested)
                    {
                        if (lease.State == RunnerRunStateEnum.Paused || (lease.NeedsOffer && !held)) return new RunOutcome(RunStateEnum.Paused, null);
                        if (!pauseSent) pauseSent = await session.Connection.SendAsync(new RunnerRunPause { RunId = lease.RunId, LeaseEpoch = lease.Epoch }, token).ConfigureAwait(false);
                    }
                    else if (lease.Refused == null && lease.NeedsOffer)
                    {
                        RunnerRunOffer offer = await OfferAsync(execution, lease, token).ConfigureAwait(false);
                        // Noted first, because the answer can come before sending returns.
                        lease.Offered();
                        await session.Connection.SendAsync(offer, token).ConfigureAwait(false);
                    }
                    else if (!resumeSent && (lease.State == RunnerRunStateEnum.Paused || lease.State == RunnerRunStateEnum.Pausing))
                    {
                        resumeSent = await session.Connection.SendAsync(new RunnerRunResume { RunId = lease.RunId, LeaseEpoch = lease.Epoch }, token).ConfigureAwait(false);
                    }
                }
                using CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(cancelled == null ? token : CancellationToken.None, execution.PauseRequested.IsCancellationRequested ? CancellationToken.None : execution.PauseRequested);
                await Task.WhenAny(changed, Task.Delay(_Poll, wait.Token)).ConfigureAwait(false);
                await wait.CancelAsync().ConfigureAwait(false);
            }
        }

        private static string? Short(string? text, int max)
        {
            return text == null || text.Length <= max ? text : text.Substring(0, max);
        }

        private Task<Run?> ReadAsync(RunExecution execution)
        {
            return _Database.Runs.ReadAsync(TenantScope.All, execution.Run.Id);
        }

        private async Task<RunnerRunOffer> OfferAsync(RunExecution execution, RunnerLease lease, CancellationToken token)
        {
            List<RunnerPackRef> packs = new List<RunnerPackRef>();
            foreach (string id in execution.Request?.PackIds ?? new List<string>())
            {
                Pack pack = await _Database.Packs.ReadAsync(TenantScope.For(lease.TenantId), id, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.SubjectInvalid, "A pack of this run was deleted.").With("reason", "packMissing");
                packs.Add(new RunnerPackRef { Name = pack.Name, Sha256 = await _Catalog.RunnerHashAsync(pack, token).ConfigureAwait(false) });
            }
            return await RunnerOfferBuilder.BuildAsync(execution, _Subjects, packs, lease.Epoch, token).ConfigureAwait(false);
        }

        // Reads the stored messages again, so it works the same after a restart.
        private async Task<RunOutcome> EndAsync(RunExecution execution, RunnerLease lease)
        {
            RunnerRunCompleted end = lease.Completed!;
            Run run = execution.Run;
            EvaluationReport? report = null;
            PackEvaluation? packs = null;
            string? damage = null;
            int unreadable = 0;
            // Only what this lease delivered counts, because it holds the whole run.
            run.TelemetryComplete = true;
            run.DroppedRecords = 0;
            ServerTelemetrySink sink = new ServerTelemetrySink(execution);
            int attempt = 0;
            RunnerRecordAssembler assembler = new RunnerRecordAssembler();
            await _Hub.Leases.ReadAsync(lease, async message =>
            {
                if (message is not RunnerTelemetryBatch batch || batch.Sequence <= lease.FirstSequence) return;
                List<TelemetryRecord> trace = new List<TelemetryRecord>();
                int now = batch.Records.Count > 0 ? batch.Records[0].Attempt : attempt;
                // Each attempt counts its lost records from 0, so each has a sink that adds to what is there.
                if (attempt != 0 && now != attempt) sink = new ServerTelemetrySink(execution, true);
                attempt = now;
                foreach (RunnerRecord part in batch.Records)
                {
                    try
                    {
                        RunnerRecord? whole = assembler.Add(part);
                        if (whole?.Data == null) continue;
                        string json = whole.Data.Value.GetRawText();
                        // The sink leaves content out when the run does not want it, whatever the runner sent.
                        if (whole.Kind == RunnerTelemetrySink.RecordKind && TelemetryJson.Deserialize(Encoding.UTF8.GetBytes(json)) is TelemetryRecord record)
                        {
                            record.StartUtc = Shift(record.StartUtc, lease.ClockDifference);
                            trace.Add(record);
                        }
                        // The last attempt's results count.
                        if (whole.Kind == "report" && whole.Attempt == end.Attempt) report = ReportStore.Parse(Encoding.UTF8.GetBytes(json));
                        if (whole.Kind == "packs" && whole.Attempt == end.Attempt) packs = JsonSerializer.Deserialize(json, PackJsonContext.Default.PackEvaluation);
                    }
                    catch (Exception e) when (e is RunnerProtocolException || e is JsonException || (e is ServerException s && s.Code == ErrorCodes.ReportInvalid))
                    {
                        if (part.Kind == RunnerTelemetrySink.RecordKind) unreadable++;
                        else damage = e.Message;
                    }
                }
                await sink.WriteAsync(trace, CancellationToken.None).ConfigureAwait(false);
            }, CancellationToken.None).ConfigureAwait(false);
            run.TelemetryComplete = run.TelemetryComplete && end.TelemetryComplete && unreadable < 1;
            run.DroppedRecords += end.DroppedRecords + end.DroppedContent + unreadable;
            if (packs != null) await StorePacksAsync(execution, packs).ConfigureAwait(false);
            // Older runners give the report an id of its own.
            if (report != null) report.RunId = run.Id;
            // The runner may not have known the setting, or not have kept to it.
            if (report != null && !run.CaptureContent)
            {
                foreach (TrialResult trial in report.Cases.SelectMany(c => c.Trials)) ServerRunExecutor.RemoveContent(trial);
                report.Transcripts.Clear();
            }
            if (end.Outcome == RunnerRunOutcomeEnum.Cancelled) return new RunOutcome(RunStateEnum.Cancelled, report) { ErrorCode = Short(end.Code, 64), ErrorMessage = Short(end.Reason, 2000) };
            if (end.Outcome == RunnerRunOutcomeEnum.Failed) return new RunOutcome(RunStateEnum.Failed, report) { ErrorCode = Short(end.Code, 64) ?? ErrorCodes.InternalError, ErrorMessage = Short(end.Reason, 2000) ?? "The run failed on the runner." };
            if (report == null && packs != null && damage == null) return new RunOutcome(end.Outcome == RunnerRunOutcomeEnum.Completed && packs.Complete ? RunStateEnum.Completed : RunStateEnum.Incomplete, null, true) { ErrorMessage = Short(packs.StopReason, 2000) };
            if (report == null) return new RunOutcome(RunStateEnum.Failed, null) { ErrorCode = ErrorCodes.ReportInvalid, ErrorMessage = "The runner ended the run, but its report is missing or damaged." + (damage == null ? "" : " " + Short(damage, 500)) };
            return new RunOutcome(end.Outcome == RunnerRunOutcomeEnum.Completed && report.Complete && packs?.Complete != false ? RunStateEnum.Completed : RunStateEnum.Incomplete, report);
        }

        private static DateTime Shift(DateTime utc, TimeSpan difference)
        {
            long ticks = utc.Ticks;
            // Neither clock is to be trusted with the ends of the calendar.
            if (difference.Ticks > DateTime.MaxValue.Ticks - ticks) return DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
            if (difference.Ticks < -ticks) return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            return DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(difference);
        }

        private async Task StorePacksAsync(RunExecution execution, PackEvaluation packs)
        {
            Run run = execution.Run;
            Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in execution.Request?.PackIds ?? new List<string>())
            {
                Pack? pack = await _Database.Packs.ReadAsync(TenantScope.For(run.TenantId), id).ConfigureAwait(false);
                if (pack != null) ids["sha256:" + await _Catalog.RunnerHashAsync(pack).ConfigureAwait(false)] = pack.Id;
            }
            List<TaskResult> rows = new List<TaskResult>();
            foreach (PackResult pack in packs.Packs)
                // Packs count trials from 0, the server from 1.
                foreach (Waffle.Packs.TaskResult trial in pack.Tasks.SelectMany(t => t.Trials))
                    rows.Add(new TaskResult
                    {
                        TenantId = run.TenantId, RunId = run.Id, PackId = ids.GetValueOrDefault(pack.ContentHash), PackName = Short(pack.Name.Length > 0 ? pack.Name : pack.Id, 256)!, PackHash = Short(pack.ContentHash, 128), Task = Short(trial.Task, 256)!, TrialNumber = Math.Min(trial.Trial, Int32.MaxValue - 1) + 1,
                        Outcome = ServerJson.EnumText(trial.Outcome), Score = trial.Score, Reason = run.CaptureContent ? Short(trial.Reason, 2000) : null, DurationMs = trial.SubjectMs + trial.GradingMs
                    });
            await execution.WriteAsync(new WriteBatch().DeleteChildren<TaskResult>(run.Id).Add(rows), new List<string> { "tasks" }).ConfigureAwait(false);
        }
    }
}
