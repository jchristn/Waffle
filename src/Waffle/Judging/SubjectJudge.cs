namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// A judge backed by its own subject (never the model under test): temperature 0, fixed rubric prompt
    /// (JudgePrompts), verdict read from the "VERDICT: PASS|FAIL" line. Transient subject errors and unparseable
    /// replies are retried up to JudgeOptions.MaxRetries times with a short backoff. Thread safe.
    /// </summary>
    public class SubjectJudge : IJudge, IDisposable, ISecretHolder
    {
        private int _RetryBaseDelayMs = 500;

        private readonly ISubject _Subject;
        private readonly JudgeOptions _Options;
        private long _Requests = 0;
        private bool _Disposed = false;

        /// <inheritdoc />
        public ReportJudge Info { get; } = new ReportJudge();

        /// <inheritdoc />
        public long Requests
        {
            get { return Interlocked.Read(ref _Requests); }
        }

        /// <inheritdoc />
        public PricingSettings? Pricing
        {
            get { return _Options.Pricing; }
        }

        IEnumerable<string> ISecretHolder.SecretValues
        {
            get { return (_Subject as ISecretHolder)?.SecretValues ?? new List<string>(); }
        }

        /// <summary>
        /// Whether the judge's subject passes a sampling seed on.
        /// </summary>
        internal bool HonorsSeed
        {
            get { return _Subject.Capabilities.SamplingSeed; }
        }

        /// <summary>
        /// Delay before the first retry in milliseconds; doubles on each retry. Default 500, minimum 0.
        /// Minimum 0, maximum 60000.
        /// </summary>
        public int RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Instantiate the judge.
        /// </summary>
        /// <param name="subject">Judge subject. Not null. Disposed with the judge.</param>
        /// <param name="options">Options, or null for defaults.</param>
        /// <exception cref="ArgumentNullException">Subject is null.</exception>
        public SubjectJudge(ISubject subject, JudgeOptions? options)
        {
            ArgumentNullException.ThrowIfNull(subject);
            _Subject = subject;
            _Options = options ?? new JudgeOptions();
            Info.Model = subject.Info.Model;
            Info.Provider = subject.Info.Provider;
            Info.Endpoint = subject.Info.Endpoint;
            Info.Family = _Options.Family ?? ModelFamily.Detect(subject.Info.Model);
            Info.Kappa = _Options.Kappa;
            string? subjectFamily = _Options.SubjectFamily ?? ModelFamily.Detect(_Options.SubjectModel);
            if (Info.Family != null && subjectFamily != null && String.Equals(Info.Family, subjectFamily, StringComparison.OrdinalIgnoreCase))
                Info.Warnings.Add("The judge is from the same model family (" + Info.Family + ") as the subject; judged checks may favor the subject.");
            if (Info.Kappa == null) Info.Warnings.Add("The judge is uncalibrated; judged checks cannot reach Medium confidence.");
        }

        /// <inheritdoc />
        public async Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (_Disposed) throw new ObjectDisposedException(nameof(SubjectJudge));
            RequestPolicy? policy = request.Policy;
            SamplingSettings? chosen = policy?.JudgeSampling;
            SamplingSettings sampling = new SamplingSettings
            {
                Temperature = chosen?.Temperature ?? (_Subject.Capabilities.Sampling ? 0 : null),
                TopP = chosen?.TopP,
                MaxTokens = chosen?.MaxTokens ?? _Options.MaxTokens,
                ReasoningEffort = chosen?.ReasoningEffort,
                Seed = chosen?.Seed
            };
            int budget = sampling.MaxTokens.Value;
            SubjectRequest sr = new SubjectRequest
            {
                System = JudgePrompts.System,
                Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = JudgePrompts.Build(request) } },
                Sampling = sampling,
                Context = (request.Origin ?? new RequestContext()).ForJudge()
            };
            policy?.Apply(sr);
            JudgeVoteTelemetry? vote = TelemetryScope.Current.Record as JudgeVoteTelemetry;
            if (vote != null)
            {
                vote.Prompt = sr.Messages[0].Content;
                vote.ParseFailures = 0;
            }
            sr.CaptureContent |= TelemetryScope.Current.WantsBodies;

            string lastProblem = "";
            int attempts = (policy?.MaxRetries ?? _Options.MaxRetries) + 1;
            int baseDelay = policy?.RetryBaseDelayMs ?? RetryBaseDelayMs;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                int delay = attempt + 1 < attempts ? (int)Math.Min((long)baseDelay << Math.Min(attempt, 10), 600000) : 0;
                AttemptMeasurement m = new AttemptMeasurement { Purpose = RequestPurposeEnum.Judge, Round = request.Vote, Number = attempt + 1 };
                SubjectResponse? response = null;
                SubjectException? failure = null;
                using (TelemetryScope<RequestTelemetry> sent = TelemetryScope.Current.Begin(RequestMapper.From(sr, _Subject.Info, RequestPurposeEnum.Judge)))
                using (IDisposable? place = policy?.Pacer == null ? null : await policy.Pacer.AdmitAsync(m, token).ConfigureAwait(false))
                using (BudgetReservation? room = request.Allowance == null ? null : await RoomAsync(request.Allowance, sr, m, sent, token).ConfigureAwait(false))
                using (TelemetryScope<AttemptTelemetry> tried = sent.Begin(AttemptRecorder.Start(m)))
                {
                    Interlocked.Increment(ref _Requests);
                    m.StartedUtc = DateTime.UtcNow;
                    long start = Stopwatch.GetTimestamp();
                    try
                    {
                        response = await AttemptLimit.RunAsync(t => _Subject.SendAsync(sr, t), _Subject.Capabilities, sr.AttemptTimeoutSeconds, token).ConfigureAwait(false);
                    }
                    catch (SubjectException ex)
                    {
                        failure = ex;
                    }
                    catch (OperationCanceledException)
                    {
                        m.Canceled = true;
                        m.Error = "canceled";
                        m.DurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        AttemptRecorder.Finish(tried, m, null, false);
                        sent.End(TelemetryStatusEnum.Canceled);
                        throw;
                    }
                    finally
                    {
                        m.DurationMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    }
                    if (failure != null)
                    {
                        m.Error = failure.Message;
                        m.Failure = failure.Failure;
                        m.Exchange = failure.Exchange;
                        m.RetryDelayMs = failure.IsTransient ? delay : 0;
                        AttemptRecorder.Finish(tried, m, failure, failure.IsTransient && attempt + 1 < attempts);
                        sent.Fail(failure);
                    }
                    else
                    {
                        room?.Settle(InputTokens(response!, sr), OutputTokens(response!));
                        RequestMapper.Succeeded(tried.Record, response!);
                        AttemptRecorder.Finish(tried, m, null, false);
                        sent.End();
                    }
                }
                if (failure != null)
                {
                    request.AttemptEnded?.Invoke(m);
                    if (!failure.IsTransient) throw new JudgeException("The judge request failed: " + failure.Message, failure);
                    lastProblem = failure.Message;
                    if (delay > 0) await Task.Delay(delay, token).ConfigureAwait(false);
                    continue;
                }
                m.Exchange = response!.Exchange;
                m.FinishReason = response.FinishReason;
                m.ServedModel = response.ServedModel;
                m.InputTokens = InputTokens(response, sr);
                m.OutputTokens = OutputTokens(response);
                m.TokensEstimated = response.Usage == null;
                m.CostUsd = RunBudget.Cost(m.InputTokens, m.OutputTokens, _Options.Pricing.InputPerMillionTokens, _Options.Pricing.OutputPerMillionTokens);
                string raw = response.Content ?? "";
                if (vote != null) vote.RawReply = raw;
                string? verdict = ResponseText.ExtractAnswer(raw, "VERDICT");
                string v = ResponseText.Normalize(verdict);
                if (v.StartsWith("pass", StringComparison.Ordinal) || v.StartsWith("fail", StringComparison.Ordinal))
                {
                    request.AttemptEnded?.Invoke(m);
                    return new JudgeVerdict
                    {
                        Passed = v.StartsWith("pass", StringComparison.Ordinal),
                        Evidence = ResponseText.Evidence(ResponseText.ExtractAnswer(raw, "EVIDENCE") ?? ""),
                        Raw = raw.Length > 1000 ? raw.Substring(0, 1000) : raw
                    };
                }
                if (vote != null) vote.ParseFailures++;
                if (String.IsNullOrWhiteSpace(raw))
                {
                    // Reasoning models can spend the whole budget before writing any content: give the next attempt more room.
                    lastProblem = "empty reply (the judge may have used its whole budget of " + sampling.MaxTokens + " tokens on reasoning)";
                    sampling.MaxTokens = Math.Min(budget * 2, Math.Max(budget, 32768));
                    budget = sampling.MaxTokens.Value;
                }
                else
                {
                    lastProblem = "unparseable verdict: " + ResponseText.Evidence(raw);
                }
                m.Error = lastProblem;
                m.RetryDelayMs = delay;
                request.AttemptEnded?.Invoke(m);
                if (delay > 0) await Task.Delay(delay, token).ConfigureAwait(false);
            }
            throw new JudgeException("The judge gave no verdict after " + attempts + " attempt(s): " + lastProblem);
        }

        // The request keeps its place while it waits for room. The requests that it waits for have theirs.
        private async Task<BudgetReservation> RoomAsync(JudgeAllowance allowance, SubjectRequest request, AttemptMeasurement m, TelemetryScope<RequestTelemetry> sent, CancellationToken token)
        {
            long asked = Stopwatch.GetTimestamp();
            try
            {
                return await allowance.ReserveAsync(RequestGateway.EstimateTokens(request), request.Sampling.MaxTokens, Pricing, token).ConfigureAwait(false);
            }
            catch (JudgeLimitException ex)
            {
                sent.Record.RefusedBy = allowance.RefusedBy;
                sent.Fail(ex);
                throw;
            }
            finally
            {
                m.LimiterWaitMs += Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
            }
        }

        private static long InputTokens(SubjectResponse response, SubjectRequest request)
        {
            return response.Usage?.InputTokens ?? RequestGateway.EstimateTokens(request);
        }

        private static long OutputTokens(SubjectResponse response)
        {
            return response.Usage?.OutputTokens ?? RequestGateway.EstimateTokens(response.Content);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose the judge subject.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing) _Subject.Dispose();
            _Disposed = true;
        }
    }
}
