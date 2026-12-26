namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// Divides the duration of a trial into parts that add up to it: queue, setup, waits before and between requests, the
    /// model's responses, tools, grading, cleanup and the rest. Thread safe (stateless).
    /// </summary>
    internal static class TrialTimes
    {
        /// <summary>
        /// Fill in the parts. The queue, setup, tool, grading and cleanup times and the time of the model must be there already.
        /// </summary>
        internal static void Fill(TrialTelemetry r, TelemetryTotals t)
        {
            ArgumentNullException.ThrowIfNull(r);
            ArgumentNullException.ThrowIfNull(t);
            r.RequestWaitMs ??= t.Stage(TelemetryStageEnum.RequestWait) ?? 0;
            r.RetryWaitMs ??= t.Stage(TelemetryStageEnum.RetryWait) ?? 0;
            r.FirstOutputWaitMs ??= t.FirstOutputWait;
            r.GeneratingMs ??= t.Generating;
            r.ResponseMs ??= Math.Max(0, (r.ModelMs ?? 0) - (r.FirstOutputWaitMs ?? 0) - (r.GeneratingMs ?? 0));
            if (r.FirstOutputWaitMs == null || r.GeneratingMs == null) AttemptMath.Explain(r, t.Undivided ?? TelemetryMissingEnum.NotApplicable, "firstOutputWaitMs", "generatingMs");
            if (r.DurationMs == null)
            {
                AttemptMath.Explain(r, TelemetryMissingEnum.NotRecorded, "otherMs");
                return;
            }

            // A pause that the end of the trial cut short is recorded with its planned length, and a host's agent may do several things at once.
            double excess = Known(r) - r.DurationMs.Value;
            r.RetryWaitMs = Cut(r.RetryWaitMs, ref excess);
            r.RequestWaitMs = Cut(r.RequestWaitMs, ref excess);
            r.ToolMs = Cut(r.ToolMs, ref excess);
            r.ResponseMs = Cut(r.ResponseMs, ref excess);
            r.GeneratingMs = Cut(r.GeneratingMs, ref excess);
            r.FirstOutputWaitMs = Cut(r.FirstOutputWaitMs, ref excess);
            r.GradingMs = Cut(r.GradingMs, ref excess);
            r.SetupMs = Cut(r.SetupMs, ref excess);
            r.CleanupMs = Cut(r.CleanupMs, ref excess);
            r.QueueMs = Cut(r.QueueMs, ref excess);
            r.ModelMs = (r.FirstOutputWaitMs ?? 0) + (r.GeneratingMs ?? 0) + (r.ResponseMs ?? 0);
            r.OtherMs ??= Math.Max(0, r.DurationMs.Value - Known(r));
        }

        private static double Known(TrialTelemetry r)
        {
            return (r.QueueMs ?? 0) + (r.SetupMs ?? 0) + (r.RequestWaitMs ?? 0) + (r.RetryWaitMs ?? 0) + (r.FirstOutputWaitMs ?? 0) + (r.GeneratingMs ?? 0) + (r.ResponseMs ?? 0)
                + (r.ToolMs ?? 0) + (r.GradingMs ?? 0) + (r.CleanupMs ?? 0);
        }

        private static double? Cut(double? part, ref double excess)
        {
            if (part == null || excess <= 0) return part;
            double less = Math.Min(part.Value, excess);
            excess -= less;
            return part.Value - less;
        }
    }
}
