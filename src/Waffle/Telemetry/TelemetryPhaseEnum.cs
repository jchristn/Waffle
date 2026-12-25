namespace Waffle.Telemetry
{
    /// <summary>
    /// Steps of a run.
    /// </summary>
    public enum TelemetryPhaseEnum
    {
        /// <summary>
        /// Load suites.
        /// </summary>
        Load,

        /// <summary>
        /// Select templates and check applicability.
        /// </summary>
        Plan,

        /// <summary>
        /// Generate cases.
        /// </summary>
        Generate,

        /// <summary>
        /// Run trials.
        /// </summary>
        Evaluate,

        /// <summary>
        /// Ask the judge.
        /// </summary>
        Judge,

        /// <summary>
        /// Measure performance.
        /// </summary>
        Performance,

        /// <summary>
        /// Run task packs.
        /// </summary>
        Packs,

        /// <summary>
        /// Calculate scores.
        /// </summary>
        Score
    }
}
