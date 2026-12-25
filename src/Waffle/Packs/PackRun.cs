namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// One run of packs against one subject. Used once.
    /// </summary>
    internal sealed class PackRun
    {
        private readonly TaskPackEvaluator _Evaluator;
        private readonly PackEvaluationRequest _Request;
        private readonly IEpisodeSubject _Subject;
        private readonly PackEvaluation _Result = new PackEvaluation();
        private readonly List<IDisposable> _Owned = new List<IDisposable>();
        private readonly object _Lock = new object();
        private RunBudget _Budget = new RunBudget(null, null, null);
        private long _MaxRequests = Int64.MaxValue;
        private long _Requests = 0;
        private string? _Stopped = null;
        private StepRun? _Run = null;

        internal PackRun(TaskPackEvaluator evaluator, PackEvaluationRequest request, IEpisodeSubject subject)
        {
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(subject);
            _Evaluator = evaluator;
            _Request = request;
            _Subject = subject;
        }

        internal async Task<PackEvaluation> RunAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                ResolvedSettings resolved = RunProfileResolver.Resolve(_Request.Profile, _Request.Settings, RunStepEnum.Packs, null);
                RunSettings step = resolved.Values;
                List<PackRunUnit> units = Plan(step);
                _Budget = new RunBudget(step.Limits?.MaxTokens, step.Limits?.MaxCostUsd, _Request.Pricing);
                if (step.Limits?.MaxCostUsd != null && _Request.Pricing == null) _Result.Warnings.Add("limits.maxCostUsd has no effect without prices");
                _MaxRequests = step.Limits?.MaxRequests ?? Int64.MaxValue;
                _Result.PlannedTrials = units.Sum(u => u.Results.Length);
                Restore(units);

                _Run = Begin(resolved, units);
                // Trials from before an interruption may have used it up.
                StopAtBudget();
                int seconds = Math.Min(step.StepTimeoutSeconds ?? Int32.MaxValue, step.RunTimeoutSeconds ?? Int32.MaxValue);
                using (CancellationTokenSource deadline = new CancellationTokenSource())
                using (CancellationTokenSource run = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token))
                {
                    if (seconds < Int32.MaxValue) deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
                    Dictionary<PackRunUnit, TelemetryScope<CaseTelemetry>> cases = units.ToDictionary(u => u, u => _Run.Case(PackRecorder.Case(u), u.Results.Count(r => r == null)));
                    List<Task> trials = new List<Task>();
                    int rounds = units.Count < 1 ? 0 : units.Max(u => u.Results.Length);
                    for (int trial = 0; trial < rounds; trial++)
                        foreach (PackRunUnit unit in units) if (trial < unit.Results.Length && unit.Results[trial] == null) trials.Add(TrialAsync(unit, cases[unit], trial, deadline.Token, run.Token, token));
                    try
                    {
                        await Task.WhenAll(trials).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        token.ThrowIfCancellationRequested();
                        throw;
                    }
                    if (deadline.IsCancellationRequested && units.Any(u => u.Results.Any(r => r == null)))
                        Stop("the time limit of " + seconds + " seconds was reached", step.StepTimeoutSeconds == seconds ? "stepTimeoutSeconds" : "runTimeoutSeconds");
                }
                Collect(units);
                await _Run.EndAsync(_Result.Complete ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Canceled, _Result.Complete ? null : _Stopped ?? "not every trial ran", _Result.Warnings).ConfigureAwait(false);
                return _Result;
            }
            catch (Exception ex)
            {
                if (_Run != null) await _Run.FailAsync(ex).ConfigureAwait(false);
                throw;
            }
            finally
            {
                foreach (IDisposable d in _Owned) d.Dispose();
            }
        }

        private StepRun Begin(ResolvedSettings step, List<PackRunUnit> units)
        {
            StepRun ret;
            if (_Request.Recorder != null) ret = StepRun.Inside(_Request.Recorder, TelemetryPhaseEnum.Packs, _Result.PlannedTrials, TelemetrySetup.Policy(step.Values, _Request.Recorder.RunPolicy.Transcripts));
            else
            {
                TelemetryOptions options = TelemetrySetup.Options(_Request.Telemetry, step.Values, TranscriptRetentionEnum.Failed, _Request.SecretValues, new object?[] { _Subject, _Evaluator.Judge }, _Request.Pricing, _Request.RedactEndpoint, _Request.Finished.Count > 0 ? 1 : 0);
                ret = StepRun.Alone(_Request.RunId ?? "wfk_none", options, _Request.TelemetrySink, _Subject.Info, _Evaluator.Judge?.Info, _Request.Labels, _Request.Profile?.Name, step, TelemetryPhaseEnum.Packs, _Result.PlannedTrials);
            }
            ret.Run(r =>
            {
                List<TaskPack> used = units.Select(u => u.Pack).Distinct().ToList();
                r.PackVersions = used.ToDictionary(p => p.Id, p => p.Manifest.Version.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
                r.PackHashes = used.ToDictionary(p => p.Id, p => p.ContentHash, StringComparer.Ordinal);
            });
            return ret;
        }

        private void Restore(List<PackRunUnit> units)
        {
            foreach (TaskResult done in _Request.Finished)
            {
                PackRunUnit? unit = units.Find(u => u.Pack.Id == done.Pack && u.Task.Id == done.Task);
                if (unit == null || done.Trial >= unit.Results.Length || unit.Results[done.Trial] != null) continue;
                unit.Results[done.Trial] = done;
                _Requests += done.Attempts;
                _Budget.Add(done.InputTokens, done.OutputTokens);
            }
        }

        private List<PackRunUnit> Plan(RunSettings step)
        {
            List<string> duplicates = _Request.Packs.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicates.Count > 0) throw new WaffleConfigurationException("Pack '" + duplicates[0] + "' is given more than once.");
            foreach (TaskPack pack in _Request.Packs) TaskPackEvaluator.CheckValid(pack);
            HashSet<string> known = new HashSet<string>(_Request.Packs.SelectMany(p => p.Manifest.Tasks.Select(t => p.Id + "/" + t.Id)), StringComparer.Ordinal);
            foreach (string name in _Request.Tasks) if (!known.Contains(name)) throw new WaffleConfigurationException("Unknown task '" + name + "'. Name a task as pack/task.");
            CheckScopes(known);

            List<PackRunUnit> units = new List<PackRunUnit>();
            SemaphoreSlim all = Slots(step.Concurrency ?? 4);
            RateLimiter rate = new RateLimiter(step.RequestsPerMinute);
            foreach (TaskPack pack in _Request.Packs)
            {
                ResolvedSettings packSettings = RunProfileResolver.Resolve(_Request.Profile, _Request.Settings, RunStepEnum.Packs, RunProfileResolver.TaskScopes(pack.Id, null));
                SemaphoreSlim? packSlots = From(packSettings, "concurrency", SettingScopeEnum.Pack) ? Slots(packSettings.Values.Concurrency ?? 1) : null;
                RateLimiter? packRate = From(packSettings, "requestsPerMinute", SettingScopeEnum.Pack) ? new RateLimiter(packSettings.Values.RequestsPerMinute) : null;
                foreach (PackTask task in pack.Manifest.Tasks)
                {
                    if (_Request.Tasks.Count > 0 && !_Request.Tasks.Contains(pack.Id + "/" + task.Id)) continue;
                    ResolvedSettings resolved = RunProfileResolver.Resolve(_Request.Profile, _Request.Settings, RunStepEnum.Packs, RunProfileResolver.TaskScopes(pack.Id, task.Id));
                    if (resolved.Values.Enabled == false) continue;
                    if (task.RunsCommands && !_Evaluator.AllowCommands) throw TaskPackEvaluator.NotAllowed(pack, task);
                    PackRunUnit unit = new PackRunUnit(pack, task, resolved, _Request.DefaultTimeoutSeconds);
                    if (From(resolved, "concurrency", SettingScopeEnum.Task)) unit.Slots.Add(Slots(resolved.Values.Concurrency ?? 1));
                    if (packSlots != null) unit.Slots.Add(packSlots);
                    unit.Slots.Add(all);
                    if (From(resolved, "requestsPerMinute", SettingScopeEnum.Task)) unit.Rates.Add(new RateLimiter(resolved.Values.RequestsPerMinute));
                    if (packRate != null) unit.Rates.Add(packRate);
                    unit.Rates.Add(rate);
                    units.Add(unit);
                }
            }
            if (units.Count < 1) _Result.Warnings.Add("no task is selected and enabled");
            return units;
        }

        private void CheckScopes(HashSet<string> known)
        {
            StepProfile? profile;
            if (_Request.Profile == null || !_Request.Profile.Steps.TryGetValue(RunStepEnum.Packs, out profile) || profile == null) return;
            HashSet<string> packs = new HashSet<string>(_Request.Packs.Select(p => p.Id), StringComparer.Ordinal);
            Dictionary<string, RunSettings>? named;
            if (profile.Scopes.TryGetValue(SettingScopeEnum.Task, out named) && named != null)
            {
                foreach (string name in named.Keys)
                {
                    if (known.Contains(name)) continue;
                    int slash = name.IndexOf('/', StringComparison.Ordinal);
                    // A profile may cover packs that this run leaves out, but a wrong name in a pack that runs is a mistake.
                    if (slash < 1 || packs.Contains(name.Substring(0, slash))) throw new WaffleConfigurationException("The run profile has settings for the unknown task '" + name + "' ($.steps.packs.tasks['" + name + "']).");
                    _Result.Warnings.Add("the run profile has settings for task '" + name + "', whose pack is not in this run");
                }
            }
            if (profile.Scopes.TryGetValue(SettingScopeEnum.Pack, out named) && named != null)
                foreach (string name in named.Keys) if (!packs.Contains(name)) _Result.Warnings.Add("the run profile has settings for pack '" + name + "', which is not in this run");
        }

        private static bool From(ResolvedSettings settings, string name, SettingScopeEnum scope)
        {
            SettingOrigin? origin;
            return settings.Origins.TryGetValue(name, out origin) && origin.Scope == scope;
        }

        private SemaphoreSlim Slots(int count)
        {
            SemaphoreSlim ret = new SemaphoreSlim(count, count);
            _Owned.Add(ret);
            return ret;
        }

        private void StopAtBudget()
        {
            foreach (string limit in _Budget.Reached().Keys) Stop("the token or cost limit was reached", limit);
        }

        private void Stop(string reason, string limit)
        {
            lock (_Lock) _Stopped ??= reason;
            _Run?.Limit(limit, reason);
        }

        private bool IsStopped()
        {
            lock (_Lock) return _Stopped != null;
        }

        private async Task TrialAsync(PackRunUnit unit, TelemetryScope<CaseTelemetry> caseScope, int trial, CancellationToken deadline, CancellationToken run, CancellationToken token)
        {
            List<SemaphoreSlim> held = new List<SemaphoreSlim>();
            PhaseMeter meter = _Run!.Meter;
            using TelemetryScope<TrialTelemetry> recorded = caseScope.Begin(new TrialTelemetry { Trial = trial + 1 });
            long queued = Stopwatch.GetTimestamp();
            bool entered = false;
            TaskResult? result = null;
            try
            {
                foreach (SemaphoreSlim slot in unit.Slots)
                {
                    await slot.WaitAsync(run).ConfigureAwait(false);
                    held.Add(slot);
                }
                double waited = Stopwatch.GetElapsedTime(queued).TotalMilliseconds;
                recorded.AddStage(TelemetryStageEnum.Queued, waited);
                meter.Waited(waited);
                meter.Enter();
                entered = true;
                if (IsStopped()) return;
                result = await AttemptsAsync(unit, run).ConfigureAwait(false);
                if (result == null) return;
                result.Pack = unit.Pack.Id;
                result.Task = unit.Task.Id;
                result.Trial = trial;
                result.Grader = unit.Task.Grader.Type;
                result.Labels = new Dictionary<string, string>(unit.Task.Labels, StringComparer.Ordinal);
                unit.Results[trial] = result;
                meter.Done(PackRecorder.End(recorded, result));
                _Request.Progress?.Report(result);
                int pause = unit.Settings.PauseBetweenTrialsMs ?? 0;
                if (pause > 0) _Run.Scope.Event(TelemetryEventEnum.Pause, "Paused between trials.", null, pause);
                if (pause > 0) await Task.Delay(pause, run).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
            {
                // The step's time is up. A trial without a result makes the evaluation incomplete.
            }
            finally
            {
                if (result == null) meter.Done(PackRecorder.End(recorded, null));
                if (entered) meter.Leave();
                foreach (SemaphoreSlim slot in held) slot.Release();
            }
        }

        private async Task<TaskResult?> AttemptsAsync(PackRunUnit unit, CancellationToken run)
        {
            TaskResult usage = new TaskResult();
            using (TrialClock clock = new TrialClock(unit.TimeoutSeconds))
            {
                int attempt = 0;
                while (true)
                {
                    // Waiting for a workspace, the rate limit or a place is not the subject's doing.
                    clock.Pause();
                    // A new workspace each time: a failed attempt may have left half of its work behind.
                    IWorkspace workspace;
                    try
                    {
                        using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup)) workspace = await _Request.Workspaces.CreateAsync(unit.Pack.Id + "/" + unit.Task.Id, run).ConfigureAwait(false);
                    }
                    catch (SandboxException ex)
                    {
                        return CouldNotRun(usage, ex.Message, false);
                    }
                    TimeSpan wait;
                    try
                    {
                        PreparedTask prepared;
                        WorkspaceSnapshot before;
                        try
                        {
                            using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup))
                            {
                                prepared = await _Evaluator.PrepareTaskAsync(unit.Pack, unit.Task.Id, workspace, run).ConfigureAwait(false);
                                before = await workspace.SnapshotAsync(run).ConfigureAwait(false);
                            }
                        }
                        catch (SandboxException ex)
                        {
                            return CouldNotRun(usage, "the task could not be prepared: " + ex.Message, false);
                        }
                        if (prepared.Problem != null) return CouldNotRun(usage, prepared.Problem, false);
                        long asked = Stopwatch.GetTimestamp();
                        if (!await StartAsync(unit, run).ConfigureAwait(false)) return null;
                        double rateWaitMs = Stopwatch.GetElapsedTime(asked).TotalMilliseconds;

                        asked = Stopwatch.GetTimestamp();
                        IDisposable? lease = await PlaceAsync(unit, run).ConfigureAwait(false);
                        double limiterWaitMs = Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                        usage.Attempts++;
                        clock.Resume();
                        Stopwatch watch = Stopwatch.StartNew();
                        try
                        {
                            EpisodeResult episode;
                            using (lease) episode = await SessionAsync(unit, prepared, workspace, attempt, rateWaitMs, limiterWaitMs, clock.Token, run).ConfigureAwait(false);
                            usage.SubjectMs += watch.ElapsedMilliseconds;
                            Count(usage, prepared, episode);
                            return await GradeAsync(unit, workspace, before, episode, usage, run).ConfigureAwait(false);
                        }
                        catch (TimeoutException ex)
                        {
                            usage.SubjectMs += watch.ElapsedMilliseconds;
                            return TimedOut(unit, usage, ex.Message);
                        }
                        catch (SubjectException ex) when (ex.Failure == SubjectFailureEnum.Timeout)
                        {
                            usage.SubjectMs += watch.ElapsedMilliseconds;
                            return TimedOut(unit, usage, ex.Message);
                        }
                        catch (SubjectException ex)
                        {
                            usage.SubjectMs += watch.ElapsedMilliseconds;
                            if (!ex.IsTransient || attempt >= (unit.Settings.MaxRetries ?? 0)) return CouldNotRun(usage, ex.Message, true);
                            wait = RetryWait(unit, ex, attempt);
                            attempt++;
                        }
                    }
                    finally
                    {
                        using (TelemetryScope.Current.Stage(TelemetryStageEnum.Cleanup)) await workspace.DisposeAsync().ConfigureAwait(false);
                    }
                    using (CancellationTokenSource both = CancellationTokenSource.CreateLinkedTokenSource(run, clock.Token))
                    {
                        try
                        {
                            if (wait > TimeSpan.Zero) await Task.Delay(wait < TimeSpan.FromMinutes(2) ? wait : TimeSpan.FromMinutes(2), both.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!run.IsCancellationRequested)
                        {
                            return TimedOut(unit, usage, "the subject did not finish within " + unit.TimeoutSeconds + " seconds, retries included");
                        }
                    }
                }
            }
        }

        private async Task<bool> StartAsync(PackRunUnit unit, CancellationToken run)
        {
            foreach (RateLimiter rate in unit.Rates) await rate.WaitAsync(run).ConfigureAwait(false);
            lock (_Lock)
            {
                if (_Stopped != null) return false;
                if (_Requests < _MaxRequests)
                {
                    _Requests++;
                    return true;
                }
            }
            Stop("the limit of " + _MaxRequests + " requests was reached", "limits.maxRequests");
            return false;
        }

        private static TimeSpan RetryWait(PackRunUnit unit, SubjectException ex, int attempt)
        {
            return ex.RetryAfter ?? TimeSpan.FromMilliseconds(Math.Min((unit.Settings.RetryBaseDelayMs ?? 0) * Math.Pow(2, attempt), 60000));
        }

        private async Task<EpisodeResult> SessionAsync(PackRunUnit unit, PreparedTask prepared, IWorkspace workspace, int attempt, double rateWaitMs, double limiterWaitMs, CancellationToken trialTime, CancellationToken run)
        {
            using (TelemetryScope<SessionTelemetry> session = TelemetryScope.Current.Begin(PackRecorder.Session(prepared, workspace, attempt)))
            using (TelemetryScope<TurnTelemetry> turn = session.Begin(CaseMapper.Turn(prepared.Prompt, 0)))
            {
                try
                {
                    EpisodeResult ret = await EpisodeAsync(unit, prepared, workspace, attempt, rateWaitMs, limiterWaitMs, trialTime, run).ConfigureAwait(false);
                    CaseMapper.Answered(turn.Record, ret.FinalMessage);
                    turn.End();
                    session.End();
                    return ret;
                }
                catch (Exception ex)
                {
                    turn.Fail(ex);
                    session.Fail(ex);
                    throw;
                }
            }
        }

        private async Task<IDisposable?> PlaceAsync(PackRunUnit unit, CancellationToken run)
        {
            if (_Request.Limiter == null) return null;
            return await _Request.Limiter.AcquireAsync(new ConcurrencyRequest
            {
                Host = ConcurrencyRequest.HostOf(_Subject.Info.Endpoint, _Subject.Info.Harness ?? _Subject.Info.Command ?? "subject"),
                RunId = _Request.RunId,
                Labels = Labels(unit.Task)
            }, run).ConfigureAwait(false);
        }

        private async Task<EpisodeResult> EpisodeAsync(PackRunUnit unit, PreparedTask prepared, IWorkspace workspace, int attempt, double rateWaitMs, double limiterWaitMs, CancellationToken trialTime, CancellationToken run)
        {
            EpisodeRequest request = new EpisodeRequest { Prompt = prepared.Prompt, System = prepared.System, Workspace = workspace, SandboxDirectory = workspace.LocalPath ?? "", Sampling = _Request.Sampling };
            AttemptTelemetry started = new AttemptTelemetry { Number = attempt + 1, RateLimitWaitMs = rateWaitMs, LimiterWaitMs = limiterWaitMs };
            using TelemetryScope<RequestTelemetry> sent = TelemetryScope.Current.Begin(RequestMapper.From(request, _Subject.Info));
            using (TelemetryScope<AttemptTelemetry> tried = sent.Begin(started))
            using (CancellationTokenSource attemptTime = new CancellationTokenSource())
            using (CancellationTokenSource all = CancellationTokenSource.CreateLinkedTokenSource(run, trialTime, attemptTime.Token))
            {
                int? seconds = unit.Settings.AttemptTimeoutSeconds;
                if (seconds != null) attemptTime.CancelAfter(TimeSpan.FromSeconds(seconds.Value));
                try
                {
                    EpisodeResult ret = await EpisodeRecorder.RunAsync(_Subject, request, all.Token).ConfigureAwait(false);
                    RequestMapper.EpisodeSucceeded(started, ret);
                    if (ret.Usage == null) RequestMapper.Estimated(started, RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System), RequestGateway.EstimateTokens(ret.FinalMessage));
                    tried.End();
                    sent.End();
                    return ret;
                }
                catch (Exception ex) when ((ex is OperationCanceledException || ex is SubjectException) && !run.IsCancellationRequested && all.IsCancellationRequested)
                {
                    int limit = trialTime.IsCancellationRequested ? unit.TimeoutSeconds : seconds ?? unit.TimeoutSeconds;
                    RequestMapper.Canceled(started, "the subject did not finish within " + limit + " seconds");
                    tried.End(TelemetryStatusEnum.TimedOut);
                    sent.End(TelemetryStatusEnum.TimedOut);
                    throw new TimeoutException("the subject did not finish within " + limit + " seconds", ex);
                }
                catch (SubjectException ex)
                {
                    started.SetMissing(TelemetryMissingEnum.NotApplicable, "statusCode");
                    if (ex.Failure != SubjectFailureEnum.Timeout && ex.IsTransient && attempt < (unit.Settings.MaxRetries ?? 0)) RequestMapper.Retried(started, RetryWait(unit, ex, attempt));
                    tried.Fail(ex);
                    sent.Fail(ex);
                    throw;
                }
                catch (OperationCanceledException)
                {
                    RequestMapper.Canceled(started, "canceled");
                    tried.End(TelemetryStatusEnum.Canceled);
                    sent.End(TelemetryStatusEnum.Canceled);
                    throw;
                }
            }
        }

        private Dictionary<string, string> Labels(PackTask task)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(_Request.Labels, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> l in task.Labels) ret[l.Key] = l.Value;
            return ret;
        }

        private void Count(TaskResult usage, PreparedTask prepared, EpisodeResult episode)
        {
            long input = episode.Usage?.InputTokens ?? RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System);
            long output = episode.Usage?.OutputTokens ?? RequestGateway.EstimateTokens(episode.FinalMessage);
            usage.TokensEstimated |= episode.Usage == null;
            usage.InputTokens += input;
            usage.OutputTokens += output;
            if (!_Budget.Add(input, output)) return;
            StopAtBudget();
        }

        private async Task<TaskResult> GradeAsync(PackRunUnit unit, IWorkspace workspace, WorkspaceSnapshot before, EpisodeResult episode, TaskResult usage, CancellationToken run)
        {
            List<PackFileChange> changes = new List<PackFileChange>();
            string? problem = null;
            try
            {
                WorkspaceSnapshot after = await workspace.SnapshotAsync(run).ConfigureAwait(false);
                List<WorkspaceChange> changed = before.ChangesTo(after);
                if (TelemetryScope.Current.Keeps(TelemetryRecordKindEnum.FileChange))
                    foreach (WorkspaceChange c in changed) TelemetryScope.Current.Write(FileChangeMapper.From(c));
                changes = changed.Select(c => new PackFileChange { Path = c.Path, Kind = c.Kind }).ToList();
            }
            catch (SandboxException ex)
            {
                problem = "changes could not be listed: " + ex.Message;
            }
            TaskResult ret;
            using (TelemetryScope.Current.Stage(TelemetryStageEnum.Grading))
            using (TelemetryScope<CheckTelemetry> check = TelemetryScope.Current.Begin(PackRecorder.Check(unit.Task)))
            {
                try
                {
                    ret = await _Evaluator.GradeAsync(unit.Pack, unit.Task.Id, workspace, episode.FinalMessage, false, run).ConfigureAwait(false);
                    PackRecorder.Graded(check, ret, episode.FinalMessage);
                }
                catch (Exception ex)
                {
                    check.Fail(ex);
                    throw;
                }
            }
            ret.Changes = changes;
            if (problem != null) ret.Reason = ret.Reason.Length > 0 ? ret.Reason + "; " + problem : problem;
            CopyUsage(usage, ret);
            return ret;
        }

        private static TaskResult TimedOut(PackRunUnit unit, TaskResult usage, string reason)
        {
            bool fail = unit.Settings.OnTrialTimeout != "error";
            TaskResult ret = new TaskResult { Outcome = fail ? TaskOutcomeEnum.Failed : TaskOutcomeEnum.CouldNotRun, Score = fail ? 0 : null, TimedOut = true, Reason = reason, Summary = "ran out of time" };
            CopyUsage(usage, ret);
            return ret;
        }

        private static TaskResult CouldNotRun(TaskResult usage, string reason, bool subjectError)
        {
            TaskResult ret = new TaskResult { Outcome = TaskOutcomeEnum.CouldNotRun, SubjectError = subjectError, Reason = reason, Summary = subjectError ? "the subject failed" : "could not run" };
            CopyUsage(usage, ret);
            return ret;
        }

        private static void CopyUsage(TaskResult from, TaskResult to)
        {
            to.Attempts = from.Attempts;
            to.InputTokens = from.InputTokens;
            to.OutputTokens = from.OutputTokens;
            to.TokensEstimated = from.TokensEstimated;
            to.SubjectMs = from.SubjectMs;
        }

        private void Collect(List<PackRunUnit> units)
        {
            _Result.StopReason = _Stopped;
            _Result.Complete = units.All(u => u.Results.All(r => r != null));
            _Result.Requests = (int)Math.Min(_Requests, Int32.MaxValue);
            _Result.InputTokens = _Budget.InputTokens;
            _Result.OutputTokens = _Budget.OutputTokens;
            _Result.CostUsd = _Budget.CostUsd;
            foreach (TaskPack pack in _Request.Packs)
            {
                List<PackRunUnit> mine = units.Where(u => u.Pack == pack).ToList();
                if (mine.Count < 1) continue;
                PackResult ret = new PackResult { Id = pack.Id, Name = pack.Manifest.Name, Version = pack.Manifest.Version, ContentHash = pack.ContentHash };
                foreach (PackRunUnit unit in mine)
                {
                    List<TaskResult> done = unit.Results.Where(r => r != null).Select(r => r!).ToList();
                    int passed = done.Count(r => r.Outcome == TaskOutcomeEnum.Passed);
                    int failed = done.Count(r => r.Outcome == TaskOutcomeEnum.Failed);
                    ret.Passed += passed;
                    ret.Failed += failed;
                    ret.CouldNotRun += done.Count(r => r.Outcome == TaskOutcomeEnum.CouldNotRun);
                    ret.NotGraded += done.Count(r => r.Outcome == TaskOutcomeEnum.NotGraded);
                    ret.Tasks.Add(new PackTaskSummary { Task = unit.Task.Id, Title = unit.Task.Title, Settings = unit.Described, Trials = done, PassRate = passed + failed < 1 ? null : (double)passed / (passed + failed) });
                }
                List<double> rates = ret.Tasks.Where(t => t.PassRate != null).Select(t => t.PassRate!.Value).ToList();
                ret.GradedTasks = rates.Count;
                if (rates.Count > 0)
                {
                    ret.PassRate = rates.Average();
                    ScoreInterval interval = WilsonInterval.FromProportion(ret.PassRate.Value, rates.Count);
                    ret.IntervalLow = interval.Low;
                    ret.IntervalHigh = interval.High;
                }
                _Result.Packs.Add(ret);
            }
        }
    }
}
