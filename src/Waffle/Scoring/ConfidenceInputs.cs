namespace Waffle.Scoring
{
    /// <summary>
    /// The facts a confidence label is decided from.
    /// </summary>
    public class ConfidenceInputs
    {
        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Cases not applicable.
        /// </summary>
        public int NotApplicable { get; set; } = 0;

        /// <summary>
        /// Interval half-width, or null when there is no interval.
        /// </summary>
        public double? HalfWidth { get; set; } = null;

        /// <summary>
        /// Required checks graded by code.
        /// </summary>
        public long DeterministicChecks { get; set; } = 0;

        /// <summary>
        /// Required checks graded by a judge.
        /// </summary>
        public long JudgedChecks { get; set; } = 0;

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int ErrorTrials { get; set; } = 0;

        /// <summary>
        /// Trials in the denominator (graded and errored).
        /// </summary>
        public int Trials { get; set; } = 0;

        /// <summary>
        /// Judge kappa from a calibration file, or null when uncalibrated.
        /// </summary>
        public double? JudgeKappa { get; set; } = null;
    }
}
