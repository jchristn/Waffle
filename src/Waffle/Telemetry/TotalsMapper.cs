namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// Fills in the fields of a record that are sums over the records below it. Values that are already set are kept.
    /// Thread safe (stateless).
    /// </summary>
    internal static class TotalsMapper
    {
        internal static void Fill(TelemetryRecord record, TelemetryTotals t)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(t);
            switch (record)
            {
                case RunTelemetry r:
                    r.Cases ??= t.Cases;
                    r.Trials ??= t.Trials;
                    r.TrialsPassed ??= t.TrialsPassed;
                    r.TrialsFailed ??= t.TrialsFailed;
                    r.TrialsErrored ??= t.TrialsErrored;
                    r.TrialsSkipped ??= t.TrialsSkipped;
                    r.Turns ??= t.Turns;
                    r.Requests ??= t.Requests;
                    r.JudgeRequests ??= t.JudgeRequests;
                    r.Attempts ??= t.Attempts + t.JudgeAttempts;
                    r.Retries ??= t.Retries + t.JudgeRetries;
                    r.ToolCalls ??= t.ToolCalls;
                    r.ChecksPassed ??= t.ChecksPassed;
                    r.ChecksFailed ??= t.ChecksFailed;
                    r.ChecksNotGraded ??= t.ChecksNotGraded;
                    r.Checks ??= t.ChecksPassed + t.ChecksFailed + t.ChecksNotGraded;
                    r.JudgeVotes ??= t.Votes;
                    r.JudgeInputTokens ??= t.JudgeInput;
                    r.JudgeOutputTokens ??= t.JudgeOutput;
                    r.ServedModel ??= t.ServedModel;
                    if (r.JudgeInputTokens == null || r.JudgeOutputTokens == null) AttemptMath.Explain(r, t.JudgeRequests > 0 ? TelemetryMissingEnum.NotReportedByProvider : TelemetryMissingEnum.NotApplicable, "judgeInputTokens", "judgeOutputTokens");
                    if (r.ServedModel == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotReportedByProvider, "servedModel");
                    if (r.PackVersions == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "packVersions", "packHashes");
                    Usage(r, t);
                    break;
                case TrialTelemetry r:
                    r.QueueMs ??= t.Stage(TelemetryStageEnum.Queued);
                    r.SetupMs ??= t.Stage(TelemetryStageEnum.Setup);
                    r.ModelMs ??= t.Stage(TelemetryStageEnum.Model) ?? 0;
                    r.ToolMs ??= t.Stage(TelemetryStageEnum.Tool) ?? 0;
                    r.WorkspaceMs ??= t.Stage(TelemetryStageEnum.Workspace) ?? 0;
                    r.GradingMs ??= t.Stage(TelemetryStageEnum.Grading);
                    r.CleanupMs ??= t.Stage(TelemetryStageEnum.Cleanup);
                    TrialTimes.Fill(r, t);
                    r.Turns ??= t.Turns;
                    r.Requests ??= t.Requests;
                    r.Attempts ??= t.Attempts;
                    r.Retries ??= t.Retries;
                    r.ToolCalls ??= t.ToolCalls;
                    r.ChecksPassed ??= t.ChecksPassed;
                    r.ChecksFailed ??= t.ChecksFailed;
                    r.ChecksNotGraded ??= t.ChecksNotGraded;
                    r.ContextStartTokens ??= t.FirstInput;
                    r.ContextEndTokens ??= t.LastInput;
                    r.ContextGrowthTokens ??= r.ContextEndTokens - r.ContextStartTokens;
                    if (r.ContextStartTokens == null) AttemptMath.Explain(r, TelemetryMissingEnum.NoResponse, "contextStartTokens", "contextEndTokens", "contextGrowthTokens");
                    if (t.Estimated) r.SetOrigin(TelemetryOriginEnum.Estimated, "contextStartTokens", "contextEndTokens", "contextGrowthTokens");
                    if (r.Error == null && r.Status != TelemetryStatusEnum.Error) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "error");
                    if (r.StopReason == null && (r.Status == TelemetryStatusEnum.Ok || r.Status == TelemetryStatusEnum.Failed)) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "stopReason");
                    Usage(r, t);
                    break;
                case TurnTelemetry r:
                    r.ModelMs ??= t.Stage(TelemetryStageEnum.Model) ?? 0;
                    r.ToolMs ??= t.Stage(TelemetryStageEnum.Tool) ?? 0;
                    r.ToolSteps ??= t.ToolSteps;
                    r.ToolCalls ??= t.ToolCalls;
                    r.Requests ??= t.Requests;
                    if (r.FinalText == null) AttemptMath.Explain(r, TelemetryMissingEnum.NoResponse, "finalText", "outputBytes");
                    Usage(r, t);
                    break;
                case RequestTelemetry r:
                    r.Attempts ??= t.Attempts;
                    r.Retries ??= t.Retries;
                    r.ServedModel ??= t.ServedModel;
                    r.FinishReason ??= t.FinishReason;
                    if (r.ServedModel == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotReportedByProvider, "servedModel");
                    if (r.FinishReason == null) AttemptMath.Explain(r, r.Status == TelemetryStatusEnum.Ok ? TelemetryMissingEnum.NotReportedByProvider : TelemetryMissingEnum.NoResponse, "finishReason");
                    if (r.RefusedBy == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "refusedBy");
                    if (r.RequestBody == null) AttemptMath.Explain(r, TelemetryMissingEnum.CaptureDisabled, "requestBody");
                    Usage(r, t);
                    break;
                case HarnessTelemetry r:
                    r.Events ??= t.HarnessEvents;
                    // A host's own agent does not tell what the harness subject measures.
                    if (r.Adapter == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotMeasuredBySubject, "adapter");
                    if (r.ProcessStartedUtc == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotMeasuredBySubject, "processStartedUtc", "processStartMs", "firstEventMs");
                    if (r.TotalTokens == null) r.TotalTokens = Guard.Add(r.InputTokens, r.OutputTokens);
                    break;
                case JudgeVoteTelemetry r:
                    if (t.JudgeRequests > 0) r.Attempts ??= t.JudgeRequests;
                    if (r.Attempts == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotMeasuredBySubject, "attempts");
                    if (r.Error == null && r.Passed != null) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "error");
                    break;
                case CheckTelemetry r:
                    r.Votes ??= t.Votes;
                    long voted = t.VotesPassed + t.VotesFailed;
                    if (r.Agreement == null && voted > 0 && (r.Status == TelemetryStatusEnum.Ok || r.Status == TelemetryStatusEnum.Failed))
                        r.Agreement = (double)(r.Status == TelemetryStatusEnum.Ok ? t.VotesPassed : t.VotesFailed) / voted;
                    if (r.Agreement == null) AttemptMath.Explain(r, TelemetryMissingEnum.NotApplicable, "agreement");
                    break;
            }
        }

        private static void Usage(TelemetryUsage r, TelemetryTotals t)
        {
            r.InputTokens ??= t.Input;
            r.OutputTokens ??= t.Output;
            r.CachedInputTokens ??= t.CachedInput;
            r.CacheWriteTokens ??= t.CacheWrite;
            r.ReasoningTokens ??= t.Reasoning;
            r.TotalTokens ??= Guard.Add(r.InputTokens, r.OutputTokens);
            r.InputPricePerMillion ??= t.InputPrice;
            r.OutputPricePerMillion ??= t.OutputPrice;
            r.CostUsd ??= t.Cost;
            if (t.Estimated) r.SetOrigin(TelemetryOriginEnum.Estimated, "inputTokens", "outputTokens", "totalTokens", "costUsd");
            TelemetryMissingEnum tokens = t.Attempts == 0 ? TelemetryMissingEnum.NotApplicable : TelemetryMissingEnum.NotReportedByProvider;
            if (r.InputTokens == null) AttemptMath.Explain(r, tokens, "inputTokens");
            if (r.OutputTokens == null) AttemptMath.Explain(r, tokens, "outputTokens");
            if (r.TotalTokens == null) AttemptMath.Explain(r, tokens, "totalTokens");
            if (r.CachedInputTokens == null) AttemptMath.Explain(r, tokens, "cachedInputTokens");
            if (r.CacheWriteTokens == null) AttemptMath.Explain(r, tokens, "cacheWriteTokens");
            if (r.ReasoningTokens == null) AttemptMath.Explain(r, tokens, "reasoningTokens");
            if (r.InputPricePerMillion == null) AttemptMath.Explain(r, TelemetryMissingEnum.NoPrice, "inputPricePerMillion");
            if (r.OutputPricePerMillion == null) AttemptMath.Explain(r, TelemetryMissingEnum.NoPrice, "outputPricePerMillion");
            if (r.CostUsd == null) AttemptMath.Explain(r, TelemetryMissingEnum.NoPrice, "costUsd");
        }
    }
}
