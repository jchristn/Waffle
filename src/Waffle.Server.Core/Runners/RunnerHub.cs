namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Knows the connected runners and handles what they send. It does not know how messages travel.
    /// </summary>
    public sealed class RunnerHub
    {
        private const int _MaxLogged = 1000;
        private readonly IDatabase _Database;
        private readonly EventHub _Events;
        private readonly LoggingModule _Logging;
        private readonly ConcurrentDictionary<string, RunnerSession> _Sessions = new ConcurrentDictionary<string, RunnerSession>();
        private readonly SemaphoreSlim _Rows = new SemaphoreSlim(1, 1);
        private Action _Changed = () => { };

        /// <summary>
        /// Leases.
        /// </summary>
        public RunnerLeaseStore Leases { get; }

        /// <summary>
        /// Times of the link.
        /// </summary>
        public RunnerLinkSettings Times { get; }

        /// <summary>
        /// Called when a runner came or may have room again. Never null.
        /// </summary>
        public Action Changed
        {
            get { return _Changed; }
            set { _Changed = Require.NotNull(value, nameof(Changed)); }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="leases">Leases.</param>
        /// <param name="events">Events.</param>
        /// <param name="logging">Log.</param>
        /// <param name="times">Times of the link.</param>
        public RunnerHub(IDatabase database, RunnerLeaseStore leases, EventHub events, LoggingModule logging, RunnerLinkSettings times)
        {
            _Database = Require.NotNull(database, nameof(database));
            Leases = Require.NotNull(leases, nameof(leases));
            _Events = Require.NotNull(events, nameof(events));
            _Logging = Require.NotNull(logging, nameof(logging));
            Times = Require.NotNull(times, nameof(times));
        }

        /// <summary>
        /// No runner is connected when the server starts, whatever the database says.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            RunnerFilter filter = new RunnerFilter { State = RunnerStateEnum.Online, MaxResults = EnumerationQuery.MaxPageSize };
            List<Runner> online = new List<Runner>();
            do
            {
                EnumerationResult<Runner> page = await _Database.Runners.EnumerateAsync(TenantScope.All, filter, true, token).ConfigureAwait(false);
                online.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            foreach (Runner runner in online)
            {
                runner.State = RunnerStateEnum.Offline;
                runner.ActiveRuns = 0;
                await _Database.Runners.UpdateAsync(runner, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The link of a runner.
        /// </summary>
        /// <param name="runnerId">Runner.</param>
        /// <returns>Session, or null when it is away.</returns>
        public RunnerSession? Find(string runnerId)
        {
            return _Sessions.GetValueOrDefault(Require.NotBlank(runnerId, nameof(runnerId)));
        }

        /// <summary>
        /// Connected runners that approved a pack, as they said when they connected.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="sha256">Content hash of the pack, 64 hexadecimal digits.</param>
        /// <returns>Approvals, by name of the runner.</returns>
        public List<PackApproval> Approvals(TenantScope scope, string sha256)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(sha256, nameof(sha256));
            return _Sessions.Values.Where(s => scope.TenantId == null || s.Runner.TenantId == scope.TenantId)
                .SelectMany(s => s.Handshake.Packs.Where(p => String.Equals(p.Sha256, sha256, StringComparison.Ordinal)).Select(p => new PackApproval { RunnerId = s.Runner.Id, RunnerName = s.Runner.Name, PackName = p.Name }))
                .OrderBy(a => a.RunnerName, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// Check a handshake and open the link. The answer is sent before anything else.
        /// </summary>
        /// <param name="connection">Link.</param>
        /// <param name="handshake">Handshake.</param>
        /// <param name="credential">Credential of the upgrade request, or null.</param>
        /// <param name="serverVersion">Version of the server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Session, or null when the runner was refused. The caller then closes the link.</returns>
        public async Task<RunnerSession?> ConnectAsync(IRunnerConnection connection, RunnerHandshake handshake, string? credential, string serverVersion, CancellationToken token = default)
        {
            Require.NotNull(connection, nameof(connection));
            Require.NotNull(handshake, nameof(handshake));
            Require.NotBlank(serverVersion, nameof(serverVersion));
            RunnerHandshakeAck ack = new RunnerHandshakeAck { CorrelationId = handshake.CorrelationId, ProtocolVersion = RunnerProtocol.Version, ServerVersion = serverVersion, ServerTimeUtc = DateTime.UtcNow };
            Runner? runner = await _Database.Runners.ReadAsync(TenantScope.All, handshake.RunnerId, token).ConfigureAwait(false);
            if (runner == null || String.IsNullOrEmpty(credential) || runner.CredentialHash.Length < 1 || !Tokens.Same(runner.CredentialHash, Tokens.Hash(credential))) return await RefuseAsync(connection, ack, RunnerErrorCodes.CredentialInvalid, "The credential does not belong to this runner.", token).ConfigureAwait(false);
            if (runner.State == RunnerStateEnum.Revoked) return await RefuseAsync(connection, ack, RunnerErrorCodes.CredentialRevoked, "The credential was revoked.", token).ConfigureAwait(false);
            if (!RunnerProtocol.IsCompatible(RunnerProtocol.Version, handshake.ProtocolVersion)) return await RefuseAsync(connection, ack, RunnerErrorCodes.VersionMismatch, "The server speaks protocol " + RunnerProtocol.Version + ".", token).ConfigureAwait(false);

            foreach (RunnerActiveRun active in handshake.ActiveRuns) ack.Runs.Add(await InstructAsync(runner.Id, active, token).ConfigureAwait(false));
            foreach (RunnerKeptRun kept in handshake.KeptRuns)
            {
                // Nobody can continue a run that is complete, deleted, without its content or on another runner.
                Run? run = await _Database.Runs.ReadAsync(TenantScope.All, kept.RunId, token).ConfigureAwait(false);
                bool wanted = run != null && run.RunnerId == runner.Id && run.State != RunStateEnum.Completed && run.ContentExpiredUtc == null;
                if (!wanted) ack.Runs.Add(new RunnerRunInstruction { RunId = kept.RunId, LeaseEpoch = kept.LeaseEpoch, Action = RunnerInstructionEnum.Discard });
            }
            ack.Accepted = true;
            RunnerSession session = new RunnerSession(connection, handshake, runner);
            if (!await connection.SendAsync(ack, token).ConfigureAwait(false)) return null;
            RunnerSession? replaced = null;
            _Sessions.AddOrUpdate(runner.Id, session, (id, old) =>
            {
                replaced = old;
                return session;
            });
            try
            {
                Runner? stored = await ChangeAsync(runner.Id, r => r.State != RunnerStateEnum.Revoked && Describe(r, handshake), token).ConfigureAwait(false);
                if (stored == null || stored.State == RunnerStateEnum.Revoked)
                {
                    // Revoked after the credential was checked.
                    _Sessions.TryRemove(new KeyValuePair<string, RunnerSession>(runner.Id, session));
                    await connection.SendAsync(new RunnerCredentialRevoked(), token).ConfigureAwait(false);
                    await ReplaceAsync(replaced).ConfigureAwait(false);
                    return null;
                }
                session.Runner = stored;
                await AnnounceAsync(stored, "connected", "Waffle " + handshake.WaffleVersion + (handshake.Reconnects > 0 ? ", link " + (handshake.Reconnects + 1) : ""), token).ConfigureAwait(false);
                await HoldAsync(session, token).ConfigureAwait(false);
            }
            catch
            {
                // The caller gets no session, so nobody else would take this one away.
                try
                {
                    await DisconnectAsync(session).ConfigureAwait(false);
                }
                finally
                {
                    await ReplaceAsync(replaced).ConfigureAwait(false);
                }
                throw;
            }
            Changed();
            // Last, because an old link that is dead takes a while to close.
            await ReplaceAsync(replaced).ConfigureAwait(false);
            return session;
        }

        /// <summary>
        /// Handle a message of an open link.
        /// </summary>
        /// <param name="session">Session.</param>
        /// <param name="message">Message.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task ReceiveAsync(RunnerSession session, RunnerMessage message, CancellationToken token = default)
        {
            Require.NotNull(session, nameof(session));
            Require.NotNull(message, nameof(message));
            switch (message)
            {
                case RunnerHeartbeat heartbeat:
                    session.Measure(heartbeat.SentUtc);
                    session.Hold(heartbeat.ActiveRuns, heartbeat.KeptRuns);
                    await session.Connection.SendAsync(new RunnerHeartbeatAck { Sequence = heartbeat.Sequence, ServerTimeUtc = DateTime.UtcNow }, token).ConfigureAwait(false);
                    await BeatAsync(session, heartbeat, token).ConfigureAwait(false);
                    break;
                case RunnerSequencedMessage sequenced:
                    if (sequenced is RunnerRunCompleted end) session.Ended(end);
                    await session.Connection.SendAsync(await Leases.StoreAsync(session.Runner.Id, sequenced, session.ClockDifference ?? TimeSpan.Zero, token).ConfigureAwait(false), token).ConfigureAwait(false);
                    break;
                // An answer on a link that was replaced is older than the handshake of the new one, which says what the runner has.
                case RunnerRunAccepted or RunnerRunRefused when Find(session.Runner.Id) != session:
                    break;
                case RunnerRunAccepted accepted:
                    (await LeaseAsync(session, accepted.RunId, accepted.LeaseEpoch, token).ConfigureAwait(false))?.Accepted();
                    break;
                case RunnerRunRefused refused:
                    (await LeaseAsync(session, refused.RunId, refused.LeaseEpoch, token).ConfigureAwait(false))?.Refuse(refused);
                    break;
                case RunnerErrorMessage error:
                    _Logging.Warn("[Runners] " + session.Runner.Id + " reports " + LogText.Line(error.Code) + ": " + LogText.Line(error.Message));
                    Answer(session, error);
                    break;
                default:
                    Answer(session, message);
                    break;
            }
        }

        /// <summary>
        /// A link is gone.
        /// </summary>
        /// <param name="session">Session.</param>
        /// <returns>Task.</returns>
        public async Task DisconnectAsync(RunnerSession session)
        {
            Require.NotNull(session, nameof(session));
            foreach (TaskCompletionSource<RunnerMessage> waiting in session.Waiting.Values) waiting.TrySetException(new ServerException(ErrorCodes.EndpointFailed, "The runner disconnected."));
            // A newer link of the same runner stays.
            if (!_Sessions.TryRemove(new KeyValuePair<string, RunnerSession>(session.Runner.Id, session))) return;
            Runner? runner = await ChangeAsync(session.Runner.Id, r =>
            {
                // A new link can be open by now, and its state counts.
                if (_Sessions.ContainsKey(r.Id)) return false;
                if (r.State != RunnerStateEnum.Revoked) r.State = RunnerStateEnum.Offline;
                r.ActiveRuns = 0;
                return true;
            }, CancellationToken.None).ConfigureAwait(false);
            if (runner != null) await AnnounceAsync(runner, "disconnected", null, CancellationToken.None).ConfigureAwait(false);
        }

        /// <summary>
        /// Whether the credential of a session is still valid.
        /// </summary>
        /// <param name="session">Session.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the runner was revoked or deleted.</returns>
        public async Task<bool> IsValidAsync(RunnerSession session, CancellationToken token = default)
        {
            Require.NotNull(session, nameof(session));
            Runner? runner = await _Database.Runners.ReadAsync(TenantScope.All, session.Runner.Id, token).ConfigureAwait(false);
            return runner != null && runner.State != RunnerStateEnum.Revoked;
        }

        /// <summary>
        /// Tell a runner that its credential was revoked, and close its link.
        /// </summary>
        /// <param name="runnerId">Runner.</param>
        /// <returns>Task.</returns>
        public async Task RevokeAsync(string runnerId)
        {
            RunnerSession? session = Find(runnerId);
            if (session == null) return;
            await session.Connection.SendAsync(new RunnerCredentialRevoked()).ConfigureAwait(false);
            await session.Connection.CloseAsync(RunnerProtocol.CloseCredentialRevoked, "credential revoked").ConfigureAwait(false);
        }

        /// <summary>
        /// Ask a connected runner something.
        /// </summary>
        /// <typeparam name="T">Type of the answer.</typeparam>
        /// <param name="session">Session.</param>
        /// <param name="question">Question. It gets a correlation id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Answer.</returns>
        /// <exception cref="ServerException"><c>endpointFailed</c>: no answer, or an error.</exception>
        public async Task<T> AskAsync<T>(RunnerSession session, RunnerMessage question, CancellationToken token = default) where T : RunnerMessage
        {
            Require.NotNull(session, nameof(session));
            Require.NotNull(question, nameof(question));
            string id = Guid.NewGuid().ToString("N");
            question.CorrelationId = id;
            TaskCompletionSource<RunnerMessage> answer = new TaskCompletionSource<RunnerMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
            session.Waiting[id] = answer;
            try
            {
                if (!await session.Connection.SendAsync(question, token).ConfigureAwait(false)) throw new ServerException(ErrorCodes.EndpointFailed, "The runner disconnected.");
                RunnerMessage found = await answer.Task.WaitAsync(Times.Request, token).ConfigureAwait(false);
                return found as T ?? throw new ServerException(ErrorCodes.EndpointFailed, (found as RunnerErrorMessage)?.Message ?? "The runner sent another answer than expected.");
            }
            catch (TimeoutException e)
            {
                throw new ServerException(ErrorCodes.EndpointFailed, "The runner did not answer in time.", null, null, e);
            }
            finally
            {
                session.Waiting.TryRemove(id, out TaskCompletionSource<RunnerMessage>? _);
            }
        }

        /// <summary>
        /// Change a stored runner. Changes follow each other and each starts with what is stored, so that the end of a link or a
        /// heartbeat never takes back a revocation.
        /// </summary>
        /// <param name="runnerId">Runner.</param>
        /// <param name="edit">Changes the runner. False leaves the stored one as it is.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Runner as it is now, or null when it does not exist.</returns>
        internal async Task<Runner?> ChangeAsync(string runnerId, Func<Runner, bool> edit, CancellationToken token)
        {
            Require.NotBlank(runnerId, nameof(runnerId));
            Require.NotNull(edit, nameof(edit));
            await _Rows.WaitAsync(token).ConfigureAwait(false);
            try
            {
                Runner? runner = await _Database.Runners.ReadAsync(TenantScope.All, runnerId, token).ConfigureAwait(false);
                if (runner == null || !edit(runner)) return runner;
                runner.UpdatedUtc = Require.Now();
                return await _Database.Runners.UpdateAsync(runner, token).ConfigureAwait(false) ? runner : null;
            }
            finally
            {
                _Rows.Release();
            }
        }

        private static async Task ReplaceAsync(RunnerSession? replaced)
        {
            if (replaced != null) await replaced.Connection.CloseAsync(RunnerProtocol.CloseReplaced, "another link of this runner was opened").ConfigureAwait(false);
        }

        // What a runner writes ends up in the log, where a line break would look like a line of the server.
        // After the link is open, so that an execution that wakes up can use it.
        private async Task HoldAsync(RunnerSession session, CancellationToken token)
        {
            List<RunnerLease> held = new List<RunnerLease>();
            foreach (Run run in await _Database.Runs.ReadByStatesAsync(RunStates.Active.Concat(RunStates.Waiting).Append(RunStateEnum.Paused).ToList(), token).ConfigureAwait(false))
            {
                RunnerLease? lease = run.RunnerId == session.Runner.Id ? await Leases.CurrentAsync(run, token).ConfigureAwait(false) : null;
                if (lease == null || lease.RunnerId != session.Runner.Id) continue;
                lease.Held(session.Handshake.ActiveRuns.FirstOrDefault(a => a.RunId == lease.RunId && a.LeaseEpoch == lease.Epoch));
                held.Add(lease);
            }
            session.IsReady = true;
            foreach (RunnerLease lease in held) lease.Touch();
        }

        private static async Task<RunnerSession?> RefuseAsync(IRunnerConnection connection, RunnerHandshakeAck ack, string code, string reason, CancellationToken token)
        {
            ack.Accepted = false;
            ack.Code = code;
            ack.Reason = reason;
            await connection.SendAsync(ack, token).ConfigureAwait(false);
            return null;
        }

        private static void Answer(RunnerSession session, RunnerMessage message)
        {
            if (message.CorrelationId != null && session.Waiting.TryGetValue(message.CorrelationId, out TaskCompletionSource<RunnerMessage>? waiting)) waiting.TrySetResult(message);
        }

        private static bool Describe(Runner runner, RunnerHandshake handshake)
        {
            runner.State = RunnerStateEnum.Online;
            runner.Version = handshake.WaffleVersion;
            runner.Platform = handshake.Platform + " " + handshake.Architecture;
            runner.MaxRuns = Math.Clamp(handshake.MaxRuns, 1, 64);
            runner.ActiveRuns = handshake.ActiveRuns.Count(a => !a.Finished);
            runner.Capabilities = handshake.Capabilities.Concat(handshake.Harnesses.Select(h => "harness:" + h)).Concat(handshake.Commands.Select(c => "command:" + c)).Concat(handshake.Packs.Select(p => "pack:" + p.Name)).Distinct(StringComparer.Ordinal).ToList();
            runner.ConnectedUtc = Require.Now();
            runner.LastSeenUtc = runner.ConnectedUtc;
            return true;
        }

        private async Task AnnounceAsync(Runner runner, string what, string? message, CancellationToken token)
        {
            await _Database.RunnerEvents.CreateAsync(new RunnerEvent { TenantId = runner.TenantId, RunnerId = runner.Id, EventType = what, Message = message }, token).ConfigureAwait(false);
            _Events.Publish("runner.updated", runner.TenantId, null, new Dictionary<string, string> { { "id", runner.Id }, { "action", "updated" } });
        }

        private async Task<RunnerLease?> LeaseAsync(RunnerSession session, string runId, long epoch, CancellationToken token)
        {
            Run? run = await _Database.Runs.ReadAsync(TenantScope.All, runId, token).ConfigureAwait(false);
            RunnerLease? ret = run == null ? null : await Leases.CurrentAsync(run, token).ConfigureAwait(false);
            return ret != null && ret.Epoch == epoch && ret.RunnerId == session.Runner.Id ? ret : null;
        }

        // What a runner has to do with a run it holds. The database decides, so a missed message does no harm.
        private async Task<RunnerRunInstruction> InstructAsync(string runnerId, RunnerActiveRun active, CancellationToken token)
        {
            RunnerRunInstruction ret = new RunnerRunInstruction { RunId = active.RunId, LeaseEpoch = active.LeaseEpoch, Action = RunnerInstructionEnum.Discard };
            Run? run = await _Database.Runs.ReadAsync(TenantScope.All, active.RunId, token).ConfigureAwait(false);
            RunnerLease? lease = run == null ? null : await Leases.CurrentAsync(run, token).ConfigureAwait(false);
            if (run == null || lease == null || lease.Epoch != active.LeaseEpoch || lease.RunnerId != runnerId) return ret;
            ret.LastSequence = lease.LastSequence;
            if (lease.Completed != null) ret.Action = RunnerInstructionEnum.Continue;
            else if (run.State == RunStateEnum.Pausing || run.State == RunStateEnum.Paused) ret.Action = RunnerInstructionEnum.Pause;
            else if (run.State == RunStateEnum.Cancelling || run.State == RunStateEnum.Cancelled) ret.Action = RunnerInstructionEnum.Cancel;
            else if (!RunStates.Ended.Contains(run.State)) ret.Action = RunnerInstructionEnum.Continue;
            return ret;
        }

        private static RunProgress Progress(RunExecution execution, RunnerActiveRun active)
        {
            // Before the evaluator has planned, and in a run of task packs alone, the runner has no counters. The known ones stay.
            bool counted = active.TotalTrials > 0;
            Run known = new Run { TrialCount = execution.Run.TrialCount, PackTrials = execution.Run.PackTrials };
            (execution.Latest ?? RunProgress.From(execution.Run)).CopyTo(known);
            RunProgress ret = counted ? new RunProgress
            {
                TotalTrials = active.TotalTrials, CompletedTrials = active.CompletedTrials, ActiveTrials = active.ActiveTrials, Errors = active.Errors, InputTokens = active.InputTokens, OutputTokens = active.OutputTokens,
                Requests = active.Requests, Retries = active.Retries, JudgeRequests = active.JudgeRequests, JudgeInputTokens = active.JudgeInputTokens, JudgeOutputTokens = active.JudgeOutputTokens, JudgeCostUsd = active.JudgeCostUsd, ChecksTotal = active.ChecksTotal, ChecksPassed = active.ChecksPassed, EstimatedCostUsd = active.EstimatedCostUsd
            } : RunProgress.From(known);
            ret.Phase = active.PackTrials > 0 ? PerformanceStep.PacksName : active.TotalMeasurements > 0 ? PerformanceStep.Name : counted || execution.Run.TrialCount < 1 ? "running" : "planning";
            ret.Measurements = active.Measurements;
            ret.TotalMeasurements = active.TotalMeasurements;
            // Before the packs step the runner has not counted them, and the known ones stay.
            ret.PackTrials = active.PackTrials > 0 ? active.PackTrials : known.PackTrials;
            ret.CompletedPackTrials = active.PackTrials > 0 ? active.CompletedPackTrials : known.CompletedPackTrials;
            ret.PassedPackTrials = active.PackTrials > 0 ? active.PassedPackTrials : known.PassedPackTrials;
            ret.ElapsedMs = Math.Max(0, (DateTime.UtcNow - (execution.Run.StartedUtc ?? DateTime.UtcNow)).TotalMilliseconds);
            return ret;
        }

        private async Task BeatAsync(RunnerSession session, RunnerHeartbeat heartbeat, CancellationToken token)
        {
            foreach (RunnerActiveRun active in heartbeat.ActiveRuns.Where(a => !a.Finished))
            {
                RunnerRunInstruction what = await InstructAsync(session.Runner.Id, active, token).ConfigureAwait(false);
                bool pausing = active.State == RunnerRunStateEnum.Pausing || active.State == RunnerRunStateEnum.Paused;
                if ((what.Action == RunnerInstructionEnum.Cancel || what.Action == RunnerInstructionEnum.Discard) && active.State != RunnerRunStateEnum.Cancelling)
                    await session.Connection.SendAsync(new RunnerRunCancel { RunId = active.RunId, LeaseEpoch = active.LeaseEpoch }, token).ConfigureAwait(false);
                else if (what.Action == RunnerInstructionEnum.Pause && !pausing)
                    await session.Connection.SendAsync(new RunnerRunPause { RunId = active.RunId, LeaseEpoch = active.LeaseEpoch }, token).ConfigureAwait(false);
                RunExecution? execution = (await LeaseAsync(session, active.RunId, active.LeaseEpoch, token).ConfigureAwait(false))?.Execution;
                if (execution != null) execution.Progress(Progress(execution, active));
            }
            int now = heartbeat.ActiveRuns.Count(a => !a.Finished);
            bool changed = now != session.Runner.ActiveRuns;
            if (!changed && DateTime.UtcNow - session.Noted < Times.Recheck) return;
            session.Noted = Require.Now();
            Runner? runner = await ChangeAsync(session.Runner.Id, r =>
            {
                // A link that was replaced says nothing about the runner any more.
                if (r.State == RunnerStateEnum.Revoked || Find(r.Id) != session) return false;
                r.ActiveRuns = now;
                r.LastSeenUtc = Require.Now();
                return true;
            }, token).ConfigureAwait(false);
            if (runner == null || runner.State == RunnerStateEnum.Revoked) return;
            session.Runner = runner;
            if (changed) Changed();
        }
    }
}
