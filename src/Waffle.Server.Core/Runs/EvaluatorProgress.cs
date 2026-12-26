namespace Waffle.Server.Core.Runs
{
    using System;
    using Waffle.Performance;

    /// <summary>
    /// Passes progress of the evaluator on, in the flow of the trial that just ended. Thread safe.
    /// </summary>
    internal sealed class EvaluatorProgress : IProgress<EvaluationProgress>, IProgress<PerformanceProgress>
    {
        private readonly object _Lock = new object();
        private readonly RunExecution _Execution;
        private readonly Action _TrialEnded;
        private readonly Func<bool> _Stopping;
        private EvaluationProgress _Last = new EvaluationProgress();
        private long? _RetriesBefore = null;
        private long _Retries = 0;
        private int _Active = 0;
        private PerformanceProgress? _Measured = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="execution">Execution.</param>
        /// <param name="trialEnded">Called in the flow of a trial when it ended.</param>
        /// <param name="stopping">Whether the run is paused or cancelled, so that it does not look done.</param>
        internal EvaluatorProgress(RunExecution execution, Action trialEnded, Func<bool> stopping)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _TrialEnded = Require.NotNull(trialEnded, nameof(trialEnded));
            _Stopping = Require.NotNull(stopping, nameof(stopping));
        }

        /// <inheritdoc />
        public void Report(EvaluationProgress value)
        {
            Require.NotNull(value, nameof(value));
            _TrialEnded();
            bool last = value.Phase == EvaluationPhaseEnum.Scoring || value.Phase == EvaluationPhaseEnum.Done;
            if (last && _Stopping()) return;
            lock (_Lock)
            {
                // Trials that end together report in any order. An older snapshot must not take a trial back.
                if (value.Phase == _Last.Phase && value.Requests <= _Last.Requests && value.CompletedTrials < _Last.CompletedTrials) return;
                _Last = value;
                // Retries of earlier attempts of the run. Nothing runs yet when the first snapshot is taken.
                if (value.Phase == EvaluationPhaseEnum.Running) _RetriesBefore ??= value.Retries;
                Publish();
            }
        }

        /// <inheritdoc />
        public void Report(PerformanceProgress value)
        {
            Require.NotNull(value, nameof(value));
            if (_Stopping()) return;
            lock (_Lock)
            {
                // Several clients report at once, and the last one is not always the furthest.
                if (_Measured != null && value.Completed < _Measured.Completed) return;
                _Measured = value;
                Publish();
            }
        }

        /// <summary>
        /// Count a trial that started.
        /// </summary>
        internal void TrialStarted()
        {
            lock (_Lock)
            {
                _Active++;
                Publish();
            }
        }

        /// <summary>
        /// Count a trial that ended. The report that follows announces it.
        /// </summary>
        internal void TrialEnded()
        {
            lock (_Lock) _Active = Math.Max(_Active - 1, 0);
        }

        /// <summary>
        /// Count a request that is sent again.
        /// </summary>
        internal void Retried()
        {
            lock (_Lock)
            {
                _Retries++;
                Publish();
            }
        }

        private void Publish()
        {
            Models.Run run = _Execution.Run;
            // The evaluator reads the usage of a resumed run only after planning, but the run knows what it had when it stopped.
            bool planning = _Last.Phase == EvaluationPhaseEnum.Planning;
            _Execution.Progress(new RunProgress
            {
                Phase = _Measured != null && _Last.Phase != EvaluationPhaseEnum.Done ? PerformanceStep.Name : ServerJson.EnumText(_Last.Phase),
                Measurements = _Measured?.Completed ?? 0,
                TotalMeasurements = _Measured?.Planned ?? 0,
                // Before the cases are generated, the evaluator does not know what the plan of the run said.
                TotalTrials = planning && _Last.TotalTrials < 1 ? run.TrialCount : _Last.TotalTrials,
                CompletedTrials = _Last.CompletedTrials,
                ActiveTrials = _Active,
                Errors = planning ? run.ErrorCount : _Last.Errors,
                ChecksTotal = planning ? run.ChecksTotal : _Last.ChecksTotal,
                ChecksPassed = planning ? run.ChecksPassed : _Last.ChecksPassed,
                JudgeRequests = planning ? run.JudgeRequests : _Last.JudgeRequests,
                JudgeInputTokens = planning ? run.JudgeInputTokens : _Last.JudgeInputTokens,
                JudgeOutputTokens = planning ? run.JudgeOutputTokens : _Last.JudgeOutputTokens,
                JudgeCostUsd = planning ? run.JudgeCostUsd : _Last.JudgeCostUsd,
                InputTokens = planning ? run.InputTokens : _Last.InputTokens,
                OutputTokens = planning ? run.OutputTokens : _Last.OutputTokens,
                Requests = planning ? run.Requests : _Last.Requests,
                Retries = planning ? run.Retries : (_RetriesBefore ?? _Last.Retries) + _Retries,
                EstimatedCostUsd = planning ? run.EstimatedCostUsd : _Last.EstimatedCostUsd,
                ElapsedMs = run.StartedUtc == null ? 0 : (Require.Now() - run.StartedUtc.Value).TotalMilliseconds,
                Message = run.CaptureContent ? _Last.Message : null
            });
        }
    }
}
