namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hashing;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Sends the requests of one performance plan. Used once.
    /// </summary>
    internal sealed class PerformanceRunner : IDisposable
    {
        private const int _LongestRetryDelayMs = 60000;
        private const int _LongestServerDelayMs = 120000;
        // A limiter that only takes a moment to answer has not kept anybody waiting.
        private const double _SharedMs = 10;

        private readonly PerformanceRequest _Request;
        private readonly ISubject _Subject;
        private readonly PerformancePlan _Plan;
        private readonly int _Seed;
        private readonly StepRun _Run;
        private readonly IProgress<PerformanceProgress>? _Progress;
        private readonly CancellationToken _Caller;
        private readonly CancellationTokenSource? _Deadline;
        private readonly CancellationTokenSource _Linked;
        private readonly ReportMessage _DeadlineReason;
        private readonly TimeProvider _Clock;
        private readonly long _Start;
        private readonly PerformanceBudget _Budget;
        private readonly List<string> _Secrets;
        private readonly string _Host;
        private readonly RateLimiter _StepRate;
        private readonly Dictionary<string, RateLimiter> _ProbeRates = new Dictionary<string, RateLimiter>(StringComparer.Ordinal);
        private readonly object _Lock = new object();
        private readonly List<PerformanceSample> _Samples = new List<PerformanceSample>();
        private readonly long _Planned;
        private long _Completed = 0;
        private ReportMessage? _Stop = null;
        private readonly List<ReportMessage> _Messages = new List<ReportMessage>();
        private string? _ServedModel = null;
        private bool _AnySuccess = false;
        private int _NotAlone = 0;
        private double _HeldMs = 0;
        private readonly SortedSet<string> _Others = new SortedSet<string>(StringComparer.Ordinal);
        private int _HeldWorkloads = 0;
        private bool _Answered = false;
        private int _UnreachableInARow = 0;
        private double _UnreachableEndMs = -1;
        private readonly RunLeaseGate? _Gate;

        internal PerformanceRunner(PerformanceRequest request, PerformancePlan plan, int seed, StepRun run, IProgress<PerformanceProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(plan);
            _Request = request;
            _Subject = Guard.Required(request.Subject, "PerformanceRequest.Subject");
            _Plan = plan;
            if (request.Limiter != null && request.LimiterScope == LimiterScopeEnum.Run) _Gate = new RunLeaseGate(request.Limiter);
            _Seed = seed;
            _Run = Guard.NotNull(run, nameof(run));
            _Progress = progress;
            _Caller = token;
            _Clock = request.TimeProvider;
            _Start = _Clock.GetTimestamp();
            RunSettings step = plan.StepSettings.Values;
            _Budget = new PerformanceBudget(step.Limits, request.Pricing, request.TokenBudget, new TokenBudgetRequest { Purpose = RequestPurposeEnum.Performance, RunId = request.RunId, Labels = request.Labels });
            _StepRate = new RateLimiter(step.RequestsPerMinute);
            _Host = ConcurrencyRequest.HostOf(_Subject.Info.Endpoint, _Subject.Info.Access.ToString().ToLowerInvariant() + ":" + (_Subject.Info.Harness ?? _Subject.Info.Command ?? _Subject.Info.Model));
            _Secrets = new List<string>(request.SecretValues);
            if (request.RedactEndpoint) AddHost(_Secrets, _Subject.Info.Endpoint);
            _Planned = plan.Requests;

            int? seconds = step.StepTimeoutSeconds;
            string limit = "stepTimeoutSeconds";
            if (step.RunTimeoutSeconds != null && (seconds == null || step.RunTimeoutSeconds.Value < seconds.Value))
            {
                seconds = step.RunTimeoutSeconds;
                limit = "runTimeoutSeconds";
            }
            _DeadlineReason = PerformanceMessages.TimeLimit(limit, seconds ?? 0);
            if (seconds != null)
            {
                _Deadline = new CancellationTokenSource(TimeSpan.FromSeconds(seconds.Value), _Clock);
                _Linked = CancellationTokenSource.CreateLinkedTokenSource(token, _Deadline.Token);
            }
            else
            {
                _Linked = CancellationTokenSource.CreateLinkedTokenSource(token);
            }
        }

        internal async Task<PerformanceResult> RunAsync()
        {
            if (_Gate == null) return await MeasureAsync().ConfigureAwait(false);
            IDisposable? lease = null;
            double asked = Now();
            try
            {
                Task<IDisposable> place = _Gate.OpenAsync(Place(true), _Linked.Token);
                bool free = place.IsCompleted;
                lease = NoteExclusive(await place.ConfigureAwait(false));
                if (!free) NoteHeld(null, Now() - asked, lease);
            }
            catch (OperationCanceledException) when (Stopped())
            {
                // Nothing is sent then, and the result says why.
            }
            finally
            {
                _Run.Meter.Waited(Now() - asked);
            }
            using (lease) return await MeasureAsync().ConfigureAwait(false);
        }

        private async Task<PerformanceResult> MeasureAsync()
        {
            PerformanceResult result = new PerformanceResult
            {
                RunId = _Request.RunId,
                StartedUtc = _Clock.GetUtcNow().UtcDateTime,
                Model = _Subject.Info.Model,
                Provider = _Subject.Info.Provider,
                Endpoint = ResultWriter.Endpoint(_Subject.Info.Endpoint, _Request.RedactEndpoint),
                Seed = _Seed,
                Settings = ResultWriter.Settings(_Plan)
            };
            ContextWindowReport? context = null;
            bool contextProbe = _Plan.Probes.ContainsKey(PerformanceProbes.ContextWindow);
            if (contextProbe)
            {
                context = await DiscoverAsync().ConfigureAwait(false);
                SkipWhatDoesNotFit(context.Effective());
            }
            foreach (PlannedWorkload w in _Plan.Workloads) result.Workloads.Add(await WorkloadAsync(w).ConfigureAwait(false));
            if (contextProbe && _AnySuccess && !Stopped() && context!.Effective()?.Kind != ContextWindowKindEnum.Served)
            {
                // Some servers tell the served limit only once the model is loaded.
                ContextWindowReport again = await DiscoverAsync().ConfigureAwait(false);
                if (again.Findings.Count >= context.Findings.Count) context = again;
            }

            result.Samples = Ordered();
            result.ServedModel = _ServedModel ?? _Subject.Info.ServedModel;
            if (contextProbe) result.ContextWindow = ResultWriter.Context(_Plan.Probes[PerformanceProbes.ContextWindow], context!, _Messages);
            result.Usage = _Budget.Usage();
            result.DurationMs = Now();
            ResultWriter.Conclude(result, _Stop, _Request.TimeoutSuggestions, _Messages);
            if (!_Subject.Capabilities.SamplingSeed && _Plan.Workloads.Any(w => w.Settings.Values.SamplingSeed != null)) result.Warnings.Add(Note(ReportMessages.SeedUnsupported(_Subject.Info.Model, false)));
            if (Volatile.Read(ref _NotAlone) == 1) result.Warnings.Add(Note(PerformanceMessages.NotAlone()));
            if (_HeldMs >= _SharedMs || _HeldWorkloads > 0) result.Warnings.Add(Note(PerformanceMessages.Shared(_HeldMs, _HeldWorkloads, _Others)));
            result.Messages = PerformanceMessages.Of(result, _Messages);
            return result;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Linked.Dispose();
            _Deadline?.Dispose();
        }

        private static void AddHost(List<string> secrets, string? endpoint)
        {
            Uri? uri;
            if (endpoint != null && Uri.TryCreate(endpoint, UriKind.Absolute, out uri) && uri.Host.Length > 0) secrets.Add(uri.Host);
        }

        private double Now()
        {
            return _Clock.GetElapsedTime(_Start).TotalMilliseconds;
        }

        private bool Stopped()
        {
            lock (_Lock)
            {
                if (_Stop != null) return true;
                if (!_Linked.IsCancellationRequested) return false;
                _Stop = _Caller.IsCancellationRequested ? PerformanceMessages.Canceled() : _DeadlineReason;
                NoteLimit(_Stop.Text);
                return true;
            }
        }

        private void StopAtBudget()
        {
            string reason = _Budget.Limit();
            lock (_Lock) _Stop ??= PerformanceMessages.Budget(reason, _Budget.Values());
            foreach (KeyValuePair<string, string> reached in _Budget.Reached()) _Run.Limit(reached.Key, reason, _Budget.Details(reached.Value));
        }

        private void NoteLimit(string reason)
        {
            string? name = StepRun.LimitName(reason);
            if (name != null) _Run.Limit(name, reason);
        }

        private async Task<ContextWindowReport> DiscoverAsync()
        {
            IContextWindowSource? source = _Subject as IContextWindowSource;
            if (source == null)
                return Without(PerformanceMessages.ContextNotSupported(_Subject.Info.Provider ?? _Subject.Info.Access.ToString().ToLowerInvariant()));
            if (Stopped()) return Without(_Stop);
            try
            {
                using (IDisposable? lease = await LeaseAsync(false).ConfigureAwait(false))
                {
                    ContextWindowReport ret = await source.DiscoverContextWindowAsync(_Linked.Token).ConfigureAwait(false);
                    return ret.Reason == null ? ret : Scrubbed(ret);
                }
            }
            catch (OperationCanceledException) when (Stopped())
            {
                return Without(_Stop);
            }
        }

        private static ContextWindowReport Without(ReportMessage? reason)
        {
            return new ContextWindowReport { Reason = reason?.Text, Message = reason };
        }

        // The report belongs to the subject, which may give the same one again.
        private ContextWindowReport Scrubbed(ContextWindowReport report)
        {
            ReportMessage? message = report.Message;
            string reason = SecretScrubber.Scrub(report.Reason!, _Secrets);
            // A subject that changes only the text would be shown with the wrong sentence.
            if (message == null || message.Text != report.Reason || message.Code.Length < 1) return new ContextWindowReport { Findings = report.Findings, Reason = reason };
            ReportMessage clean = new ReportMessage { Code = message.Code, Text = reason };
            foreach (KeyValuePair<string, string> v in message.Parameters) clean.With(v.Key, SecretScrubber.Scrub(v.Value ?? "", _Secrets));
            return new ContextWindowReport { Findings = report.Findings, Reason = reason, Message = clean };
        }

        private void SkipWhatDoesNotFit(ContextWindowFinding? limit)
        {
            if (limit == null) return;
            foreach (PlannedWorkload w in _Plan.Workloads)
            {
                long needed = (long)w.InputTokens + w.OutputTokens;
                if (w.SkipReason == null && needed > limit.Tokens) w.Skip(PerformanceMessages.AboveEndpoint(needed, limit.Tokens, limit.Source));
            }
        }

        private async Task<IDisposable?> LeaseAsync(bool exclusive, WorkloadState? state = null)
        {
            IConcurrencyLimiter? limiter = _Gate ?? _Request.Limiter;
            if (limiter == null) return null;
            double asked = Now();
            Task<IDisposable> place = limiter.AcquireAsync(Place(exclusive), _Linked.Token);
            // A place that is free is given at once.
            bool free = place.IsCompleted;
            IDisposable lease = await place.ConfigureAwait(false);
            if (!free && _Gate == null) NoteHeld(state, Now() - asked, lease);
            return exclusive && _Gate == null ? NoteExclusive(lease) : lease;
        }

        private void NoteHeld(WorkloadState? state, double milliseconds, IDisposable lease)
        {
            IReadOnlyList<string> others = (lease as ISharedLease)?.WaitedFor ?? Array.Empty<string>();
            lock (_Lock)
            {
                foreach (string id in others) _Others.Add(id);
                _HeldMs += Guard.AtLeastZero(milliseconds);
                if (state != null && state.Began) state.HeldMs += milliseconds;
            }
        }

        private ConcurrencyRequest Place(bool exclusive)
        {
            return new ConcurrencyRequest { Host = _Host, Purpose = RequestPurposeEnum.Performance, RunId = _Request.RunId, Exclusive = exclusive, Labels = _Request.Labels };
        }

        private IDisposable NoteExclusive(IDisposable lease)
        {
            if ((lease as IConcurrencyLease)?.Exclusive == false) Interlocked.Exchange(ref _NotAlone, 1);
            return lease;
        }

        private RateLimiter Rate(PlannedWorkload w)
        {
            // A limit given for a probe has its own budget of requests; otherwise the step shares one.
            SettingOrigin? origin;
            if (!w.Settings.Origins.TryGetValue("requestsPerMinute", out origin) || origin.Scope != SettingScopeEnum.Probe) return _StepRate;
            RateLimiter? own;
            if (!_ProbeRates.TryGetValue(w.Probe, out own)) _ProbeRates[w.Probe] = own = new RateLimiter(w.Settings.Values.RequestsPerMinute);
            return own;
        }

        private async Task<PerformanceWorkload> WorkloadAsync(PlannedWorkload w)
        {
            PerformanceWorkload ret = new PerformanceWorkload
            {
                Probe = w.Probe,
                Name = w.Name,
                TargetInputTokens = w.InputTokens,
                RequestedOutputTokens = w.OutputTokens,
                Concurrency = w.Concurrency,
                SharedPrompt = w.SharedPrompt,
                PlannedIterations = w.Concurrency * w.Repetitions,
                SkipReason = w.SkipReason
            };
            WorkloadState state = new WorkloadState(w, Rate(w));
            if (w.SkipReason == null)
            {
                // A slow first answer must not look like a program that hangs.
                if (!Stopped()) _Progress?.Report(new PerformanceProgress { Workload = w.Name, Completed = Interlocked.Read(ref _Completed), Planned = _Planned });
                if (!Stopped()) await PhasesAsync(state).ConfigureAwait(false);
                if (state.Stopped != null) ret.IncompleteReason = Note(state.Stopped);
                else if (state.Finished < ret.PlannedIterations) ret.IncompleteReason = Note(_Stop ?? PerformanceMessages.IterationsMissing());
            }
            else if (w.SkipMessage != null) Note(w.SkipMessage);
            List<PerformanceSample> samples;
            lock (_Lock) samples = _Samples.Where(s => s.Workload == w.Name).ToList();
            ret.Interrupted = state.Interrupted;
            if (WorkloadSummarizer.Fill(ret, samples, w.Settings.Values.RequestsPerMinute != null || w.Settings.Values.PauseBetweenTrialsMs > 0, state.HeldMs)) _HeldWorkloads++;
            if (w.SkipReason == null && ret.IncompleteReason == null && ret.Succeeded < 1) ret.IncompleteReason = Note(PerformanceMessages.NoSuccess());
            ret.Complete = w.SkipReason == null && ret.IncompleteReason == null;
            return ret;
        }

        private string Note(ReportMessage message)
        {
            _Messages.Add(message);
            return message.Text;
        }

        private async Task PhasesAsync(WorkloadState state)
        {
            try
            {
                // Simultaneous requests share one exclusive lease: with one each, they would wait for each other.
                using (IDisposable? lease = state.Plan.Concurrency > 1 && _Gate == null ? await LeaseAsync(true, state).ConfigureAwait(false) : null)
                {
                    state.Lease = lease;
                    if (state.Plan.WarmupIterations > 0) await PhaseAsync(state, true, state.Plan.WarmupIterations).ConfigureAwait(false);
                    await PhaseAsync(state, false, state.Plan.Repetitions).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (Stopped())
            {
                // The result says what is missing.
            }
        }

        private async Task PhaseAsync(WorkloadState state, bool warmup, int iterations)
        {
            Task[] clients = new Task[state.Plan.Concurrency];
            for (int c = 0; c < clients.Length; c++)
            {
                int client = c;
                clients[c] = Task.Run(() => ClientAsync(state, warmup, client, iterations));
            }
            await Task.WhenAll(clients).ConfigureAwait(false);
        }

        private async Task ClientAsync(WorkloadState state, bool warmup, int client, int iterations)
        {
            int pause = state.Plan.Settings.Values.PauseBetweenTrialsMs ?? 0;
            try
            {
                for (int i = 0; i < iterations; i++)
                {
                    if (Stopped() || state.Stopped != null) return;
                    if (!await IterationAsync(state, warmup, client, i).ConfigureAwait(false)) return;
                    if (pause > 0) _Run.Scope.Event(TelemetryEventEnum.Pause, "Paused between requests.", null, pause);
                    if (pause > 0) await Task.Delay(TimeSpan.FromMilliseconds(pause), _Clock, _Linked.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (Stopped())
            {
                // Other clients see the same stop.
            }
        }

        private async Task<bool> IterationAsync(WorkloadState state, bool warmup, int client, int iteration)
        {
            int retries = state.Plan.Settings.Values.MaxRetries ?? 0;
            for (int attempt = 1; ; attempt++)
            {
                PerformanceSample sample = new PerformanceSample
                {
                    Probe = state.Plan.Probe,
                    Workload = state.Plan.Name,
                    Warmup = warmup,
                    Client = client,
                    Iteration = iteration,
                    Attempt = attempt,
                    TargetInputTokens = state.Plan.InputTokens,
                    Concurrency = state.Plan.Concurrency
                };
                SubjectException? failure = await AttemptAsync(state, sample).ConfigureAwait(false);
                if (failure == null && !sample.Succeeded) return false;
                bool again = failure != null && failure.IsTransient && attempt <= retries && !NotReached();
                sample.Retried = again;
                if (!again) Finish(state, sample);
                _Progress?.Report(new PerformanceProgress { Workload = state.Plan.Name, Completed = Interlocked.Read(ref _Completed), Planned = _Planned, Sample = sample });
                if (!again) return true;
                if (Stopped()) return false;
                TimeSpan delay = RetryDelay(state, sample, failure!);
                await FullWait.RunAsync(delay, _Clock, _Linked.Token).ConfigureAwait(false);
            }
        }

        private void Finish(WorkloadState state, PerformanceSample sample)
        {
            Interlocked.Increment(ref _Completed);
            lock (_Lock)
            {
                if (!sample.Warmup) state.Finished++;
                if (sample.Succeeded)
                {
                    state.FailuresInARow = 0;
                    return;
                }
                state.FailuresInARow++;
                if (_Request.StopAfterFailures < 1 || state.FailuresInARow < _Request.StopAfterFailures || state.Stopped != null || _Stop != null) return;
                state.Stopped = PerformanceMessages.FailuresInARow(state.FailuresInARow, !_AnySuccess, sample.Error);
                if (!_AnySuccess) _Stop ??= state.Stopped;
            }
        }

        private bool NotReached()
        {
            lock (_Lock) return _Stop?.Code == ReportMessageCodes.EndpointNotReached;
        }

        // Attempts that ran at the same time count once: a server that restarts refuses all of them in the same moment.
        private void NoteReached(SubjectException? failure, PerformanceSample sample, int retries)
        {
            lock (_Lock)
            {
                if (failure == null || !failure.Unreachable)
                {
                    _Answered = true;
                    _UnreachableInARow = 0;
                    return;
                }
                if (sample.StartOffsetMs < _UnreachableEndMs) return;
                _UnreachableEndMs = sample.EndOffsetMs;
                _UnreachableInARow++;
                int most = _Answered ? Math.Max(_Request.StopAfterUnreachable, 2 * (retries + 1)) : _Request.StopAfterUnreachable;
                if (_Request.StopAfterUnreachable < 1 || _UnreachableInARow < most) return;
                _Stop ??= PerformanceMessages.NotReached(_UnreachableInARow, sample.Error);
            }
        }

        /// <summary>
        /// Send one attempt. An attempt that was not sent leaves the sample empty.
        /// </summary>
        private async Task<SubjectException?> AttemptAsync(WorkloadState state, PerformanceSample sample)
        {
            SubjectRequest request = Build(state.Plan, sample);
            double asked = Now();
            await state.Rate.WaitAsync(_Linked.Token).ConfigureAwait(false);
            double admitted = Now();
            using (IDisposable? lease = state.Plan.Concurrency > 1 && _Gate == null ? null : await LeaseAsync(true, state).ConfigureAwait(false))
            using (BudgetReservation? room = await _Budget.StartAsync(request, _Linked.Token).ConfigureAwait(false))
            {
                if (room == null)
                {
                    StopAtBudget();
                    return null;
                }
                SubjectException? failure = null;
                sample.StartOffsetMs = Now();
                if (!sample.Warmup) state.Began = true;
                sample.WaitMs = sample.StartOffsetMs - asked;
                _Run.Meter.Waited(sample.WaitMs);
                request.CaptureContent |= _Run.Scope.WantsBodies;
                using PerformanceRecorder recorded = new PerformanceRecorder(_Run, sample, request, _Subject.Info, state.Plan.OutputTokens, admitted - asked, (state.Lease ?? lease) as IConcurrencyLease);
                _Run.Meter.Enter();
                long sent = _Clock.GetTimestamp();
                try
                {
                    SubjectResponse response;
                    using (new BudgetFlow(room)) response = await _Subject.SendAsync(request, _Linked.Token).ConfigureAwait(false);
                    double elapsed = _Clock.GetElapsedTime(sent).TotalMilliseconds;
                    sample.EndOffsetMs = sample.StartOffsetMs + elapsed;
                    SampleBuilder.Succeed(sample, request, response, _Subject.Capabilities, elapsed, _Request.MinimumRateWindowMs);
                    _Budget.Settle(room, sample);
                    recorded.Succeeded(sample, response);
                    _Run.Meter.Done(TelemetryStatusEnum.Ok);
                    NoteReached(null, sample, 0);
                    lock (_Lock)
                    {
                        _AnySuccess = true;
                        if (!String.IsNullOrEmpty(response.ServedModel)) _ServedModel ??= response.ServedModel;
                    }
                }
                catch (SubjectException ex)
                {
                    failure = ex;
                }
                catch (OperationCanceledException) when (Stopped())
                {
                    lock (_Lock) state.Interrupted++;
                    recorded.Canceled();
                    _Run.Meter.Done(TelemetryStatusEnum.Canceled);
                    throw;
                }
                catch (OperationCanceledException ex)
                {
                    // The subject gave up by itself.
                    failure = new SubjectException("The request was canceled by the subject: " + ex.Message, ex, null, true) { Failure = SubjectFailureEnum.Timeout };
                }
                finally
                {
                    _Run.Meter.Leave();
                }
                if (failure != null)
                {
                    double elapsed = _Clock.GetElapsedTime(sent).TotalMilliseconds;
                    sample.EndOffsetMs = sample.StartOffsetMs + elapsed;
                    SampleBuilder.Fail(sample, failure, SecretScrubber.Scrub(failure.Message, _Secrets), elapsed);
                    NoteReached(failure, sample, state.Plan.Settings.Values.MaxRetries ?? 0);
                    bool again = failure.IsTransient && sample.Attempt <= (state.Plan.Settings.Values.MaxRetries ?? 0) && !NotReached();
                    recorded.Failed(sample, failure, again ? RetryDelay(state, sample, failure) : null);
                    if (!again) _Run.Meter.Done(TelemetryStatusEnum.Error);
                }
                if (_Request.RedactEndpoint && sample.Exchange != null) sample.Exchange.Host = "***";
                lock (_Lock) _Samples.Add(sample);
                return failure;
            }
        }

        private SubjectRequest Build(PlannedWorkload w, PerformanceSample s)
        {
            RunSettings v = w.Settings.Values;
            string key = w.Name + "/" + (s.Warmup ? "warmup" : "measured") + "/" + PerformancePlanner.Text(s.Client) + "/" + PerformancePlanner.Text(s.Iteration) + "/" + PerformancePlanner.Text(s.Attempt);
            string prompt = w.SharedPrompt
                ? PerformancePrompts.Shared(_Seed, w.Name, key, w.InputTokens, w.OutputTokens)
                : PerformancePrompts.Unique(_Seed, key, w.InputTokens, w.OutputTokens);
            return new SubjectRequest
            {
                Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = prompt } },
                Sampling = new SamplingSettings { Temperature = v.Temperature, TopP = v.TopP, MaxTokens = w.OutputTokens, ReasoningEffort = v.ReasoningEffort, Seed = v.SamplingSeed },
                Streaming = v.Streaming == "on" ? StreamingModeEnum.On : v.Streaming == "off" ? StreamingModeEnum.Off : StreamingModeEnum.Auto,
                AttemptTimeoutSeconds = v.AttemptTimeoutSeconds,
                FirstOutputTimeoutSeconds = v.FirstOutputTimeoutSeconds,
                IdleTimeoutSeconds = v.IdleTimeoutSeconds,
                CaptureContent = v.CaptureContent ?? v.TelemetryLevel == "full",
                Context = new RequestContext { Purpose = RequestPurposeEnum.Performance, Warmup = s.Warmup, RunId = _Request.RunId, CaseKey = RequestContext.KeyOf(_Request.RunId, w.Name), Trial = s.Iteration, Labels = _Request.Labels }
            };
        }

        private TimeSpan RetryDelay(WorkloadState state, PerformanceSample sample, SubjectException failure)
        {
            if (failure.RetryAfter != null && failure.RetryAfter.Value > TimeSpan.Zero)
                return TimeSpan.FromMilliseconds(Math.Min(failure.RetryAfter.Value.TotalMilliseconds, _LongestServerDelayMs));
            double first = state.Plan.Settings.Values.RetryBaseDelayMs ?? 0;
            // Spread out, so that clients that failed together do not return together.
            double jitter = SeededRandom.From(_Seed, "retry", sample.Workload, PerformancePlanner.Text(sample.Client), PerformancePlanner.Text(sample.Iteration), PerformancePlanner.Text(sample.Attempt)).NextDouble();
            return TimeSpan.FromMilliseconds(Math.Min(first * Math.Pow(2, sample.Attempt - 1) * (0.5 + jitter), _LongestRetryDelayMs));
        }

        private List<PerformanceSample> Ordered()
        {
            List<string> order = _Plan.Workloads.Select(w => w.Name).ToList();
            lock (_Lock)
            {
                return _Samples.OrderBy(s => order.IndexOf(s.Workload)).ThenBy(s => s.Warmup ? 0 : 1).ThenBy(s => s.Iteration).ThenBy(s => s.Client).ThenBy(s => s.Attempt).ToList();
            }
        }
    }
}
