namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Hashing;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Link;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Runner.Spool;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// A runner: keeps the link to the server, checks each request against the local policy, carries out runs and delivers
    /// their results. Runs go on while the server is away, and unfinished runs start again with the process. Thread safe;
    /// RunAsync runs once.
    /// </summary>
    public class RunnerAgent : IRunnerLinkHandler, IDisposable
    {
        #region Private-Members

        private const int _MaxTests = 4;
        private const int _MaxHeldRuns = 200;
        private static readonly TimeSpan _ClockTolerance = TimeSpan.FromMinutes(5);
        private readonly object _Lock = new object();
        private readonly RunnerAgentOptions _Options;
        private readonly RunnerTimings _Timings;
        private readonly RunnerSecrets _Secrets = new RunnerSecrets();
        private readonly IRunnerLog _Log;
        private readonly RunnerEnvironment _Environment;
        private readonly RunnerPolicyStore _PolicyStore;
        private readonly RunnerStatusStore _StatusStore;
        private readonly RunnerProcessLedger _Ledger;
        private readonly IRunnerExecutor _Executor;
        private readonly RunnerSpoolBudget _Budget = new RunnerSpoolBudget(new RunnerPolicy().MaxSpoolBytes);
        private readonly HostConcurrencyLimiter _Limiter = new HostConcurrencyLimiter(new RunnerPolicy().MaxRequests, new RunnerPolicy().MaxRequests);
        private readonly SemaphoreSlim _Tests = new SemaphoreSlim(_MaxTests, _MaxTests);
        // One at a time: a validation runs the commands of the pack.
        private readonly SemaphoreSlim _Validations = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, RunnerRun> _Runs = new Dictionary<string, RunnerRun>(StringComparer.Ordinal);
        private readonly RunnerSuiteParts _SuiteParts = new RunnerSuiteParts();
        private RunnerCredential _Credential = new RunnerCredential();
        private RunnerFinishedLeases? _Finished = null;
        private RunnerKeptRuns? _Kept = null;
        private RunnerLink? _Link = null;
        private string _AdvertisedPolicy = "";
        private RunnerLinkStateEnum _LinkState = RunnerLinkStateEnum.Stopped;
        private string? _LinkCode = null;
        private string? _LinkReason = null;
        private DateTime? _ConnectedUtc = null;
        private double? _ClockDifference = null;
        private int _NextRun = 0;
        private volatile bool _Stopping = false;
        private readonly TaskCompletionSource<string?> _Revoked = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _Used = 0;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Requests of all runs that wait for a place under the limit of this runner. Minimum 0.
        /// </summary>
        public int WaitingRequests
        {
            get { return _Limiter.Waiting; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="options">Options. Not null. Folder is required.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="ArgumentException">The folder is missing.</exception>
        public RunnerAgent(RunnerAgentOptions options)
        {
            _Options = RunnerGuard.NotNull(options, nameof(options));
            RunnerGuard.Text(options.Folder, 4096, "options.Folder");
            _Timings = options.Timings;
            _Log = new RunnerScrubbedLog(options.Log, _Secrets);
            _Environment = new RunnerEnvironment(options.Folder, options.Environment);
            _PolicyStore = new RunnerPolicyStore(options.Folder);
            _StatusStore = new RunnerStatusStore(options.Folder);
            _Ledger = new RunnerProcessLedger(options.Folder, _Log);
            _Executor = options.Executor ?? new EvaluatorRunnerExecutor();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Run until cancelled. Then active runs stop where they are and continue at the next start.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task that ends after everything stopped.</returns>
        /// <exception cref="WaffleConfigurationException">The runner is not enrolled, another process uses the folder, or a file cannot be used.</exception>
        /// <exception cref="InvalidOperationException">Called a second time.</exception>
        public async Task RunAsync(CancellationToken token)
        {
            if (Interlocked.Exchange(ref _Used, 1) != 0) throw new InvalidOperationException("RunAsync can be called once.");
            _Credential = new RunnerCredentialStore(_Options.Folder).Load() ?? throw new WaffleConfigurationException("This computer is not enrolled. Run: waffle runner enroll --server <url> --token <one-time token>");
            _Secrets.Add(_Credential.Secret);
            RunnerServerAddress address = new RunnerServerAddress(_Credential.Server, _Credential.AllowInsecure);
            ReadPolicy();
            RunnerFiles.EnsureFolder(_Options.Folder);
            using (FileStream? held = RunnerStatusStore.TryLock(_Options.Folder))
            {
                if (held == null) throw new WaffleConfigurationException("Another runner process uses " + _Options.Folder + ".");
                _Ledger.StopLeftovers();
                _Finished = new RunnerFinishedLeases(_Options.Folder);
                _Kept = new RunnerKeptRuns(_Options.Folder, _Credential.RunnerId);
                _Link = new RunnerLink(address.Link, _Credential.Secret, _Timings, this, _Secrets, _Log);
                Clean(ValidateFolder());
                LoadRuns();
                using (CancellationTokenSource linkStop = new CancellationTokenSource())
                {
                    Task link = _Link.RunAsync(linkStop.Token);
                    try
                    {
                        while (!token.IsCancellationRequested && !_Revoked.Task.IsCompleted)
                        {
                            Tick();
                            await Task.WhenAny(Task.Delay(_Timings.HeartbeatInterval, token), _Revoked.Task).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        // Asked to stop.
                    }
                    await StopRunsAsync().ConfigureAwait(false);
                    linkStop.Cancel();
                    await link.ConfigureAwait(false);
                }
                SaveStatus();
                lock (_Lock)
                {
                    foreach (RunnerRun run in _Runs.Values) run.Dispose();
                    _Runs.Clear();
                }
                if (_Revoked.Task.IsCompleted)
                {
                    lock (_Lock)
                    {
                        _LinkState = RunnerLinkStateEnum.Refused;
                        _LinkCode = RunnerErrorCodes.CredentialRevoked;
                        _LinkReason = "The server revoked the credential of this runner. Enroll again to use it.";
                    }
                    SaveStatus();
                    // Without the file, a service does not start the runner again until it is enrolled.
                    new RunnerCredentialStore(_Options.Folder).Remove(_Credential);
                    throw new RunnerProtocolException(RunnerErrorCodes.CredentialRevoked, "The server revoked the credential of this runner. Enroll again to use it.");
                }
            }
        }

        /// <summary>
        /// The current status.
        /// </summary>
        /// <returns>Status.</returns>
        public RunnerStatus GetStatus()
        {
            List<RunnerActiveRun> runs = Snapshot().Select(r => r.Describe()).ToList();
            lock (_Lock)
            {
                return new RunnerStatus
                {
                    ProcessId = Environment.ProcessId,
                    WaffleVersion = RunnerPlatform.WaffleVersion,
                    Server = _Credential.Server,
                    RunnerId = _Credential.RunnerId,
                    Link = _LinkState,
                    Code = _LinkCode,
                    Reason = _LinkReason,
                    UpdatedUtc = DateTime.UtcNow,
                    ConnectedUtc = _ConnectedUtc,
                    Reconnects = _Link == null ? 0 : _Link.Reconnects,
                    RoundTripMs = _Link == null ? null : _Link.RoundTripMs,
                    ClockDifferenceSeconds = _ClockDifference,
                    SpoolBytes = _Budget.Bytes,
                    Runs = runs
                };
            }
        }

        /// <inheritdoc />
        public RunnerHandshake BuildHandshake()
        {
            RunnerPolicy policy = new RunnerPolicy { Endpoints = new List<string>() };
            try
            {
                policy = ReadPolicy();
            }
            catch (WaffleConfigurationException ex)
            {
                _Log.Write(RunnerLogLevelEnum.Error, ex.Message + " Nothing is allowed until it is repaired.");
            }
            lock (_Lock) _AdvertisedPolicy = Text(policy);
            return new RunnerHandshake
            {
                RunnerId = _Credential.RunnerId,
                Name = _Credential.Name,
                ProtocolVersion = RunnerProtocol.Version,
                WaffleVersion = RunnerPlatform.WaffleVersion,
                Platform = RunnerPlatform.OperatingSystem,
                Architecture = RunnerPlatform.Architecture,
                SentUtc = DateTime.UtcNow,
                MaxRuns = policy.MaxRuns,
                MaxConcurrency = policy.MaxConcurrency,
                MaxTelemetryLevel = policy.MaxTelemetryLevel,
                Capabilities = new RunnerPolicyChecker(policy, _Environment).Capabilities(_Executor.Capabilities),
                Labels = policy.Labels,
                Harnesses = policy.Harnesses.Select(h => h.Name).ToList(),
                Commands = policy.Commands.Select(c => c.Name).ToList(),
                Packs = policy.Packs.Select(p => new RunnerPackRef { Name = p.Name, Sha256 = p.Sha256 }).ToList(),
                ActiveRuns = Snapshot().Select(r => r.Describe()).Take(1000).ToList(),
                KeptRuns = KeptRuns(),
                HeartbeatIntervalMs = (int)Math.Clamp(_Timings.HeartbeatInterval.TotalMilliseconds, 1, 3600000)
            };
        }

        /// <inheritdoc />
        public async Task OnConnectedAsync(RunnerHandshakeAck ack, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(ack);
            _SuiteParts.Clear();
            TimeSpan difference = ack.ServerTimeUtc - DateTime.UtcNow;
            lock (_Lock)
            {
                _ClockDifference = Math.Round(difference.TotalSeconds, 1);
                _ConnectedUtc = DateTime.UtcNow;
            }
            _Log.Write(RunnerLogLevelEnum.Info, "Connected to " + _Credential.Server + " as " + _Credential.Name + ".");
            if (difference.Duration() > _ClockTolerance)
                _Log.Write(RunnerLogLevelEnum.Warning, "The clocks of this computer and the server differ by " + ((long)difference.Duration().TotalSeconds).ToString(CultureInfo.InvariantCulture) + " seconds. Times in reports will not line up; nothing else is affected.");

            foreach (RunnerRunInstruction instruction in ack.Runs)
            {
                RunnerRun? run = Find(instruction.RunId, instruction.LeaseEpoch);
                if (run == null)
                {
                    // It is complete, deleted or went to another runner, so nobody will ask for it again.
                    if (instruction.Action == RunnerInstructionEnum.Discard && Find(instruction.RunId) == null) _Kept!.Forget(instruction.RunId);
                    continue;
                }
                if (instruction.Action == RunnerInstructionEnum.Discard)
                {
                    await DiscardAsync(run).ConfigureAwait(false);
                    continue;
                }
                run.Spool.Synchronize(instruction.LastSequence);
                if (instruction.Action == RunnerInstructionEnum.Cancel) Cancel(run, RunnerStopReasonEnum.Cancelled);
                else run.Pause(instruction.Action == RunnerInstructionEnum.Pause);
                RemoveIfDelivered(run);
            }
            foreach (RunnerRun run in Snapshot()) run.ResetSent();
        }

        /// <inheritdoc />
        public async Task OnMessageAsync(RunnerMessage message, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(message);
            switch (message)
            {
                case RunnerRunOffer offer:
                    await OfferAsync(offer).ConfigureAwait(false);
                    break;
                case RunnerSuitePart part:
                    SuitePart(part);
                    break;
                case RunnerTelemetryAck ack:
                    await AcknowledgedAsync(ack).ConfigureAwait(false);
                    break;
                case RunnerRunPause pause:
                    WithRun(pause.RunId, pause.LeaseEpoch, pause, r => r.Pause(true));
                    break;
                case RunnerRunResume resume:
                    WithRun(resume.RunId, resume.LeaseEpoch, resume, r => r.Pause(false));
                    break;
                case RunnerRunCancel cancel:
                    _SuiteParts.Take(cancel.RunId, cancel.LeaseEpoch);
                    WithRun(cancel.RunId, cancel.LeaseEpoch, cancel, r => Cancel(r, RunnerStopReasonEnum.Cancelled));
                    break;
                case RunnerSubjectTestRequest test:
                    StartTest(test, token, _Tests, _Timings.TestTimeout, TestSubjectAsync, (d) => new RunnerSubjectTestResult { Code = d.Code, Reason = d.Reason, Remedy = d.Remedy });
                    break;
                case RunnerModelListRequest list:
                    StartTest(list, token, _Tests, _Timings.TestTimeout, ListModelsAsync, (d) => new RunnerModelListResult { Code = d.Code, Reason = d.Reason, Remedy = d.Remedy });
                    break;
                case RunnerPackValidateRequest pack:
                    StartTest(pack, token, _Validations, _Timings.PackValidateTimeout, ValidatePackAsync, (d) => new RunnerPackValidateResult { Code = d.Code, Reason = d.Reason, Remedy = d.Remedy });
                    break;
                case RunnerCredentialRevoked revoked:
                    _Log.Write(RunnerLogLevelEnum.Error, "The server revoked the credential of this runner. Its runs are cancelled, and it stops.");
                    Revoke(revoked.Reason);
                    break;
                case RunnerHeartbeatAck:
                    break;
                default:
                    _Link?.Post(new RunnerErrorMessage { CorrelationId = message.CorrelationId, Code = RunnerErrorCodes.InvalidMessage, Message = "A " + message.Type + " message is not expected here." });
                    break;
            }
        }

        /// <inheritdoc />
        public RunnerHeartbeat BuildHeartbeat()
        {
            List<RunnerRun> runs = Snapshot();
            int max = 0;
            try
            {
                max = ReadPolicy().MaxRuns;
            }
            catch (WaffleConfigurationException)
            {
                // No work is accepted until the file is repaired; the handshake reported it.
            }
            return new RunnerHeartbeat
            {
                SentUtc = DateTime.UtcNow,
                ActiveRuns = runs.Select(r => r.Describe()).Take(1000).ToList(),
                KeptRuns = KeptRuns(),
                FreeRuns = _Stopping ? 0 : Math.Clamp(max - runs.Count(r => !r.Finished), 0, 64),
                SpoolBytes = _Budget.Bytes
            };
        }

        /// <inheritdoc />
        public string? NextSequenced()
        {
            List<RunnerRun> runs = Snapshot();
            for (int i = 0; i < runs.Count; i++)
            {
                // Take turns, so one large run does not hold up the others.
                int index = (int)((uint)Interlocked.Increment(ref _NextRun) % (uint)runs.Count);
                string? text = runs[index].NextToSend();
                if (text != null) return text;
            }
            return null;
        }

        /// <inheritdoc />
        public void OnStateChanged(RunnerLinkStateEnum state, string? code, string? reason)
        {
            RunnerGuard.Defined(state, nameof(state));
            lock (_Lock)
            {
                _LinkState = state;
                if (state == RunnerLinkStateEnum.Connected || code != null || reason != null)
                {
                    _LinkCode = code;
                    _LinkReason = reason == null ? null : _Secrets.Scrub(reason);
                }
                if (state != RunnerLinkStateEnum.Connected) _ConnectedUtc = null;
            }
            if (state != RunnerLinkStateEnum.Connected) _SuiteParts.Clear();
            // The server can also say it when it refuses or closes the link, for example after the runner was away.
            if (code == RunnerErrorCodes.CredentialRevoked) Revoke(null);
            SaveStatus();
        }

        /// <summary>
        /// Free resources. Call after RunAsync ended.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Free resources.
        /// </summary>
        /// <param name="disposing">Whether called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            _Disposed = true;
            if (disposing && _Options.Executor == null) (_Executor as IDisposable)?.Dispose();
        }

        #endregion

        #region Private-Methods

        // The server knows this credential and will never take it again, so trying on would last for ever.
        private void Revoke(string? reason)
        {
            foreach (RunnerRun run in Snapshot()) Cancel(run, RunnerStopReasonEnum.CredentialRevoked);
            _Revoked.TrySetResult(reason);
        }

        private static string Text(RunnerPolicy policy)
        {
            return JsonSerializer.Serialize(policy, RunnerStorageJsonContext.Default.RunnerPolicy);
        }

        private static async Task<bool> WaitAsync(Task task, TimeSpan limit)
        {
            return await Task.WhenAny(task, Task.Delay(limit)).ConfigureAwait(false) == task;
        }

        private static RunnerRunOffer Comparable(RunnerRunOffer offer)
        {
            RunnerRunOffer copy = RunnerRunFile.WithoutKeys(offer);
            copy.CorrelationId = null;
            copy.TraceParent = null;
            return copy;
        }

        private string RunsFolder()
        {
            return Path.Combine(_Options.Folder, "runs");
        }

        private string ValidateFolder()
        {
            return Path.Combine(_Options.Folder, "validate");
        }

        private RunnerPolicy ReadPolicy()
        {
            RunnerPolicy policy = _PolicyStore.Load();
            if (_Options.MaxRuns != null) policy.MaxRuns = _Options.MaxRuns.Value;
            if (_Options.Labels != null) policy.Labels = new List<string>(_Options.Labels);
            if (_Budget.MaxBytes != policy.MaxSpoolBytes) _Budget.MaxBytes = policy.MaxSpoolBytes;
            if (_Limiter.MaxOverall != policy.MaxRequests)
            {
                _Limiter.MaxOverall = policy.MaxRequests;
                _Limiter.MaxPerHost = policy.MaxRequests;
            }
            return policy;
        }

        private List<RunnerRun> Snapshot()
        {
            lock (_Lock) return _Runs.Values.ToList();
        }

        private RunnerRun? Find(string runId)
        {
            lock (_Lock) return _Runs.GetValueOrDefault(runId);
        }

        // One whose end was not delivered yet continues in the same way.
        private List<RunnerKeptRun> KeptRuns()
        {
            if (!_Executor.Capabilities.Contains(RunnerCapabilities.Resume)) return new List<RunnerKeptRun>();
            List<RunnerKeptRun> ret = Snapshot().Where(r => r.Finished && CanContinue(r)).Select(r => new RunnerKeptRun { RunId = r.RunId, LeaseEpoch = r.LeaseEpoch }).ToList();
            ret.AddRange(_Kept!.List().Where(k => !ret.Exists(r => r.RunId == k.RunId)));
            return ret.Take(1000).ToList();
        }

        private bool CanContinue(RunnerRun run)
        {
            return !run.File.Completed && run.StopReason != RunnerStopReasonEnum.CredentialRevoked && _Executor.Capabilities.Contains(RunnerCapabilities.Resume) && RunnerJournalFiles.Exist(WorkOf(run.Folder));
        }

        private static string WorkOf(string folder)
        {
            return Path.Combine(folder, "work");
        }

        private RunnerRun? Find(string runId, long leaseEpoch)
        {
            lock (_Lock)
            {
                RunnerRun? run;
                return _Runs.TryGetValue(runId, out run) && run.LeaseEpoch == leaseEpoch ? run : null;
            }
        }

        private void WithRun(string runId, long leaseEpoch, RunnerMessage message, Action<RunnerRun> action)
        {
            RunnerRun? run = Find(runId, leaseEpoch);
            if (run != null)
            {
                action(run);
                _Link?.Wake();
                return;
            }
            _Link?.Post(new RunnerErrorMessage { CorrelationId = message.CorrelationId, Code = RunnerErrorCodes.UnknownRun, RunId = runId, Message = "This runner does not hold the run and lease." });
        }

        private void SuitePart(RunnerSuitePart part)
        {
            string? code = null;
            if (!_Executor.Capabilities.Contains(RunnerCapabilities.SuiteChanges)) code = RunnerErrorCodes.Unsupported;
            // An offer that is repeated for a run which the runner holds needs no files.
            else if (Find(part.RunId, part.LeaseEpoch) == null) code = _SuiteParts.Add(part);
            if (code == null) return;
            _Log.Write(RunnerLogLevelEnum.Warning, "A part of a suite file for run " + part.RunId + " was not kept (" + code + ").");
            _Link?.Post(new RunnerErrorMessage { CorrelationId = part.CorrelationId, Code = code, RunId = part.RunId, Message = "The part of the suite file was not kept." });
        }

        private void Tick()
        {
            foreach (string id in _SuiteParts.Expire(_Timings.SuitePartsTimeout)) _Log.Write(RunnerLogLevelEnum.Warning, "The suite files of run " + id + " were dropped, because no offer came for them.");
            foreach (RunnerRun run in Snapshot())
            {
                if (run.ResendIfStuck(_Timings.AcknowledgementTimeout)) _Log.Write(RunnerLogLevelEnum.Warning, "The server did not acknowledge messages of run " + run.RunId + ". They are sent again.");
            }
            _Link?.Wake();
            try
            {
                string policy = Text(ReadPolicy());
                bool changed;
                lock (_Lock) changed = _LinkState == RunnerLinkStateEnum.Connected && !String.Equals(policy, _AdvertisedPolicy, StringComparison.Ordinal);
                if (changed) _Link?.Restart("The local policy changed, so the runner connects again to tell the server.");
            }
            catch (WaffleConfigurationException ex)
            {
                _Log.Write(RunnerLogLevelEnum.Error, ex.Message + " Nothing new is allowed until it is repaired.");
            }
            SaveStatus();
        }

        private void SaveStatus()
        {
            try
            {
                _StatusStore.Save(GetStatus());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Log.Write(RunnerLogLevelEnum.Debug, "The status was not written: " + ex.Message);
            }
        }

        private void LoadRuns()
        {
            RunnerFiles.EnsureFolder(RunsFolder());
            foreach (string folder in Directory.EnumerateDirectories(RunsFolder()).OrderBy(f => f, StringComparer.Ordinal).ToList())
            {
                try
                {
                    LoadRun(folder);
                }
                catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException || ex is RunnerProtocolException)
                {
                    _Log.Write(RunnerLogLevelEnum.Error, "The run in " + folder + " cannot be read and is left alone: " + ex.Message);
                }
            }
        }

        private void LoadRun(string folder)
        {
            string path = RunnerRun.FilePath(folder);
            if (!File.Exists(path))
            {
                // The process stopped before it accepted the run, so the server was never told.
                Directory.Delete(folder, true);
                return;
            }
            RunnerRunFile file = JsonSerializer.Deserialize(File.ReadAllText(path), RunnerStorageJsonContext.Default.RunnerRunFile) ?? throw new JsonException("The file is empty.");
            file.Offer.Validate();
            if (!String.Equals(file.RunnerId, _Credential.RunnerId, StringComparison.Ordinal))
            {
                _Log.Write(RunnerLogLevelEnum.Warning, "Run " + file.Offer.RunId + " belongs to another enrollment and is left alone in " + folder + ".");
                return;
            }
            if (_Finished!.HighestEpoch(file.Offer.RunId) >= file.Offer.LeaseEpoch)
            {
                Clean(folder);
                return;
            }
            // What an earlier process left behind when it was stopped.
            Clean(Path.Combine(folder, "work", "sandboxes"));
            Clean(Path.Combine(folder, "work", "workspaces"));

            RunnerRun run = new RunnerRun(folder, file, new RunnerSpool(Path.Combine(folder, "spool"), file.Offer.RunId, file.Offer.LeaseEpoch, _Budget, _Secrets));
            lock (_Lock) _Runs[run.RunId] = run;
            if (run.Spool.DamagedMessages > 0) _Log.Write(RunnerLogLevelEnum.Error, run.Spool.DamagedMessages.ToString(CultureInfo.InvariantCulture) + " message(s) of run " + run.RunId + " were damaged on disk.");
            if (run.Finished)
            {
                RemoveIfDelivered(run);
                return;
            }
            if (file.NeedsSecret) run.SetState(RunnerRunStateEnum.WaitingForSecret, false, "The runner restarted and needs the offer again for its key.");
            else Start(run, file.Offer);
        }

        private bool Clean(string folder)
        {
            string? problem = RunnerFolders.TryDelete(folder);
            if (problem != null) _Log.Write(RunnerLogLevelEnum.Warning, "The folder " + folder + " was not deleted: " + problem);
            return problem == null;
        }

        private void Start(RunnerRun run, RunnerRunOffer offer)
        {
            run.Work = Task.Run(() => ExecuteAsync(run, offer));
        }

        private void Reply(RunnerRunOffer offer, RunnerDecision refusal)
        {
            _Log.Write(RunnerLogLevelEnum.Warning, "Refused run " + offer.RunId + ": " + refusal.Reason + (refusal.Remedy == null ? "" : " To allow it: " + refusal.Remedy));
            _Link?.Post(new RunnerRunRefused { CorrelationId = offer.CorrelationId, RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Code = refusal.Code!, Reason = refusal.Reason, Remedy = refusal.Remedy, Retryable = refusal.Retryable });
        }

        private void Accepted(RunnerRunOffer offer, RunnerRun run)
        {
            _Link?.Post(new RunnerRunAccepted { CorrelationId = offer.CorrelationId, RunId = run.RunId, LeaseEpoch = run.LeaseEpoch, Limits = run.File.Limits, Seed = run.File.Seed });
        }

        // The content of the packs is checked separately, because reading it takes time.
        private RunnerDecision Check(RunnerRunOffer offer, out RunnerPolicy policy)
        {
            policy = new RunnerPolicy();
            try
            {
                policy = ReadPolicy();
            }
            catch (WaffleConfigurationException ex)
            {
                _Log.Write(RunnerLogLevelEnum.Error, ex.Message);
                return RunnerDecision.Refuse(RunnerErrorCodes.PolicyUnreadable, "The policy file of this runner cannot be read, so nothing is allowed.");
            }
            return new RunnerPolicyChecker(policy, _Environment).CheckOffer(offer, _Executor.Capabilities);
        }

        private async Task OfferAsync(RunnerRunOffer offer)
        {
            // Taken first, so that every refusal below drops them.
            RunnerSuiteUpload? upload = _SuiteParts.Take(offer.RunId, offer.LeaseEpoch);
            if (_Stopping)
            {
                Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.Stopping, "This runner is shutting down.", null, true));
                return;
            }
            RunnerRun? held;
            lock (_Lock) _Runs.TryGetValue(offer.RunId, out held);
            if (held != null && held.LeaseEpoch == offer.LeaseEpoch)
            {
                Repeated(offer, held);
                return;
            }
            long finished = _Finished!.HighestEpoch(offer.RunId);
            if (held != null && held.LeaseEpoch > offer.LeaseEpoch || finished > offer.LeaseEpoch)
            {
                Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.StaleLease, "This runner has seen a newer lease of the run."));
                return;
            }
            if (finished == offer.LeaseEpoch)
            {
                Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.AlreadyFinished, "This runner finished the run under the same lease."));
                return;
            }
            if (held != null && !await DiscardAsync(held).ConfigureAwait(false))
            {
                Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.Busy, "The older lease of the run has not stopped yet.", null, true));
                return;
            }

            RunnerPolicy policy;
            RunnerDecision decision = Check(offer, out policy);
            if (decision.Allowed) decision = Room(policy);
            if (decision.Allowed) decision = await new RunnerPolicyChecker(policy, _Environment).CheckOfferAsync(offer, _Executor.Capabilities, CancellationToken.None).ConfigureAwait(false);
            List<byte[]> suiteFiles = new List<byte[]>();
            if (decision.Allowed && offer.Settings.SuiteRefs != null) decision = RunnerSuiteParts.Join(offer.Settings.SuiteRefs, upload, out suiteFiles);
            if (!decision.Allowed)
            {
                Reply(offer, decision);
                return;
            }
            RegisterKeys(offer);

            RunnerRun run;
            string folder = Path.Combine(RunsFolder(), Fnv1a.Hex64(offer.RunId) + "-" + offer.LeaseEpoch.ToString(CultureInfo.InvariantCulture));
            try
            {
                if (!Clean(folder)) throw new IOException("Its folder is in use.");
                RunnerRunFile file = new RunnerRunFile
                {
                    RunnerId = _Credential.RunnerId,
                    Offer = RunnerRunFile.WithoutKeys(offer),
                    NeedsSecret = RunnerRunFile.HasLiteralKey(offer),
                    Limits = new RunnerPolicyChecker(policy, _Environment).Limits(offer),
                    Seed = offer.Settings.Seed ?? RunnerProfileReader.Seed(RunnerProfileReader.Read(offer)) ?? RandomNumberGenerator.GetInt32(1, Int32.MaxValue)
                };
                RunnerKeptFile? kept = _Executor.Capabilities.Contains(RunnerCapabilities.Resume) ? _Kept!.CopyTo(offer.RunId, offer.LeaseEpoch, WorkOf(folder)) : null;
                if (kept != null)
                {
                    file.Attempt = kept.Attempt;
                    file.EarlierAttempts = kept.Attempt;
                    file.Seed = kept.Seed;
                    _Log.Write(RunnerLogLevelEnum.Info, "Run " + offer.RunId + " continues after the trials that finished under an older lease.");
                }
                run = new RunnerRun(folder, file, new RunnerSpool(Path.Combine(folder, "spool"), offer.RunId, offer.LeaseEpoch, _Budget, _Secrets));
                RunnerSuiteFolder.Save(folder, suiteFiles);
                run.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Log.Write(RunnerLogLevelEnum.Error, "Run " + offer.RunId + " cannot be stored: " + ex.Message);
                Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.InternalError, "The runner could not store the run.", null, true));
                return;
            }
            lock (_Lock) _Runs[run.RunId] = run;
            Accepted(offer, run);
            _Log.Write(RunnerLogLevelEnum.Info, "Accepted run " + run.RunId + ".");
            Start(run, offer);
        }

        private void RegisterKeys(RunnerRunOffer offer)
        {
            RegisterKeys(offer.Subject);
            if (offer.Judge != null) RegisterKeys(offer.Judge.Subject);
        }

        private RunnerDecision Room(RunnerPolicy policy)
        {
            List<RunnerRun> runs = Snapshot();
            if (runs.Count(r => !r.Finished) >= policy.MaxRuns)
                return RunnerDecision.Refuse(RunnerErrorCodes.AtCapacity, "This runner is busy with " + policy.MaxRuns.ToString(CultureInfo.InvariantCulture) + " run(s), its limit.", null, true);
            // Each one holds files until the server acknowledged it, however little it did.
            if (runs.Count >= _MaxHeldRuns)
                return RunnerDecision.Refuse(RunnerErrorCodes.AtCapacity, "This runner holds the results of " + runs.Count.ToString(CultureInfo.InvariantCulture) + " run(s) that the server has not acknowledged.", null, true);
            return RunnerDecision.Allow;
        }

        private void RegisterKeys(RunnerSubject subject)
        {
            _Secrets.Add(subject.ApiKey);
            foreach (RunnerHeader h in subject.Headers) _Secrets.Add(h.Value);
        }

        private void Repeated(RunnerRunOffer offer, RunnerRun held)
        {
            if (!held.Finished && held.State == RunnerRunStateEnum.WaitingForSecret)
            {
                if (!RunnerRunFile.HasLiteralKey(offer) || !String.Equals(RunnerProtocol.Serialize(Comparable(offer)), RunnerProtocol.Serialize(Comparable(held.File.Offer)), StringComparison.Ordinal))
                {
                    Reply(offer, RunnerDecision.Refuse(RunnerErrorCodes.InvalidConfiguration, "The repeated offer has no key or differs from the first one."));
                    return;
                }
                RegisterKeys(offer);
                if (held.Work.IsCompleted) Start(held, offer);
            }
            Accepted(offer, held);
        }

        private async Task AcknowledgedAsync(RunnerTelemetryAck ack)
        {
            RunnerRun? run = Find(ack.RunId, ack.LeaseEpoch);
            // An acknowledgement can arrive again after the run was delivered and forgotten.
            if (run == null) return;
            if (!ack.Accepted)
            {
                _Log.Write(RunnerLogLevelEnum.Warning, "The server rejected the lease of run " + run.RunId + " (" + (ack.Code ?? RunnerErrorCodes.StaleLease) + "). The run is dropped.");
                await DiscardAsync(run).ConfigureAwait(false);
                return;
            }
            run.Acknowledge(ack.Sequence);
            RemoveIfDelivered(run);
            _Link?.Wake();
        }

        private void RemoveIfDelivered(RunnerRun run)
        {
            if (!run.Finished || run.Spool.AcknowledgedSequence < run.Spool.LastSequence) return;
            _Log.Write(RunnerLogLevelEnum.Info, "Run " + run.RunId + " was delivered.");
            Remove(run);
        }

        private void Remove(RunnerRun run)
        {
            // First, because the folder is deleted once the lease is on the list.
            Keep(run);
            _Finished!.Add(run.RunId, run.LeaseEpoch);
            lock (_Lock)
            {
                RunnerRun? held;
                if (_Runs.TryGetValue(run.RunId, out held) && ReferenceEquals(held, run)) _Runs.Remove(run.RunId);
            }
            run.Dispose();
            // When that fails the next start tries again, because the lease is on the list of finished ones.
            Clean(run.Folder);
        }

        private void Keep(RunnerRun run)
        {
            if (run.File.Completed) _Kept!.Forget(run.RunId);
            if (!CanContinue(run)) return;
            try
            {
                RunnerKeptFile file = new RunnerKeptFile { RunnerId = run.File.RunnerId, RunId = run.RunId, LeaseEpoch = run.LeaseEpoch, Attempt = Math.Max(1, run.File.Attempt), Seed = run.File.Seed, KeptUtc = DateTime.UtcNow };
                _Kept!.Keep(file, WorkOf(run.Folder), _Budget.MaxBytes);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Log.Write(RunnerLogLevelEnum.Error, "The finished trials of run " + run.RunId + " could not be kept, so it would start over: " + ex.Message);
            }
        }

        private async Task<bool> DiscardAsync(RunnerRun run)
        {
            run.TryStop(RunnerStopReasonEnum.LeaseLost);
            if (!await WaitAsync(run.Work, _Timings.StopTimeout).ConfigureAwait(false))
            {
                _Log.Write(RunnerLogLevelEnum.Error, "Run " + run.RunId + " did not stop in time.");
                return false;
            }
            Remove(run);
            return true;
        }

        private void Cancel(RunnerRun run, RunnerStopReasonEnum reason)
        {
            if (!run.TryStop(reason)) return;
            _Log.Write(RunnerLogLevelEnum.Info, "Cancelling run " + run.RunId + ".");
            // A run that waits for a key has no work that would notice.
            if (run.Work.IsCompleted) run.Work = Task.Run(() => EndAsync(run, null, null, DateTime.UtcNow));
        }

        private async Task StopRunsAsync()
        {
            _Stopping = true;
            List<RunnerRun> runs = Snapshot();
            foreach (RunnerRun run in runs) if (!run.Finished) run.TryStop(RunnerStopReasonEnum.Shutdown);
            if (!await WaitAsync(Task.WhenAll(runs.Select(r => r.Work)), _Timings.StopTimeout).ConfigureAwait(false)) _Log.Write(RunnerLogLevelEnum.Error, "Some work did not stop in time.");
            int open = runs.Count(r => !r.Finished);
            if (open > 0) _Log.Write(RunnerLogLevelEnum.Info, open.ToString(CultureInfo.InvariantCulture) + " unfinished run(s) will continue at the next start.");
        }

        private async Task ExecuteAsync(RunnerRun run, RunnerRunOffer offer)
        {
            DateTime started = DateTime.UtcNow;
            RunnerRunResult? result = null;
            RunnerRecordWriter? writer = null;
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            using (CancellationTokenSource limit = new CancellationTokenSource())
            {
                if (run.Start(cancel))
                {
                    try
                    {
                        RunnerPolicy policy;
                        // The policy can have changed since the run was accepted.
                        RunnerDecision decision = Check(offer, out policy);
                        if (decision.Allowed && run.File.Attempt - run.File.EarlierAttempts >= policy.MaxAttempts)
                            decision = RunnerDecision.Refuse(RunnerErrorCodes.TooManyRestarts, "The runner stopped " + (run.File.Attempt - run.File.EarlierAttempts).ToString(CultureInfo.InvariantCulture) + " times during this run, which is its limit.");
                        if (decision.Allowed) decision = await new RunnerPolicyChecker(policy, _Environment).CheckOfferAsync(offer, _Executor.Capabilities, cancel.Token).ConfigureAwait(false);
                        if (!decision.Allowed)
                        {
                            result = new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = decision.Code, Reason = decision.Reason };
                        }
                        else
                        {
                            run.File.Attempt++;
                            run.Save();
                            run.SetState(RunnerRunStateEnum.Running, run.File.Attempt > 1 && _Executor.Capabilities.Contains(RunnerCapabilities.Resume), null);
                            run.ApplyPause();
                            _Link?.Wake();
                            writer = new RunnerRecordWriter(run.Spool, _Budget, _Secrets, _Log, run.File.Attempt, offer.CaptureContent, _Timings.BatchInterval, () => _Link?.Wake());
                            ProcessRunner.Observer = _Ledger;
                            RunnerRunContext context = Context(run, offer, policy, writer);
                            using (limit.Token.Register(() => run.TryStop(RunnerStopReasonEnum.TimeLimit)))
                            {
                                limit.CancelAfter(_Timings.MinuteLength * run.File.Limits.MaxRunMinutes);
                                result = await _Executor.RunAsync(context, cancel.Token).ConfigureAwait(false);
                            }
                        }
                    }
                    catch (OperationCanceledException) when (cancel.IsCancellationRequested)
                    {
                        // The reason is known to the run.
                    }
                    catch (RunnerProtocolException ex) when (ex.Code == RunnerErrorCodes.SuiteFilesIncomplete)
                    {
                        result = new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = ex.Code, Reason = ex.Message };
                    }
                    catch (Exception ex)
                    {
                        // Whatever happens to one run, the runner and its other runs go on, and the server gets an answer.
                        _Log.Write(RunnerLogLevelEnum.Error, "Run " + run.RunId + " failed: " + ex);
                        result = new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = RunnerErrorCodes.InternalError, Reason = ex.Message };
                    }
                }
                await EndAsync(run, result, writer, started).ConfigureAwait(false);
            }
        }

        private RunnerRunContext Context(RunnerRun run, RunnerRunOffer offer, RunnerPolicy policy, RunnerRecordWriter writer)
        {
            RunnerPolicyChecker checker = new RunnerPolicyChecker(policy, _Environment);
            string work = WorkOf(run.Folder);
            RunnerFiles.EnsureFolder(work);
            return new RunnerRunContext
            {
                Offer = offer,
                Subject = Allowed(checker.Resolve(offer.Subject)),
                Judge = offer.Judge == null ? null : Allowed(checker.Resolve(offer.Judge.Subject)),
                Limits = run.File.Limits,
                Seed = run.File.Seed,
                Attempt = run.File.Attempt,
                WorkFolder = work,
                SuiteFiles = offer.Settings.SuiteRefs == null ? new List<SuiteDocument>() : RunnerSuiteFolder.Load(run.Folder, offer.Settings.SuiteRefs),
                Gate = run.Gate,
                Limiter = _Limiter,
                Records = writer,
                Environment = _Environment.Get,
                Secrets = _Secrets,
                Packs = offer.Packs.Select(p => policy.FindPack(p.Sha256) ?? throw new WaffleConfigurationException("Pack '" + p.Name + "' is not approved on this runner.")).ToList(),
                StartedOver = (everything, reason) =>
                {
                    _Log.Write(RunnerLogLevelEnum.Warning, "Run " + run.RunId + ": " + reason);
                    run.StartOver(everything, reason);
                    _Link?.Wake();
                },
                Progress = run.SetProgress,
                Measured = run.SetMeasured,
                PackTrials = run.SetPacks
            };
        }

        private static SubjectSpec Allowed(RunnerResolvedSubject subject)
        {
            return subject.Spec ?? throw new WaffleConfigurationException(subject.Decision.Reason ?? "The subject is not allowed.");
        }

        private async Task EndAsync(RunnerRun run, RunnerRunResult? result, RunnerRecordWriter? writer, DateTime started)
        {
            RunnerStopReasonEnum stop = run.BeginEnd();
            using (writer)
            {
                writer?.Flush();
                if (stop == RunnerStopReasonEnum.Shutdown || stop == RunnerStopReasonEnum.LeaseLost) return;
                RunnerRunCompleted end = Summary(run, result, stop, started);
                if (writer != null)
                {
                    end.HasReport = result?.Report != null && Write(run, "report", () => writer.WriteReport(JsonReportWriter.Serialize(result.Report)));
                    end.HasPacks = result?.Packs != null && Write(run, "task pack result", () => writer.WritePacks(RunnerPackJournal.Text(result.Packs)));
                    end.Records = writer.Records;
                    end.DroppedRecords = writer.DroppedRecords;
                    end.DroppedContent = writer.DroppedContent;
                }
                run.File.Completed = end.Outcome == RunnerRunOutcomeEnum.Completed;
                end.CanContinue = CanContinue(run);
                Save(run);
                end.DamagedMessages = run.Spool.DamagedMessages;
                end.TelemetryComplete = end.DroppedRecords == 0 && end.DroppedContent == 0 && end.DamagedMessages == 0;
                writer?.Dispose();
                while (!TryEnd(run, end))
                {
                    if (_Stopping || run.StopReason == RunnerStopReasonEnum.LeaseLost) return;
                    await Task.Delay(_Timings.DropDelay).ConfigureAwait(false);
                }
                _Log.Write(RunnerLogLevelEnum.Info, "Run " + run.RunId + " ended: " + end.Outcome.ToString().ToLowerInvariant() + (end.Reason == null ? "." : ", " + end.Reason));
            }
            _Link?.Wake();
        }

        // Without it, a complete run is kept for a while and then offered to nobody.
        private void Save(RunnerRun run)
        {
            try
            {
                run.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Log.Write(RunnerLogLevelEnum.Warning, "The end of run " + run.RunId + " was not noted: " + ex.Message);
            }
        }

        private RunnerRunCompleted Summary(RunnerRun run, RunnerRunResult? result, RunnerStopReasonEnum stop, DateTime started)
        {
            RunnerRunCompleted end = new RunnerRunCompleted { Attempt = Math.Max(1, run.File.Attempt), StartedUtc = started, FinishedUtc = DateTime.UtcNow };
            switch (stop)
            {
                case RunnerStopReasonEnum.Cancelled:
                    end.Outcome = RunnerRunOutcomeEnum.Cancelled;
                    end.Reason = "The run was cancelled.";
                    break;
                case RunnerStopReasonEnum.CredentialRevoked:
                    end.Outcome = RunnerRunOutcomeEnum.Cancelled;
                    end.Code = RunnerErrorCodes.CredentialRevoked;
                    end.Reason = "The credential of the runner was revoked.";
                    break;
                case RunnerStopReasonEnum.TimeLimit:
                    end.Outcome = RunnerRunOutcomeEnum.Incomplete;
                    end.Code = RunnerErrorCodes.TimeLimit;
                    end.Reason = "The run reached the limit of " + run.File.Limits.MaxRunMinutes.ToString(CultureInfo.InvariantCulture) + " minute(s) on this runner.";
                    break;
                default:
                    end.Outcome = result == null ? RunnerRunOutcomeEnum.Failed : result.Outcome;
                    end.Code = result == null ? RunnerErrorCodes.InternalError : result.Code;
                    end.Reason = result == null ? "The run ended without a result." : result.Reason;
                    break;
            }
            return end;
        }

        private bool Write(RunnerRun run, string what, Func<bool> write)
        {
            try
            {
                return write();
            }
            catch (Exception ex) when (ex is IOException || ex is RunnerProtocolException)
            {
                _Log.Write(RunnerLogLevelEnum.Error, "The " + what + " of run " + run.RunId + " could not be stored: " + ex.Message);
                return false;
            }
        }

        private bool TryEnd(RunnerRun run, RunnerRunCompleted end)
        {
            try
            {
                run.Spool.Append(end);
                return true;
            }
            catch (IOException ex)
            {
                _Log.Write(RunnerLogLevelEnum.Error, "The end of run " + run.RunId + " could not be stored; trying again: " + ex.Message);
                return false;
            }
        }

        private void StartTest<TRequest>(TRequest request, CancellationToken token, SemaphoreSlim places, TimeSpan time, Func<TRequest, CancellationToken, Task<RunnerMessage>> work, Func<RunnerDecision, RunnerMessage> refuse) where TRequest : RunnerMessage
        {
            if (!places.Wait(0))
            {
                RunnerMessage busy = refuse(RunnerDecision.Refuse(RunnerErrorCodes.Busy, "Too many tests are running on this runner. Try again soon.", null, true));
                busy.CorrelationId = request.CorrelationId;
                _Link?.Post(busy);
                return;
            }
            _ = Task.Run(async () =>
            {
                RunnerMessage answer;
                try
                {
                    ProcessRunner.Observer = _Ledger;
                    using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        limit.CancelAfter(time);
                        answer = await work(request, limit.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    answer = refuse(RunnerDecision.Refuse(RunnerErrorCodes.Timeout, "There was no answer in time."));
                }
                catch (WaffleException ex)
                {
                    answer = refuse(RunnerDecision.Refuse(ex is WaffleConfigurationException ? RunnerErrorCodes.InvalidConfiguration : RunnerErrorCodes.SubjectFailed, ex.Message));
                }
                catch (Exception ex)
                {
                    _Log.Write(RunnerLogLevelEnum.Error, "A test failed: " + ex);
                    answer = refuse(RunnerDecision.Refuse(RunnerErrorCodes.InternalError, "The test failed on the runner. Its log has the details."));
                }
                finally
                {
                    places.Release();
                }
                answer.CorrelationId = request.CorrelationId;
                _Link?.Post(answer);
            }, CancellationToken.None);
        }

        private RunnerResolvedSubject Resolve(RunnerSubject subject)
        {
            RunnerPolicy policy;
            try
            {
                policy = ReadPolicy();
            }
            catch (WaffleConfigurationException)
            {
                return new RunnerResolvedSubject(RunnerDecision.Refuse(RunnerErrorCodes.PolicyUnreadable, "The policy file of this runner cannot be read, so nothing is allowed."), null);
            }
            RunnerResolvedSubject ret = new RunnerPolicyChecker(policy, _Environment).Resolve(subject);
            if (ret.Spec != null) RegisterKeys(subject);
            return ret;
        }

        private async Task<RunnerMessage> TestSubjectAsync(RunnerSubjectTestRequest request, CancellationToken token)
        {
            RunnerResolvedSubject subject = Resolve(request.Subject);
            if (subject.Spec == null) return new RunnerSubjectTestResult { Code = subject.Decision.Code, Reason = subject.Decision.Reason, Remedy = subject.Decision.Remedy };
            return await _Executor.TestSubjectAsync(subject.Spec, _Environment.Get, _Secrets, token).ConfigureAwait(false);
        }

        private async Task<RunnerMessage> ListModelsAsync(RunnerModelListRequest request, CancellationToken token)
        {
            RunnerResolvedSubject subject = Resolve(request.Subject);
            if (subject.Spec == null) return new RunnerModelListResult { Code = subject.Decision.Code, Reason = subject.Decision.Reason, Remedy = subject.Decision.Remedy };
            List<string> models = (await _Executor.ListModelsAsync(subject.Spec, _Environment.Get, _Secrets, token).ConfigureAwait(false))
                .Where(m => !String.IsNullOrWhiteSpace(m) && m.Length <= 256 && !m.Any(Char.IsControl)).ToList();
            return new RunnerModelListResult { Success = true, Models = models.Take(1000).ToList(), Truncated = models.Count > 1000 };
        }

        private async Task<RunnerMessage> ValidatePackAsync(RunnerPackValidateRequest request, CancellationToken token)
        {
            RunnerPolicy policy;
            try
            {
                policy = ReadPolicy();
            }
            catch (WaffleConfigurationException)
            {
                return new RunnerPackValidateResult { Code = RunnerErrorCodes.PolicyUnreadable, Reason = "The policy file of this runner cannot be read, so nothing is allowed." };
            }
            RunnerDecision decision = await new RunnerPolicyChecker(policy, _Environment).CheckPackAsync(request.Pack, token).ConfigureAwait(false);
            if (!decision.Allowed) return new RunnerPackValidateResult { Code = decision.Code, Reason = decision.Reason, Remedy = decision.Remedy };
            return await _Executor.ValidatePackAsync(policy.FindPack(request.Pack.Sha256)!, ValidateFolder(), token).ConfigureAwait(false);
        }

        #endregion
    }
}
