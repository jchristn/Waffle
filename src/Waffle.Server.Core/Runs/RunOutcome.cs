namespace Waffle.Server.Core.Runs
{
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// How an execution attempt ended.
    /// </summary>
    public sealed class RunOutcome
    {
        /// <summary>
        /// <c>completed</c>, <c>incomplete</c>, <c>paused</c>, <c>cancelled</c> or <c>failed</c>.
        /// </summary>
        public RunStateEnum State { get; }

        /// <summary>
        /// Report, or null when there is none yet. That of a paused or cancelled run holds what had finished.
        /// </summary>
        public EvaluationReport? Report { get; }

        /// <summary>
        /// Results of task packs that are not in the report, or null.
        /// </summary>
        public PackEvaluation? Packs { get; init; }

        /// <summary>
        /// Stable code of a failure, or null.
        /// </summary>
        public string? ErrorCode { get; init; }

        /// <summary>
        /// Message of a failure, or null.
        /// </summary>
        public string? ErrorMessage { get; init; }

        /// <summary>
        /// Whether the run no longer belongs to the runner that was chosen, so that any runner may take it. Default false.
        /// </summary>
        public bool ReleasesRunner { get; init; } = false;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="state">State that is not in progress.</param>
        /// <param name="report">Report. Required for <c>completed</c> and <c>incomplete</c>.</param>
        /// <param name="onlyPacks">Whether the run had only task packs, which have no report. Default false.</param>
        public RunOutcome(RunStateEnum state, EvaluationReport? report, bool onlyPacks = false)
        {
            Require.Defined(state, nameof(state));
            if (state != RunStateEnum.Paused && state != RunStateEnum.WaitingForRunner && !IsEnd(state)) throw new System.ArgumentOutOfRangeException(nameof(state), "An outcome must be paused, waiting for a runner or ended.");
            if (report == null && !onlyPacks && (state == RunStateEnum.Completed || state == RunStateEnum.Incomplete)) throw new System.ArgumentNullException(nameof(report));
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
