namespace Waffle.Reporting
{
    /// <summary>
    /// How much Waffle trusts a score.
    /// </summary>
    public enum ConfidenceLabelEnum
    {
        /// <summary>
        /// At least 30 cases, a narrow interval, mostly deterministic checks and few errors.
        /// </summary>
        High,

        /// <summary>
        /// At least 20 cases and a moderate interval, judged checks only from a calibrated judge.
        /// </summary>
        Medium,

        /// <summary>
        /// Graded, but missed Medium.
        /// </summary>
        Low,

        /// <summary>
        /// Too few graded cases, too many errors, or nothing applicable.
        /// </summary>
        Insufficient
    }
}
