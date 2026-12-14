namespace Waffle.Execution
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hashing;
    using Waffle.Subjects;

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

        /// <summary>
        /// Called on every retry with a message (no secrets).
        /// </summary>
        public Action<string>? OnRetry { get; set; } = null;

        /// <summary>
        /// Called when the budget trips.
        /// </summary>
        public Action? OnBudgetExceeded { get; set; } = null;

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
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, TrialCounters counters, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(counters);
            int attempt = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                await _Limiter.WaitAsync(token).ConfigureAwait(false);
                counters.Requests++;
                try
                {
                    SubjectResponse response = await _Subject.SendAsync(request, token).ConfigureAwait(false);
                    long input;
                    long output;
                    if (response.Usage != null)
                    {
                        input = response.Usage.InputTokens;
                        output = response.Usage.OutputTokens;
                    }
                    else
                    {
                        input = EstimateTokens(request);
                        output = EstimateTokens(response.Content) + response.ToolCalls.Sum(c => EstimateTokens(c.ArgumentsJson) + 4);
                        counters.Estimated = true;
                        Interlocked.Exchange(ref _TokensEstimated, 1);
                    }
                    counters.InputTokens += input;
                    counters.OutputTokens += output;
                    if (_Budget.Add(input, output)) OnBudgetExceeded?.Invoke();
                    if (!String.IsNullOrEmpty(response.ServedModel))
                    {
                        lock (_Lock)
                        {
                            if (_ServedModel == null) _ServedModel = response.ServedModel;
                        }
                    }
                    return response;
                }
                catch (SubjectException ex) when (ex.IsTransient && attempt < _MaxRetries && !token.IsCancellationRequested)
                {
                    attempt++;
                    counters.Retries++;
                    TimeSpan delay = BackoffDelay(attempt, ex.RetryAfter);
                    OnRetry?.Invoke("retry " + attempt + " of " + _MaxRetries + " after " + ex.Message);
                    if (delay > TimeSpan.Zero) await Task.Delay(delay, token).ConfigureAwait(false);
                }
            }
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
        public async Task<EpisodeResult> RunEpisodeAsync(IEpisodeSubject subject, EpisodeRequest request, TrialCounters counters, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(counters);
            int attempt = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                await _Limiter.WaitAsync(token).ConfigureAwait(false);
                counters.Requests++;
                try
                {
                    EpisodeResult result = await subject.RunEpisodeAsync(request, token).ConfigureAwait(false);
                    long input;
                    long output;
                    if (result.Usage != null)
                    {
                        input = result.Usage.InputTokens;
                        output = result.Usage.OutputTokens;
                    }
                    else
                    {
                        input = EstimateTokens(request.Prompt) + EstimateTokens(request.System);
                        output = EstimateTokens(result.FinalMessage);
                        counters.Estimated = true;
                        Interlocked.Exchange(ref _TokensEstimated, 1);
                    }
                    counters.InputTokens += input;
                    counters.OutputTokens += output;
                    if (_Budget.Add(input, output)) OnBudgetExceeded?.Invoke();
                    if (!String.IsNullOrEmpty(result.ServedModel))
                    {
                        lock (_Lock)
                        {
                            if (_ServedModel == null) _ServedModel = result.ServedModel;
                        }
                    }
                    return result;
                }
                catch (SubjectException ex) when (ex.IsTransient && attempt < _MaxRetries && !token.IsCancellationRequested)
                {
                    attempt++;
                    counters.Retries++;
                    OnRetry?.Invoke("retry " + attempt + " of " + _MaxRetries + " after " + ex.Message);
                    TimeSpan delay = BackoffDelay(attempt, ex.RetryAfter);
                    if (delay > TimeSpan.Zero) await Task.Delay(delay, token).ConfigureAwait(false);
                }
            }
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
            long n = EstimateTokens(request.System);
            foreach (ChatMessage m in request.Messages)
            {
                n += EstimateTokens(m.Content) + 4;
                if (m.ToolCalls != null) n += m.ToolCalls.Sum(c => EstimateTokens(c.ArgumentsJson) + 4);
            }
            foreach (ToolDefinition t in request.Tools) n += EstimateTokens(t.Description) + EstimateTokens(t.ParametersSchemaJson);
            return n;
        }

        private TimeSpan BackoffDelay(int attempt, TimeSpan? retryAfter)
        {
            if (retryAfter != null && retryAfter.Value > TimeSpan.Zero) return retryAfter.Value > TimeSpan.FromMinutes(2) ? TimeSpan.FromMinutes(2) : retryAfter.Value;
            if (_BaseDelayMs == 0) return TimeSpan.Zero;
            double exp = _BaseDelayMs * Math.Pow(2, attempt - 1);
            double jitter;
            lock (_Lock) jitter = _Jitter.NextDouble();
            double ms = Math.Min(exp * (0.5 + jitter), 60000);
            return TimeSpan.FromMilliseconds(ms);
        }
    }
}
