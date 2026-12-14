namespace Waffle.Cli.Tui
{
    using Waffle.Reporting;

    /// <summary>
    /// A dimension's figures in a report summary.
    /// </summary>
    public class DimensionSummary
    {
        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Compliance, or null when not graded.
        /// </summary>
        public double? Score { get; set; } = null;

        /// <summary>
        /// Interval low end.
        /// </summary>
        public double? Low { get; set; } = null;

        /// <summary>
        /// Interval high end.
        /// </summary>
        public double? High { get; set; } = null;

        /// <summary>
        /// Cases.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceLabelEnum Label { get; set; } = ConfidenceLabelEnum.Insufficient;
    }
}
