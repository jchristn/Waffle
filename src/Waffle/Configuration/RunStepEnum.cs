namespace Waffle.Configuration
{
    /// <summary>
    /// The configurable steps of a run.
    /// </summary>
    public enum RunStepEnum
    {
        /// <summary>
        /// Generating, running and grading behavior cases.
        /// </summary>
        Behavior,

        /// <summary>
        /// Judge requests for rubric checks.
        /// </summary>
        Judging,

        /// <summary>
        /// Latency, throughput and context measurements.
        /// </summary>
        Performance,

        /// <summary>
        /// Repository task packs.
        /// </summary>
        Packs
    }
}
