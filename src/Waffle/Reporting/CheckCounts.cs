namespace Waffle.Reporting
{
    /// <summary>
    /// Check counts for a dimension.
    /// </summary>
    public class CheckCounts
    {
        /// <summary>
        /// Required checks.
        /// </summary>
        public long Total { get; set; } = 0;

        /// <summary>
        /// Passed required checks.
        /// </summary>
        public long Passed { get; set; } = 0;

        /// <summary>
        /// Checks graded by code.
        /// </summary>
        public long Deterministic { get; set; } = 0;

        /// <summary>
        /// Checks graded by a judge.
        /// </summary>
        public long Judged { get; set; } = 0;

        /// <summary>
        /// Checks that could not be graded.
        /// </summary>
        public long NotGraded { get; set; } = 0;
    }
}
