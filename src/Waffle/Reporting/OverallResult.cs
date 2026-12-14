namespace Waffle.Reporting
{
    /// <summary>
    /// The unweighted mean across evaluated dimensions.
    /// </summary>
    public class OverallResult
    {
        /// <summary>
        /// Overall score, or null when nothing was graded.
        /// </summary>
        public double? Score { get; set; }

        /// <summary>
        /// Lower bound of the 95% interval.
        /// </summary>
        public double? Low { get; set; }

        /// <summary>
        /// Upper bound of the 95% interval.
        /// </summary>
        public double? High { get; set; }

        /// <summary>
        /// Dimensions with a score.
        /// </summary>
        public int Dimensions { get; set; } = 0;
    }
}
