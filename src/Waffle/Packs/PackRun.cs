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
    using Waffle.Judging;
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
        private readonly List<TaskResult> _Unjudged = new List<TaskResult>();
        private PackJudging? _Judging = null;
        private string? _Stopped = null;
        private readonly RunLeaseGate? _Gate;
        private StepRun? _Run = null;

        internal PackRun(TaskPackEvaluator evaluator, PackEvaluationRequest request, IEpisodeSubject subject)
        {
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(subject);
            _Evaluator = evaluator;
            _Request = request;
            _Subject = subject;
            if (request.Limiter != null && request.LimiterScope == LimiterScopeEnum.Run) _Gate = new RunLeaseGate(request.Limiter);
        }

        internal async Task<PackEvaluation> RunAsync(CancellationToken token)
        {
            if (!_Request.ReturnsPartialResult) token.ThrowIfCancellationRequested();
            try
            {
                ResolvedSettings resolved = RunProfileResolver.Resolve(_Request.Profile, _Request.Settings, RunStepEnum.Packs, null);
                RunSettings step = resolved.Values;
                List<PackRunUnit> units = Plan(step);
                List<BudgetCap> caps = new List<BudgetCap> { new BudgetCap("", step.Limits ?? new RunLimits()) };
                if (_Request.RunLimits != null) caps.Add(new BudgetCap("limit of the run", _Request.RunLimits));
                bool judges = _Evaluator.Judge != null && units.Any(u => u.Task.Grader.Type == PackGraderTypeEnum.Rubric);
                _Budget = new RunBudget(caps, _Request.Pricing, _Request.TokenBudget, new TokenBudgetRequest { RunId = _Request.RunId, Labels = _Request.Labels }) { HasJudge = judges };
                if (_Evaluator.Judge != null) _Judging = new PackJudging(JudgePolicy(_Evaluator.Judge), _Budget.CountsJudge ? () => new JudgeAllowance(_Budget, StopAtBudget) : null);
                if (judges && _Request.Pricing != null && caps.Any(c => c.Limits.MaxCostUsd != null && c.CountsJudge) && !JudgeEstimate.Priced(_Evaluator.Judge!)) _Result.Warnings.Add(ReportMessages.JudgeUnpriced(_Evaluator.Judge!.Info.Model).Text);
                if (caps.Any(c => c.Limits.MaxCostUsd != null) && _Request.Pricing == null) _Result.Warnings.Add("limits.maxCostUsd has no effect without prices");
                if (_Request.Sampling.Seed != null && !_Subject.Capabilities.SamplingSeed) _Result.Warnings.Add(ReportMessages.SeedUnsupported(_Subject.Info.Model, false).Text);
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
                    int rounds = units.Count < 1 ? 0 : units.Max(u => u.Results.Length);
                    bool pending = !IsStopped() && units.Any(u => u.Results.Any(r => r == null));
                    try
                    {
                        using (IDisposable? lease = await OpenAsync(pending, run.Token).ConfigureAwait(false))
                        {
                            List<Task> trials = new List<Task>();
                            for (int trial = 0; trial < rounds; trial++)
                                foreach (PackRunUnit unit in units) if (trial < unit.Results.Length && unit.Results[trial] == null) trials.Add(TrialAsync(unit, cases[unit], trial, deadline.Token, run.Token, token));
                            await Task.WhenAll(trials).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
                    {
                        // The time ran out while the run waited for its lease.
                    }
                    catch (OperationCanceledException) when (_Request.ReturnsPartialResult && token.IsCancellationRequested)
                    {
                        // Every trial has ended by now. Those with a result are kept.
                        lock (_Lock) _Stopped ??= "the evaluation was cancelled";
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
            ret.Open();
            return ret;
        }

        private void Restore(List<PackRunUnit> units)
        {
            foreach (TaskResult done in _Request.Finished)
            {
                PackRunUnit? unit = units.Find(u => u.Pack.Id == done.Pack && u.Task.Id == done.Task);
                if (unit == null || done.Trial >= unit.Results.Length || unit.Results[done.Trial] != null) continue;
                // An answer without a verdict was paid for, and the trial runs again.
                if (done.BudgetReached) _Unjudged.Add(done);
                else unit.Results[done.Trial] = done;
                _Budget.Restore(done.InputTokens, done.OutputTokens, done.Attempts);
                _Budget.AddJudge(done.JudgeRequests, done.JudgeInputTokens ?? 0, done.JudgeOutputTokens ?? 0, done.JudgeCostUsd);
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
            string? refusal = _Budget.Refusal;
            BudgetCap? cap = _Budget.TrippedCap;
            string judge = cap == null || !_Budget.HasJudge ? "" : cap.CountsJudge ? ", the judge included" : ", the judge not included";
            string first = "limits." + _Budget.TrippedLimit;
            foreach (KeyValuePair<string, string> reached in _Budget.Reached().OrderBy(r => r.Key == first ? 0 : 1))
            {
                string reason = reached.Key == "limits.maxRequests" ? "the limit of " + cap!.Limits.MaxRequests + " requests was reached"
                    : "the token or cost limit was reached" + (refusal == null ? "" : ": " + refusal);
                Stop(reason + judge, reached.Key, _Budget.Details(reached.Value));
            }
        }

        private void Stop(string reason, string limit, Dictionary<string, string>? details = null)
        {
            lock (_Lock) _Stopped ??= reason;
            _Run?.Limit(limit, reason, details);
        }

        private void WarnOnce(string warning)
        {
            lock (_Lock) if (!_Result.Warnings.Contains(warning)) _Result.Warnings.Add(warning);
        }

        private void Warn(string warning)
        {
            lock (_Lock) _Result.Warnings.Add(warning);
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
                result = await AttemptsAsync(unit, trial, run).ConfigureAwait(false);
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

        private async Task<TaskResult?> AttemptsAsync(PackRunUnit unit, int trial, CancellationToken run)
        {
            RequestContext context = new RequestContext { RunId = _Request.RunId, CaseKey = RequestContext.KeyOf(_Request.RunId, unit.Pack.Id + "/" + unit.Task.Id), Trial = trial, Labels = _Request.Labels };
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
                        WorkspaceSnapshot? before = null;
                        try
                        {
                            using (TelemetryScope.Current.Stage(TelemetryStageEnum.Setup))
                            {
                                prepared = await _Evaluator.PrepareTaskAsync(unit.Pack, unit.Task.Id, workspace, run).ConfigureAwait(false);
                                IWorkspaceSnapshots? snapshots = workspace as IWorkspaceSnapshots;
                                if (snapshots != null) before = await snapshots.SnapshotAsync(run).ConfigureAwait(false);
                                else WarnOnce("The files that the subject changed are not listed, because the workspace on " + workspace.HostLabel + " cannot take snapshots.");
                            }
                        }
                        catch (SandboxException ex)
                        {
                            return CouldNotRun(usage, "the task could not be prepared: " + ex.Message, false);
                        }
                        if (prepared.Problem != null) return CouldNotRun(usage, prepared.Problem, false);
                        long asked = Stopwatch.GetTimestamp();
                        foreach (RateLimiter rate in unit.Rates) await rate.WaitAsync(run).ConfigureAwait(false);
                        double rateWaitMs = Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                        asked = Stopwatch.GetTimestamp();
                        double limiterWaitMs = 0;
                        Stopwatch watch = new Stopwatch();
                        try
                        {
                            EpisodeResult episode;
                            using (IDisposable? lease = await PlaceAsync(unit, run).ConfigureAwait(false))
                            {
                                using BudgetReservation? room = await StartAsync(prepared, run).ConfigureAwait(false);
                                limiterWaitMs = Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                                if (room == null) return null;
                                usage.Attempts++;
                                // Waiting for a place and for the rate limit is not the subject's time.
                                clock.Resume();
                                watch.Start();
                                using (new BudgetFlow(room)) episode = await SessionAsync(unit, prepared, workspace, context, attempt, rateWaitMs, limiterWaitMs, clock.Token, run).ConfigureAwait(false);
                                usage.SubjectMs += watch.ElapsedMilliseconds;
                                Count(usage, prepared, episode, room);
                            }
                            return await GradeAsync(unit, workspace, before, context, episode, usage, run).ConfigureAwait(false);
                        }
                        catch (WorkspaceUnavailableException ex)
                        {
                            // The agent lost its workspace. That says nothing about the agent.
                            usage.SubjectMs += watch.ElapsedMilliseconds;
                            return CouldNotRun(usage, TaskPackEvaluator.Unreachable(ex.Message), false);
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
                        using (TelemetryScope.Current.Stage(TelemetryStageEnum.Cleanup)) await new WorkspaceScope(workspace, Warn).DisposeAsync().ConfigureAwait(false);
                    }
                    using (CancellationTokenSource both = CancellationTokenSource.CreateLinkedTokenSource(run, clock.Token))
                    {
                        try
                        {
                            await FullWait.RunAsync(wait < TimeSpan.FromMinutes(2) ? wait : TimeSpan.FromMinutes(2), TimeProvider.System, both.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!run.IsCancellationRequested)
                        {
                            return TimedOut(unit, usage, "the subject did not finish within " + unit.TimeoutSeconds + " seconds, retries included");
                        }
                    }
                }
            }
        }

        private async Task<IDisposable?> PlaceAsync(PackRunUnit unit, CancellationToken run)
        {
            IConcurrencyLimiter? limiter = _Gate ?? _Request.Limiter;
            return limiter == null ? null : await limiter.AcquireAsync(Place(Labels(unit.Task)), run).ConfigureAwait(false);
        }

        private async Task<IDisposable?> OpenAsync(bool pending, CancellationToken run)
        {
            if (_Gate == null || !pending) return null;
            long asked = Stopwatch.GetTimestamp();
            try
            {
                return await _Gate.OpenAsync(Place(_Request.Labels), run).ConfigureAwait(false);
            }
            finally
            {
                _Run!.Meter.Waited(Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
            }
        }

        private ConcurrencyRequest Place(IReadOnlyDictionary<string, string> labels)
        {
            return new ConcurrencyRequest { Host = ConcurrencyRequest.HostOf(_Subject.Info.Endpoint, _Subject.Info.Harness ?? _Subject.Info.Command ?? "subject"), RunId = _Request.RunId, Labels = labels };
        }

        private async Task<BudgetReservation?> StartAsync(PreparedTask prepared, CancellationToken run)
        {
            if (IsStopped()) return null;
            long input = RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System);
            BudgetReservation? room = await _Budget.ReserveAsync(input, _Request.Sampling.MaxTokens, true, run).ConfigureAwait(false);
            if (room == null)
            {
                StopAtBudget();
                return null;
            }
            if (!IsStopped()) return room;
            _Budget.Unsent(room);
            return null;
        }

        // Requests of the judge take a place like those of the tested model, and before room in the limits. The other way round, the
        // two could wait for each other for ever.
        private RequestPolicy JudgePolicy(IJudge judge)
        {
            ConcurrencyRequest place = new ConcurrencyRequest { Host = ConcurrencyRequest.HostOf(judge.Info.Endpoint, judge.Info.Provider ?? judge.Info.Model), Purpose = RequestPurposeEnum.Judge, RunId = _Request.RunId, Labels = _Request.Labels };
            return new RequestPolicy { Pacer = new RequestPacer(new List<RateLimiter>(), _Gate ?? _Request.Limiter, place) };
        }

        private static TimeSpan RetryWait(PackRunUnit unit, SubjectException ex, int attempt)
        {
            return ex.RetryAfter ?? TimeSpan.FromMilliseconds(Math.Min((unit.Settings.RetryBaseDelayMs ?? 0) * Math.Pow(2, attempt), 60000));
        }

        private async Task<EpisodeResult> SessionAsync(PackRunUnit unit, PreparedTask prepared, IWorkspace workspace, RequestContext context, int attempt, double rateWaitMs, double limiterWaitMs, CancellationToken trialTime, CancellationToken run)
        {
            using (TelemetryScope<SessionTelemetry> session = TelemetryScope.Current.Begin(PackRecorder.Session(prepared, workspace, attempt)))
            using (TelemetryScope<TurnTelemetry> turn = session.Begin(CaseMapper.Turn(prepared.Prompt, 0)))
            {
                try
                {
                    EpisodeResult ret = await EpisodeAsync(unit, prepared, workspace, context, attempt, rateWaitMs, limiterWaitMs, trialTime, run).ConfigureAwait(false);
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

        private async Task<EpisodeResult> EpisodeAsync(PackRunUnit unit, PreparedTask prepared, IWorkspace workspace, RequestContext context, int attempt, double rateWaitMs, double limiterWaitMs, CancellationToken trialTime, CancellationToken run)
        {
            EpisodeRequest request = new EpisodeRequest { Prompt = prepared.Prompt, System = prepared.System, Workspace = workspace, SandboxDirectory = workspace.LocalPath ?? "", Sampling = _Request.Sampling.ForTrial((context.Trial ?? 0) + 1), Context = context };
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
                catch (WorkspaceUnavailableException ex)
                {
                    started.SetMissing(TelemetryMissingEnum.NotApplicable, "statusCode");
                    tried.Fail(ex);
                    sent.Fail(ex);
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

        private void Count(TaskResult usage, PreparedTask prepared, EpisodeResult episode, BudgetReservation room)
        {
            long input = episode.Usage?.InputTokens ?? RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System);
            long output = episode.Usage?.OutputTokens ?? RequestGateway.EstimateTokens(episode.FinalMessage);
            usage.TokensEstimated |= episode.Usage == null;
            usage.InputTokens = Guard.Add(usage.InputTokens, input);
            usage.OutputTokens = Guard.Add(usage.OutputTokens, output);
            room.Settle(input, output);
            if (_Budget.Exceeded) StopAtBudget();
        }

        private async Task<TaskResult> GradeAsync(PackRunUnit unit, IWorkspace workspace, WorkspaceSnapshot? before, RequestContext context, EpisodeResult episode, TaskResult usage, CancellationToken run)
        {
            List<PackFileChange> changes = new List<PackFileChange>();
            string? problem = null;
            try
            {
                IWorkspaceSnapshots? snapshots = workspace as IWorkspaceSnapshots;
                if (snapshots != null && before != null)
                {
                    WorkspaceSnapshot after = await snapshots.SnapshotAsync(run).ConfigureAwait(false);
                    List<WorkspaceChange> changed = before.ChangesTo(after);
                    if (TelemetryScope.Current.Keeps(TelemetryRecordKindEnum.FileChange))
                        foreach (WorkspaceChange c in changed) TelemetryScope.Current.Write(FileChangeMapper.From(c));
                    changes = changed.Select(c => new PackFileChange { Path = c.Path, Kind = c.Kind }).ToList();
                }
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
                    ret = await _Evaluator.GradeAsync(unit.Pack, unit.Task.Id, workspace, episode.FinalMessage, false, context, _Judging, run).ConfigureAwait(false);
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
            _Result.Complete = units.All(u => u.Results.All(r => r != null && !r.BudgetReached));
            _Result.Requests = (int)Math.Min(_Budget.Requests, Int32.MaxValue);
            _Result.InputTokens = _Budget.InputTokens;
            _Result.OutputTokens = _Budget.OutputTokens;
            _Result.CostUsd = _Budget.CostUsd;
            JudgeMeter judged = new JudgeMeter();
            foreach (TaskResult done in units.SelectMany(u => u.Results).Where(r => r != null).Select(r => r!).Concat(_Unjudged))
            {
                judged.Add(done);
                _Result.TokensEstimated |= done.TokensEstimated;
            }
            judged.WriteTo(_Result);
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
