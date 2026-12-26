namespace Waffle.Execution
{
    using System;
    using System.Diagnostics;
    using System.Linq;
    using System.Runtime.ExceptionServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hashing;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Sends requests to the subject with rate limiting, retries with exponential backoff and jitter, usage
    /// accounting and budget checks. Thread safe.
    /// </summary>
    public class RequestGateway
    {
        private readonly ISubject _Subject;
        private readonly RateLimiter _Limiter;
        private readonly RunBudget _Budget;
        private readonly int _MaxRetries;
        private readonly int _BaseDelayMs;
        private readonly object _Lock = new object();
        private readonly SeededRandom _Jitter = new SeededRandom((ulong)DateTime.UtcNow.Ticks);
        private string? _ServedModel = null;
        private int _TokensEstimated = 0;
        private long _Answers = 0;
        private long _EmptyAnswers = 0;

        /// <summary>
        /// Called on every retry with a message (no secrets).
        /// </summary>
        public Action<string>? OnRetry { get; set; } = null;

        /// <summary>
        /// Called when the budget trips. May be called more than once.
        /// </summary>
        public Action? OnBudgetExceeded { get; set; } = null;

        /// <summary>
        /// Canceled when nothing new may be sent. Requests that wait for a place or a retry then give up; requests in flight
        /// go on, because they are paid for. Any value is valid.
        /// </summary>
        internal CancellationToken Stopping { get; set; } = CancellationToken.None;

        /// <summary>
        /// The subject.
        /// </summary>
        public ISubject Subject
        {
            get { return _Subject; }
        }

        /// <summary>
        /// The budget.
        /// </summary>
        public RunBudget Budget
        {
            get { return _Budget; }
        }

        /// <summary>
        /// First served model name reported by the subject, or null.
        /// </summary>
        public string? ServedModel
        {
            get
            {
                lock (_Lock) return _ServedModel;
            }
        }

        /// <summary>
        /// True when any token count was estimated.
        /// </summary>
        public bool TokensEstimated
        {
            get { return Volatile.Read(ref _TokensEstimated) == 1; }
        }

        // Answers of the subject, and how many of them had neither text nor a tool call.
        internal long Answers
        {
            get { return Interlocked.Read(ref _Answers); }
        }

        internal long EmptyAnswers
        {
            get { return Interlocked.Read(ref _EmptyAnswers); }
        }

        /// <summary>
        /// Instantiate the gateway.
        /// </summary>
        /// <param name="subject">Subject. Not null.</param>
        /// <param name="limiter">Rate limiter. Not null.</param>
        /// <param name="budget">Budget. Not null.</param>
        /// <param name="maxRetries">Retries for transient errors, 0 to 20.</param>
        /// <param name="baseDelayMs">Base backoff delay in milliseconds, 0 to 60000.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RequestGateway(ISubject subject, RateLimiter limiter, RunBudget budget, int maxRetries, int baseDelayMs)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(limiter);
            ArgumentNullException.ThrowIfNull(budget);
            _Subject = subject;
            _Limiter = limiter;
            _Budget = budget;
            _MaxRetries = Math.Clamp(maxRetries, 0, 20);
            _BaseDelayMs = Math.Clamp(baseDelayMs, 0, 60000);
        }

        /// <summary>
        /// Send a request with retries.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <param name="counters">Trial counters to update.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response.</returns>
        /// <exception cref="SubjectException">The request failed after its retries or with a non-transient error.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public Task<SubjectResponse> SendAsync(SubjectRequest request, TrialCounters counters, CancellationToken token)
        {
            return SendAsync(request, counters, null, token);
        }

        /// <summary>
        /// Send a request with retries under a policy.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="counters">Trial counters to update. Not null.</param>
        /// <param name="policy">Retries, time limits and pacing, or null for the gateway's own.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response.</returns>
        /// <exception cref="SubjectException">The request failed after its retries or with a non-transient error.</exception>
        /// <exception cref="OperationCanceledException">Canceled, or the budget has no room for the request.</exception>
        public Task<SubjectResponse> SendAsync(SubjectRequest request, TrialCounters counters, RequestPolicy? policy, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(counters);
            request.CaptureContent |= TelemetryScope.Current.WantsBodies;
            Func<CancellationToken, Task<BudgetReservation?>> reserve = t => _Budget.ReserveAsync(EstimateTokens(request), request.Sampling.MaxTokens ?? _Subject.Capabilities.DefaultMaxOutputTokens, false, t);
            return RequestAsync(reserve, t => _Subject.SendAsync(request, t), (response, m) =>
            {
                m.Exchange = response.Exchange;
                m.EmptyAnswer = response.IsEmpty;
                m.FinishReason = response.FinishReason;
                m.ServedModel = response.ServedModel;
                if (response.Usage != null)
                {
                    m.InputTokens = response.Usage.InputTokens;
                    m.OutputTokens = response.Usage.OutputTokens;
                    return;
                }
                m.InputTokens = EstimateTokens(request);
                m.OutputTokens = EstimateTokens(response.Content) + response.ToolCalls.Sum(c => EstimateTokens(c.ArgumentsJson) + 4);
                m.TokensEstimated = true;
            }, (response, a) => RequestMapper.Succeeded(a, response), RequestMapper.From(request, _Subject.Info, RequestPurposeEnum.Subject), counters, policy, token);
        }

        /// <summary>
        /// Run a harness episode with retries for transient errors.
        /// </summary>
        /// <param name="subject">Episode subject.</param>
        /// <param name="request">Episode request.</param>
        /// <param name="counters">Trial counters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Episode result.</returns>
        /// <exception cref="SubjectException">The episode failed.</exception>
        public Task<EpisodeResult> RunEpisodeAsync(IEpisodeSubject subject, EpisodeRequest request, TrialCounters counters, CancellationToken token)
        {
            return RunEpisodeAsync(subject, request, counters, null, token);
        }

        /// <summary>
        /// Run a harness episode with retries under a policy.
        /// </summary>
        /// <param name="subject">Episode subject. Not null.</param>
        /// <param name="request">Episode request. Not null.</param>
        /// <param name="counters">Trial counters. Not null.</param>
        /// <param name="policy">Retries, time limits and pacing, or null for the gateway's own.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Episode result.</returns>
        /// <exception cref="SubjectException">The episode failed.</exception>
        /// <exception cref="OperationCanceledException">Canceled, or the budget has no room for the request.</exception>
        public Task<EpisodeResult> RunEpisodeAsync(IEpisodeSubject subject, EpisodeRequest request, TrialCounters counters, RequestPolicy? policy, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(counters);
            Func<CancellationToken, Task<BudgetReservation?>> reserve = t => _Budget.ReserveAsync(EstimateTokens(request.Prompt) + EstimateTokens(request.System), request.Sampling.MaxTokens, true, t);
            return RequestAsync(reserve, t => EpisodeRecorder.RunAsync(subject, request, t), (result, m) =>
            {
                m.ServedModel = result.ServedModel;
                m.EmptyAnswer = String.IsNullOrWhiteSpace(result.FinalMessage) && (result.ToolCalls ?? 0) < 1;
                if (result.Usage != null)
                {
                    m.InputTokens = result.Usage.InputTokens;
                    m.OutputTokens = result.Usage.OutputTokens;
                    return;
                }
                m.InputTokens = EstimateTokens(request.Prompt) + EstimateTokens(request.System);
                m.OutputTokens = EstimateTokens(result.FinalMessage);
                m.TokensEstimated = true;
            }, (result, a) => RequestMapper.EpisodeSucceeded(a, result), RequestMapper.From(request, subject.Info), counters, policy, token);
        }

        /// <summary>
        /// Estimate tokens at four characters per token.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Estimate.</returns>
        public static long EstimateTokens(string? text)
        {
            if (String.IsNullOrEmpty(text)) return 0;
            return (text.Length + 3) / 4;
        }

        /// <summary>
        /// Estimate the input tokens of a request.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Estimate.</returns>
        public static long EstimateTokens(SubjectRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            long n = EstimateTokens(request.System);
            foreach (ChatMessage m in request.Messages)
            {
                n += EstimateTokens(m.Content) + 4;
                if (m.ToolCalls != null) n += m.ToolCalls.Sum(c => EstimateTokens(c.ArgumentsJson) + 4);
            }
            foreach (ToolDefinition t in request.Tools) n += EstimateTokens(t.Description) + EstimateTokens(t.ParametersSchemaJson);
            return n;
        }

        private async Task<T> RequestAsync<T>(Func<CancellationToken, Task<BudgetReservation?>> reserve, Func<CancellationToken, Task<T>> send, Action<T, AttemptMeasurement> read, Action<T, AttemptTelemetry> describe, RequestTelemetry request, TrialCounters counters, RequestPolicy? policy, CancellationToken token)
        {
            using (TelemetryScope<RequestTelemetry> sent = TelemetryScope.Current.Begin(request))
            {
                try
                {
                    T ret = await AttemptAsync(reserve, send, read, describe, sent.Record, counters, policy, token).ConfigureAwait(false);
                    sent.End();
                    return ret;
                }
                catch (Exception ex)
                {
                    sent.Fail(ex);
                    throw;
                }
            }
        }

        private async Task<T> AttemptAsync<T>(Func<CancellationToken, Task<BudgetReservation?>> reserve, Func<CancellationToken, Task<T>> send, Action<T, AttemptMeasurement> read, Action<T, AttemptTelemetry> describe, RequestTelemetry request, TrialCounters counters, RequestPolicy? policy, CancellationToken token)
        {
            int maxRetries = policy?.MaxRetries ?? _MaxRetries;
            int attempt = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                AttemptMeasurement m = new AttemptMeasurement { Purpose = RequestPurposeEnum.Subject, Session = counters.Session, Turn = counters.Turn, Round = counters.Round, Number = attempt + 1 };
                SubjectException? failure = null;
                T? result = default;
                bool retry = false;
                TimeSpan delay = TimeSpan.Zero;
                using (IDisposable? place = await AdmitAsync(m, request, counters, policy, token).ConfigureAwait(false))
                using (BudgetReservation? room = await RoomAsync(reserve, m, counters, token).ConfigureAwait(false))
                {
                    if (room == null)
                    {
                        request.RefusedBy = _Budget.RefusedBy;
                        OnBudgetExceeded?.Invoke();
                        throw new OperationCanceledException("The request was not sent: " + _Budget.Reason() + ".");
                    }
                    counters.Requests++;
                    using (TelemetryScope<AttemptTelemetry> tried = TelemetryScope.Current.Begin(AttemptRecorder.Start(m)))
                    {
                        m.StartedUtc = DateTime.UtcNow;
                        long start = Stopwatch.GetTimestamp();
                        try
                        {
                            using (new BudgetFlow(room)) result = await AttemptLimit.RunAsync(send, _Subject.Capabilities, policy?.AttemptTimeoutSeconds, token).ConfigureAwait(false);
                            read(result, m);
                            room.Settle(m.InputTokens, m.OutputTokens);
                        }
                        catch (SubjectException ex)
                        {
                            failure = ex;
                            m.Error = ex.Message;
                            m.Failure = ex.Failure;
                            m.Exchange = ex.Exchange;
                        }
                        catch (OperationCanceledException)
                        {
                            m.Canceled = true;
                            m.Error = "canceled";
                        }
                        m.DurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        if (failure != null && failure.IsTransient && attempt < maxRetries && !token.IsCancellationRequested)
                        {
                            retry = true;
                            delay = BackoffDelay(attempt + 1, policy?.RetryBaseDelayMs ?? _BaseDelayMs, failure.RetryAfter);
                            m.RetryDelayMs = delay.TotalMilliseconds;
                        }
                        if (failure == null && !m.Canceled) describe(result!, tried.Record);
                        AttemptRecorder.Finish(tried, m, failure, retry);
                    }
                }
                if (m.Canceled)
                {
                    await counters.RecordAsync(m).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    throw new OperationCanceledException("The subject canceled the request.");
                }
                if (failure == null)
                {
                    counters.InputTokens = Guard.Add(counters.InputTokens, m.InputTokens);
                    counters.OutputTokens = Guard.Add(counters.OutputTokens, m.OutputTokens);
                    NoteAnswers(1, m.EmptyAnswer ? 1 : 0);
                    if (m.TokensEstimated)
                    {
                        counters.Estimated = true;
                        Interlocked.Exchange(ref _TokensEstimated, 1);
                    }
                    if (!String.IsNullOrEmpty(m.ServedModel)) NoteServedModel(m.ServedModel);
                    await counters.RecordAsync(m).ConfigureAwait(false);
                    if (_Budget.Exceeded) OnBudgetExceeded?.Invoke();
                    return result!;
                }
                await RecordFailureAsync(counters, m, retry).ConfigureAwait(false);
                if (!retry) ExceptionDispatchInfo.Throw(failure);
                attempt++;
                _Budget.AddRetries(1);
                string message = "retry " + attempt + " of " + maxRetries + " after " + failure.Message;
                OnRetry?.Invoke(message);
                counters.Retrying?.Invoke(new TrialEvent { Message = message, Attempt = attempt, MaxRetries = maxRetries, Error = failure.Message, Failure = m.Failure });
                if (delay <= TimeSpan.Zero) continue;
                using (CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(token, Stopping)) await FullWait.RunAsync(delay, TimeProvider.System, wait.Token).ConfigureAwait(false);
            }
        }

        private static async Task RecordFailureAsync(TrialCounters counters, AttemptMeasurement m, bool retry)
        {
            if (retry) counters.Retries++;
            await counters.RecordAsync(m).ConfigureAwait(false);
        }

        private async Task<IDisposable?> AdmitAsync(AttemptMeasurement m, RequestTelemetry request, TrialCounters counters, RequestPolicy? policy, CancellationToken token)
        {
            counters.Clock?.Pause();
            try
            {
                using (CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(token, Stopping))
                {
                    if (policy?.Pacer != null) return await policy.Pacer.AdmitAsync(m, wait.Token).ConfigureAwait(false);
                    long asked = Stopwatch.GetTimestamp();
                    await _Limiter.WaitAsync(wait.Token).ConfigureAwait(false);
                    m.RateLimitWaitMs += Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                    return null;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The limiter belongs to the host, which says no with an exception of its own.
                request.RefusedBy = RequestRefusals.Limiter;
                throw;
            }
            finally
            {
                counters.Clock?.Resume();
            }
        }

        // Waiting for room in a budget is not the time of the subject, and it ends when nothing new may be sent. The request
        // keeps its place meanwhile: the requests it waits for have theirs, so they never wait for it.
        private async Task<BudgetReservation?> RoomAsync(Func<CancellationToken, Task<BudgetReservation?>> reserve, AttemptMeasurement m, TrialCounters counters, CancellationToken token)
        {
            long asked = Stopwatch.GetTimestamp();
            counters.Clock?.Pause();
            try
            {
                using (CancellationTokenSource wait = CancellationTokenSource.CreateLinkedTokenSource(token, Stopping)) return await reserve(wait.Token).ConfigureAwait(false);
            }
            finally
            {
                counters.Clock?.Resume();
                m.LimiterWaitMs += Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
            }
        }

        internal void NoteServedModel(string model)
        {
            lock (_Lock) _ServedModel ??= model;
        }

        internal void NoteAnswers(long answers, long empty)
        {
            Interlocked.Add(ref _Answers, Guard.AtLeastZero(answers));
            Interlocked.Add(ref _EmptyAnswers, Guard.AtLeastZero(empty));
        }

        internal void NoteEstimated()
        {
            Interlocked.Exchange(ref _TokensEstimated, 1);
        }

        private TimeSpan BackoffDelay(int attempt, int baseDelayMs, TimeSpan? retryAfter)
        {
            if (retryAfter != null && retryAfter.Value > TimeSpan.Zero) return retryAfter.Value > TimeSpan.FromMinutes(2) ? TimeSpan.FromMinutes(2) : retryAfter.Value;
            if (baseDelayMs == 0) return TimeSpan.Zero;
            double exp = baseDelayMs * Math.Pow(2, attempt - 1);
            double jitter;
            lock (_Lock) jitter = _Jitter.NextDouble();
            double ms = Math.Min(exp * (0.5 + jitter), 60000);
            return TimeSpan.FromMilliseconds(ms);
        }
    }
}
