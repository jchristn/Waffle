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
    using Waffle.Scoring;
    using Waffle.Subjects;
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
                RunSettings step = RunProfileResolver.Resolve(_Request.Profile, _Request.Settings, RunStepEnum.Packs, null).Values;
                List<PackRunUnit> units = Plan(step);
                _Budget = new RunBudget(new List<BudgetCap> { new BudgetCap("", new RunLimits { MaxTokens = step.Limits?.MaxTokens, MaxCostUsd = step.Limits?.MaxCostUsd }) }, _Request.Pricing, _Request.TokenBudget, new TokenBudgetRequest { RunId = _Request.RunId, Labels = _Request.Labels });
                if (step.Limits?.MaxCostUsd != null && _Request.Pricing == null) _Result.Warnings.Add("limits.maxCostUsd has no effect without prices");
                if (_Request.Sampling.Seed != null && !_Subject.Capabilities.SamplingSeed) _Result.Warnings.Add(RunConfiguration.SeedWarning(_Subject.Info.Model));
                _MaxRequests = step.Limits?.MaxRequests ?? Int64.MaxValue;
                _Result.PlannedTrials = units.Sum(u => u.Results.Length);
                Restore(units);

                int seconds = Math.Min(step.StepTimeoutSeconds ?? Int32.MaxValue, step.RunTimeoutSeconds ?? Int32.MaxValue);
                using (CancellationTokenSource deadline = new CancellationTokenSource())
                using (CancellationTokenSource run = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token))
                {
                    if (seconds < Int32.MaxValue) deadline.CancelAfter(TimeSpan.FromSeconds(seconds));
                    int rounds = units.Count < 1 ? 0 : units.Max(u => u.Results.Length);
                    bool pending = !IsStopped() && units.Any(u => u.Results.Any(r => r == null));
                    try
                    {
                        using (IDisposable? lease = pending && _Request.LimiterScope == LimiterScopeEnum.Run ? await LeaseAsync(LimiterScopeEnum.Run, _Request.Labels, run.Token).ConfigureAwait(false) : null)
                        {
                            List<Task> trials = new List<Task>();
                            for (int trial = 0; trial < rounds; trial++)
                                foreach (PackRunUnit unit in units) if (trial < unit.Results.Length && unit.Results[trial] == null) trials.Add(TrialAsync(unit, trial, deadline.Token, run.Token, token));
                            await Task.WhenAll(trials).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
                    {
                        // The time ran out while the run waited for its lease.
                    }
                    catch (OperationCanceledException)
                    {
                        token.ThrowIfCancellationRequested();
                        throw;
                    }
                    if (deadline.IsCancellationRequested && units.Any(u => u.Results.Any(r => r == null))) Stop("the time limit of " + seconds + " seconds was reached");
                }
                Collect(units);
                return _Result;
            }
            finally
            {
                foreach (IDisposable d in _Owned) d.Dispose();
            }
        }

        private void Restore(List<PackRunUnit> units)
        {
            foreach (TaskResult done in _Request.Finished)
            {
                PackRunUnit? unit = units.Find(u => u.Pack.Id == done.Pack && u.Task.Id == done.Task);
                if (unit == null || done.Trial >= unit.Results.Length || unit.Results[done.Trial] != null) continue;
                unit.Results[done.Trial] = done;
                _Requests += done.Attempts;
                if (_Budget.Add(done.InputTokens, done.OutputTokens)) Stop("the token or cost limit was reached");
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

        private void Stop(string reason)
        {
            lock (_Lock) _Stopped ??= reason;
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

        private async Task TrialAsync(PackRunUnit unit, int trial, CancellationToken deadline, CancellationToken run, CancellationToken token)
        {
            List<SemaphoreSlim> held = new List<SemaphoreSlim>();
            try
            {
                foreach (SemaphoreSlim slot in unit.Slots)
                {
                    await slot.WaitAsync(run).ConfigureAwait(false);
                    held.Add(slot);
                }
                if (IsStopped()) return;
                TaskResult? result = await AttemptsAsync(unit, trial, run).ConfigureAwait(false);
                if (result == null) return;
                result.Pack = unit.Pack.Id;
                result.Task = unit.Task.Id;
                result.Trial = trial;
                result.Grader = unit.Task.Grader.Type;
                result.Labels = new Dictionary<string, string>(unit.Task.Labels, StringComparer.Ordinal);
                unit.Results[trial] = result;
                _Request.Progress?.Report(result);
                int pause = unit.Settings.PauseBetweenTrialsMs ?? 0;
                if (pause > 0) await Task.Delay(pause, run).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
            {
                // The step's time is up. A trial without a result makes the evaluation incomplete.
            }
            finally
            {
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
                        workspace = await _Request.Workspaces.CreateAsync(unit.Pack.Id + "/" + unit.Task.Id, run).ConfigureAwait(false);
                    }
                    catch (SandboxException ex)
                    {
                        return CouldNotRun(usage, ex.Message, false);
                    }
                    TimeSpan wait;
                    await using (new WorkspaceScope(workspace, Warn).ConfigureAwait(false))
                    {
                        PreparedTask prepared;
                        WorkspaceSnapshot? before = null;
                        try
                        {
                            prepared = await _Evaluator.PrepareTaskAsync(unit.Pack, unit.Task.Id, workspace, run).ConfigureAwait(false);
                            IWorkspaceSnapshots? snapshots = workspace as IWorkspaceSnapshots;
                            if (snapshots != null) before = await snapshots.SnapshotAsync(run).ConfigureAwait(false);
                            else WarnOnce("The files that the subject changed are not listed, because the workspace on " + workspace.HostLabel + " cannot take snapshots.");
                        }
                        catch (SandboxException ex)
                        {
                            return CouldNotRun(usage, "the task could not be prepared: " + ex.Message, false);
                        }
                        if (prepared.Problem != null) return CouldNotRun(usage, prepared.Problem, false);
                        foreach (RateLimiter rate in unit.Rates) await rate.WaitAsync(run).ConfigureAwait(false);
                        Stopwatch watch = new Stopwatch();
                        try
                        {
                            EpisodeResult episode;
                            using (IDisposable? lease = await PlaceAsync(unit, run).ConfigureAwait(false))
                            using (BudgetReservation? room = await StartAsync(prepared, run).ConfigureAwait(false))
                            {
                                if (room == null) return null;
                                usage.Attempts++;
                                // Waiting for a place and for the rate limit is not the subject's time.
                                clock.Resume();
                                watch.Start();
                                episode = await EpisodeAsync(unit, prepared, workspace, context, clock.Token, run).ConfigureAwait(false);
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
                            wait = ex.RetryAfter ?? TimeSpan.FromMilliseconds(Math.Min((unit.Settings.RetryBaseDelayMs ?? 0) * Math.Pow(2, attempt), 60000));
                            attempt++;
                        }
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

        private async Task<IDisposable?> PlaceAsync(PackRunUnit unit, CancellationToken run)
        {
            if (_Request.LimiterScope == LimiterScopeEnum.Run) return null;
            Dictionary<string, string> labels = new Dictionary<string, string>(_Request.Labels, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> l in unit.Task.Labels) labels[l.Key] = l.Value;
            return await LeaseAsync(LimiterScopeEnum.Request, labels, run).ConfigureAwait(false);
        }

        private async Task<IDisposable?> LeaseAsync(LimiterScopeEnum scope, IReadOnlyDictionary<string, string> labels, CancellationToken run)
        {
            if (_Request.Limiter == null) return null;
            string host = ConcurrencyRequest.HostOf(_Subject.Info.Endpoint, _Subject.Info.Harness ?? _Subject.Info.Command ?? "subject");
            return await _Request.Limiter.AcquireAsync(new ConcurrencyRequest { Host = host, RunId = _Request.RunId, Scope = scope, Labels = labels }, run).ConfigureAwait(false);
        }

        private async Task<BudgetReservation?> StartAsync(PreparedTask prepared, CancellationToken run)
        {
            if (IsStopped()) return null;
            long input = RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System);
            BudgetReservation? room = await _Budget.ReserveAsync(input, _Request.Sampling.MaxTokens, true, run).ConfigureAwait(false);
            if (room == null)
            {
                Stop("the token or cost limit was reached" + (_Budget.Refusal == null ? "" : ": " + _Budget.Refusal));
                return null;
            }
            lock (_Lock)
            {
                if (_Stopped == null && _Requests >= _MaxRequests) _Stopped = "the limit of " + _MaxRequests + " requests was reached";
                if (_Stopped == null)
                {
                    _Requests++;
                    return room;
                }
            }
            room.Dispose();
            return null;
        }

        private async Task<EpisodeResult> EpisodeAsync(PackRunUnit unit, PreparedTask prepared, IWorkspace workspace, RequestContext context, CancellationToken trialTime, CancellationToken run)
        {
            EpisodeRequest request = new EpisodeRequest { Prompt = prepared.Prompt, System = prepared.System, Workspace = workspace, SandboxDirectory = workspace.LocalPath ?? "", Sampling = _Request.Sampling, Context = context };
            using (CancellationTokenSource attemptTime = new CancellationTokenSource())
            using (CancellationTokenSource all = CancellationTokenSource.CreateLinkedTokenSource(run, trialTime, attemptTime.Token))
            {
                int? seconds = unit.Settings.AttemptTimeoutSeconds;
                if (seconds != null) attemptTime.CancelAfter(TimeSpan.FromSeconds(seconds.Value));
                try
                {
                    return await _Subject.RunEpisodeAsync(request, all.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when ((ex is OperationCanceledException || ex is SubjectException) && !run.IsCancellationRequested && all.IsCancellationRequested)
                {
                    int limit = trialTime.IsCancellationRequested ? unit.TimeoutSeconds : seconds ?? unit.TimeoutSeconds;
                    throw new TimeoutException("the subject did not finish within " + limit + " seconds", ex);
                }
            }
        }

        private void Count(TaskResult usage, PreparedTask prepared, EpisodeResult episode, BudgetReservation room)
        {
            long input = episode.Usage?.InputTokens ?? RequestGateway.EstimateTokens(prepared.Prompt) + RequestGateway.EstimateTokens(prepared.System);
            long output = episode.Usage?.OutputTokens ?? RequestGateway.EstimateTokens(episode.FinalMessage);
            usage.TokensEstimated |= episode.Usage == null;
            usage.InputTokens += input;
            usage.OutputTokens += output;
            room.Settle(input, output);
            if (_Budget.Exceeded) Stop("the token or cost limit was reached");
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
                    changes = before.ChangesTo(after).Select(c => new PackFileChange { Path = c.Path, Kind = c.Kind }).ToList();
                }
            }
            catch (SandboxException ex)
            {
                problem = "changes could not be listed: " + ex.Message;
            }
            TaskResult ret = await _Evaluator.GradeAsync(unit.Pack, unit.Task.Id, workspace, episode.FinalMessage, false, context, run).ConfigureAwait(false);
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
