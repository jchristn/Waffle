namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using Waffle.Reporting;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Results;

    /// <summary>
    /// How an execution attempt ended.
    /// </summary>
    public sealed class RunOutcome
    {
        private readonly IReadOnlyDictionary<string, TrialTiming> _Timings = new Dictionary<string, TrialTiming>();

        /// <summary>
        /// <c>completed</c>, <c>incomplete</c>, <c>paused</c>, <c>cancelled</c> or <c>failed</c>.
        /// </summary>
        public RunStateEnum State { get; }

        /// <summary>
        /// Report, or null when there is none yet. That of a paused or cancelled run holds what had finished.
        /// </summary>
        public EvaluationReport? Report { get; }

        /// <summary>
        /// Stable code of a failure, or null.
        /// </summary>
        public string? ErrorCode { get; init; }

        /// <summary>
        /// Message of a failure, or null.
        /// </summary>
        public string? ErrorMessage { get; init; }

        /// <summary>
        /// What was measured of the trials of this attempt, by row id. Default empty.
        /// </summary>
        public IReadOnlyDictionary<string, TrialTiming> Timings
        {
            get { return _Timings; }
            init { _Timings = Require.NotNull(value); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="state">State that is not in progress.</param>
        /// <param name="report">Report. Required for <c>completed</c> and <c>incomplete</c>.</param>
        public RunOutcome(RunStateEnum state, EvaluationReport? report)
        {
            Require.Defined(state, nameof(state));
            if (state != RunStateEnum.Paused && !IsEnd(state)) throw new System.ArgumentOutOfRangeException(nameof(state), "An outcome must be paused or ended.");
            if (report == null && (state == RunStateEnum.Completed || state == RunStateEnum.Incomplete)) throw new System.ArgumentNullException(nameof(report));
            State = state;
            Report = report;
        }

        private static bool IsEnd(RunStateEnum state)
        {
            foreach (RunStateEnum end in RunStates.Ended) if (end == state) return true;
            return false;
        }
    }
}
