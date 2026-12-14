namespace Waffle.Comparison
{
    /// <summary>
    /// Paired comparison of one dimension or sub-dimension.
    /// </summary>
    public class DimensionComparison
    {
        /// <summary>
        /// Dimension or sub-dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Baseline score over matched cases.
        /// </summary>
        public double? Baseline { get; set; }

        /// <summary>
        /// Candidate score over matched cases.
        /// </summary>
        public double? Candidate { get; set; }

        /// <summary>
        /// Candidate minus baseline.
        /// </summary>
        public double? Delta { get; set; }

        /// <summary>
        /// Lower bound of the 95% interval of the delta.
        /// </summary>
        public double? Low { get; set; }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High { get; set; }

        /// <summary>
        /// Cases present in both reports.
        /// </summary>
        public int MatchedCases { get; set; } = 0;

        /// <summary>
        /// Matched cases whose scores differ between the reports.
        /// </summary>
        public int Discordant { get; set; } = 0;

        /// <summary>
        /// Two-sided exact sign test p-value over the discordant cases, or null when none differ.
        /// </summary>
        public double? SignTestP { get; set; }

        /// <summary>
        /// True when the interval excludes zero.
        /// </summary>
        public bool Significant { get; set; } = false;

        /// <summary>
        /// True when the drop exceeds the tolerance and is significant.
        /// </summary>
        public bool Regression { get; set; } = false;

        /// <summary>
        /// True when the gain exceeds the tolerance and is significant.
        /// </summary>
        public bool Improvement { get; set; } = false;
    }
}
