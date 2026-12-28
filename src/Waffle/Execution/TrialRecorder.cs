namespace Waffle.Execution
{
    using System;
    using System.Globalization;
    using System.Linq;
    using Waffle.Reporting;
    using Waffle.Telemetry;

    /// <summary>
    /// Ends the record of a trial with the outcome the report gives it.
    /// </summary>
    internal static class TrialRecorder
    {
        /// <summary>
        /// End the record.
        /// </summary>
        /// <returns>Status of the trial.</returns>
        internal static TelemetryStatusEnum End(TelemetryScope<TrialTelemetry> scope, TrialResult result, string? skipped, TemplateSettings settings, TrialTranscript? transcript)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(settings);
            TrialTelemetry r = scope.Record;
            TelemetryStatusEnum status;
            r.Outcome = skipped != null ? "NotApplicable" : result.Status.ToString();
            r.Error = result.Error;
            if (result.Status == TrialStatusEnum.Graded) r.Score = result.Score;
            else r.SetMissing(TelemetryMissingEnum.NotApplicable, "score");
            if (skipped != null)
            {
                status = TelemetryStatusEnum.Skipped;
                r.StopReason = TrialStopReasons.ToolsUnsupported;
            }
            else if (result.TimedOut)
            {
                status = TelemetryStatusEnum.TimedOut;
                r.StopReason = TrialStopReasons.TrialTimeout;
                scope.Event(TelemetryEventEnum.Limit, "The trial reached its time limit of " + (settings.Behavior.TrialTimeoutSeconds ?? 0).ToString(CultureInfo.InvariantCulture) + " seconds.", "trialTimeoutSeconds");
            }
            else if (result.PromptCut)
            {
                status = TelemetryStatusEnum.Skipped;
                r.StopReason = TrialStopReasons.PromptCut;
            }
            else if (result.Status == TrialStatusEnum.Error) status = TelemetryStatusEnum.Error;
            else if (result.Status == TrialStatusEnum.NotRun)
            {
                status = TelemetryStatusEnum.Canceled;
                r.StopReason = TrialStopReasons.RunStopped;
            }
            else
            {
                status = result.Score >= 1 ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Failed;
                if (transcript != null && transcript.Sessions.Any(s => s.IterationLimitReached)) r.StopReason = TrialStopReasons.ToolIterations;
            }
            if (r.StopReason == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "stopReason");
            if (r.Error == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "error");
            foreach (string stage in new[] { "queueMs", "setupMs", "gradingMs", "cleanupMs" }) r.SetMissing(TelemetryMissingEnum.NotApplicable, stage);
            scope.End(status);
            return status;
        }
    }
}
