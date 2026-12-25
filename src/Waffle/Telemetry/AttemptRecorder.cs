namespace Waffle.Telemetry
{
    using System;
    using Waffle.Exceptions;
    using Waffle.Execution;

    /// <summary>
    /// Turns the measurement of an attempt into its record, so that events and telemetry never state two different values.
    /// </summary>
    internal static class AttemptRecorder
    {
        internal static AttemptTelemetry Start(AttemptMeasurement measured)
        {
            ArgumentNullException.ThrowIfNull(measured);
            return new AttemptTelemetry { Number = measured.Number, LimiterWaitMs = measured.LimiterWaitMs, RateLimitWaitMs = measured.RateLimitWaitMs };
        }

        /// <summary>
        /// End the record of an attempt. For one that succeeded the caller has already described the response.
        /// </summary>
        internal static void Finish(TelemetryScope<AttemptTelemetry> tried, AttemptMeasurement measured, SubjectException? failure, bool retry)
        {
            ArgumentNullException.ThrowIfNull(tried);
            ArgumentNullException.ThrowIfNull(measured);
            if (!tried.Recording) return;
            tried.Record.DurationMs = measured.DurationMs;
            if (measured.TokensEstimated) RequestMapper.Estimated(tried.Record, measured.InputTokens, measured.OutputTokens);
            if (failure != null)
            {
                if (retry) RequestMapper.Retried(tried.Record, TimeSpan.FromMilliseconds(measured.RetryDelayMs));
                if ((tried.Parent?.Record as RequestTelemetry)?.ToolDefinitions == null) tried.Record.SetMissing(TelemetryMissingEnum.NotApplicable, "statusCode");
                tried.Fail(failure);
            }
            else if (measured.Canceled)
            {
                RequestMapper.Canceled(tried.Record, measured.Error);
                tried.End(TelemetryStatusEnum.Canceled);
            }
            else tried.End();
        }
    }
}
