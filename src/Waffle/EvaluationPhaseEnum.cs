namespace Waffle
{
    /// <summary>
    /// Phase of a run.
    /// </summary>
    public enum EvaluationPhaseEnum
    {
        /// <summary>
        /// Loading suites and generating cases.
        /// </summary>
        Planning,

        /// <summary>
        /// Running trials.
        /// </summary>
        Running,

        /// <summary>
        /// Scoring and writing the report.
        /// </summary>
        Scoring,

        /// <summary>
        /// Finished.
        /// </summary>
        Done
    }
}
