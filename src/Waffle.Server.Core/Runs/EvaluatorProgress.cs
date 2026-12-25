namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Diagnostics;

    /// <summary>
    /// Passes progress of the evaluator on, in the flow of the trial that just ended.
    /// </summary>
    internal sealed class EvaluatorProgress : IProgress<EvaluationProgress>
    {
        private readonly RunExecution _Execution;
        private readonly Action _TrialEnded;
        private readonly long _Start = Stopwatch.GetTimestamp();

        internal EvaluatorProgress(RunExecution execution, Action trialEnded)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _TrialEnded = Require.NotNull(trialEnded, nameof(trialEnded));
        }

        /// <inheritdoc />
        public void Report(EvaluationProgress value)
        {
            Require.NotNull(value, nameof(value));
            _TrialEnded();
            _Execution.Progress(new RunProgress
            {
                Phase = ServerJson.EnumText(value.Phase),
                TotalTrials = value.TotalTrials,
                CompletedTrials = value.CompletedTrials,
                Errors = value.Errors,
                InputTokens = value.InputTokens,
                OutputTokens = value.OutputTokens,
                EstimatedCostUsd = value.EstimatedCostUsd,
                ElapsedMs = Stopwatch.GetElapsedTime(_Start).TotalMilliseconds,
                Message = _Execution.Run.CaptureContent ? value.Message : null
            });
        }
    }
}
