namespace Waffle.Reporting
{
    /// <summary>
    /// Outcome of one trial.
    /// </summary>
    public enum TrialStatusEnum
    {
        /// <summary>
        /// The trial ran and was graded.
        /// </summary>
        Graded,

        /// <summary>
        /// The trial failed after its retries (transport, timeout or protocol error). Scores 0 and counts as an error.
        /// </summary>
        Error,

        /// <summary>
        /// The subject lacks a capability the case needs, or its endpoint cut the prompt. Excluded from the denominator.
        /// </summary>
        NotApplicable,

        /// <summary>
        /// The run stopped (cancellation or budget) before this trial ran. Excluded from the denominator; the run is marked incomplete.
        /// </summary>
        NotRun
    }
}
