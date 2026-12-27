namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Sums over everything below one record. Not thread safe; the scope that owns it holds a lock.
    /// </summary>
    internal sealed class TelemetryTotals
    {
        private readonly Dictionary<TelemetryStageEnum, double> _Stages = new Dictionary<TelemetryStageEnum, double>();
        private Dictionary<string, long>? _Calls = null;
        private long? _FirstStep = null;
        private long? _LastStep = null;

        internal long Cases { get; private set; }
        internal long Trials { get; private set; }
        internal long TrialsPassed { get; private set; }
        internal long TrialsFailed { get; private set; }
        internal long TrialsErrored { get; private set; }
        internal long TrialsSkipped { get; private set; }
        internal long Turns { get; private set; }
        internal long Requests { get; private set; }
        internal long JudgeRequests { get; private set; }
        internal long Attempts { get; private set; }
        internal long Retries { get; private set; }
        internal long JudgeAttempts { get; private set; }
        internal long JudgeRetries { get; private set; }
        internal long ToolCalls { get; private set; }
        /// <summary>
        /// Rounds of tool calls. An agent program numbers its calls over the whole trial, so a later turn does not begin at 0.
        /// </summary>
        internal long ToolSteps { get { return _LastStep == null ? 0 : _LastStep.Value - _FirstStep!.Value + 1; } }
        internal long ChecksPassed { get; private set; }
        internal long ChecksFailed { get; private set; }
        internal long ChecksNotGraded { get; private set; }
        internal long Votes { get; private set; }
        internal long VotesPassed { get; private set; }
        internal long VotesFailed { get; private set; }
        internal long HarnessEvents { get; private set; }
        internal long? Input { get; private set; }
        internal long? Output { get; private set; }
        internal long? CachedInput { get; private set; }
        internal long? CacheWrite { get; private set; }
        internal long? Reasoning { get; private set; }
        internal decimal? Cost { get; private set; }
        internal long? JudgeInput { get; private set; }
        internal long? JudgeOutput { get; private set; }
        internal long? FirstInput { get; private set; }
        internal long? LastInput { get; private set; }
        internal bool Estimated { get; private set; }
        internal decimal? InputPrice { get; private set; }
        internal decimal? OutputPrice { get; private set; }
        internal string? ServedModel { get; private set; }
        internal string? FinishReason { get; private set; }

        /// <summary>
        /// Time to the first output of the responses that show it, or null when none did.
        /// </summary>
        internal double? FirstOutputWait { get; private set; }

        /// <summary>
        /// Time from the first output to the end of those responses, or null when none showed it.
        /// </summary>
        internal double? Generating { get; private set; }

        /// <summary>
        /// Why the last response that cannot be divided has no time of its first output, or null.
        /// </summary>
        internal TelemetryMissingEnum? Undivided { get; private set; }

        internal double? Stage(TelemetryStageEnum stage)
        {
            double ms;
            return _Stages.TryGetValue(stage, out ms) ? ms : null;
        }

        internal void AddStage(TelemetryStageEnum stage, double ms)
        {
            double before;
            _Stages.TryGetValue(stage, out before);
            _Stages[stage] = before + Guard.AtLeastZero(ms);
        }

        /// <summary>
        /// Count a call and return how often it was made before.
        /// </summary>
        internal long CountCall(string key)
        {
            ArgumentNullException.ThrowIfNull(key);
            _Calls ??= new Dictionary<string, long>(StringComparer.Ordinal);
            long before;
            _Calls.TryGetValue(key, out before);
            _Calls[key] = before + 1;
            return before;
        }

        internal void Add(TelemetryRecord record, bool judge)
        {
            ArgumentNullException.ThrowIfNull(record);
            switch (record)
            {
                case CaseTelemetry:
                    Cases++;
                    break;
                case TrialTelemetry:
                    Trials++;
                    if (record.Status == TelemetryStatusEnum.Ok) TrialsPassed++;
                    else if (record.Status == TelemetryStatusEnum.Failed) TrialsFailed++;
                    else if (record.Status == TelemetryStatusEnum.Error || record.Status == TelemetryStatusEnum.TimedOut) TrialsErrored++;
                    else TrialsSkipped++;
                    break;
                case TurnTelemetry:
                    Turns++;
                    break;
                case RequestTelemetry:
                    if (judge) JudgeRequests++;
                    else
                    {
                        Requests++;
                        AddRequest((RequestTelemetry)record);
                    }
                    break;
                case AttemptTelemetry a:
                    AddAttempt(a, judge);
                    break;
                case ToolCallTelemetry t:
                    ToolCalls++;
                    _FirstStep = Math.Min(_FirstStep ?? Int64.MaxValue, t.Step ?? 0);
                    _LastStep = Math.Max(_LastStep ?? 0, t.Step ?? 0);
                    AddStage(TelemetryStageEnum.Tool, record.DurationMs ?? 0);
                    break;
                case WorkspaceCommandTelemetry:
                    AddStage(TelemetryStageEnum.Workspace, record.DurationMs ?? 0);
                    break;
                case HarnessEventTelemetry:
                    HarnessEvents++;
                    break;
                case JudgeVoteTelemetry v:
                    Votes++;
                    if (v.Passed == true) VotesPassed++;
                    else if (v.Passed == false) VotesFailed++;
                    break;
                case CheckTelemetry:
                    if (record.Status == TelemetryStatusEnum.Ok) ChecksPassed++;
                    else if (record.Status == TelemetryStatusEnum.Failed) ChecksFailed++;
                    else ChecksNotGraded++;
                    break;
            }
        }

        // A host's own agent may record requests without their attempts. One that was refused or canceled before its first attempt only waited.
        private void AddRequest(RequestTelemetry r)
        {
            if (r.Attempts > 0 || r.RefusedBy != null || r.Status == TelemetryStatusEnum.Canceled) return;
            AddStage(TelemetryStageEnum.Model, r.DurationMs ?? 0);
            Undivided = TelemetryMissingEnum.NotMeasuredBySubject;
        }

        private void AddTimes(AttemptTelemetry a, bool retried)
        {
            AddStage(TelemetryStageEnum.RequestWait, (a.LimiterWaitMs ?? 0) + (a.RateLimitWaitMs ?? 0));
            if (retried) AddStage(TelemetryStageEnum.RetryWait, a.RetryDelayMs ?? 0);
            double took = a.DurationMs ?? a.TotalMs ?? 0;
            AddStage(TelemetryStageEnum.Model, took);
            if (a.FirstOutputMs == null)
            {
                Undivided = AttemptMath.ReasonOf(a, "firstOutputMs");
                return;
            }
            double first = Math.Min(a.FirstOutputMs.Value, took);
            FirstOutputWait = (FirstOutputWait ?? 0) + first;
            Generating = (Generating ?? 0) + (took - first);
        }

        private void AddAttempt(AttemptTelemetry a, bool judge)
        {
            bool retried = a.RetryDecision == TelemetryRetryEnum.Retried;
            if (a.ServedModel != null) ServedModel = a.ServedModel;
            FinishReason = a.FinishReason;
            if (judge)
            {
                JudgeAttempts++;
                if (retried) JudgeRetries++;
                JudgeInput = Sum(JudgeInput, a.InputTokens);
                JudgeOutput = Sum(JudgeOutput, a.OutputTokens);
                return;
            }
            Attempts++;
            if (retried) Retries++;
            AddTimes(a, retried);
            Input = Sum(Input, a.InputTokens);
            Output = Sum(Output, a.OutputTokens);
            CachedInput = Sum(CachedInput, a.CachedInputTokens);
            CacheWrite = Sum(CacheWrite, a.CacheWriteTokens);
            Reasoning = Sum(Reasoning, a.ReasoningTokens);
            if (a.CostUsd != null) Cost = (Cost ?? 0) + a.CostUsd;
            if (a.InputPricePerMillion != null) InputPrice = a.InputPricePerMillion;
            if (a.OutputPricePerMillion != null) OutputPrice = a.OutputPricePerMillion;
            if (a.OriginOf("inputTokens") == TelemetryOriginEnum.Estimated || a.OriginOf("outputTokens") == TelemetryOriginEnum.Estimated) Estimated = true;
            if (a.InputTokens != null)
            {
                FirstInput ??= a.InputTokens;
                LastInput = a.InputTokens;
            }
        }

        private static long? Sum(long? total, long? more)
        {
            return more == null ? total : Guard.Add(total ?? 0, more.Value);
        }
    }
}
