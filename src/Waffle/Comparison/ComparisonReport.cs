namespace Waffle.Comparison
{
    using System.Collections.Generic;

    /// <summary>
    /// The result of comparing two reports.
    /// </summary>
    public class ComparisonReport
    {
        /// <summary>
        /// Comparison schema version.
        /// </summary>
        public string SchemaVersion { get; set; } = "1.0";

        /// <summary>
        /// Baseline run id.
        /// </summary>
        public string BaselineRunId { get; set; } = "";

        /// <summary>
        /// Candidate run id.
        /// </summary>
        public string CandidateRunId { get; set; } = "";

        /// <summary>
        /// Baseline model.
        /// </summary>
        public string BaselineModel { get; set; } = "";

        /// <summary>
        /// Candidate model.
        /// </summary>
        public string CandidateModel { get; set; } = "";

        /// <summary>
        /// Options used.
        /// </summary>
        public ComparisonOptions Options { get; set; } = new ComparisonOptions();

        /// <summary>
        /// Per-dimension comparisons.
        /// </summary>
        public List<DimensionComparison> Dimensions { get; set; } = new List<DimensionComparison>();

        /// <summary>
        /// Per-sub-dimension comparisons.
        /// </summary>
        public List<DimensionComparison> SubDimensions { get; set; } = new List<DimensionComparison>();

        /// <summary>
        /// Case ids present in only one report.
        /// </summary>
        public List<string> UnmatchedCases { get; set; } = new List<string>();

        /// <summary>
        /// Warnings, for example differing suite versions.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();

        /// <summary>
        /// True when any dimension regressed.
        /// </summary>
        public bool Regression { get; set; } = false;

        /// <summary>
        /// PASS or REGRESSION.
        /// </summary>
        public string Result { get; set; } = "PASS";
    }
}
