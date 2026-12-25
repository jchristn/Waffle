namespace Waffle.Performance
{
    using System;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Records one attempt of a performance step: the sample with its workload, the request below it and the attempt with
    /// the content. All three take their figures from the measured sample.
    /// </summary>
    internal sealed class PerformanceRecorder : IDisposable
    {
        private readonly TelemetryScope<PerformanceSampleTelemetry> _Sample;
        private readonly TelemetryScope<RequestTelemetry> _Request;
        private readonly TelemetryScope<AttemptTelemetry> _Attempt;

        internal PerformanceRecorder(StepRun run, PerformanceSample sample, SubjectRequest request, SubjectInfo info, int outputTokens, double rateWaitMs, IConcurrencyLease? held)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(sample);
            ArgumentNullException.ThrowIfNull(request);
            double lease = Math.Max(0, sample.WaitMs - rateWaitMs);
            _Sample = run.Scope.Begin(new PerformanceSampleTelemetry
            {
                Probe = sample.Probe,
                Workload = sample.Workload,
                Repetition = sample.Iteration,
                Warmup = sample.Warmup,
                Number = sample.Attempt,
                TargetInputTokens = sample.TargetInputTokens,
                TargetOutputTokens = outputTokens,
                Concurrency = sample.Concurrency,
                RateLimitWaitMs = rateWaitMs,
                LimiterWaitMs = lease,
                Exclusive = held?.Exclusive
            });
            if (held?.Exclusive == null) _Sample.Record.SetMissing(held == null ? TelemetryMissingEnum.NotApplicable : TelemetryMissingEnum.NotMeasuredBySubject, "exclusive");
            _Request = _Sample.Begin(RequestMapper.From(request, info, RequestPurposeEnum.Performance));
            _Attempt = _Request.Begin(new AttemptTelemetry { Number = sample.Attempt, RateLimitWaitMs = rateWaitMs, LimiterWaitMs = lease });
        }

        internal void Succeeded(PerformanceSample sample, SubjectResponse response)
        {
            ArgumentNullException.ThrowIfNull(sample);
            ArgumentNullException.ThrowIfNull(response);
            foreach (AttemptTelemetry a in new[] { _Attempt.Record, _Sample.Record })
            {
                RequestMapper.Succeeded(a, response);
                if (sample.InputTokensSource == TokenCountSourceEnum.Estimated || sample.OutputTokensSource == TokenCountSourceEnum.Estimated)
                    RequestMapper.Estimated(a, sample.InputTokens ?? 0, sample.OutputTokens ?? 0);
                a.OutputTokensPerSecond = sample.OutputTokensPerSecond;
                a.EndToEndTokensPerSecond = sample.EndToEndTokensPerSecond;
                // The step gives no rate for output that arrived too quickly to measure, and neither does the record.
                if (a.OutputTokensPerSecond == null) a.SetMissing(a.Streamed == false ? TelemetryMissingEnum.EndpointDidNotStream : TelemetryMissingEnum.NotApplicable, "outputTokensPerSecond");
                if (a.EndToEndTokensPerSecond == null) a.SetMissing(TelemetryMissingEnum.NotApplicable, "endToEndTokensPerSecond");
                a.DurationMs = sample.EndOffsetMs - sample.StartOffsetMs;
            }
            _Sample.Record.ActualInputTokens = sample.InputTokens;
            _Attempt.End();
            _Request.End();
            WithoutContent();
            _Sample.End();
        }

        internal void Failed(PerformanceSample sample, SubjectException exception, TimeSpan? retryDelay)
        {
            ArgumentNullException.ThrowIfNull(sample);
            ArgumentNullException.ThrowIfNull(exception);
            foreach (AttemptTelemetry a in new[] { _Attempt.Record, _Sample.Record })
            {
                a.DurationMs = sample.EndOffsetMs - sample.StartOffsetMs;
                if (retryDelay != null) RequestMapper.Retried(a, retryDelay.Value);
            }
            _Attempt.Fail(exception);
            _Request.Fail(exception);
            _Sample.Record.SetMissing(TelemetryMissingEnum.NoResponse, "actualInputTokens");
            RequestMapper.Failed(_Sample.Record, exception);
            WithoutContent();
            // The attempt below has already written the event for the retry.
            _Sample.Fail(exception);
        }

        internal void Canceled()
        {
            RequestMapper.Canceled(_Attempt.Record, "canceled");
            _Attempt.End(TelemetryStatusEnum.Canceled);
            _Request.End(TelemetryStatusEnum.Canceled);
            RequestMapper.Canceled(_Sample.Record, "canceled");
            _Sample.Record.SetMissing(TelemetryMissingEnum.NoResponse, "actualInputTokens");
            _Sample.End(TelemetryStatusEnum.Canceled);
        }

        public void Dispose()
        {
            _Attempt.Dispose();
            _Request.Dispose();
            _Sample.Dispose();
        }

        // The attempt keeps the content; once is enough.
        private void WithoutContent()
        {
            PerformanceSampleTelemetry s = _Sample.Record;
            s.RequestBody = null;
            s.ResponseBody = null;
            s.Reasoning = null;
            s.Parts = null;
            s.SetMissing(TelemetryMissingEnum.OnRequest, "requestBody", "responseBody", "reasoning", "parts");
        }
    }
}
